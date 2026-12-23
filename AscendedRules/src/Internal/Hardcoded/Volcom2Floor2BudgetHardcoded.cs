// ============================================================
//  AscendedRules — Volcom2Floor2BudgetHardcoded.cs
// ============================================================
//
// Volcom 2.0 only: more enemies on floor 2, so the run goes up step by step
// (floor 1 hard, floors 2 and 3 very hard).
//
// AIDirectorConfig has no per-floor setting, so the spawn budget is scaled
// where the director computes it, as Floor2SpawnBudgetReducedHardcoded did
// (that one lowered floor 2 by 15% and is not registered any more):
// GetAmbientPowerIndexDelta (the ambient spawns) and
// GetDifficultPowerIndexDelta (the spawn spikes) are multiplied by
// Multiplier on floor 2 only. The delta is "target power level minus the
// enemy power already on the board": only a positive delta is scaled, a
// negative one (already too many enemies) is left alone.
//
// Patch: Postfix on AIDirectorDataHelper.GetAmbientPowerIndexDelta and
//        GetDifficultPowerIndexDelta

namespace AscendedRules.Internal
{

    using HarmonyLib;

    public static class Volcom2Floor2BudgetHardcoded
    {
        private const float Multiplier = 1.2f;   // +20%
        private const int TargetFloorIndex = 2;

        public static void Patch(Harmony harmony)
        {
            var type = AccessTools.TypeByName("Boardgame.AIDirector.AIDirectorDataHelper");
            var postfix = new HarmonyMethod(typeof(Volcom2Floor2BudgetHardcoded), nameof(Postfix));
            var patched = 0;
            foreach (var name in new[] { "GetAmbientPowerIndexDelta", "GetDifficultPowerIndexDelta" })
            {
                var method = AccessTools.Method(type, name);
                if (method == null)
                {
                    Plugin.Log?.LogWarning($"[Volcom2Floor2BudgetHardcoded] {name} not found — not patched.");
                    continue;
                }
                harmony.Patch(method, postfix: postfix);
                patched++;
            }
            if (patched > 0)
                Plugin.Log?.LogInfo($"[Volcom2Floor2BudgetHardcoded] Patch applied — Volcom 2.0: floor {TargetFloorIndex} spawn budget x{Multiplier} ({patched} method(s)).");
        }

        private static void Postfix(object __instance, ref int __result)
        {
            if (__result <= 0 || !FloorSpawnBudgetRule.Active) return;
            var floor = Traverse.Create(__instance).Method("GetCurrentPlayableFloorIndex").GetValue<int>();
            if (!FloorSpawnBudgetRule.Config.TryGetValue(floor, out var multiplier)) return;
            __result = (int)(__result * multiplier);
        }
    }
}
