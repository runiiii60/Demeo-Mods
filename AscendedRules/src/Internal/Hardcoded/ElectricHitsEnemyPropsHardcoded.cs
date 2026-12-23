// ============================================================
//  AscendedRules — ElectricHitsEnemyPropsHardcoded.cs
// ============================================================
//
// Lets the heroes' electric abilities (Zap, LightningBolt, Overload) damage the
// enemy props listed below again.
//
// HouseRules' PartyDamageOverridden rule, in its "electric only" mode, cancels
// the heroes' electric damage on every prop outside a short built-in list, to
// protect friendly props. That also makes enemy props such as a HealingBeacon
// immune. That cancellation is skipped for HealingBeacon, SmiteWard and
// SporeFungus.
//
// Always on while a ruleset uses AscendedRules (no JSON entry, not shown in the rules panel).

namespace AscendedRules.Internal
{
    using System.Collections.Generic;
    using DataKeys;
    using HarmonyLib;

    internal static class ElectricHitsEnemyPropsHardcoded
    {
        private static readonly HashSet<BoardPieceId> _props = new HashSet<BoardPieceId>
        {
            BoardPieceId.HealingBeacon,
            BoardPieceId.SmiteWard,
            BoardPieceId.SporeFungus,
        };

        internal static void Patch(Harmony harmony)
        {
            // Found by name so that the DLL still loads without HouseRules.Essentials.
            var type = AccessTools.TypeByName("HouseRules.Essentials.Rules.PartyDamageOverriddenRule");
            var method = type == null ? null : AccessTools.Method(type, "Damage_DealDamage_Prefix");
            if (method == null)
            {
                Plugin.Log?.LogWarning("[ElectricHitsEnemyProps] PartyDamageOverriddenRule.Damage_DealDamage_Prefix not found, patch skipped.");
                return;
            }

            harmony.Patch(method, prefix: new HarmonyMethod(typeof(ElectricHitsEnemyPropsHardcoded), nameof(Prefix)));
        }

        // Returning false skips the HouseRules prefix; __result = true lets
        // Damage.DealDamage run normally.
        private static bool Prefix(Boardgame.GameplayEffects.Target target, ref bool __result)
        {
            if (target.piece == null || !_props.Contains(target.piece.boardPieceId)) return true;
            __result = true;
            return false;
        }
    }
}
