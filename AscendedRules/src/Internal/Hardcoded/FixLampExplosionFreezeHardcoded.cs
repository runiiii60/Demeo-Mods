// ============================================================
//  AscendedRules — FixLampExplosionFreezeHardcoded.cs
// ============================================================
//
// Fixes a game freeze: when a piece with no team, such as a lamp pushed into gas
// and exploding, deals damage or kills, the game's telemetry reads the
// attacker's team (MotherTracker -> TeamData.GetOtherTeam), which throws for
// Team.None. Thrown inside the gas ignition coroutine, the exception kills the
// coroutine, the sequence never ends and the current turn never finishes.
//
// A finalizer on every MotherTracker.Track* method swallows the exception. These
// methods only send metrics, so dropping their failures changes nothing in play,
// and a telemetry call added by a game update is covered too.
//
// Always on while a ruleset uses AscendedRules (no JSON entry, not shown in the rules panel).

namespace AscendedRules.Internal
{
    using System;
    using System.Linq;
    using System.Reflection;
    using HarmonyLib;

    internal static class FixLampExplosionFreezeHardcoded
    {
        internal static void Patch(Harmony harmony)
        {
            var tracker = AccessTools.TypeByName("MotherTracker");
            var methods = tracker == null
                ? new MethodInfo[0]
                : tracker.GetMethods(AccessTools.all)
                    .Where(m => m.Name.StartsWith("Track", StringComparison.Ordinal)
                        && !m.ContainsGenericParameters
                        && m.GetMethodBody() != null)
                    .ToArray();

            if (methods.Length == 0)
            {
                Plugin.Log?.LogWarning("[FixLampExplosionFreeze] No MotherTracker.Track* method found, patch skipped.");
                return;
            }

            var finalizer = new HarmonyMethod(typeof(FixLampExplosionFreezeHardcoded), nameof(Finalizer));
            foreach (var method in methods)
            {
                harmony.Patch(method, finalizer: finalizer);
            }
        }

        private static Exception? Finalizer(Exception? __exception, MethodBase __originalMethod)
        {
            if (__exception == null) return __exception;

            Plugin.Log?.LogWarning($"[FixLampExplosionFreeze] Exception swallowed in MotherTracker.{__originalMethod?.Name}: {__exception.GetType().Name}, {__exception.Message}");
            return null;
        }
    }
}
