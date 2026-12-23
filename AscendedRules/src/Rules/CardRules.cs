// ============================================================
//  AscendedRules — CardRules.cs
// ============================================================
//
// The rules about the heroes' cards. Each class is one rule; its Config is what
// the ruleset JSON gives after "Config". The game patches they drive are in
// Internal\Hardcoded (CardTweaksHardcoded, DamageGuardsHardcoded, CryptUnheardHardcoded
// for the hand size); the data changes are made in Start and put back in Stop.

namespace AscendedRules.Rules
{
    using System;
    using System.Collections.Generic;
    using System.Runtime.CompilerServices;
    using Boardgame.BoardEntities;
    using DataKeys;
    using HarmonyLib;
    using HouseRules.Core;
    using HouseRules.Core.Types;

    

    // Every hero's hand holds at least this many cards (total). Natively the
    // limit is 9 + numberOfReplenishableCards, checked on every machine when a
    // card is added; HouseRules' CardLimitModified changes that formula on the
    // host only, so the hands drift apart online. This rule changes the number
    // instead (host side): the count is part of the game state the host sends,
    // so after the next board sync every machine finds the same limit with the
    // native formula. The total stays the same when a replenishable card is
    // gained (it takes one of the slots); a hand natively bigger keeps its size.
    // shortcut: a machine without the rule counts that gained card as one more
    // slot until the next board sync; fine while syncs follow every move.
    //   { "Rule": "CardLimitExtended", "Config": 15 }
    public sealed class CardLimitExtendedRule : AscendedRule<CardLimitExtendedRule, int>, IMultiplayerSafe
    {
        // The slots this rule added to each inventory, so the real count is known.
        private static readonly ConditionalWeakTable<Inventory, StrongBox<int>> Added = new ConditionalWeakTable<Inventory, StrongBox<int>>();
        private static AccessTools.FieldRef<Inventory, int>? _count;

        // Places added by LevelUp's HandSize: they come on top of the total, never into it.
        private static readonly ConditionalWeakTable<Inventory, StrongBox<int>> LevelSlots = new ConditionalWeakTable<Inventory, StrongBox<int>>();

        // Works with or without this rule: without it, the native limit (9 + count) grows by n.
        internal static void AddSlots(Inventory inventory, int n)
        {
            _count ??= AccessTools.FieldRefAccess<Inventory, int>("numberOfReplenishableCards");
            _count(inventory) += n;
            LevelSlots.GetOrCreateValue(inventory).Value += n;
        }

        public CardLimitExtendedRule(int config) : base(config) { }

        public override string Description => $"Heroes can hold {Config} cards";

        // The raised count only reaches the other players with a board sync.
        protected override SyncableTrigger ModifiedSyncables => SyncableTrigger.NewPieceModified;

        internal static void Patch(Harmony harmony)
        {
            var getter = AccessTools.PropertyGetter(typeof(Inventory), "MaxNumberOfCards");
            _count = AccessTools.FieldRefAccess<Inventory, int>("numberOfReplenishableCards");
            if (getter != null) harmony.Patch(getter, postfix: new HarmonyMethod(typeof(CardLimitExtendedRule), nameof(Max_Postfix)));
            else Plugin.Log?.LogWarning("[CardLimitExtended] Inventory.MaxNumberOfCards not found — hands keep their native size.");
        }

        private static void Max_Postfix(Inventory __instance, ref int __result)
        {
            if (!Active || _count == null || __instance == null) return;
            try
            {
                ref var count = ref _count(__instance);
                var nativeBase = __result - count;
                var added = Added.GetOrCreateValue(__instance);
                var levelSlots = LevelSlots.GetOrCreateValue(__instance).Value;
                var real = count - added.Value - levelSlots;
                added.Value = Math.Max(0, Config - nativeBase - real);
                count = real + added.Value + levelSlots;
                __result = nativeBase + count;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[CardLimitExtended] Hand size not changed: {ex.Message}");
            }
        }
    }
}
