// ============================================================
//  AscendedRules — RiftCorruptionLookHardcoded.cs
// ============================================================
//
// Two state rules:
//
//   - BornWithState: the listed pieces are born with these states and
//     keep them for good. Every piece, at level start or summoned later, is
//     created by PieceSpawner.CreatePieceInternal, which applies the spawn
//     settings' status effects: the states are added to those settings. The
//     game passes duration -1 there, which means "the default duration from the
//     status config", not "permanent": the state counts down in
//     StatusEffect.Tick and is removed at 0. So for those states on those
//     pieces the turns left are put back after each tick and the tick reports
//     "keep". The states are the game's own: Frozen stops a piece from acting,
//     Overcharge counters the hits (effectsCausingCounterDamage).
//   - EnemyStatesByLevel (ExtendedRules, through the Tiers hook): the same, for enemies born once the heroes reach a
//     level tier (states added to BornWithState's, kept the same way).
//   - OverchargeCounter (moved to ExtendedRules' OverchargeCounterHardcoded on 18 Dec 2026): what hitting an Overcharged piece costs
//     (CounterDamage.CalculateCounterDamageAmount), the charge a hero takes when
//     hitting one in melee, and the charge an enemy creature takes when hitting
//     a hero (Damage.DealDamage). A piece Overcharged for good by
//     ChargeOnCast counts like a born one.
//
// Patches: Prefix on Boardgame.PieceSpawner.CreatePieceInternal
//          Prefix + Postfix on Boardgame.BoardEntities.StatusEffect.Tick


namespace AscendedRules.Internal
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Boardgame;
    using Boardgame.BoardEntities;
    using Boardgame.BoardEntities.Abilities;
    using Boardgame.GameplayEffects;
    using DataKeys;

    using HarmonyLib;

    public static class RiftCorruptionLookHardcoded
    {
        private static AccessTools.FieldRef<StatusEffect, int>? _turnsLeft;
        private static AccessTools.FieldRef<StatusEffect, int>? _owner;

        public static void Patch(Harmony harmony)
        {
            var method = AccessTools.Method(typeof(PieceSpawner), "CreatePieceInternal");
            if (method == null)
            {
                Plugin.Log?.LogWarning("[RiftCorruptionLookHardcoded] PieceSpawner.CreatePieceInternal not found — no piece is born with a state.");
                return;
            }

            harmony.Patch(method, prefix: new HarmonyMethod(typeof(RiftCorruptionLookHardcoded), nameof(Prefix)));

            var tick = AccessTools.Method(typeof(StatusEffect), "Tick", Type.EmptyTypes);
            _turnsLeft = AccessTools.FieldRefAccess<StatusEffect, int>("durationTurnsLeft");
            _owner = AccessTools.FieldRefAccess<StatusEffect, int>("sourcePieceId");
            if (tick != null)
                harmony.Patch(tick,
                    prefix: new HarmonyMethod(typeof(RiftCorruptionLookHardcoded), nameof(TickPrefix)),
                    postfix: new HarmonyMethod(typeof(RiftCorruptionLookHardcoded), nameof(TickPostfix)));
            else
                Plugin.Log?.LogWarning("[RiftCorruptionLookHardcoded] StatusEffect.Tick not found — born states expire after their normal duration.");

            Plugin.Log?.LogInfo("[RiftCorruptionLookHardcoded] Patch applied — states at birth.");
        }

        private static readonly EffectStateType[] None = new EffectStateType[0];

        // The states a piece is born with and keeps for good (BornWithState, plus EnemyStatesByLevel's tiers).
        // shortcut: a tier state the piece got later from something else is kept for good too; rare, tiers hold buffs.
        // Set by ExtendedRules: EnemyStatesByLevel's tier states (null when it is off), and the pieces
        // ChargeOnCast keeps Overcharged for good.
        internal static Func<BoardPieceId, Team, bool, IList<EffectStateType>?>? Tiers;
        internal static Func<Piece, bool>? PermanentCharge;

        internal static IList<EffectStateType> BornStates(Piece piece) =>
            WithTiers(BornWithStateRule.Active && PieceSpec.TryFind(BornWithStateRule.Config, piece, out var states) && states != null ? states : None,
                piece.boardPieceId, piece.Team, false);

        private static IList<EffectStateType> BornStates(PieceSpawnSettings settings) =>
            WithTiers(BornWithStateRule.Active && PieceSpec.TryFind(BornWithStateRule.Config, settings, out var states) && states != null ? states : None,
                settings.boardPieceId, settings.Team, true);

        private static IList<EffectStateType> WithTiers(IList<EffectStateType> born, BoardPieceId id, Team team, bool spawn)
        {
            var tiers = Tiers?.Invoke(id, team, spawn);
            if (tiers == null || tiers.Count == 0) return born;
            foreach (var state in born) if (!tiers.Contains(state)) tiers.Add(state);
            return tiers;
        }

        // __state = turns left before the tick, or -1 when this tick is left alone.
        private static void TickPrefix(StatusEffect __instance, out int __state)
        {
            __state = -1;
            try
            {
                var ptc = StatusEffect.pieceAndTurnController;
                if (ptc == null || !ptc.TryGetPiece(_owner!(__instance), out var piece) || piece == null) return;
                var state = __instance.effectStateType;
                var keep = BornStates(piece).Contains(state)
                    || (state == EffectStateType.Overcharge && PermanentCharge?.Invoke(piece) == true);
                if (!keep) return;
                __state = _turnsLeft!(__instance);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[RiftCorruptionLookHardcoded] Error before a status tick (normal countdown kept): {ex.Message}");
            }
        }

        private static void TickPostfix(StatusEffect __instance, int __state, ref StatusEffect.TickEval __result)
        {
            if (__state <= 0) return;
            _turnsLeft!(__instance) = __state;
            __result = StatusEffect.TickEval.Keep;
        }

        private static void Prefix(PieceSpawnSettings spawnSettings)
        {
            try
            {
                if (spawnSettings == null) return;
                foreach (var born in BornStates(spawnSettings))
                    if (spawnSettings.statusEffects?.Contains(born) != true) spawnSettings.AddEffectState(born);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[RiftCorruptionLookHardcoded] Error (piece born without its states): {ex.Message}");
            }
        }
    }
}
