using BepInEx.Logging;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using ScrapScrap.TraditionalChinese.Cache;
using ScrapScrap.TraditionalChinese.Conversion;
using UnityEngine;

namespace ScrapScrap.TraditionalChinese.Runtime;

internal sealed class LocalizationTable
{
    private const string LanguageCode = "zh-Hans";
    private readonly VersionedTextCache cache;
    private readonly ManualLogSource log;

    internal LocalizationTable(string cachePath, ManualLogSource log)
    {
        cache = new(cachePath);
        this.log = log;
    }

    internal void Translate(Il2CppSystem.Collections.Generic.List<Il2CppStringArray> rows)
    {
        if (rows == null || rows.Count < 2)
            return;

        Il2CppStringArray header = rows[0];
        if (header.Length < 4 || header[0] != "key" || header[1] != "context" || header[2] != "en")
            return;

        int column = 3;
        while (column < header.Length && header[column] != LanguageCode)
            column++;
        if (column == header.Length)
            return;

        var entries = new List<(Il2CppStringArray Row, SourceText Source)>();
        for (int i = 1; i < rows.Count; i++)
        {
            Il2CppStringArray row = rows[i];
            if (row.Length <= column)
                continue;
            string key = row[0];
            string text = row[column];
            if (!string.IsNullOrWhiteSpace(key) && !string.IsNullOrEmpty(text))
                entries.Add((row, new SourceText(key, text)));
        }
        if (entries.Count == 0)
            return;

        CacheResult result = cache.LoadOrBuild(Application.version, Plugin.Version,
            entries.Select(entry => entry.Source).ToArray(), CreateConverter);
        foreach (var entry in entries)
            entry.Row[column] = result.Document.Text[entry.Source.Id];

        log.LogInfo($"Chinese table: {entries.Count} entries, version {Application.version} ({result.Reason}).");
        if (result.SaveError != null)
            log.LogWarning($"Could not save the translation cache: {result.SaveError}");
    }

    private static Func<string, string> CreateConverter()
    {
        var converter = EmbeddedOpenCc.CreateBundled(ConversionProfile.S2TW, cacheCapacity: 0);
        return text =>
        {
            ConversionResult result = converter.ConvertDetailed(text);
            if (!result.Completed)
                throw new InvalidOperationException("OpenCC conversion timed out.");
            return result.Final;
        };
    }
}
