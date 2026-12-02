using BAP.SCRAP;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using ScrapScrap.TraditionalChinese.Cache;
using ScrapScrap.TraditionalChinese.Runtime;

namespace ScrapScrap.TraditionalChinese;

[BepInPlugin(Id, "ScrapScrap Traditional Chinese", Version)]
[BepInProcess("scrapscrap.exe")]
public sealed class Plugin : BasePlugin
{
    public const string Id = "local.scrapscrap.traditionalchinese";
    public const string Version = "1.0.0";
    private static Plugin? instance;
    private LocalizationTable? table;

    public override void Load()
    {
        table = new(PluginCachePath.ForAssembly(typeof(Plugin).Assembly.Location), Log);
        instance = this;

        var parse = AccessTools.Method(typeof(LocCsv), nameof(LocCsv.Parse), new[] { typeof(string) });
        var postfix = AccessTools.Method(typeof(Plugin), nameof(AfterParse));
        new Harmony(Id).Patch(parse, postfix: new HarmonyMethod(postfix));
    }

    private static void AfterParse(Il2CppSystem.Collections.Generic.List<Il2CppStringArray> __result)
    {
        try
        {
            instance?.table?.Translate(__result);
        }
        catch (Exception error)
        {
            instance?.Log.LogWarning($"Could not apply the Traditional Chinese table: {error}");
        }
    }
}
