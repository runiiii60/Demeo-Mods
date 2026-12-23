// ============================================================
//  AscendedRules — AscendedRule.cs
// ============================================================
//
// Base class of the AscendedRules rules. It holds what every rule needs, once:
//
//   - Active and Config, static and separate for each rule class (a static field
//     of a generic class exists once per closed type), so the game patches read
//     SpendAllActionPointsRule.Active or .Config directly;
//   - the gate: the first rule of a ruleset that starts applies the game patches
//     (Gate.cs), the last one that stops removes them;
//   - Start / Stop / PreGame hooks for the rules that change game data while the
//     ruleset runs and put it back after.
//
// Every rule adds IMultiplayerSafe: only the host needs the DLL. A rule that
// would not be safe in multiplayer would simply leave it out.

namespace AscendedRules
{
    using System;
    using HouseRules.Core.Types;

    public abstract class AscendedRule<TSelf, TConfig> : Rule, IConfigWritable<TConfig>
        where TSelf : AscendedRule<TSelf, TConfig>
    {
        internal static bool Active { get; private set; }

        internal static TConfig Config { get; private set; } = default!;

        private readonly TConfig _config;

        protected AscendedRule(TConfig config) { _config = config; }

        public TConfig GetConfigObject() => _config;

        protected override void OnActivate(Context context)
        {
            Config = _config;
            // A rule set to false in the JSON stays off.
            Active = !(_config is bool on) || on;
            Gate.RuleOn(this);
            try { Start(context); }
            catch (Exception ex) { Plugin.Log?.LogError($"[{GetType().Name}] Start failed: {ex}"); }
        }

        protected override void OnDeactivate(Context context)
        {
            try { Stop(context); }
            catch (Exception ex) { Plugin.Log?.LogError($"[{GetType().Name}] Stop failed: {ex}"); }
            Active = false;
            Gate.RuleOff(this);
        }

        protected override void OnPreGameCreated(Context context)
        {
            try { PreGame(context); }
            catch (Exception ex) { Plugin.Log?.LogError($"[{GetType().Name}] PreGame failed: {ex}"); }
        }

        // Game data changed here must be put back in Stop.
        protected virtual void Start(Context context) { }

        protected virtual void Stop(Context context) { }

        // Runs once the game data is loaded, before the game is created.
        protected virtual void PreGame(Context context) { }
    }
}
