// ============================================================
//  AscendedRules — BossExtraActionsHardcoded.cs
// ============================================================
//
// Stops MotherCy, ElvenSummoner and RootLord from ending their turn right
// after their first ability: as long as they still have action points
// left, the turn keeps going, so the AP pool decides when the turn ends.
//
// Natively, these bosses end up calling Behaviour.TryEndTurnAfterAttack()
// as soon as an ability is queued, without looking at remaining AP —
// MotherCyBossBehaviour does it directly from its main actions
// (TryUseRain, TryUseElectricity, TryUseMeleeAttack), RootLord only from
// its last-resort melee branch, and ElvenSummoner through the generic
// RangedAttackBehaviour ("RangedSpellCaster") it falls back to. Whichever
// path is taken, TryEndTurnAfterAttack is the single bottleneck that
// queues CreateEndTurn, so patching it once covers all of them.
//
// Safety: when the piece is out of AP the original method runs as before
// (and the engine would force the turn to end anyway), and the native
// "no plan to execute" fallback — CreatePlan() returning null ends the
// turn immediately — is untouched, so no infinite turn is possible.
//
// SpendAllActionPoints covers the listed bosses, the Rat King and the Snake
// Boss (AscendedTargetPieces), only while that ruleset is active, so
// Progressive is unchanged.
//
// TheCrypt covers the Rat King, the Snake Boss and the Mad Elven King hand
// (CryptTargetPieces), only while that ruleset is active.
//
// Crypt UnHeard also covers its floor 1 keyholder Unheard
// (CryptUnheardHardcoded.IsBossUnheard), not the other Unheards.
//
// TheCrypt and Crypt UnHeard: some behaviours end the turn themselves, with
// AP left, by putting an EndTurn in their plan (CastOnTeam after its spell, the
// Unheard keyholder's turn seen in the log: one spell, then EndTurn with 1 AP
// left). For these bosses the EndTurn is taken out of a plan that also plays
// an ability or a move while the boss has more than 1 AP, so the AI plans
// again. A charged shockwave's end of turn (ElvenKingShockwaveChargeup) is
// kept. At most MaxStripsPerTurn plans per turn are changed, so an ability
// that costs no AP can never loop.
//
// To cover more pieces later, add their BoardPieceId to TargetPieces.
//
// Patch: Prefix on Boardgame.BoardEntities.AI.Behaviour.TryEndTurnAfterAttack;
//        Postfix on PieceAI.CreatePlan and Piece.RestoreActionPoints (TheCrypt)

namespace AscendedRules.Internal
{

    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Boardgame;
    using Boardgame.BoardEntities;
    using Boardgame.BoardEntities.AI;
    using Boardgame.LevelLoading;
    using Boardgame.SerializableEvents;
    using DataKeys;
    using HarmonyLib;

    public static class BossExtraActionsHardcoded
    {

        // TheCrypt: the Rat King, the Snake Boss and the Mad Elven King hand (the Elven Summoner's death) too.


        public static void Patch(Harmony harmony)
        {
            var behaviourType = AccessTools.TypeByName("Boardgame.BoardEntities.AI.Behaviour");
            if (behaviourType == null)
            {
                Plugin.Log?.LogWarning("[BossExtraActionsHardcoded] Boardgame.BoardEntities.AI.Behaviour not found — patch skipped, MotherCy/ElvenSummoner/RootLord keep their native behaviour.");
                return;
            }

            var method = AccessTools.Method(behaviourType, "TryEndTurnAfterAttack");
            if (method == null)
            {
                Plugin.Log?.LogWarning("[BossExtraActionsHardcoded] TryEndTurnAfterAttack not found — patch skipped, MotherCy/ElvenSummoner/RootLord keep their native behaviour.");
                return;
            }

            // Same method as the one patched by BerserkEndsTurnHardcoded. The two
            // do not collide: Harmony runs every registered Prefix, the original
            // is skipped as soon as ONE Prefix returns false, and all Postfixes
            // run either way.
            harmony.Patch(
                method,
                prefix: new HarmonyMethod(typeof(BossExtraActionsHardcoded), nameof(TryEndTurnAfterAttack_Prefix)));

            var createPlan = AccessTools.Method(typeof(PieceAI), "CreatePlan",
                new[] { typeof(Piece), typeof(PieceAndTurnController), typeof(BoardModel), typeof(LevelLoaderAndInitializer) });
            var restore = AccessTools.Method(typeof(Piece), "RestoreActionPoints");
            if (createPlan != null && restore != null)
            {
                harmony.Patch(createPlan, postfix: new HarmonyMethod(typeof(BossExtraActionsHardcoded), nameof(CreatePlan_Postfix)));
                harmony.Patch(restore, postfix: new HarmonyMethod(typeof(BossExtraActionsHardcoded), nameof(RestoreActionPoints_Postfix)));
            }
            else Plugin.Log?.LogWarning("[BossExtraActionsHardcoded] PieceAI.CreatePlan not found — TheCrypt bosses whose behaviour ends the turn keep doing it.");

            Plugin.Log?.LogInfo(
                "[BossExtraActionsHardcoded] Patch applied (outside HouseRules and the JSON, invisible in the panel) — MotherCy/ElvenSummoner/RootLord no longer end their turn automatically after an ability while they still have AP left.");
        }

        // Returns false to skip the original TryEndTurnAfterAttack entirely (no
        // CreateEndTurn queued) for a targeted piece that still has AP left.
        // Returns true — native behaviour unchanged — in every other case.
        // The pieces listed in SpendAllActionPoints.
        private static bool IsTarget(Piece thisPiece) =>
            SpendAllActionPointsRule.Active && PieceSpec.Any(SpendAllActionPointsRule.Config, thisPiece);

        private static bool TryEndTurnAfterAttack_Prefix(Piece thisPiece)
        {
            if (thisPiece == null || !IsTarget(thisPiece)) return true;
            if (thisPiece.GetActionPoints() > 0) return false;

            return true;
        }

        // ── TheCrypt: EndTurn taken out of a boss plan while AP are left ──
        private const int MaxStripsPerTurn = 6;
        private static readonly Dictionary<int, int> _strips = new Dictionary<int, int>();

        private static void RestoreActionPoints_Postfix(Piece __instance)
        {
            if (__instance != null) _strips.Remove(__instance.networkID);
        }

        private static void CreatePlan_Postfix(Piece piece, ref SerializableEvent[] __result)
        {
            try
            {
                if (piece == null || __result == null || __result.Length == 0 || !IsTarget(piece)) return;
                if (piece.GetActionPoints() <= 1) return;
                if (!__result.Any(e => e is SerializableEventEndTurn)) return;
                if (!__result.Any(e => e is SerializableEventMove || (e is SerializableEventUseAbility u && u.abilityKey != AbilityKey.ElvenKingShockwaveChargeup))) return;
                if (__result.Any(e => e is SerializableEventUseAbility u && u.abilityKey == AbilityKey.ElvenKingShockwaveChargeup)) return;
                _strips.TryGetValue(piece.networkID, out var done);
                if (done >= MaxStripsPerTurn) return;
                _strips[piece.networkID] = done + 1;

                __result = __result.Where(e => !(e is SerializableEventEndTurn)).ToArray();
                Plugin.Log?.LogInfo($"[BossExtraActionsHardcoded] {piece.boardPieceId} keeps playing ({piece.GetActionPoints()} AP left before this action).");
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[BossExtraActionsHardcoded] Error on a boss plan (native plan kept): {ex.Message}");
            }
        }
    }
}
