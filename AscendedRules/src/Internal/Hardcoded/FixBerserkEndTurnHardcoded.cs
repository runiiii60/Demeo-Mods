// ============================================================
//  AscendedRules — FixBerserkEndTurnHardcoded.cs
// ============================================================
//
// Fixes a piece in Berserk that never ends its turn, and keeps its Berserk.
//
// Once a monster drops below its BerserkBelowHealth, the game gives it the
// permanent Berserk state. Behaviour.TryEndTurnAfterAttack() then refuses to end
// the turn of any Berserk piece that is not in the DataKeys.EndTurnAfterAttackWithBerserk
// list (SandScorpion is the only one), so the piece never hands control back.
//
// A .NET enum cannot be extended at runtime, so Berserk is turned off for the
// duration of that one call and turned back on right after: the game takes its
// normal path and ends the turn, and the piece stays Berserk.
//
// Every non-hero piece in Berserk is covered, except SandScorpion, which the game
// already handles. Heroes use another state (PlayerBerserk) and never had the bug.
//
// Always on while a ruleset uses AscendedRules (no JSON entry, not shown in the rules panel).

namespace AscendedRules.Internal
{
    using System.Collections.Generic;
    using Boardgame.BoardEntities;
    using DataKeys;
    using HarmonyLib;

    internal static class FixBerserkEndTurnHardcoded
    {
        private static readonly HashSet<BoardPieceId> NativelyExempt = new HashSet<BoardPieceId>
        {
            BoardPieceId.SandScorpion,
        };

        // Pieces whose Berserk was turned off for the native call (networkID).
        private static readonly HashSet<int> _pendingRestore = new HashSet<int>();

        // Runs each time a ruleset using AscendedRules starts.
        internal static void Patch(Harmony harmony)
        {
            _pendingRestore.Clear();
            var behaviourType = AccessTools.TypeByName("Boardgame.BoardEntities.AI.Behaviour");
            var method = behaviourType == null ? null : AccessTools.Method(behaviourType, "TryEndTurnAfterAttack");
            if (method == null)
            {
                Plugin.Log?.LogWarning("[FixBerserkEndTurn] Behaviour.TryEndTurnAfterAttack not found, patch skipped.");
                return;
            }

            harmony.Patch(
                method,
                prefix: new HarmonyMethod(typeof(FixBerserkEndTurnHardcoded), nameof(TryEndTurnAfterAttack_Prefix)),
                postfix: new HarmonyMethod(typeof(FixBerserkEndTurnHardcoded), nameof(TryEndTurnAfterAttack_Postfix)));
        }

        private static void TryEndTurnAfterAttack_Prefix(Piece thisPiece)
        {
            if (thisPiece == null || thisPiece.IsPlayer()) return;
            if (NativelyExempt.Contains(thisPiece.boardPieceId)) return;
            if (!thisPiece.HasEffectState(EffectStateType.Berserk)) return;

            thisPiece.DisableEffectState(EffectStateType.Berserk);
            _pendingRestore.Add(thisPiece.networkID);
        }

        private static void TryEndTurnAfterAttack_Postfix(Piece thisPiece)
        {
            if (thisPiece == null || !_pendingRestore.Remove(thisPiece.networkID)) return;

            // Duration -1 = permanent, as the game sets it: the piece stays Berserk.
            thisPiece.EnableEffectState(EffectStateType.Berserk, -1, null);
        }
    }
}
