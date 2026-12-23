// ============================================================
//  AscendedRules — DisplayRules.cs
// ============================================================
//
// What the players see: the heroes' HUD, the texts of the HouseRules panels,
// the look of the rifts and of some bosses. None of these rules changes the
// game itself.

namespace AscendedRules.Rules
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Linq;
    using System.Reflection;
    using System.Text;
    using System.Text.RegularExpressions;
    using Boardgame;
    using Boardgame.BoardEntities;
    using Boardgame.NonVR;
    using Boardgame.NonVR.Ui;
    using Boardgame.Ui;
    using Common.UI;
    using Common.UI.Element;
    using DataKeys;
    using HarmonyLib;
    using HouseRules.Core;
    using HouseRules.Core.Types;
    using UnityEngine;

    public sealed class HudConfig
    {
        // Name, Level, CurrentPerk, NextPerk, Knockdowns, Replenishable, Strength,
        // Swiftness, Magic, Resist, Immunities, CritEffects — in the order shown.
        public List<string> Hud = new List<string>();
        public float HudSeconds = 12f;

        // Hero (HeroBard...) -> the line shown under "Critical hit".
        public Dictionary<string, string> CritText = new Dictionary<string, string>();
    }

    // The text shown when a hero is grabbed (VR) or selected (PC).
    //   { "Rule": "Hud", "Config": { "Hud": ["Name", "Level", "CurrentPerk", "NextPerk", "Knockdowns"], "HudSeconds": 12 } }
    public sealed class HudRule : AscendedRule<HudRule, HudConfig>, IMultiplayerSafe
    {
        public HudRule(HudConfig config) : base(config ?? new HudConfig()) { }

        public override string Description => "Hero HUD set by the ruleset";

        private static readonly string[] Known =
        {
            "Name", "Level", "CurrentPerk", "NextPerk", "Knockdowns", "Replenishable",
            "Strength", "Swiftness", "Magic", "Resist", "Immunities", "CritEffects",
        };

        private static readonly string[] StatEntries = { "Knockdowns", "Replenishable", "Strength", "Swiftness", "Magic", "Resist" };

        protected override void Start(Context context)
        {
            var unknown = Config.Hud.Where(n => !Known.Contains(n, StringComparer.OrdinalIgnoreCase)).ToList();
            if (unknown.Count > 0) Plugin.Log?.LogWarning($"[Hud] Unknown HUD entry name(s), skipped: {string.Join(", ", unknown)}.");
        }

        internal static void Patch(Harmony harmony)
        {
            var self = typeof(HudRule);
            harmony.Patch(AccessTools.Method(typeof(NonVrInfoPanelController), "OnSelectPiece"), postfix: new HarmonyMethod(self, nameof(NonVr_Postfix)));
            harmony.Patch(AccessTools.Method(typeof(GrabbedPieceHudInstantiator), "CloneCurrentHudState"),
                postfix: new HarmonyMethod(self, nameof(Vr_Postfix)) { priority = Priority.Last });
        }

        private static void NonVr_Postfix(PiceDetectionData selectData)
        {
            if (!Active || !selectData.Grabbable || !selectData.HasHudInstantiator) return;
            Show(selectData.HudInstantiator);
        }

        private static void Vr_Postfix(GrabbedPieceHudInstantiator __instance)
        {
            if (Active) Show(__instance);
        }

        private static string Colorize(string text, Color color) => $"<color=#{ColorUtility.ToHtmlStringRGB(color)}>{text}</color>";

        private static void Show(GrabbedPieceHudInstantiator data)
        {
            try
            {
                var piece = data.MyPiece;
                if (piece == null || !piece.IsPlayer()) return;
                var nameController = Traverse.Create(data).Field<IPieceNameController>("pieceNameController").Value;
                var sb = new StringBuilder();
                var level = Math.Max(1, piece.GetStatMax(Stats.Type.CritChance));
                var maxLevel = LevelUpRule.Active ? LevelUpRule.Config.MaxLevel : 10;
                var critText = new Dictionary<string, string>(Config.CritText, StringComparer.OrdinalIgnoreCase);
                var statsTitle = false;
                foreach (var raw in Config.Hud)
                {
                    var entry = Known.FirstOrDefault(k => string.Equals(k, raw, StringComparison.OrdinalIgnoreCase));
                    if (entry == null) continue;
                    if (Array.IndexOf(StatEntries, entry) >= 0 && !statsTitle)
                    {
                        if (sb.Length > 0) sb.AppendLine();
                        sb.AppendLine(Colorize("-- Stats --", Color.gray));
                        statsTitle = true;
                    }
                    switch (entry)
                    {
                        case "Name":
                            sb.AppendLine(Colorize($"<u>{nameController?.GetPieceName()}</u>", Color.yellow));
                            break;
                        case "Level":
                            sb.Append(Colorize("--", Color.gray)).Append(Colorize(" Level ", Color.white));
                            sb.Append(Colorize($"{level}", level >= maxLevel ? Color.magenta : Color.cyan)).AppendLine(Colorize(" --", Color.gray));
                            break;
                        case "CurrentPerk":
                            var perk = LevelUpRule.GetLevelMessage(piece.boardPieceId, level);
                            if (!string.IsNullOrEmpty(perk)) sb.AppendLine(Colorize(perk, Color.white));
                            break;
                        case "NextPerk":
                            if (level >= maxLevel) break;
                            var next = LevelUpRule.GetLevelMessage(piece.boardPieceId, level + 1);
                            if (string.IsNullOrEmpty(next)) break;
                            sb.Append(Colorize("Next: ", Color.green)).AppendLine(Colorize(next, Color.white));
                            break;
                        case "Knockdowns":
                            var downs = piece.GetStat(Stats.Type.DownedCounter);
                            var kdColor = downs switch { 0 => Color.green, 1 => Color.yellow, 2 => new Color(1f, 0.5f, 0f), _ => Color.red };
                            sb.Append(Colorize("Knockdowns: ", Color.white)).AppendLine(Colorize($"{3 - downs}/3", kdColor));
                            break;
                        case "Replenishable":
                            sb.Append(Colorize("Replenishable: ", Color.white))
                                .AppendLine(Colorize($"{piece.inventory.Items.Count(i => i.IsReplenishable)}", Color.yellow));
                            break;
                        case "Strength": Stat(sb, piece, Stats.Type.Strength, "Strength"); break;
                        case "Swiftness": Stat(sb, piece, Stats.Type.Speed, "Swiftness"); break;
                        case "Magic": Stat(sb, piece, Stats.Type.MagicBonus, "Magic"); break;
                        case "Resist": Stat(sb, piece, Stats.Type.DamageResist, "Resist"); break;
                        case "Immunities":
                            var immune = Traverse.Create(data).Field<PieceConfigData>("pieceConfig").Value?.ImmuneToStatusEffects;
                            var titles = (immune ?? new EffectStateType[0]).Select(StatusEffectsConfig.GetLocalizedTitle)
                                .Where(t => !string.IsNullOrEmpty(t) && !t.Contains("Undefined")).ToList();
                            if (titles.Count == 0) break;
                            if (sb.Length > 0) sb.AppendLine();
                            sb.AppendLine(Colorize("-- Immunities --", Color.gray));
                            sb.AppendLine(string.Join(Colorize(", ", Color.cyan), titles.Select(t => Colorize(t, Color.cyan))));
                            break;
                        case "CritEffects":
                            if (!critText.TryGetValue(piece.boardPieceId.ToString(), out var crit) || string.IsNullOrWhiteSpace(crit)) break;
                            if (sb.Length > 0) sb.AppendLine();
                            sb.AppendLine(Colorize("-- Critical hit --", Color.gray));
                            sb.AppendLine(Colorize(crit, Color.white));
                            break;
                    }
                }
                if (sb.Length > 0) GameUI.ShowCameraMessage(sb.ToString(), Config.HudSeconds > 0 ? Config.HudSeconds : 12f);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[Hud] HUD not shown: {ex.Message}");
            }
        }

        private static void Stat(StringBuilder sb, Piece piece, Stats.Type type, string label)
        {
            // A ticked stat is always shown, 0 included (it used to be hidden at 0, so the line seemed missing).
            var value = piece.GetStat(type);
            sb.Append(Colorize($"{label}: ", Color.cyan)).AppendLine(Colorize($"{value}/{piece.GetStatMax(type)}", value > 0 ? Color.green : Color.gray));
        }
    }

    // Hides TheGrayAlien's AdvancedStats text while the ruleset runs.
    //   { "Rule": "HideAdvancedStats", "Config": true }
    public sealed class HideAdvancedStatsRule : AscendedRule<HideAdvancedStatsRule, bool>, IMultiplayerSafe
    {
        public HideAdvancedStatsRule(bool config) : base(config) { }

        public override string Description => "AdvancedStats hidden";

        internal static void Patch(Harmony harmony)
        {
            foreach (var (type, method) in new[]
            {
                ("NonVRAdvancedStatsView", "NonVrInfoPanelController_OnSelectPiece_Postfix"),
                ("VRAdvancedStatsView", "GrabbedPieceHudInstantiator_CloneCurrentHudState_Postfix"),
            })
            {
                var original = AccessTools.TypeByName(type) is Type t ? AccessTools.Method(t, method) : null;
                if (original != null) harmony.Patch(original, prefix: new HarmonyMethod(typeof(HideAdvancedStatsRule), nameof(Skip)));
            }
        }

        private static bool Skip() => !Active;
    }

    // The text at the top of the "Active Rules" panel, instead of the ruleset's name line.
    // The rule itself is not listed in that panel (nor in its rule count).
    //   { "Rule": "IntroText", "Config": "<color=#000000>Playing</color> <color=#90EE90>Ascended</color> ..." }
    public sealed class IntroTextRule : AscendedRule<IntroTextRule, string>, IMultiplayerSafe
    {
        public IntroTextRule(string config) : base(config ?? "") { }

        public override string Description => "Ruleset intro text";

        internal static void Patch(Harmony harmony)
        {
            var type = AccessTools.TypeByName("HouseRulesUiGameVr");
            var method = type == null ? null : AccessTools.Method(type, "Initialize");
            if (method != null)
                harmony.Patch(
                    method,
                    prefix: new HarmonyMethod(typeof(IntroTextRule), nameof(Prefix)),
                    postfix: new HarmonyMethod(typeof(IntroTextRule), nameof(Postfix)),
                    finalizer: new HarmonyMethod(typeof(IntroTextRule), nameof(Finalizer)));
        }

        // The panel lists HR.SelectedRuleset.Rules: this rule leaves the list while the panel is built.
        private static void Prefix(out (int Index, Rule? Rule) __state)
        {
            __state = (-1, null);
            if (!Active) return;
            var rules = HR.SelectedRuleset?.Rules;
            var index = rules?.FindIndex(r => r is IntroTextRule) ?? -1;
            if (index < 0) return;
            __state = (index, rules![index]);
            rules.RemoveAt(index);
        }

        // Runs even if the panel throws, so the rule is always put back where it was.
        private static void Finalizer((int Index, Rule? Rule) __state)
        {
            if (__state.Rule == null) return;
            var rules = HR.SelectedRuleset?.Rules;
            if (rules != null && !rules.Contains(__state.Rule)) rules.Insert(Math.Min(__state.Index, rules.Count), __state.Rule);
        }

        // The panel's text components are found by their public "text" property (neither UI library is referenced).
        private static void Postfix(object __instance)
        {
            try
            {
                if (!Active || string.IsNullOrEmpty(Config) || !(__instance is MonoBehaviour mb)) return;
                foreach (var comp in mb.GetComponentsInChildren<Component>(true))
                {
                    var prop = comp.GetType().GetProperty("text", BindingFlags.Public | BindingFlags.Instance);
                    if (prop == null || prop.PropertyType != typeof(string) || !(prop.GetValue(comp) is string text) || !text.Contains("ruleset!")) continue;
                    prop.SetValue(comp, Config);
                    break;
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[IntroText] Text not changed: {ex.Message}");
            }
        }
    }

    // The VR panel of LevelUp's PanelText, next to the game board.
    internal sealed class PerksPanel : MonoBehaviour
    {
        private static readonly Vector3 PanelPosition = new Vector3(7f, 41.4f, -53f);
        private static readonly Quaternion PanelRotation = Quaternion.Euler(0f, 180f, 0f);

        private void Start() => StartCoroutine(WaitAndInitialize());

        private IEnumerator WaitAndInitialize()
        {
            while (!VrElementCreator.IsReady() || Resources.FindObjectsOfTypeAll<GameObject>().Count(go => go.name == "~LeanTween") < 1)
                yield return new WaitForSecondsRealtime(1f);
            try
            {
                Initialize();
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[LevelUp] Perks panel not shown: {ex.Message}");
            }
        }

        private void Initialize()
        {
            var resources = VrResourceTable.Instance();
            var creator = VrElementCreator.Instance();
            transform.SetParent(Resources.FindObjectsOfTypeAll<GameObject>().First(go => go.name == "~LeanTween").transform, true);
            transform.position = PanelPosition;
            transform.rotation = PanelRotation;

            var text = LevelUpRule.Config.PanelText;
            // Panel height from the text length.
            var visibleLength = text.Length - Regex.Matches(text, "<color=").Count * 23;
            var lineMetric = 13f + (visibleLength - 650f) / 65f + Regex.Matches(text, "\n\n").Count;

            var background = new GameObject("Background");
            background.AddComponent<MeshFilter>().mesh = resources.MenuMesh;
            background.AddComponent<MeshRenderer>().material = resources.MenuMaterial;
            background.transform.SetParent(transform, false);
            background.transform.localPosition = Vector3.zero;
            background.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            background.transform.localScale = new Vector3(4.75f, 1f, 1.5f + 0.09f * (lineMetric - 11f));

            var header = creator.CreateMenuHeaderText(LevelUpRule.Config.PanelHeader);
            header.transform.SetParent(transform, false);
            header.transform.localPosition = new Vector3(0f, 3.6f + 0.21f * (lineMetric - 11f), -0.2f);

            var body = creator.CreateLeftText($"<color=#000000>{text}</color>\n");
            body.transform.SetParent(transform, false);
            body.transform.localPosition = new Vector3(0f, -0.195f * lineMetric, -0.2f);
            gameObject.AddComponent<BoxCollider>();
        }
    }
}
