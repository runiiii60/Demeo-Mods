// ============================================================
//  AscendedRules — CritRules.cs
// ============================================================
//
// What a hero gains on a critical hit. One patch on Ability.GenerateAttackDamage
// serves both rules. The "level" compared with MinLevel is the hero's CritChance
// stat, the value the level rules raise.
//
// FreeBuffOnCrit and FreeArmorOnCrit (17 Dec 2026) keep only what HouseRules has no rule for:
// the class effect and the armour, one value per hero and the level from Unlock in LevelUp,
// exactly as HouseRules' FreeHealOnCrit, FreeGoldOnCrit, FreeActionPointsOnCrit and FreeAbilityOnCrit.

namespace AscendedRules.Rules
{
    using System;
    using System.Collections.Generic;
    using Boardgame;
    using Boardgame.BoardEntities;
    using Boardgame.BoardEntities.Abilities;
    using DataKeys;
    using HarmonyLib;
    using HouseRules.Core.Types;

    

    // The class effect on a critical hit, one per hero, written "State" or "State:n" ("Invisibility", "MarkOfVerga:7", "Bark:1",
    // "MagicArmor:1"). Built like HouseRules' FreeAbilityOnCrit: the hero's level comes from Unlock in LevelUp, none = from the start.
    // Last action only: "FreeBuffOnCrit:LastAction" in the hero's Unlock, as for every crit and kill rule.
    //   { "Rule": "FreeBuffOnCrit", "Config": { "HeroWarlock": "Deflect", "HeroRogue": "Invisibility", "HeroBarbarian": "MarkOfVerga:7" } }
    public sealed class FreeBuffOnCritRule : AscendedRule<FreeBuffOnCritRule, Dictionary<BoardPieceId, string>>, IMultiplayerSafe
    {
        public FreeBuffOnCritRule(Dictionary<BoardPieceId, string> config) : base(config ?? new Dictionary<BoardPieceId, string>()) { }

        public override string Description => "Heroes gain their class effect on a critical hit";
    }

    // Armor on a critical hit, per hero: "N" adds N armor up to the hero's own max, "N:max" up to max (the max is raised if needed).
    // Level and last action from Unlock in LevelUp, as FreeBuffOnCrit.
    //   { "Rule": "FreeArmorOnCrit", "Config": { "HeroBard": "1:5", "HeroGuardian": "2" } }
    public sealed class FreeArmorOnCritRule : AscendedRule<FreeArmorOnCritRule, Dictionary<BoardPieceId, string>>, IMultiplayerSafe
    {
        public FreeArmorOnCritRule(Dictionary<BoardPieceId, string> config) : base(config ?? new Dictionary<BoardPieceId, string>()) { }

        public override string Description => "Heroes gain armor on a critical hit";
    }

    // The patch FreeBuffOnCrit and FreeArmorOnCrit ride on. ExtendedRules' CritBonus and CritCard
    // hook in before and after them (BeforeBuffs / AfterBuffs), so the order stays the one of the old single DLL.
    internal static class CritHook
    {
        internal static Action<Piece, int>? BeforeBuffs, AfterBuffs;

        internal static void Patch(Harmony harmony) =>
            harmony.Patch(AccessTools.Method(typeof(Ability), "GenerateAttackDamage"),
                postfix: new HarmonyMethod(typeof(CritHook), nameof(Postfix)));

        private static void Postfix(Piece source, Dice.Outcome diceResult)
        {
            if (diceResult != Dice.Outcome.Crit || source == null || !source.IsPlayer()) return;
            var level = source.GetStatMax(Stats.Type.CritChance);
            BeforeBuffs?.Invoke(source, level);

            // FreeBuffOnCrit and FreeArmorOnCrit ride on the same patch.
            if (FreeBuffOnCritRule.Active && FreeBuffOnCritRule.Config.TryGetValue(source.boardPieceId, out var buff) && LevelUpRule.Unlocked(source, "FreeBuffOnCrit"))
                Guard("effect", () => ApplyEffect(source, buff));
            if (FreeArmorOnCritRule.Active && FreeArmorOnCritRule.Config.TryGetValue(source.boardPieceId, out var armor) && LevelUpRule.Unlocked(source, "FreeArmorOnCrit"))
                Guard("armor", () =>
                {
                    var parts = (armor ?? "").Split(':');
                    var add = int.Parse(parts[0].Trim());
                    var cap = parts.Length > 1 ? int.Parse(parts[1].Trim()) : source.GetMaxArmor(0);
                    if (cap > source.GetMaxArmor(0)) source.effectSink.TrySetStatMaxValue(Stats.Type.Armor, cap);
                    source.effectSink.TrySetStatBaseValue(Stats.Type.Armor, Math.Min(source.GetArmor() + add, cap));
                });

            AfterBuffs?.Invoke(source, level);
        }

        // Empty list = every hero.
        internal static bool For(List<BoardPieceId> heroes, Piece hero) => heroes == null || heroes.Count == 0 || heroes.Contains(hero.boardPieceId);

        internal static void ApplyEffect(Piece hero, string effect)
        {
            var parts = effect.Split(':');
            var name = parts[0].Trim();
            var amount = parts.Length > 1 && int.TryParse(parts[1], out var n) ? n : 1;
            switch (name)
            {
                case "Bark":
                    hero.effectSink.TrySetStatMaxValue(Stats.Type.BarkArmor, Math.Max(hero.GetMaxBarkArmor(0), amount));
                    hero.effectSink.TrySetStatBaseValue(Stats.Type.BarkArmor, Math.Max(hero.GetBarkArmor(), amount));
                    return;
                case "MagicArmor":
                    var armor = hero.GetMagicArmor();
                    hero.effectSink.TrySetStatMaxValue(Stats.Type.MagicArmor, Math.Max(hero.GetMaxMagicArmor(0), armor + amount));
                    hero.effectSink.TrySetStatBaseValue(Stats.Type.MagicArmor, armor + amount);
                    return;
            }

            if (!Enum.TryParse<EffectStateType>(name, out var state))
            {
                Plugin.Log?.LogWarning($"[CritBonus] Unknown effect \"{effect}\".");
                return;
            }

            // MarkOfVerga stacks: the turns are added to what is left.
            var turns = state == EffectStateType.MarkOfVerga ? hero.effectSink.GetEffectStateDurationTurnsLeft(state) + amount : amount;
            hero.EnableEffectState(state, turns);
        }

        internal static void Guard(string what, Action action)
        {
            try { action(); }
            catch (Exception ex) { Plugin.Log?.LogError($"[CritBonus] Critical hit {what} failed (attack kept): {ex.Message}"); }
        }
    }
}
