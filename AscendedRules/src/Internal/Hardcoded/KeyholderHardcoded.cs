// ============================================================
//  AscendedRules — KeyholderHardcoded.cs
// ============================================================
//
// Keyholders, for KeyholderStats:
//
//   - KeyholderStats: a keyholder (created with the floor Key, or with
//     KeyEndChest on the last floor) gets its own copy of its piece data. While
//     PieceSpawner.CreatePieceInternal builds it, GameDataAPI.GetPieceConfig
//     returns a copy of the kind's data with the rule's values written in
//     (same field names as HouseRules' PieceConfigAdjusted), the immunities
//     added and the ability and behaviour lists replaced. The piece keeps that
//     copy for good (Piece.pieceConfig), so everything the game reads later
//     (berserk threshold, immunities, AI behaviours, abilities: set_PieceConfig
//     loads the copy's own) is the keyholder's; the other pieces of its kind
//     keep the kind's data. With StartHealth set, the party auto-balance is
//     rescaled so StartHealth is the health with 4 heroes (less with fewer).
//   - SummonOnDeath moved to ExtendedRules (SummonOnDeathHardcoded) on 18 Dec 2026.
//
// The copy is made with MemberwiseClone: it shares the kind's native Unity
// object, which is never destroyed while a game runs.
//
// Any error leaves the native piece data and the native key.
//
// Patches: Prefix + Finalizer on PieceSpawner.CreatePieceInternal;
//          Postfix on GameDataAPI.GetPieceConfig(BoardPieceId, GameConfigType);
//          Postfix on Piece.SetAutoBalanceData

namespace AscendedRules.Internal
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Reflection;
    using AscendedRules.Rules;
    using Boardgame;
    using Boardgame.BoardEntities;
    using Boardgame.BoardgameActions;
    using Boardgame.Data;
    using Boardgame.SerializableEvents;
    using DataKeys;
    using HarmonyLib;
    using UnityEngine;

    public static class KeyholderHardcoded
    {
        private static readonly MethodInfo Clone = AccessTools.Method(typeof(object), "MemberwiseClone");

        // The keyholder being created and its stats (null for any other piece).
        private static KeyholderStats? _pending;
        private static BoardPieceId _pendingId;
        private static bool _rescaleHealth;

        public static void Patch(Harmony harmony)
        {
            var self = typeof(KeyholderHardcoded);
            var create = AccessTools.Method(typeof(PieceSpawner), "CreatePieceInternal");
            var getConfig = AccessTools.Method(typeof(GameDataAPI), "GetPieceConfig", new[] { typeof(BoardPieceId), typeof(GameConfigType) });
            var autoBalance = AccessTools.Method(typeof(Piece), "SetAutoBalanceData");
            if (create != null && getConfig != null && autoBalance != null)
            {
                harmony.Patch(create, prefix: new HarmonyMethod(self, nameof(Create_Prefix)), finalizer: new HarmonyMethod(self, nameof(Create_Finalizer)));
                harmony.Patch(getConfig, postfix: new HarmonyMethod(self, nameof(GetConfig_Postfix)));
                harmony.Patch(autoBalance, postfix: new HarmonyMethod(self, nameof(AutoBalance_Postfix)));
            }
            else Plugin.Log?.LogWarning("[KeyholderHardcoded] Piece creation not found — keyholders keep their kind's stats.");
        }

        internal static bool HoldsKey(PieceSpawnSettings? settings) =>
            settings?.statusEffects != null
            && (settings.statusEffects.Contains(EffectStateType.Key) || settings.statusEffects.Contains(EffectStateType.KeyEndChest));

        private static void Create_Prefix(PieceSpawnSettings spawnSettings)
        {
            _pending = null;
            _rescaleHealth = false;
            if (!KeyholderStatsRule.Active || !HoldsKey(spawnSettings)) return;
            if (!KeyholderStatsRule.Config.TryGetValue(spawnSettings.boardPieceId, out var stats) || stats == null) return;
            _pending = stats;
            _pendingId = spawnSettings.boardPieceId;
        }

        private static void Create_Finalizer()
        {
            _pending = null;
            _rescaleHealth = false;
        }

        // The first read of the keyholder's kind while it is created gets the keyholder's copy.
        private static void GetConfig_Postfix(BoardPieceId id, ref PieceConfigData __result)
        {
            var stats = _pending;
            if (stats == null || id != _pendingId || __result is null) return; // "is null": no call into the engine
            _pending = null;
            try
            {
                var copy = (PieceConfigData)Clone.Invoke(__result, null);
                foreach (var pair in stats.Values) Write(copy, pair.Key, pair.Value);
                if (stats.Immunities.Count > 0)
                    copy.ImmuneToStatusEffects = (copy.ImmuneToStatusEffects ?? new EffectStateType[0]).Concat(stats.Immunities).Distinct().ToArray();
                if (stats.Abilities != null) copy.Abilities = stats.Abilities.ToArray();
                if (stats.Behaviours != null) copy.Behaviours = stats.Behaviours.ToArray();
                _rescaleHealth = stats.Values.Keys.Any(k => string.Equals(k, "StartHealth", StringComparison.OrdinalIgnoreCase));
                __result = copy;
                Plugin.Log?.LogInfo($"[KeyholderHardcoded] Keyholder {id}: {copy.StartHealth} HP, {copy.ActionPoint} AP, own data ({string.Join(", ", stats.Values.Keys)}).");
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[KeyholderHardcoded] Keyholder {id} keeps its kind's data: {ex.Message}");
            }
        }

        // One piece data field, by name, as HouseRules' PieceConfigAdjusted writes it (int or float).
        private static void Write(PieceConfigData data, string name, object value)
        {
            var field = AccessTools.Field(typeof(PieceConfigData), name);
            if (field == null || (field.FieldType != typeof(int) && field.FieldType != typeof(float)))
            {
                Plugin.Log?.LogWarning($"[KeyholderHardcoded] \"{name}\" is not a number of the piece data — ignored.");
                return;
            }
            var number = Convert.ToSingle(value, System.Globalization.CultureInfo.InvariantCulture);
            field.SetValue(data, field.FieldType == typeof(int) ? (object)(int)Math.Round(number) : number);
        }

        // StartHealth is the health with 4 heroes: the party modifiers are scaled so the largest is 1.
        private static void AutoBalance_Postfix(Piece __instance, AutoBalancingData dto, int numPlayers, float maxHealthMultipliers)
        {
            try
            {
                if (!_rescaleHealth || __instance == null || dto?.EnemyHPModifiers == null || !__instance.ShouldUseAutoBalance()) return;
                var modifiers = (float[])dto.EnemyHPModifiers.Clone();
                var downOnly = __instance.GetPieceConfig().healthAutoBalanceMode == PieceConfigData.HealthAutoBalanceMode.AutoBalanceDownOnly;
                var max = 0f;
                for (var i = 0; i < modifiers.Length; i++)
                {
                    if (downOnly) modifiers[i] = Mathf.Min(modifiers[i], 1f);
                    max = Mathf.Max(max, modifiers[i]);
                }
                if (max <= 0f) return;
                for (var i = 0; i < modifiers.Length; i++) modifiers[i] /= max;
                __instance.effectSink.SetAutoBalanceModifiers(Stats.Type.Health, modifiers, numPlayers, maxHealthMultipliers);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[KeyholderHardcoded] Keyholder health: native auto-balance kept ({ex.Message}).");
            }
        }
    }
}
