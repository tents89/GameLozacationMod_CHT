using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using HarmonyLib;
using UnityEngine;

namespace GraveyardKeeperCHT;

[BepInPlugin("tw.gyk.traditionalchinese", "Graveyard Keeper Traditional Chinese", "1.2.1")]
[HarmonyPatch(typeof(GJL), nameof(GJL.LoadLanguageResource))]
public sealed class Plugin : BaseUnityPlugin
{
    const string FontPath = "ngui_fonts/ch_jp_12";
    static Plugin instance;
    static UIFont original, expanded;

    void Awake()
    {
        instance = this;
        Harmony.CreateAndPatchAll(typeof(Plugin), Info.Metadata.GUID);
    }

    [HarmonyPostfix, HarmonyPriority(Priority.First)]
    static void Localize(GJL ___cur_lng, Dictionary<string, UIFont> ____loaded_fonts)
    {
        try
        {
            // Japanese shares the font path. Return it to the game on language change.
            if (expanded != null && ____loaded_fonts.TryGetValue(FontPath, out var current) && current == expanded)
                ____loaded_fonts[FontPath] = original;
            if (___cur_lng == null || ___cur_lng.id != "zh_cn") return;

            string directory = Path.GetDirectoryName(instance.Info.Location);
            string path = Path.Combine(directory, "_cache", "_translate.json");
            var source = ___cur_lng.dict;
            var text = Translation.Load(source, path, Application.version, s => instance.Logger.LogInfo(s));
            if (original == null)
                original = ____loaded_fonts.TryGetValue(FontPath, out var existing) ? existing : Resources.Load<UIFont>(FontPath);
            if (original == null) throw new InvalidOperationException("Missing " + FontPath);
            if (expanded == null)
            {
                var chars = text.Values.SelectMany(s => s).Where(c => !char.IsControl(c)).Distinct().ToArray();
                expanded = FontAtlas.Build(original, chars, s => instance.Logger.LogInfo(s));
                instance.Logger.LogInfo($"Retained {expanded.symbols.Count} NGUI symbols.");
            }
            ____loaded_fonts[FontPath] = expanded;
            int changed = 0, skipped = 0;
            foreach (var pair in text)
            {
                if (source[pair.Key] == pair.Value) continue;
                // Preserve a readable line if a future translation uses unsupported text.
                if (pair.Value.Any(c => !char.IsControl(c) && expanded.bmFont.GetGlyph(c) == null))
                {
                    skipped++;
                    continue;
                }
                source[pair.Key] = pair.Value;
                changed++;
            }
            if (skipped != 0) instance.Logger.LogWarning($"Kept {skipped} original lines with unsupported glyphs.");
            instance.Logger.LogInfo($"zh_cn: localized {changed}/{source.Count} entries.");
        }
        catch (Exception e) { instance.Logger.LogError("Traditional Chinese unavailable. " + e); }
    }
}
