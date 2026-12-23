// ============================================================
//  AscendedRules — EnemyRules.cs
// ============================================================
//
// The rules about how strong the enemies are and how many come. The scaling and
// AI director rules carry their own patches; the others drive patches in
// Internal\Hardcoded (Volcom2Floor2BudgetHardcoded, Volcom2BossWaveHardcoded,
// BerserkExtraActionHardcoded,
// DreadElvenSummonersDisabledHardcoded).

namespace AscendedRules.Rules
{
    using System;
    using System.Collections.Generic;
    using System.Reflection;
    using System.Runtime.CompilerServices;
    using Boardgame;
    using Boardgame.BoardEntities;
    using DataKeys;
    using HarmonyLib;
    using HouseRules.Core.Types;
    using UnityEngine;

    public sealed class PartyScaledConfig
    {
        // [at party level 0, at the max average level]
        public float[] Attack = { 1.1f, 1.4f };
        public float[] Health = { 1.1f, 1.9f };
        public float MaxAverageLevel = 9f;

        // Shape of the curve: 1 = steady (straight line), 2 = exponential (gentle
        // at first, steep at the end). Start and end values stay the same.
        public float Curve = 1f;

        // Scale as a party at MaxAverageLevel from the very first spawn (heroes that
        // start at max level, StartLevel).
        public bool AssumeMaxLevel;

        // Fixed values for these creatures instead of the scaled ones.
        public Dictionary<BoardPieceId, int> Attacks = new Dictionary<BoardPieceId, int>();
        public Dictionary<BoardPieceId, int> Healths = new Dictionary<BoardPieceId, int>();

        // For a creature of Healths: true = its health still shrinks with fewer
        // heroes (the value is the one for a full party), false = always the value.
        public bool FixedHealthFollowsPartySize = true;

        // Health of the Rat King brought back by its own death (0 = scaled as usual).
        public int SecondRatKingHealth;
    }

    // Replaces HouseRules' EnemyAttackScaled and EnemyHealthScaled (which must stay
    // out of the ruleset, or the scaling counts twice) with a multiplier that
    // follows the party's average level (displayed level = CritChance - 1),
    // recomputed every time an enemy is created. Canines are left alone.
    //   { "Rule": "PartyScaledEnemies", "Config": { "Attack": [1.1, 1.4], "Health": [1.1, 1.9], "Curve": 2 } }
    public sealed class PartyScaledEnemiesRule : AscendedRule<PartyScaledEnemiesRule, PartyScaledConfig>, IMultiplayerSafe
    {
        public PartyScaledEnemiesRule(PartyScaledConfig config) : base(config ?? new PartyScaledConfig()) { }

        public override string Description => "Enemies scale with the party's average level";

        internal static void Patch(Harmony harmony)
        {
            harmony.Patch(AccessTools.Method(typeof(Piece), "CreatePiece"),
                postfix: new HarmonyMethod(typeof(PartyScaledEnemiesRule), nameof(CreatePiece_Postfix)));
            harmony.Patch(AccessTools.Method(typeof(Piece), "SetAutoBalanceData"),
                postfix: new HarmonyMethod(typeof(PartyScaledEnemiesRule), nameof(SetAutoBalanceData_Postfix)));
        }

        private static void CreatePiece_Postfix(ref Piece __result, PieceConfigData config)
        {
            if (!Active || __result == null || __result.IsPlayer()) return;
            if (!config.HasPieceType(PieceType.Creature) || config.HasPieceType(PieceType.Canine)) return;

            var c = Config;
            var avgLevel = c.AssumeMaxLevel ? c.MaxAverageLevel : GetPartyAverageLevel();
            var frac = Mathf.Pow(Mathf.Clamp01(avgLevel / c.MaxAverageLevel), c.Curve > 0f ? c.Curve : 1f);
            var attackMultiplier = c.Attack[0] + frac * (c.Attack[1] - c.Attack[0]);
            var healthMultiplier = c.Health[0] + frac * (c.Health[1] - c.Health[0]);

            if (config.AttackDamage >= 1)
            {
                var newAttack = Mathf.RoundToInt(config.AttackDamage * attackMultiplier);
                if (c.Attacks.TryGetValue(config.ID, out var fixedAttack)) newAttack = fixedAttack;
                __result.effectSink.TrySetStatBaseValue(Stats.Type.AttackDamage, newAttack);
            }

            var newHealth = Mathf.RoundToInt(__result.GetMaxHealth(0) * healthMultiplier);
            if (c.Healths.TryGetValue(config.ID, out var fixedHealth)) newHealth = fixedHealth;
            if (c.SecondRatKingHealth > 0 && config.ID == BoardPieceId.RatKing && SummonListHardcoded.IsSecondRatKing())
                newHealth = c.SecondRatKingHealth;
            __result.effectSink.TrySetStatMaxValue(Stats.Type.Health, newHealth);
            __result.effectSink.TrySetStatBaseValue(Stats.Type.Health, newHealth);
        }

        // A creature with a fixed health: either its party-size modifiers are rescaled
        // so the full party gets exactly the value, or they are all 1.
        private static void SetAutoBalanceData_Postfix(Piece __instance, AutoBalancingData dto, int numPlayers, float maxHealthMultipliers)
        {
            try
            {
                if (!Active || __instance == null || dto?.EnemyHPModifiers == null || !__instance.ShouldUseAutoBalance()) return;
                if (!Config.Healths.ContainsKey(__instance.boardPieceId)) return;

                var modifiers = (float[])dto.EnemyHPModifiers.Clone();
                if (!Config.FixedHealthFollowsPartySize)
                {
                    for (var i = 0; i < modifiers.Length; i++) modifiers[i] = 1f;
                }
                else
                {
                    var downOnly = __instance.GetPieceConfig().healthAutoBalanceMode == PieceConfigData.HealthAutoBalanceMode.AutoBalanceDownOnly;
                    var max = 0f;
                    for (var i = 0; i < modifiers.Length; i++)
                    {
                        if (downOnly) modifiers[i] = Mathf.Min(modifiers[i], 1f);
                        max = Mathf.Max(max, modifiers[i]);
                    }

                    if (max <= 0f) return;
                    for (var i = 0; i < modifiers.Length; i++) modifiers[i] /= max;
                }

                __instance.effectSink.SetAutoBalanceModifiers(Stats.Type.Health, modifiers, numPlayers, maxHealthMultipliers);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[PartyScaledEnemies] Boss health: native auto-balance kept ({ex.Message}).");
            }
        }

        internal static float GetPartyAverageLevel()
        {
            try
            {
                var game = Traverse.Create(typeof(GameHub)).Field<GameContext>("gameContext").Value;
                var pieces = game?.pieceAndTurnController == null ? null
                    : Traverse.Create(game.pieceAndTurnController).Field<Dictionary<int, Piece>>("pieces").Value;
                if (pieces == null) return 0f;
                int total = 0, count = 0;
                foreach (var piece in pieces.Values)
                {
                    if (!piece.IsPlayer()) continue;
                    total += Math.Max(0, piece.GetStatMax(Stats.Type.CritChance) - 1);
                    count++;
                }

                return count > 0 ? (float)total / count : 0f;
            }
            catch
            {
                return 0f;
            }
        }
    }

    // Sets AI director constants: spawn budgets, the power soft roof, the hard cap
    // of 50 units on the board, zone saturation, spike triggers and the per-zone
    // caps (Easy 7, Medium 5, Strong 4). Only the names given are changed. The
    // game's values are put back when the ruleset ends.
    //   { "Rule": "AIDirector", "Config": { "MaxNumberOfUnitsOnBoardHardCap": 60 } }
    public sealed class AIDirectorRule : AscendedRule<AIDirectorRule, Dictionary<string, double>>, IMultiplayerSafe
    {
        // Data.GameData.AIDirectorConfig, a static class (written directly).
        private static readonly HashSet<string> StaticFields = new HashSet<string>
        {
            "EasySpawnBudgetMultiplier", "NormalSpawnBudgetMultiplier", "ActivePowerIndexInLevelSoftRoof",
            "MaxNumberOfUnitsOnBoardHardCap", "AllowedSpawnZoneSaturation",
            "SpikeTrigger_MediumMap_ZoneDiscoveryPercentage", "SpikeTrigger_LargeMap_ZoneDiscoveryPercentage",
        };

        // AIDirectorController2 fields, set on every new controller.
        private static readonly HashSet<string> InstanceFields = new HashSet<string>
        {
            "MaxNumberOfEasyUnitsPerZone", "MaxNumberOfMediumUnitsPerZone", "MaxNumberOfStrongUnitsPerZone",
        };

        private static readonly Dictionary<string, object> _saved = new Dictionary<string, object>();

        public AIDirectorRule(Dictionary<string, double> config) : base(config ?? new Dictionary<string, double>()) { }

        public override string Description => "AI director constants (budgets, caps)";

        protected override void Start(Context context)
        {
            var type = AccessTools.TypeByName("Data.GameData.AIDirectorConfig");
            if (type == null) return;
            RuntimeHelpers.RunClassConstructor(type.TypeHandle);
            foreach (var pair in Config)
            {
                if (InstanceFields.Contains(pair.Key)) continue;
                var field = StaticFields.Contains(pair.Key) ? AccessTools.Field(type, pair.Key) : null;
                if (field == null || !field.IsStatic)
                {
                    Plugin.Log?.LogWarning($"[AIDirector] Unknown value {pair.Key}, ignored.");
                    continue;
                }

                if (!_saved.ContainsKey(pair.Key)) _saved[pair.Key] = field.GetValue(null);
                SetNumber(field, null, pair.Value);
            }
        }

        protected override void Stop(Context context)
        {
            var type = AccessTools.TypeByName("Data.GameData.AIDirectorConfig");
            foreach (var pair in _saved) AccessTools.Field(type, pair.Key)?.SetValue(null, pair.Value);
            _saved.Clear();
        }

        internal static void Patch(Harmony harmony)
        {
            var ctor = AccessTools.Constructor(AccessTools.TypeByName("Boardgame.AIDirector.AIDirectorController2"), Type.EmptyTypes);
            if (ctor != null) harmony.Patch(ctor, postfix: new HarmonyMethod(typeof(AIDirectorRule), nameof(Ctor_Postfix)));
        }

        private static void Ctor_Postfix(object __instance)
        {
            if (!Active) return;
            foreach (var name in InstanceFields)
            {
                if (!Config.TryGetValue(name, out var value)) continue;
                var field = AccessTools.Field(__instance.GetType(), name);
                if (field != null && !field.IsStatic) SetNumber(field, __instance, value);
            }
        }

        private static void SetNumber(FieldInfo field, object? target, double value)
        {
            if (field.FieldType == typeof(float)) field.SetValue(target, (float)value);
            else if (field.FieldType == typeof(int)) field.SetValue(target, (int)Math.Round(value));
            else if (field.FieldType == typeof(double)) field.SetValue(target, value);
        }
    }

    // Multiplies the spawn budget of a floor (ambient spawns and spikes; only a
    // positive budget, a negative one means the board is already full).
    //   { "Rule": "FloorSpawnBudget", "Config": { "2": 1.2 } }
    public sealed class FloorSpawnBudgetRule : AscendedRule<FloorSpawnBudgetRule, Dictionary<int, float>>, IMultiplayerSafe
    {
        public FloorSpawnBudgetRule(Dictionary<int, float> config) : base(config ?? new Dictionary<int, float>()) { }

        public override string Description => "Spawn budget of some floors multiplied";
    }

    public sealed class BossWaveConfig
    {
        public float BudgetMultiplier = 1f;
        public int MinCost = 5;
        public int MaxCost = 99;

        // One more piece placed near the exit on the boss floor (none if absent).
        public BoardPieceId? NearExit;
    }

    // The wave of monsters spawned around the boss at the start of a boss floor.
    // Without MonsterDeckOverridden the game's own wave is changed; with it (it
    // places only the boss) the wave is spawned again with these values.
    //   { "Rule": "BossWave", "Config": { "BudgetMultiplier": 2, "MinCost": 5, "MaxCost": 99, "NearExit": "BigBoiMutant" } }
    public sealed class BossWaveRule : AscendedRule<BossWaveRule, BossWaveConfig>, IMultiplayerSafe
    {
        public BossWaveRule(BossWaveConfig config) : base(config ?? new BossWaveConfig()) { }

        public override string Description => "Wave of monsters around the boss";
    }
}
