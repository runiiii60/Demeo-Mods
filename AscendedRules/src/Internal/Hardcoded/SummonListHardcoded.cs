// ============================================================
//  AscendedRules — SummonListHardcoded.cs
// ============================================================
//
// What a summoning ability brings, for the rules that the JSON alone cannot
// express (AbilityRandomPieceList of HouseRules works neither per caster nor
// per number):
//
//   - SummonList (ExtendedRules, through the External hook): for a caster (PieceSpec key, "RatKing:Dead"...) and
//     one of its abilities, the exact list of pieces summoned, or pieces added
//     to the ability's random list, or a new random list.
//   - PieceAbilitySummonList (Ascended): the exact list only, with OncePerGame,
//     Caps and MaxDistance; no :Alive / :Dead keys. SummonList comes first.
//
// The abilities are shared by every piece, so their spawn fields are switched
// only for the duration of GameplaySequence.GetAbilityPieceSpawnSettings, then
// put back by the finalizer. An exact list of N pieces is planned as N copies
// of the last one (RandomAmount N to N+1, upper bound excluded), then the
// postfix renames the first settings to the other pieces of the list.

namespace AscendedRules.Internal
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Reflection;
    using Boardgame;
    using Boardgame.Board;
    using Boardgame.BoardEntities;
    using Boardgame.BoardEntities.Abilities;
    using Boardgame.BoardEntities.AI;
    using Boardgame.Data;
    using Boardgame.GameplayEffects;
    using Boardgame.SerializableEvents;
    using DataKeys;
    using HarmonyLib;
    using Behaviour = Boardgame.BoardEntities.AI.Behaviour;

    public static class SummonListHardcoded
    {

        private static MethodInfo? _getAbility, _setSpawnPiece;

        // Set by ExtendedRules: SummonList's entry for this caster and ability (null = none). It comes before PieceAbilitySummonList.
        internal static Func<Piece, AbilityKey, SummonEntry?>? External;
        private static FieldInfo? _attacker;

        // The ability switched for the current call, and its own values.
        private static Ability? _saved;
        private static Ability.SpawnMode _mode;
        private static BoardPieceId _piece;
        private static Ability.SpawnAmount _amount;
        private static int _min, _max, _maxDistance;
        private static bool _fillAoe, _skipIfExists;
        private static Ability.SpawnDistanceStrategy _distanceStrategy;
        private static BoardPieceId[]? _list;

        // What the postfix does to the spawn settings of the current call.
        private static BoardPieceId[]? _mixFirst;
        private static bool _noKey;

        // OncePerGame entries already used, per game; the game of the second Rat King.
        private static readonly Dictionary<string, GameContext> _usedOnce = new Dictionary<string, GameContext>();
        private static GameContext? _respawnGame;

        public static void Patch(Harmony harmony)
        {
            var spawnSettings = AccessTools.Method(typeof(GameplaySequence), "GetAbilityPieceSpawnSettings");
            _getAbility = AccessTools.PropertyGetter(typeof(GameplaySequence), "Ability");
            _attacker = AccessTools.Field(typeof(AbilityContext), "attacker");
            _setSpawnPiece = AccessTools.PropertySetter(typeof(PieceSpawnSettings), "boardPieceId");

            if (spawnSettings == null || _getAbility == null || _attacker == null || _setSpawnPiece == null)
            {
                Plugin.Log?.LogWarning("[SummonListHardcoded] A game member was not found — patch skipped, summons stay native.");
                return;
            }

            _usedOnce.Clear();
            var self = typeof(SummonListHardcoded);
            harmony.Patch(spawnSettings, prefix: new HarmonyMethod(self, nameof(SpawnSettings_Prefix)),
                postfix: new HarmonyMethod(self, nameof(SpawnSettings_Postfix)), finalizer: new HarmonyMethod(self, nameof(SpawnSettings_Finalizer)));
        }

        // True while the Rat King brought back by a OncePerGame summon is created (PartyScaledEnemies' SecondRatKingHealth).
        public static bool IsSecondRatKing() => _respawnGame != null && ReferenceEquals(Game(), _respawnGame);

        private static GameContext Game() => Traverse.Create(typeof(GameHub)).Field<GameContext>("gameContext").Value;

        private static Piece? Performer(AbilityContext context) => ((Target)_attacker!.GetValue(context)).piece;

        // PieceAbilitySummonList keys hold no ":Alive" / ":Dead" (one list for alive and dying).
        private static bool AliveOrDead(string key) => key.Split(':').Skip(1).Any(q => q.Trim().Equals("Alive", StringComparison.OrdinalIgnoreCase) || q.Trim().Equals("Dead", StringComparison.OrdinalIgnoreCase));

        private static bool IsDead(Piece piece) => piece.IsDead() || piece.GetHealth() <= 0;

        private static int Alive(BoardPieceId id) =>
            Game()?.pieceAndTurnController?.GetPieces(p => p != null && p.boardPieceId == id && !IsDead(p)).Length ?? 0;

        private static void SpawnSettings_Prefix(GameplaySequence __instance, AbilityContext abilityContext)
        {
            try
            {
                var ability = _getAbility!.Invoke(__instance, null) as Ability;
                var performer = ability == null ? null : Performer(abilityContext);
                if (ability == null || performer == null) return;


                var entry = External?.Invoke(performer, ability.abilityKey);
                if (entry != null)
                {
                    // These two summons freeze the game: never redirected.
                    if (ability.abilityKey == AbilityKey.SpawnTombstone || ability.abilityKey == AbilityKey.SpawnExplodingBarrel)
                        Plugin.Log?.LogWarning($"[SummonListHardcoded] {ability.abilityKey} is not supported (it freezes the game): line ignored.");
                    else
                        Apply(ability, performer, entry);
                }
                else if (PieceAbilitySummonListRule.Active
                    && PieceSpec.TryFind(PieceAbilitySummonListRule.Config, k => !AliveOrDead(k) && PieceSpec.Matches(k, performer), out var byKey)
                    && byKey.TryGetValue(ability.abilityKey, out var own))
                {
                    if (ability.abilityKey == AbilityKey.SpawnTombstone || ability.abilityKey == AbilityKey.SpawnExplodingBarrel || ability.abilityKey == AbilityKey.SummoningRiftFusion)
                        Plugin.Log?.LogWarning($"[SummonListHardcoded] PieceAbilitySummonList: {ability.abilityKey} cannot be set, line ignored.");
                    else
                        Apply(ability, performer, new SummonEntry { Pieces = own.Pieces ?? new List<BoardPieceId>(), OncePerGame = own.OncePerGame, Caps = own.Caps ?? new Dictionary<BoardPieceId, int>(), MaxDistance = own.MaxDistance });
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[SummonListHardcoded] Error on a summon (native spawn kept): {ex.Message}");
            }
        }

        private static void Apply(Ability ability, Piece performer, SummonEntry entry)
        {
            var name = $"{performer.boardPieceId} {ability.abilityKey}";
            if (entry.OncePerGame)
            {
                var game = Game();
                if (_usedOnce.TryGetValue(name, out var used) && ReferenceEquals(used, game))
                {
                    Save(ability);
                    SetCount(ability, 0);
                    Plugin.Log?.LogInfo($"[SummonListHardcoded] {name}: already used this game, nothing summoned.");
                    return;
                }
                _usedOnce[name] = game;
                if (entry.Pieces.Contains(BoardPieceId.RatKing)) _respawnGame = game;
            }

            var pieces = entry.Pieces.Select(p =>
                entry.Caps.TryGetValue(p, out var cap) && Alive(p) >= cap ? entry.CapReplacement : p)
                .Where(p => p != null).Select(p => p!.Value).ToArray();

            Save(ability);
            switch ((entry.RandomList ?? "").ToLowerInvariant())
            {
                case "add":
                    if (ability.randomPieceList == null || ability.randomPieceList.Length == 0) break;
                    ability.randomPieceList = ability.randomPieceList.Concat(pieces).ToArray();
                    break;
                case "replace":
                    if (pieces.Length == 0) break;
                    ability.usePieceToSpawn = Ability.SpawnMode.PickRandomFromList;
                    ability.randomPieceList = pieces;
                    ability.pieceToSpawn = pieces[0];
                    break;
                default:
                    ability.usePieceToSpawn = Ability.SpawnMode.UsePieceToSpawn;
                    if (pieces.Length > 0) ability.pieceToSpawn = pieces[pieces.Length - 1];
                    SetCount(ability, pieces.Length);
                    ability.spawnFillAOE = false;
                    ability.skipPieceSpawnIfAlreadyExists = false;
                    if (pieces.Length > 1) _mixFirst = pieces.Take(pieces.Length - 1).ToArray();
                    break;
            }

            if (entry.MaxDistance > 0)
            {
                ability.spawnMaxDistance = Math.Max(ability.spawnMaxDistance, entry.MaxDistance);
                ability.spawnDistanceStrategy = Ability.SpawnDistanceStrategy.ClosestFreeTile;
            }
            _noKey = entry.NoKey;
            Plugin.Log?.LogInfo($"[SummonListHardcoded] {name}{(IsDead(performer) ? " (dying)" : "")}: {entry.RandomList ?? "exactly"} {string.Join(", ", pieces)}.");
        }

        // RandomAmount: Range(min, max) with max excluded, so exactly n (0 = nothing).
        private static void SetCount(Ability ability, int n)
        {
            ability.spawnAmount = Ability.SpawnAmount.RandomAmount;
            ability.spawnMinAmount = n;
            ability.spawnMaxAmount = n + 1;
        }

        private static void Save(Ability ability)
        {
            if (_saved != null) return;
            _saved = ability;
            _mode = ability.usePieceToSpawn;
            _piece = ability.pieceToSpawn;
            _amount = ability.spawnAmount;
            _min = ability.spawnMinAmount;
            _max = ability.spawnMaxAmount;
            _fillAoe = ability.spawnFillAOE;
            _skipIfExists = ability.skipPieceSpawnIfAlreadyExists;
            _list = ability.randomPieceList;
            _maxDistance = ability.spawnMaxDistance;
            _distanceStrategy = ability.spawnDistanceStrategy;
        }

        private static void SpawnSettings_Postfix(List<PieceSpawnSettings> __result)
        {
            if (__result == null) return;
            if (_mixFirst != null)
                for (var i = 0; i < __result.Count && i < _mixFirst.Length; i++)
                    _setSpawnPiece!.Invoke(__result[i], new object[] { _mixFirst[i] });
            if (_noKey)
                foreach (var s in __result) s.RemoveEffectState(EffectStateType.KeyEndChest).RemoveEffectState(EffectStateType.Key);
        }

        private static void SpawnSettings_Finalizer()
        {
            _mixFirst = null;
            _noKey = false;
            if (_saved == null) return;
            _saved.randomPieceList = _list;
            _saved.usePieceToSpawn = _mode;
            _saved.pieceToSpawn = _piece;
            _saved.spawnAmount = _amount;
            _saved.spawnMinAmount = _min;
            _saved.spawnMaxAmount = _max;
            _saved.spawnFillAOE = _fillAoe;
            _saved.skipPieceSpawnIfAlreadyExists = _skipIfExists;
            _saved.spawnMaxDistance = _maxDistance;
            _saved.spawnDistanceStrategy = _distanceStrategy;
            _saved = null;
        }
    }
}
