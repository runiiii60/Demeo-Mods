// ============================================================
//  AscendedRules — RatKingShockwaveHardcoded.cs
// ============================================================
//
// Gives the Rat King the telegraphed shockwave of the town boss (BossTown,
// the mad elven king): it charges up at the end of its turn, the tiles around
// it light up during the heroes' turn, and the explosion goes off as the very
// first action of its next turn.
//
// The town boss does this in TownBossBehaviour, which only works on the town
// map (throne, walls, hands: CheckLevelSetup), so the same two steps are
// rebuilt here on the Rat King's plan (PieceAI.CreatePlan):
//
//   1. Charge — on its last action of the turn (1 AP left, or a plan that
//      ends the turn, or nothing to do: the native AI ends the Rat King's turn
//      right after any attack, so "1 AP left" alone never came up;
//      where the Rat King has the bosses' fallback behaviour and plays
//      its whole turn, only with 1 AP left, so the charge never wastes AP), not already
//      charged, and with a living hero inside the BossShockwave area around
//      it, the planned action is replaced by ElvenKingShockwaveChargeup on its
//      own tile, the KingShockwaveCharge state (added explicitly, in case the
//      ability's data does not add it on this piece) and an end of turn.
//      So that it happens at least once in the fight, its first charge only
//      needs the Rat King to be visible to the heroes, not a hero in the area.
//   2. Explosion — on the first action of its next turn, if it still holds
//      KingShockwaveCharge, the plan becomes BossShockwave on its own tile,
//      then the state is removed. The rest of the turn plays as usual.
//
// The charged pose of the elven king (PieceVisualStateFlag.ElvenKingShockWave,
// set by KingShockwaveAnim through ElvenKingSwitchStateHelper) is an animation
// of the king's own model and does nothing on another model. As the closest
// equivalent, the Rat King wears the generic AbilityBuildUp state while
// charged: the charge-up glow monsters show before a big attack (the goblin's
// charge, the Unspoken's banish). It is removed when the shockwave goes off.
//
// The lit tiles come from TileHighlightController.UpdateElvenKingShockwaveHighLight,
// which draws the BossShockwave area around a Boss-type piece holding
// KingShockwaveCharge, but only when that piece is BossTown. A transpiler
// swaps that one id test for IsShockwaveKing, which also accepts the listed
// pieces. The area, the damage and the visuals stay the game's
// own (BossShockwave data; tune with AbilityDamageAllOverridden or
// AbilityAoeAdjusted in the JSON).
//
// The highlight code only looks at Boss-type pieces (GetPieceByType(Boss)); that
// call is swapped too, for ShockwaveCandidates, so a listed piece that is not
// Boss-type (the Mad Elven King's hands) gets its tiles lit as well.
//
// IceAge and TheCrypt: the Elven Summoner gets the same charged shockwave. Like the Unbound
// Rat King, it also charges on a plan that ends its turn, since the native AI
// ends its turn right after an attack. Its tiles light up only if the game
// counts it as a Boss-type piece (the highlight only looks at those).
//
// TheCrypt: the Elven Summoner gets it too, as in IceAge.
// Crypt UnHeard: the Rat King has it instead of the Elven Summoner, with the
// same rules (charges on a plan that ends its turn). Crypt Overload: the same,
// the Rat King only, never the Elven Summoner.
// ChargedShockwaveRule loads BossShockwave and its charge-up at activation, so the
// first charge is not lost to a load in progress.
//
// Safety net: Behaviour.CanUseAbility answers no for BossShockwave on a listed piece that is not charged,
// so its own behaviours (RangedSpellCaster...) never fire the shockwave without the charge-up first.
//
// Scope: the pieces of ChargedShockwave.
// Any error falls back to the native plan for that call.
//
// Crypt Overload: a king that cannot act this turn (petrified, stunned, frozen) neither fires nor charges.
//
// Patch: Postfix on Piece.RestoreActionPoints, PieceAI.CreatePlan and Behaviour.CanUseAbility (both overloads);
//        Transpiler on TileHighlightController.UpdateElvenKingShockwaveHighLight

namespace AscendedRules.Internal
{

    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Reflection;
    using System.Reflection.Emit;
    using Boardgame;
    using Boardgame.BoardEntities;
    using Boardgame.BoardEntities.Abilities;
    using Boardgame.BoardEntities.AI;
    using Boardgame.Data;
    using Boardgame.LevelLoading;
    using Boardgame.SerializableEvents;
    using DataKeys;
    using HarmonyLib;

    public static class RatKingShockwaveHardcoded
    {
        private const AbilityKey Chargeup = AbilityKey.ElvenKingShockwaveChargeup;
        private const AbilityKey Shockwave = AbilityKey.BossShockwave;
        private const EffectStateType Charged = EffectStateType.KingShockwaveCharge;
        private const EffectStateType Glow = EffectStateType.AbilityBuildUp;

        private static readonly HashSet<int> _turnStart = new HashSet<int>();
        private static readonly HashSet<int> _chargedOnce = new HashSet<int>();
        private static readonly HashSet<int> _firedThisTurn = new HashSet<int>();
        private static bool _loadFailureLogged;
        private static AbilityFactory? _factory;

        public static void Patch(Harmony harmony)
        {
            var restore = AccessTools.Method(typeof(Piece), "RestoreActionPoints");
            var createPlan = AccessTools.Method(typeof(PieceAI), "CreatePlan",
                new[] { typeof(Piece), typeof(PieceAndTurnController), typeof(BoardModel), typeof(LevelLoaderAndInitializer) });
            var highlight = AccessTools.Method(typeof(TileHighlightController), "UpdateElvenKingShockwaveHighLight");

            if (restore == null || createPlan == null || highlight == null)
            {
                Plugin.Log?.LogWarning("[RatKingShockwaveHardcoded] A game member was not found — patch skipped, the Rat King has no shockwave.");
                return;
            }

            var self = typeof(RatKingShockwaveHardcoded);
            harmony.Patch(restore, postfix: new HarmonyMethod(self, nameof(RestoreActionPoints_Postfix)));
            harmony.Patch(createPlan, postfix: new HarmonyMethod(self, nameof(CreatePlan_Postfix)));
            harmony.Patch(highlight, transpiler: new HarmonyMethod(self, nameof(Highlight_Transpiler)));
            // both overloads, as Volcom2KingHandsHardcoded does
            var ai = typeof(Boardgame.BoardEntities.AI.Behaviour);
            var canUse = AccessTools.Method(ai, "CanUseAbility", new[] { typeof(Piece), typeof(Ability) });
            var logger = AccessTools.TypeByName("Boardgame.BoardEntities.AI.AILogger");
            var canUse3 = logger == null ? null : AccessTools.Method(ai, "CanUseAbility", new[] { typeof(Piece), typeof(Ability), logger });
            foreach (var m in new[] { canUse, canUse3 })
                if (m != null) harmony.Patch(m, postfix: new HarmonyMethod(self, nameof(CanUse_Postfix)));
            if (canUse == null && canUse3 == null) Plugin.Log?.LogWarning("[RatKingShockwaveHardcoded] Behaviour.CanUseAbility not found — a listed piece may still cast BossShockwave without charging first.");

            Plugin.Log?.LogInfo("[RatKingShockwaveHardcoded] Patch applied (outside HouseRules and the JSON, invisible in the panel) — Rat King charges a shockwave at the end of its turn and fires it first thing next turn.");
        }

        // The pieces listed in ChargedShockwave.
        private static bool IsShockwaveSummoner(BoardPieceId id) =>
            ChargedShockwaveRule.Active && ChargedShockwaveRule.Config.Pieces.Contains(id)
            // Crypt Overload: the Mad Elven King (BossTown) has it too, off the town map (no TownBossBehaviour there).
;

        private static bool IsAscendedRatKing(Piece? piece) =>
            piece != null && IsShockwaveSummoner(piece.boardPieceId);

        // Replaces "boardPieceId == BossTown" in the highlight code.
        public static bool IsShockwaveKing(BoardPieceId id) =>
            id == BoardPieceId.BossTown || IsShockwaveSummoner(id);

        // Replaces "GetPieceByType(Boss)" in the highlight code: the charged pieces of
        // ChargedShockwave come first, so a piece that is not Boss-type (a king's hand)
        // gets its tiles lit too.
        // shortcut: the native code lights one piece's area only; two pieces charged at once show the first one, enough while charges are rare.
        public static Piece[] ShockwaveCandidates(PieceAndTurnController ptc, PieceType type)
        {
            var native = ptc.GetPieceByType(type);
            if (!ChargedShockwaveRule.Active) return native;
            var charged = ptc.GetPieces(p => p != null && IsShockwaveSummoner(p.boardPieceId) && p.HasEffectState(Charged));
            return charged.Length == 0 ? native : charged.Concat(native ?? Array.Empty<Piece>()).ToArray();
        }

        private static IEnumerable<CodeInstruction> Highlight_Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var list = instructions.ToList();
            var byType = list.FindIndex(c => (c.opcode == OpCodes.Callvirt || c.opcode == OpCodes.Call)
                && c.operand is MethodInfo m && m.Name == "GetPieceByType");
            if (byType >= 0)
                list[byType] = new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(RatKingShockwaveHardcoded), nameof(ShockwaveCandidates))).MoveLabelsFrom(list[byType]);
            else Plugin.Log?.LogWarning("[RatKingShockwaveHardcoded] GetPieceByType not found in the highlight code — only Boss-type pieces get their tiles lit.");
            var replaced = false;
            for (var i = 0; i < list.Count - 1; i++)
            {
                if (list[i].opcode == OpCodes.Ldc_I4 && list[i].operand is int v && v == (int)BoardPieceId.BossTown
                    && (list[i + 1].opcode == OpCodes.Bne_Un_S || list[i + 1].opcode == OpCodes.Bne_Un))
                {
                    list[i] = new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(RatKingShockwaveHardcoded), nameof(IsShockwaveKing))).MoveLabelsFrom(list[i]);
                    list[i + 1] = new CodeInstruction(list[i + 1].opcode == OpCodes.Bne_Un_S ? OpCodes.Brfalse_S : OpCodes.Brfalse, list[i + 1].operand).MoveLabelsFrom(list[i + 1]);
                    replaced = true;
                    break;
                }
            }
            if (!replaced) Plugin.Log?.LogWarning("[RatKingShockwaveHardcoded] BossTown test not found in the highlight code — the Rat King's tiles will not light up.");
            return list;
        }

        private static Ability? Load(AbilityKey key)
        {
            if (_factory == null)
            {
                // RG.Code.Boardgame.AssetContext.DI.Container.Resolve<AbilityFactory>(), without referencing Zenject.
                var container = AccessTools.Property(AccessTools.TypeByName("RG.Code.Boardgame.AssetContext.DI"), "Container")?.GetValue(null);
                var resolve = container?.GetType().GetMethods().FirstOrDefault(m => m.Name == "Resolve" && m.IsGenericMethod && m.GetParameters().Length == 0);
                _factory = resolve?.MakeGenericMethod(typeof(AbilityFactory)).Invoke(container, null) as AbilityFactory;
            }
            return _factory != null && _factory.LoadAbility(key).TryGetResult(out var ability) ? ability : null;
        }

        private static bool HeroInArea(Piece piece, Ability shockwave, PieceAndTurnController ptc, BoardModel boardModel)
        {
            var area = shockwave.CreateAreaOfEffect(piece.gridPos.min, piece.gridPos, ptc, boardModel, piece.Team);
            foreach (var hero in ptc.GetPlayerPieces())
            {
                if (hero == null || hero.IsDowned()) continue;
                var tile = hero.gridPos.min;
                if (area.IsValidMoveOrAction(in tile)) return true;
            }
            return false;
        }

        // Turns played by each shockwave boss (counted at its turn start); CryptUnheardHardcoded paces the Mad Elven King's spells with it.
        private static readonly Dictionary<Piece, int> _turns = new Dictionary<Piece, int>();
        internal static int TurnOf(Piece piece) => _turns.TryGetValue(piece, out var t) ? t : 0;

        private static void RestoreActionPoints_Postfix(Piece __instance)
        {
            if (!IsAscendedRatKing(__instance)) return;
            _turns[__instance] = TurnOf(__instance) + 1;
            _turnStart.Add(__instance.networkID);
            _firedThisTurn.Remove(__instance.networkID);
        }

        // Safety net: a listed piece's own AI never picks BossShockwave without the charge first. The charged
        // shot is planned above with its own UseAbility event and does not go through this check.
        private static void CanUse_Postfix(Piece __0, Ability __1, ref bool __result)
        {
            if (__result && __1 != null && __1.abilityKey == Shockwave && IsAscendedRatKing(__0) && !__0!.HasEffectState(Charged))
                __result = false;
        }

        private static void CreatePlan_Postfix(Piece piece, PieceAndTurnController pieceAndTurnController, BoardModel boardModel, ref SerializableEvent[] __result)
        {
            if (!IsAscendedRatKing(piece)) return;
            // Crypt Overload: a petrified, stunned or frozen king neither fires nor charges; the game's plan (end of turn) stays.
            if (ChargedShockwaveRule.Config.NotWhenDisabled && piece.CannotDoActionsThisTurn()) return;

            try
            {
                var id = piece.networkID;
                var tile = piece.gridPos.min;
                var first = _turnStart.Remove(id);
                var charged = piece.HasEffectState(Charged);

                if (first && charged)
                {
                    __result = new SerializableEvent[]
                    {
                        SerializableEvent.CreateUseAbility(id, Shockwave, tile, tile),
                        SerializableEvent.CreateRemoveEffectState(id, Charged),
                        SerializableEvent.CreateRemoveEffectState(id, Glow),
                    };
                    _firedThisTurn.Add(id);
                    Plugin.Log?.LogInfo($"[RatKingShockwaveHardcoded] {piece.boardPieceId} fires its shockwave.");
                    return;
                }

                if (charged || _firedThisTurn.Contains(id)) return;
                var lastAction = piece.GetActionPoints() <= 1
                    || (ChargedShockwaveRule.Config.ChargeWhenTurnEnds.Contains(piece.boardPieceId)
                        && (__result == null || __result.Length == 0 || __result.Any(e => e is SerializableEventEndTurn)));
                if (!lastAction) return;

                var shockwave = Load(Shockwave);
                if (shockwave == null)
                {
                    if (!_loadFailureLogged) Plugin.Log?.LogWarning("[RatKingShockwaveHardcoded] BossShockwave could not be loaded yet — no charge this action.");
                    _loadFailureLogged = true;
                    return;
                }
                var guaranteed = !_chargedOnce.Contains(id) && boardModel.IsVisibleInFogOfWarIgnoreDarkness(tile);
                if (!guaranteed && !HeroInArea(piece, shockwave, pieceAndTurnController, boardModel)) return;
                _chargedOnce.Add(id);

                __result = new SerializableEvent[]
                {
                    SerializableEvent.CreateUseAbility(id, Chargeup, tile, tile),
                    SerializableEvent.CreateAddEffectState(id, Charged, -1),
                    SerializableEvent.CreateAddEffectState(id, Glow, -1),
                    SerializableEvent.CreateEndTurn(id),
                };
                Plugin.Log?.LogInfo($"[RatKingShockwaveHardcoded] {piece.boardPieceId} charges its shockwave (fires next turn).");
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[RatKingShockwaveHardcoded] Error (native plan kept): {ex.Message}");
            }
        }
    }
}
