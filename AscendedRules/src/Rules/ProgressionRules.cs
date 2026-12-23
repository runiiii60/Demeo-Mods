// ============================================================
//  AscendedRules — ProgressionRules.cs
// ============================================================
//
// Heroes' progression. LevelUp holds the whole level table in the
// JSON: for each hero and each level, the cards given, the cards made free,
// the stat bonuses and the level-up text, so anyone can build a progressive
// mode by changing the table. The level is kept in the hero's CritChance max
// (level 1 = no level-up yet) and shown by the Flying state's duration.

namespace AscendedRules.Rules
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Boardgame;
    using Boardgame.BoardEntities;
    using Boardgame.BoardEntities.Abilities;
    using Boardgame.SerializableEvents;
    using DataKeys;
    using HarmonyLib;
    using HouseRules.Core.Types;
    using UnityEngine;

    // What one level gives. Keys are AbilityKey names; numbers are the card's cooldown.
    public sealed class LevelEntry
    {
        public string Text = "";

        // These cards cost no AP to this hero from this level on.
        public List<AbilityKey> Free = new List<AbilityKey>();

        // A new card that comes back after N turns (added if the hero does not hold it).
        public Dictionary<AbilityKey, int> Cards = new Dictionary<AbilityKey, int>();

        // A card of the hero's that now comes back after N turns (added if missing).
        public Dictionary<AbilityKey, int> Replenish = new Dictionary<AbilityKey, int>();

        // A card taken away; it comes back after N turns if the level is lost.
        public Dictionary<AbilityKey, int> Take = new Dictionary<AbilityKey, int>();

        // A one-use card, given if the hero does not hold it.
        public List<AbilityKey> OneUse = new List<AbilityKey>();

        // From this level the hero has exactly one of this card, whether he still holds it, played it or never had it:
        // N > 0 = it comes back every N turns, 0 = one use. Replaces Cards, Replenish and OneUse in one field (named Renewable before 0.9.9), and a
        // later level can change the rhythm (3 at level 4, then 2 at level 8): the hero's highest level reached wins.
        public Dictionary<AbilityKey, int> Card = new Dictionary<AbilityKey, int>();

        // Rules that act for this hero only from this level on: HouseRules' FreeHealOnCrit, FreeGoldOnCrit,
        // FreeActionPointsOnCrit, FreeAbilityOnCrit, FreeHealOnHit, FreeBuffOnKill, FreeRandomBuffOnKill,
        // FreeMaxHealthOnKill, and AscendedRules' FreeBuffOnCrit and FreeArmorOnCrit. The rule itself still says what each hero gets;
        // a hero with no Unlock for a rule keeps it from the start, as without LevelUp.
        // "Rule:LastAction" = only on a hit or kill made with the hero's last action point. The highest level reached decides:
        // "FreeGoldOnCrit:LastAction" at 3 then "FreeGoldOnCrit" at 6 = last action only from 3, every time from 6.
        public List<string> Unlock = new List<string>();

        // One knockdown more before the hero is down for good (and one turn more to be picked up).
        public int Knockdowns;

        // Places added to the hero's hand (multiplayer-safe, as CardLimitExtended; adds to it).
        public int HandSize;

        // Base and max of these stats (Health, Strength, MagicBonus, Speed, DamageResist...).
        public Dictionary<Stats.Type, int> Stats = new Dictionary<Stats.Type, int>();

        // The hero's first summon of this kind on the board gains these stats (not lost with the level).
        public Dictionary<BoardPieceId, Dictionary<Stats.Type, int>> Minions = new Dictionary<BoardPieceId, Dictionary<Stats.Type, int>>();
    }

    public sealed class LevelUpConfig
    {
        public int MaxLevel = 10;

        // Shown before the level's Text on a level-up.
        public string Message = "<color=#F0F312>The party has</color> <color=#00FF00>LEVELED UP!</color> ";

        // Knockdowns given at the first turn, before any level-up.
        public int StartKnockdowns;

        // Cards that cost no AP to any hero, whatever the level.
        public List<AbilityKey> AlwaysFree = new List<AbilityKey>();

        // "All" or a hero (HeroBard...) -> level -> what it gives. "All" and the hero's own entry both apply.
        public Dictionary<string, Dictionary<int, LevelEntry>> Heroes = new Dictionary<string, Dictionary<int, LevelEntry>>();

        // Every level-up text in one place: "All" or a hero -> level -> text. It wins over the level's own Text.
        public Dictionary<string, Dictionary<int, string>> Texts = new Dictionary<string, Dictionary<int, string>>();

        // Panel next to the game board in VR (none when empty).
        public string PanelHeader = "<color=#FFA500>Perks and Leveling-Up</color>";
        public string PanelText = "";

        // "Mana": a hero gains a level each time the mana bar fills up.
        // "Points": a hero gains a level each time their action points reach 100
        // (counter on the StrengthInNumbers icon); the mana bar then gives its normal card.
        public string Progression = "Mana";

        // "Points" only: what each action is worth.
        public LevelPointsConfig Points = new LevelPointsConfig();
    }

    // Raw points per action, multiplied by LevelPercentage: 100 points = one level.
    // Defaults are TheGrayAlien's "Demeo Revolutions (POINTS PROGRESSIVE)" values.
    // A negative total cancels the gain but never takes points away.
    public sealed class LevelPointsConfig
    {
        public float KillEnemy = 1, HurtEnemy = 1, HurtBoss = 2, KillBoss = 10;
        public float HurtSelf = -1, KillSelf = -2;
        public float BuffPlayer = 1, HurtPlayer = -1, KillPlayer = -2, RevivePlayer = 4;
        public float LootGold = 2, LootChest = 3, LootStand = 4, OpenDoor = 1, UnlockDoor = 2, UseFountain = 4;

        // Added to every gain while the hero carries the key.
        public float Keyholder;

        // Paid once per critical attack (not per target).
        public float CritBonus;

        // Paid to the whole party when the floor exit is crossed.
        public float FloorClearBonus;

        // +1 point per N max HP of a killed enemy (not bosses; 0 = none).
        public int KillHealthDivisor = 10;

        // Pace: every raw gain is multiplied by this (3.25 = a hit is 3.25 % of a level).
        public float LevelPercentage = 3.25f;

        // Kill value of these pieces in place of KillBoss; a listed piece counts as a boss.
        public Dictionary<BoardPieceId, float> BossPieces = new Dictionary<BoardPieceId, float>();
    }

    //   { "Rule": "LevelUp", "Config": { "MaxLevel": 10, "Heroes": { "All": { "4": { "Stats": { "Health": 2 } } },
    //       "HeroBard": { "2": { "Text": "StrengthenCourage is now FREE", "Free": ["StrengthenCourage"] } } } } }
    public sealed class LevelUpRule : AscendedRule<LevelUpRule, LevelUpConfig>, IMultiplayerSafe
    {
        public LevelUpRule(LevelUpConfig config) : base(config ?? new LevelUpConfig()) { }

        public override string Description => "Heroes level up by filling the mana bar or with action points";

        internal static bool PointsMode => Active && string.Equals(Config.Progression, "Points", StringComparison.OrdinalIgnoreCase);

        private static Context? _context;
        private static readonly HashSet<int> _startKnockdowns = new HashSet<int>();
        private static readonly HashSet<int> _startLevel = new HashSet<int>();
        private static GameObject? _panel;

        protected override void Start(Context context)
        {
            _context = context;
            _startKnockdowns.Clear();
            _startLevel.Clear();
            try
            {
                if (!string.IsNullOrWhiteSpace(Config.PanelText) && MotherbrainGlobalVars.IsRunningOnVRPlatform && _panel == null)
                    _panel = new GameObject("AscendedPerksPanel", typeof(PerksPanel));
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[LevelUp] Perks panel not shown: {ex.Message}");
            }
        }

        protected override void Stop(Context context)
        {
            if (_panel != null) UnityEngine.Object.Destroy(_panel);
            _panel = null;
        }

        internal static void Patch(Harmony harmony)
        {
            var self = typeof(LevelUpRule);
            harmony.Patch(AccessTools.Method(typeof(Piece), "CreatePiece"), postfix: new HarmonyMethod(self, nameof(CreatePiece_Postfix)));
            harmony.Patch(AccessTools.Method(typeof(SerializableEventQueue), "RespondToRequest"), prefix: new HarmonyMethod(self, nameof(Respond_Prefix)));
            harmony.Patch(AccessTools.Method(typeof(Inventory), "RestoreReplenishables"), prefix: new HarmonyMethod(self, nameof(Restore_Prefix)));

            // Unlock: a prefix on the method where each HouseRules rule acts skips it while the hero is below his level.
            foreach (var native in new[] { "FreeHealOnCrit", "FreeGoldOnCrit", "FreeActionPointsOnCrit", "FreeAbilityOnCrit", "FreeHealOnHit", "FreeBuffOnKill", "FreeRandomBuffOnKill", "FreeMaxHealthOnKill" })
            {
                var type = AccessTools.TypeByName("HouseRules.Essentials.Rules." + native + "Rule");
                var method = type == null ? null : AccessTools.GetDeclaredMethods(type).FirstOrDefault(m => m.IsStatic &&
                    (m.Name.StartsWith("Ability_GenerateAttackDamage_") || m.Name == "MotherTracker_TrackUnitDefeated_Prefix"));
                if (method == null)
                {
                    Plugin.Log?.LogWarning($"[LevelUp] Unlock: {native} not found in HouseRules.Essentials, it acts from the start.");
                    continue;
                }
                try
                {
                    var kill = method.Name.StartsWith("MotherTracker");
                    harmony.Patch(method, prefix: new HarmonyMethod(self, kill ? nameof(NativeKill_Prefix) : nameof(NativeHit_Prefix)));
                }
                catch (Exception ex)
                {
                    Plugin.Log?.LogWarning($"[LevelUp] Unlock: {native} could not be patched, it acts from the start ({ex.Message}).");
                }
            }
        }

        // Whether this hero may use this rule now, from his Unlock entries ("All" counts too): none = from the start;
        // otherwise the highest entry reached decides, and ":LastAction" asks for his last action point.
        // A summon or an enemy is never held back: the rule itself decides, as without LevelUp.
        internal static bool Unlocked(Piece? piece, string rule)
        {
            if (!Active || piece == null || !piece.IsPlayer()) return true;
            var state = UnlockState(piece.boardPieceId, Level(piece), rule);
            return state == "yes" || (state == "last" && piece.GetStat(Stats.Type.ActionPoints) <= 0);
        }

        // "yes" (no Unlock, or one reached), "no" (not reached yet) or "last" (reached, last action only).
        internal static string UnlockState(BoardPieceId hero, int level, string rule)
        {
            const string last = ":LastAction";
            var cited = false;
            var best = 0;
            var lastOnly = false;
            foreach (var key in new[] { "All", hero.ToString() })
                if (Config.Heroes.TryGetValue(key, out var levels) && levels != null)
                    foreach (var l in levels)
                        if (l.Value?.Unlock != null)
                            foreach (var u in l.Value.Unlock)
                            {
                                if (u == null) continue;
                                var isLast = u.EndsWith(last, StringComparison.OrdinalIgnoreCase);
                                if ((isLast ? u.Substring(0, u.Length - last.Length) : u) != rule) continue;
                                cited = true;
                                if (l.Key <= level && l.Key >= best) { best = l.Key; lastOnly = isLast; }
                            }
            return !cited ? "yes" : best == 0 ? "no" : lastOnly ? "last" : "yes";
        }

        private static string NativeName(System.Reflection.MethodBase m) => m.DeclaringType?.Name.Replace("Rule", "") ?? "";

        private static bool NativeHit_Prefix(Piece source, System.Reflection.MethodBase __originalMethod) => Unlocked(source, NativeName(__originalMethod));

        private static bool NativeKill_Prefix(Piece attackerUnit, System.Reflection.MethodBase __originalMethod) => Unlocked(attackerUnit, NativeName(__originalMethod));

        internal static int Level(Piece piece) => piece.GetStatMax(Stats.Type.CritChance);

        // The entries of this hero at this level: "All" first, then its own.
        private static IEnumerable<LevelEntry> Entries(BoardPieceId hero, int level)
        {
            foreach (var key in new[] { "All", hero.ToString() })
                if (Config.Heroes.TryGetValue(key, out var levels) && levels != null && levels.TryGetValue(level, out var entry) && entry != null)
                    yield return entry;
        }

        // The hero's own text first, then the "All" one; each from Texts, or else from the level's Text.
        internal static string GetLevelMessage(BoardPieceId hero, int level)
        {
            if (!Active) return "";
            var texts = new List<string>();
            foreach (var key in new[] { hero.ToString(), "All" })
            {
                var text = Config.Texts.TryGetValue(key, out var byLevel) && byLevel != null && byLevel.TryGetValue(level, out var t) ? t
                    : Config.Heroes.TryGetValue(key, out var levels) && levels != null && levels.TryGetValue(level, out var e) && e != null ? e.Text : null;
                if (!string.IsNullOrEmpty(text)) texts.Add(text!);
            }
            return string.Join(" ", texts);
        }

        // Set by ExtendedRules: StartLevel's level (0 = off), and whether HeroSummonList sets this summon's stats itself.
        internal static Func<int>? StartLevel;
        internal static Func<BoardPieceId, bool>? HeroSummonSetsStats;

        private static void CreatePiece_Postfix(ref Piece __result)
        {
            if (!Active || __result == null) return;
            if (!__result.IsPlayer())
            {
                // HeroSummonList sets its stats after this postfix and gives the bonus itself.
                if (__result.Team == TeamData.PVE_PLAYER_TEAM
                    && HeroSummonSetsStats?.Invoke(__result.boardPieceId) != true)
                    BuffNewMinion(__result);
                return;
            }
            __result.effectSink.TrySetStatMaxValue(Stats.Type.CritChance, 1);
            __result.EnableEffectState(EffectStateType.Flying);
            __result.effectSink.SetStatusEffectDuration(EffectStateType.Flying, 1);
        }

        private static void Respond_Prefix(SerializableEventQueue __instance, ref SerializableEvent request)
        {
            if (!Active) return;
            try
            {
                var game = Traverse.Create(__instance).Property<GameContext>("gameContext").Value;
                if (game == null) return;

                if (request.type == SerializableEvent.Type.StartTurn)
                {
                    if (!game.pieceAndTurnController.TryGetPiece(request.pieceId, out var hero) || !hero.IsPlayer()) return;
                    FirstTurn(hero, game);
                    return;
                }

                if (request.type != SerializableEvent.Type.AddCardToPiece || PointsMode) return;
                var add = (SerializableEventAddCardToPiece)request;
                if (Traverse.Create(add).Field<int>("cardSource").Value != (int)MotherTracker.Context.Energy) return;
                var pieceId = Traverse.Create(add).Field<int>("pieceId").Value;
                if (!game.pieceAndTurnController.TryGetPiece(pieceId, out var piece) || !piece.IsPlayer()) return;
                GainLevel(piece, game);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[LevelUp] Level-up error: {ex.Message}");
            }
        }

        // A full mana bar, or 100 action points: the hero stands up, is healed and goes up a level.
        internal static void GainLevel(Piece piece, GameContext game)
        {
            if (piece.IsDowned()) piece.SetIsDowned(false, game.pieceAndTurnController, null, default);
            piece.effectSink.Heal(piece.GetMaxHealth());
            piece.DisableEffectState(EffectStateType.Heal);
            piece.EnableEffectState(EffectStateType.Heal, 1);

            var next = Level(piece);
            if (next >= Config.MaxLevel) return;
            next++;
            GameUI.ShowCameraMessage(Config.Message + GetLevelMessage(piece.boardPieceId, next), 6);
            GrantLevel(piece, next, game);
            ApplyCosts(piece);
        }

        // First turn of a hero: the starting knockdowns, then StartLevel.
        private static void FirstTurn(Piece hero, GameContext game)
        {
            if (_startKnockdowns.Add(hero.networkID) && Config.StartKnockdowns != 0 && Level(hero) == 1)
                Knockdowns(hero, Config.StartKnockdowns);

            var start = StartLevel?.Invoke() ?? 0;
            if (start <= 0 || !_startLevel.Add(hero.networkID)) return;
            var target = Math.Min(start, Config.MaxLevel);
            var health = hero.GetHealth();
            var maxHealth = hero.GetMaxHealth();
            for (var level = Level(hero) + 1; level <= target; level++) GrantLevel(hero, level, game);
            var gained = hero.GetMaxHealth() - maxHealth;
            if (gained > 0) hero.effectSink.TrySetStatBaseValue(Stats.Type.Health, health + gained);
            ApplyCosts(hero);
            Plugin.Log?.LogInfo($"[LevelUp] {hero.boardPieceId} starts at level {target}.");
        }

        internal static void GrantLevel(Piece piece, int level, GameContext game)
        {
            piece.effectSink.TrySetStatMaxValue(Stats.Type.CritChance, level);
            piece.effectSink.SetStatusEffectDuration(EffectStateType.Flying, level);
            foreach (var e in Entries(piece.boardPieceId, level))
            {
                if (e.Knockdowns != 0) Knockdowns(piece, e.Knockdowns);
                if (e.HandSize != 0) HandSize(piece, e.HandSize);
                foreach (var s in e.Stats) AddStat(piece, s.Key, s.Value);
                foreach (var c in e.Take) RemoveCard(piece, c.Key);
                foreach (var c in e.Cards) if (!Holds(piece, c.Key)) AddCard(piece, c.Key, c.Value, true);
                foreach (var c in e.Replenish) { RemoveCard(piece, c.Key); AddCard(piece, c.Key, c.Value, true); }
                foreach (var c in e.OneUse) if (!Holds(piece, c)) AddCard(piece, c, 0, false);
                foreach (var c in e.Card) { RemoveCard(piece, c.Key); AddCard(piece, c.Key, c.Value, c.Value > 0); }
                foreach (var m in e.Minions)
                {
                    var minion = game.pieceAndTurnController.GetPieces(p => p != null && p.boardPieceId == m.Key && !p.IsDead()).FirstOrDefault();
                    if (minion != null) foreach (var s in m.Value) AddStat(minion, s.Key, s.Value);
                }
            }
            piece.AddGold(0);
        }

        // What a lost level gave is taken back (LevelLossOnRevive).
        internal static void RevertLevel(Piece piece, int level)
        {
            foreach (var e in Entries(piece.boardPieceId, level))
            {
                if (e.Knockdowns != 0) Knockdowns(piece, -e.Knockdowns);
                if (e.HandSize != 0) HandSize(piece, -e.HandSize);
                foreach (var s in e.Stats) AddStat(piece, s.Key, -s.Value);
                foreach (var c in e.Cards) RemoveCard(piece, c.Key);
                foreach (var c in e.Replenish) StopReplenishing(piece, c.Key);
                // a card that a lower level already gives keeps coming back (ApplyCosts sets that level's rhythm); otherwise it stays, one use
                foreach (var c in e.Card)
                    if (c.Value > 0 && !Enumerable.Range(1, level - 1).Any(l => Entries(piece.boardPieceId, l).Any(x => x.Card.TryGetValue(c.Key, out var n) && n > 0)))
                        StopReplenishing(piece, c.Key);
                foreach (var c in e.Take) if (!Holds(piece, c.Key)) AddCard(piece, c.Key, c.Value, true);
            }
            piece.AddGold(0);
        }

        private static void Knockdowns(Piece piece, int n)
        {
            piece.effectSink.TrySetStatBaseValue(Stats.Type.DownedCounter, piece.GetStat(Stats.Type.DownedCounter) - n);
            piece.effectSink.TrySetStatBaseValue(Stats.Type.DownedTimer, piece.GetStat(Stats.Type.DownedTimer) + n);
        }

        // The hand limit lives in the inventory, which the host sends to every player at the next board sync.
        private static void HandSize(Piece piece, int n)
        {
            CardLimitExtendedRule.AddSlots(piece.inventory, n);
            HouseRules.Core.HR.ScheduleBoardSync();
        }

        private static void AddStat(Piece piece, Stats.Type stat, int delta)
        {
            var sink = piece.effectSink;
            if (stat == Stats.Type.Health)
            {
                sink.TrySetStatBaseValue(stat, piece.GetHealth() + delta);
                sink.TrySetStatMaxValue(stat, piece.GetMaxHealth() + delta);
                return;
            }
            sink.TrySetStatBaseValue(stat, piece.GetStat(stat) + delta);
            sink.TrySetStatMaxValue(stat, piece.GetStatMax(stat) + delta);
        }

        private static bool Holds(Piece piece, AbilityKey key) => piece.inventory.Items.Any(i => i.AbilityKey == key);

        private static Traverse<int> Replenishables(Piece piece) => Traverse.Create(piece.inventory).Field<int>("numberOfReplenishableCards");

        private static void AddCard(Piece piece, AbilityKey key, int cooldown, bool replenish)
        {
            if (replenish) Replenishables(piece).Value += 1;
            piece.inventory.Items.Add(new Inventory.Item(key, flags: replenish ? (Inventory.ItemFlag)1 : 0, originalOwner: -1, replenishCooldown: cooldown));
        }

        private static void RemoveCard(Piece piece, AbilityKey key)
        {
            var i = piece.inventory.Items.FindIndex(x => x.AbilityKey == key);
            if (i < 0) return;
            if (piece.inventory.Items[i].IsReplenishing) Replenishables(piece).Value -= 1;
            piece.inventory.Items.RemoveAt(i);
        }

        private static void StopReplenishing(Piece piece, AbilityKey key)
        {
            var i = piece.inventory.Items.FindIndex(x => x.AbilityKey == key && x.IsReplenishing);
            if (i < 0) return;
            var item = piece.inventory.Items[i];
            item.flags &= ~(Inventory.ItemFlag)1;
            item.replenishCooldown = 0;
            piece.inventory.Items[i] = item;
            Replenishables(piece).Value -= 1;
        }

        // Card costs and cooldowns are on the shared abilities: they are set for the hero whose cards come back.
        private static bool Restore_Prefix(Piece piece)
        {
            if (!Active || piece == null || !piece.IsPlayer()) return true;
            try
            {
                if (piece.HasEffectState(EffectStateType.ConfusedPermanentVisualOnly))
                    piece.DisableEffectState(EffectStateType.ConfusedPermanentVisualOnly);
                ApplyCosts(piece);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[LevelUp] Card costs not set: {ex.Message}");
            }
            return true;
        }

        // A summon made after a level-up gets the Minions bonuses of the hero's levels reached so far.
        // shortcut: the first living hero with a bonus for this summon gets the credit; fine while each summon belongs to one class.
        internal static void BuffNewMinion(Piece minion)
        {
            try
            {
                var game = Traverse.Create(typeof(GameHub)).Field<GameContext>("gameContext").Value;
                var pieces = game?.pieceAndTurnController == null ? null
                    : Traverse.Create(game.pieceAndTurnController).Field<Dictionary<int, Piece>>("pieces").Value;
                if (pieces == null) return;
                foreach (var hero in pieces.Values.Where(p => p != null && p.IsPlayer() && !p.IsDead()))
                {
                    var bonus = new List<KeyValuePair<Stats.Type, int>>();
                    for (var l = 1; l <= Level(hero); l++)
                        foreach (var e in Entries(hero.boardPieceId, l))
                            if (e.Minions.TryGetValue(minion.boardPieceId, out var stats)) bonus.AddRange(stats);
                    if (bonus.Count == 0) continue;
                    foreach (var s in bonus) AddStat(minion, s.Key, s.Value);
                    return;
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[LevelUp] Summon bonus not given: {ex.Message}");
            }
        }

        // The cost of a card the hero has not made free yet: AbilityActionCostAdjusted's if it sets one, else a cost.
        private static bool PaidCost(AbilityKey key)
        {
            foreach (var rule in HouseRules.Core.HR.SelectedRuleset.Rules)
                if (rule.GetType().Name == "AbilityActionCostAdjustedRule" && rule is IConfigWritable<Dictionary<AbilityKey, bool>> costs
                    && costs.GetConfigObject().TryGetValue(key, out var cost)) return cost;
            return true;
        }

        private static void ApplyCosts(Piece piece)
        {
            if (_context == null) return;
            var level = Level(piece);
            var all = Config.Heroes.Values.Where(v => v != null).SelectMany(v => v.Values).Where(e => e != null).ToList();
            var free = new HashSet<AbilityKey>(Config.AlwaysFree);
            for (var l = 1; l <= level; l++)
                foreach (var e in Entries(piece.boardPieceId, l)) free.UnionWith(e.Free);
            foreach (var key in all.SelectMany(e => e.Free).Concat(Config.AlwaysFree).Distinct())
            {
                var cost = !free.Contains(key) && PaidCost(key);
                _context.AbilityFactory.LoadAbility(key).OnLoaded(a => a.costActionPoint = cost);
            }
            var cooldowns = new Dictionary<AbilityKey, int>();
            foreach (var pair in all.SelectMany(e => e.Cards.Concat(e.Replenish)).GroupBy(p => p.Key)) cooldowns[pair.Key] = pair.First().Value;
            // Card follows this hero's levels: set before his cards come back, like the costs above
            for (var l = 1; l <= level; l++)
                foreach (var e in Entries(piece.boardPieceId, l))
                    foreach (var c in e.Card) if (c.Value > 0) cooldowns[c.Key] = c.Value;
            foreach (var pair in cooldowns)
            {
                var cooldown = pair.Value;
                _context.AbilityFactory.LoadAbility(pair.Key).OnLoaded(a => a.replenishCooldownAfterEffectsEnd = cooldown);
            }
        }
    }

    // A hero revived by another player's Revive card loses a level and what it gave.
    //   { "Rule": "LevelLossOnRevive", "Config": true }
    public sealed class LevelLossOnReviveRule : AscendedRule<LevelLossOnReviveRule, bool>, IMultiplayerSafe
    {
        public LevelLossOnReviveRule(bool config) : base(config) { }

        public override string Description => "Heroes lose a level if revived without using magic or a potion";

        internal static void Patch(Harmony harmony) =>
            harmony.Patch(AccessTools.Method(typeof(MotherTracker), "TrackRevive"),
                prefix: new HarmonyMethod(typeof(LevelLossOnReviveRule), nameof(Revive_Prefix)));

        private static void Revive_Prefix(Piece revivedPiece, AbilityKey sourceAbility)
        {
            try
            {
                if (!Active || !LevelUpRule.Active || sourceAbility != AbilityKey.Revive || revivedPiece == null) return;
                var level = LevelUpRule.Level(revivedPiece);
                if (level < 2) return;
                revivedPiece.effectSink.TrySetStatMaxValue(Stats.Type.CritChance, level - 1);
                revivedPiece.effectSink.SetStatusEffectDuration(EffectStateType.Flying, level - 1);
                revivedPiece.effectSink.AddStatusEffect(EffectStateType.ConfusedPermanentVisualOnly, -1);
                LevelUpRule.RevertLevel(revivedPiece, level);
                // Points mode: the hero starts the lower level again from 0, as in Point Progressive.
                if (LevelUpRule.PointsMode) Internal.AscendedPointsHardcoded.ResetPoints(revivedPiece);
                var name = revivedPiece.boardPieceId.ToString().Replace("Hero", "");
                GameUI.ShowCameraMessage($"<color=#F0F312>{name}</color> <color=#FF1C06>LOST a level!</color> Now level {level - 1}", 6);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[LevelLossOnRevive] Level not taken back: {ex.Message}");
            }
        }
    }

    // Counts each hero's points on the StrengthInNumbers icon (display only).
    //   { "Rule": "ActionPointsCounter", "Config": true }
    public sealed class ActionPointsCounterRule : AscendedRule<ActionPointsCounterRule, bool>, IMultiplayerSafe
    {
        public ActionPointsCounterRule(bool config) : base(config) { }

        public override string Description => "Heroes' points shown on the StrengthInNumbers icon";
    }
}
