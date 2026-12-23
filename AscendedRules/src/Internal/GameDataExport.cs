// ============================================================
//  AscendedRules — GameDataExport.cs
// ============================================================
//
// Writes the game's own data, as loaded before any rule changes it, to
// BepInEx\AscendedRules_GameData.json: every piece sheet (death list,
// abilities, behaviours, immunities, stats...) and every card sheet, for each
// game config. Done once, when the game builds its data table at start-up;
// delete the file to have it written again (after a game update).
//
// Only plain values are written (numbers, text, keys and lists of them);
// nested objects such as sound settings are left out.

namespace AscendedRules.Internal
{
    using System;
    using System.Collections;
    using System.IO;
    using System.Reflection;
    using HarmonyLib;
    using Newtonsoft.Json;
    using Newtonsoft.Json.Linq;

    internal static class GameDataExport
    {
        private static string FilePath => Path.Combine(BepInEx.Paths.BepInExRootPath, "AscendedRules_GameData.json");

        internal static void Patch(Harmony harmony)
        {
            var ctor = AccessTools.Constructor(typeof(GameDataAPI), new[] { typeof(GameDataAPIContainer) });
            if (ctor == null)
            {
                Plugin.Log?.LogWarning("[GameDataExport] Game data constructor not found — no export.");
                return;
            }
            harmony.Patch(ctor, postfix: new HarmonyMethod(typeof(GameDataExport), nameof(Ctor_Postfix)));
        }

        private static void Ctor_Postfix(GameDataAPI __instance)
        {
            try
            {
                if (File.Exists(FilePath)) return;
                var root = new JObject
                {
                    ["Pieces"] = Sheets(__instance.PieceConfig),
                    ["Cards"] = Sheets(__instance.CardConfig),
                };
                File.WriteAllText(FilePath, root.ToString(Formatting.Indented));
                Plugin.Log?.LogInfo($"[GameDataExport] Game data written to {FilePath}.");
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning($"[GameDataExport] Export failed: {ex.Message}");
            }
        }

        // { config: { key: { field: value } } }
        private static JObject Sheets(IDictionary byConfig)
        {
            var result = new JObject();
            foreach (DictionaryEntry config in byConfig)
            {
                var sheets = new JObject();
                foreach (DictionaryEntry sheet in (IDictionary)config.Value)
                    if (sheet.Value != null) sheets[sheet.Key.ToString()] = Fields(sheet.Value);
                result[config.Key.ToString()] = sheets;
            }
            return result;
        }

        private static JObject Fields(object sheet)
        {
            var o = new JObject();
            foreach (var f in sheet.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                var token = Plain(f.GetValue(sheet));
                if (token != null) o[f.Name] = token;
            }
            return o;
        }

        // A number, text, key, or a list of those; null for anything else.
        private static JToken? Plain(object? value)
        {
            switch (value)
            {
                case null: return JValue.CreateNull();
                case string s: return s;
                case Enum e: return e.ToString();
                case bool b: return b;
                case int i: return i;
                case float fl: return fl;
                case double d: return d;
                case long l: return l;
                case IEnumerable list:
                    var a = new JArray();
                    foreach (var item in list)
                    {
                        var t = Plain(item);
                        if (t == null) return null;
                        a.Add(t);
                    }
                    return a;
                default: return null;
            }
        }
    }
}
