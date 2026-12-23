using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Newtonsoft.Json;

namespace GraveyardKeeperCHT;

internal static class ModLanguages
{
    const BindingFlags Static = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static readonly HashSet<Assembly> inspected = new();
    static Action<string> warn;

    static bool IsChinese(string code) =>
        string.Equals(code, "zh_cn", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(code, "zh-CN", StringComparison.OrdinalIgnoreCase);

    internal static bool IsChineseFile(string path)
    {
        if (string.IsNullOrEmpty(path) || !path.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            return false;
        string name = Path.GetFileNameWithoutExtension(path);
        int start = name.Length - 5;
        return start >= 0 && (start == 0 || "._-".IndexOf(name[start - 1]) >= 0)
            && IsChinese(name.Substring(start));
    }

    // Each plugin carries its own copy of Shared.Lang. Resolve the type inside
    // that plugin's assembly, not by a process-wide lookup of the type name.
    internal static int Install(Harmony harmony, IEnumerable<Assembly> plugins, Action<string> warning)
    {
        warn = warning;
        int count = 0;
        foreach (var assembly in plugins)
        {
            if (!inspected.Add(assembly)) continue;
            try
            {
                var lang = assembly.GetType("Shared.Lang");
                if (Patch(harmony, lang, "LoadLang"))
                {
                    count++;
                    bool added = RegisterAlternateFile(lang);
                    // A mod may have finished Awake before our plugin loaded.
                    var current = lang.GetField("_currentLang", Static)?.GetValue(null) as string;
                    if (IsChinese(current))
                    {
                        var field = lang.GetField("_translations", Static);
                        if (added && field?.GetValue(null) is Dictionary<string, string> previous && previous.Count == 0)
                        {
                            // Re-read the newly indexed file through the mod's own parser.
                            var load = lang.GetMethod("LoadLang", Static, null, new[] { typeof(string) }, null);
                            field.SetValue(null, load.Invoke(null, new object[] { current }));
                        }
                        else ConvertValues(field?.GetValue(null) as Dictionary<string, string>);
                    }
                }

                var move = assembly.GetType("MoveObjectsMod.Helpers.MoveButtonLocalization");
                if (Patch(harmony, move, "TryReadTranslationsFromJson"))
                {
                    count++;
                    if (move.GetField("_cachedTranslations", Static)?.GetValue(null)
                        is Dictionary<string, Dictionary<string, string>> loaded)
                        foreach (var table in loaded)
                            if (IsChinese(table.Key)) ConvertValues(table.Value);
                }
            }
            catch (Exception e) { warn($"Cannot localize {assembly.GetName().Name}: {e.Message}"); }
        }
        return count;
    }

    // Shared.Lang normally indexes only "Mod.locale.json". Accept the
    // underscore variant when the mod did not already choose a Chinese file.
    static bool RegisterAlternateFile(Type lang)
    {
        if (!(lang.GetField("_langFiles", Static)?.GetValue(null) is Dictionary<string, string> files)
            || files.Keys.Any(IsChinese)) return false;
        var dir = lang.GetField("_langDir", Static)?.GetValue(null) as string;
        var prefix = lang.GetField("_prefix", Static)?.GetValue(null) as string;
        if (string.IsNullOrEmpty(prefix) || !Directory.Exists(dir)) return false;
        foreach (string suffix in new[] { "_zh_cn.json", "_zh-CN.json" })
        {
            string file = Path.Combine(dir, prefix + suffix);
            if (!File.Exists(file)) continue;
            files["zh_cn"] = file;
            return true;
        }
        return false;
    }

    static bool Patch(Harmony harmony, Type type, string name)
    {
        var method = type?.GetMethod(name, Static, null, new[] { typeof(string) }, null);
        if (method?.ReturnType != typeof(Dictionary<string, string>)) return false;
        harmony.Patch(method, postfix: new HarmonyMethod(typeof(ModLanguages), nameof(Loaded)));
        return true;
    }

    // The first argument is a locale for Shared.Lang and a file path for Move Objects.
    static void Loaded(string __0, Dictionary<string, string> __result)
    {
        try
        {
            if (IsChinese(__0) || IsChineseFile(__0)) ConvertValues(__result);
        }
        catch (Exception e) { warn($"Cannot convert mod language {__0}: {e.Message}"); }
    }

    static void ConvertValues(Dictionary<string, string> table)
    {
        if (table == null) return;
        foreach (string key in table.Keys.ToArray())
            table[key] = Translation.ConvertText(table[key]);
    }

    // Some mods load their language only when a menu opens, after the NGUI
    // atlas has been built. Include their glyphs at the first Chinese load.
    internal static int AddGlyphs(string folder, HashSet<char> chars, Action<string> warning)
    {
        int files = 0;
        try
        {
            foreach (var path in Directory.EnumerateFiles(folder, "*.json"))
            {
                if (!IsChineseFile(path)) continue;
                try
                {
                    using var input = File.OpenText(path);
                    using var reader = new JsonTextReader(input) { DateParseHandling = DateParseHandling.None };
                    while (reader.Read())
                        if (reader.TokenType == JsonToken.String)
                            foreach (char c in Translation.ConvertText((string)reader.Value))
                                if (FontAtlas.IsChinese(c)) chars.Add(c);
                    files++;
                }
                catch (Exception e) { warning($"Cannot read {path}: {e.Message}"); }
            }
            foreach (var dir in new DirectoryInfo(folder).EnumerateDirectories())
                if ((dir.Attributes & FileAttributes.ReparsePoint) == 0)
                    files += AddGlyphs(dir.FullName, chars, warning);
        }
        catch (Exception e) { warning($"Cannot scan {folder}: {e.Message}"); }
        return files;
    }
}
