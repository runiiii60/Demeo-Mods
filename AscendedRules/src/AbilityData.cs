// ============================================================
//  AscendedRules — AbilityData.cs
// ============================================================
//
// Changes a field of a game ability (Ability objects loaded by the AbilityFactory,
// shared by every piece that uses the ability) while a rule runs, and puts the
// game's own value back when the rule stops. The first value seen is the one put
// back, so applying twice is harmless. Each change is filed under the rule that
// made it: Revert(owner) undoes only that rule's changes.
//
// A field path may go one level down, as "areaOfEffect.range".

namespace AscendedRules
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Boardgame.BoardEntities.Abilities;
    using DataKeys;
    using HarmonyLib;
    using HouseRules.Core.Types;

    internal static class AbilityData
    {
        private static readonly Dictionary<(string owner, AbilityKey key, string field), object?> Saved =
            new Dictionary<(string, AbilityKey, string), object?>();

        // The targeting of MagicShield, copied to a card that should target another hero.
        private static readonly string[] TargetingFields =
        {
            "targetingMode", "validAbilityTeams", "validAbilityTargets", "invalidAbilityTargets", "mayTargetSelf",
            "minRange", "maxRange", "useMoveRange", "validEffectTeams", "validEffectTargets", "invalidEffectTargets",
        };

        internal static void Set(Context context, string owner, AbilityKey key, string field, object? value) =>
            context.AbilityFactory.LoadAbility(key).OnLoaded(a => SetNow(owner, a, field, value));

        // Same, from inside another OnLoaded callback.
        internal static void SetNow(string owner, Ability a, string field, object? value)
        {
            var target = Traverse(a, field, out var last);
            if (target == null) return;
            var slot = (owner, a.abilityKey, field);
            if (!Saved.ContainsKey(slot)) Saved[slot] = target.Field(last).GetValue();
            target.Field(last).SetValue(value);
        }

        internal static void Revert(Context context, string owner)
        {
            foreach (var pair in Saved.Where(p => p.Key.owner == owner).ToList())
            {
                var (_, key, field) = pair.Key;
                var value = pair.Value;
                context.AbilityFactory.LoadAbility(key).OnLoaded(a =>
                {
                    var target = Traverse(a, field, out var last);
                    target?.Field(last).SetValue(value);
                });
                Saved.Remove(pair.Key);
            }
        }

        // The card targets like MagicShield (another hero, or its caster); an effect
        // it put on its caster goes on the target instead.
        internal static void TargetLikeMagicShield(Context context, string owner, AbilityKey card)
        {
            context.AbilityFactory.LoadAbility(AbilityKey.MagicShield).OnLoaded(shield =>
                context.AbilityFactory.LoadAbility(card).OnLoaded(a =>
                {
                    var from = HarmonyLib.Traverse.Create(shield);
                    foreach (var f in TargetingFields) SetNow(owner, a, f, from.Field(f).GetValue());
                    if (!a.appliesEffectToSelf) return;
                    var effect = a.effectAppliedToSelf;
                    SetNow(owner, a, "appliesEffectToSelf", false);
                    if (a.targetEffects == null || !a.targetEffects.Contains(effect))
                        SetNow(owner, a, "targetEffects", (a.targetEffects ?? new EffectStateType[0]).Concat(new[] { effect }).ToArray());
                }));
        }

        private static Traverse? Traverse(Ability a, string path, out string last)
        {
            var parts = path.Split('.');
            last = parts[parts.Length - 1];
            var t = HarmonyLib.Traverse.Create(a);
            for (var i = 0; i < parts.Length - 1; i++)
            {
                var inner = t.Field(parts[i]).GetValue();
                if (inner == null)
                {
                    Plugin.Log?.LogWarning($"[AbilityData] {a.abilityKey}: {parts[i]} is empty, {path} not changed.");
                    return null;
                }
                t = HarmonyLib.Traverse.Create(inner);
            }
            return t;
        }
    }
}
