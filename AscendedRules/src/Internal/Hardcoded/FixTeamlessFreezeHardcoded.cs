// ============================================================
//  AscendedRules — FixTeamlessFreezeHardcoded.cs
// ============================================================
//
// Fixes a game freeze: a confused piece that belongs to no team (a lamp, a
// barrel, a prop) crashes the damage sequence as soon as its team is read.
//
// Piece.Team returns TeamData.GetOtherTeam(team) for a confused piece (the charm
// swaps sides). GetOtherTeam has no answer for Team.None and throws. Damage.DealDamage
// compares the teams on every hit, so a gas explosion or any area hit that
// touches such a piece throws in the middle of the sequence and the game hangs.
//
// GetOtherTeam(None) returns None: a teamless piece stays
// teamless, which is what every caller already expects. Real teams are untouched.
//
// Always on while a ruleset uses AscendedRules (no JSON entry, not shown in the rules panel).

namespace AscendedRules.Internal
{
    using Boardgame.BoardEntities;
    using HarmonyLib;

    internal static class FixTeamlessFreezeHardcoded
    {
        internal static void Patch(Harmony harmony)
        {
            var method = AccessTools.Method(typeof(TeamData), "GetOtherTeam", new[] { typeof(Team) });
            if (method == null)
            {
                Plugin.Log?.LogWarning("[FixTeamlessFreeze] TeamData.GetOtherTeam not found, patch skipped.");
                return;
            }

            harmony.Patch(method, prefix: new HarmonyMethod(typeof(FixTeamlessFreezeHardcoded), nameof(Prefix)));
        }

        private static bool Prefix(Team team, ref Team __result)
        {
            if (team != Team.None) return true;
            __result = Team.None;
            return false;
        }
    }
}
