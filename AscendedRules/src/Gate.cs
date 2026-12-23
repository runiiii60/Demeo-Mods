// ============================================================
//  AscendedRules — Gate.cs
// ============================================================
//
// The game patches of Internal\Hardcoded are applied only while a ruleset that
// runs at least one AscendedRule is active, and removed as soon as it ends.
// The six fixes (lamp and teamless freezes, lamp slot, Berserk end of turn,
// electric hits on enemy props, level recap log) are among them: always on in
// such a ruleset, with no JSON entry.
// A ruleset without AscendedRules rules (Chaos, Volcom Rift NoDLL...) therefore
// plays exactly as if the DLL were not installed. Inside a ruleset that does use
// them, every patch also checks its own rule at run time, so a
// rule that is not listed does nothing.
//
// The patches have their own Harmony instance, so turning the gate off removes
// only them. Each patch is applied in its own try: one that fails (a game method
// renamed by an update) must not stop the others.

namespace AscendedRules
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using HarmonyLib;

    internal static class Gate
    {
        private const string HarmonyId = PluginInfo.GUID + ".patches";

        private static readonly HashSet<object> ActiveRules = new HashSet<object>();
        private static Action<Harmony>[] _patches = new Action<Harmony>[0];

        internal static Harmony? Harmony { get; private set; }

        internal static void Init(Action<Harmony>[] patches) => _patches = patches;

        // ExtendedRules' patches, applied after these ones by the same gate.
        internal static void AddPatches(Action<Harmony>[] more) => _patches = _patches.Concat(more).ToArray();

        internal static void RuleOn(object rule)
        {
            if (!ActiveRules.Add(rule) || Harmony != null) return;

            var harmony = new Harmony(HarmonyId);
            Harmony = harmony;
            var applied = 0;
            foreach (var patch in _patches)
            {
                try
                {
                    patch(harmony);
                    applied++;
                }
                catch (Exception ex)
                {
                    Plugin.Log?.LogError($"[Gate] Patch {patch.Method.DeclaringType?.Name} failed: {ex.Message}");
                }
            }

            var methods = harmony.GetPatchedMethods().Select(m => $"{m.DeclaringType?.Name}.{m.Name}").Distinct().Count();
            Plugin.Log?.LogInfo($"[Gate] AscendedRules ruleset active (first rule {rule.GetType().Name}): {applied}/{_patches.Length} patches applied, {methods} game methods patched.");
        }

        internal static void RuleOff(object rule)
        {
            if (!ActiveRules.Remove(rule) || ActiveRules.Count > 0 || Harmony == null) return;

            try
            {
                Harmony.UnpatchSelf();
                Plugin.Log?.LogInfo("[Gate] AscendedRules ruleset ended: patches removed.");
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"[Gate] Could not remove the patches: {ex.Message}");
            }
            finally
            {
                Harmony = null;
            }
        }
    }
}
