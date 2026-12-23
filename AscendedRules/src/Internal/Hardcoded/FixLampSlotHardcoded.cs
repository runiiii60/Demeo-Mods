// ============================================================
//  AscendedRules — FixLampSlotHardcoded.cs
// ============================================================
//
// Fixes a lamp slot that stays "full" for good.
//
// When a hero's grapple picks a lamp up, the game gives the hero the
// HasExplodingLamp state and the matching lamp card. The card is added with
// Piece.TryAddAbilityToInventory, which gives up when the hand is full, but the
// state is enabled anyway: the lamp is gone, there is no lamp card, and every
// later lamp is only pulled with "lamp slot full".
//
// At the start of a hero's turn, a hero who holds HasExplodingLamp without any of
// the five exploding lamp cards loses the state. It happens at turn start, on the
// host, so the change reaches the other players before the hero can grapple again.
// The lamp grabbed with a full hand stays lost, as in the base game.
//
// Always on while a ruleset uses AscendedRules (no JSON entry, not shown in the rules panel).

namespace AscendedRules.Internal
{
    using System;
    using System.Linq;
    using Boardgame.BoardEntities;
    using DataKeys;
    using HarmonyLib;

    internal static class FixLampSlotHardcoded
    {
        private static readonly AbilityKey[] LampCards =
        {
            AbilityKey.ExplodingGasLamp,
            AbilityKey.ExplodingIceLamp,
            AbilityKey.ExplodingOilLamp,
            AbilityKey.ExplodingVortexLamp,
            AbilityKey.ExplodingWaterLamp,
        };

        internal static void Patch(Harmony harmony)
        {
            var restore = AccessTools.Method(typeof(Piece), "RestoreActionPoints");
            if (restore == null)
            {
                Plugin.Log?.LogWarning("[FixLampSlot] Piece.RestoreActionPoints not found, patch skipped.");
                return;
            }

            harmony.Patch(restore, postfix: new HarmonyMethod(typeof(FixLampSlotHardcoded), nameof(RestoreActionPoints_Postfix)));
        }

        private static void RestoreActionPoints_Postfix(Piece __instance)
        {
            try
            {
                if (__instance == null || !__instance.IsPlayer() || !__instance.HasEffectState(EffectStateType.HasExplodingLamp)) return;
                var items = __instance.inventory?.Items;
                if (items != null && items.Any(i => i != null && LampCards.Contains(i.AbilityKey))) return;

                __instance.DisableEffectState(EffectStateType.HasExplodingLamp);
                Plugin.Log?.LogInfo($"[FixLampSlot] {__instance.boardPieceId} held HasExplodingLamp without a lamp card: state removed, the lamp slot is free again.");
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[FixLampSlot] Error while checking the lamp slot: {ex.Message}");
            }
        }
    }
}
