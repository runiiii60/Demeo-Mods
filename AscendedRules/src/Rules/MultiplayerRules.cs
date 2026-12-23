// ============================================================
//  AscendedRules — MultiplayerRules.cs
// ============================================================
//
// What keeps the guests' games in step with the host's. The patch is
// Internal\Hardcoded\BoardSyncHardcoded.

namespace AscendedRules.Rules
{
    using HouseRules.Core.Types;

    // Players who joined see the same monsters as the host after a summon.
    //   { "Rule": "AdvancedBoardSync", "Config": true }
    public sealed class AdvancedBoardSyncRule : AscendedRule<AdvancedBoardSyncRule, bool>, IMultiplayerSafe
    {
        public AdvancedBoardSyncRule(bool config) : base(config) { }

        public override string Description => "Players who join see the same summoned monsters as the host (board sync)";
    }
}
