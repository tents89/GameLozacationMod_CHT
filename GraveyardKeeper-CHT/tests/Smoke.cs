using System;
using System.Collections;
using System.IO;
using System.Linq;
using BepInEx;
using UnityEngine;

namespace GraveyardKeeperCHT;

// Only compiled for an explicit smoke-test build. Never opens a save.
[BepInPlugin("tw.gyk.cht.smoke", "CHT Smoke Test", "1.0.0")]
public sealed class Smoke : BaseUnityPlugin
{
    IEnumerator Start()
    {
        if (!Environment.GetCommandLineArgs().Contains("-gyk-cht-test")) yield break;
        Application.runInBackground = true;
        float timeout = Time.realtimeSinceStartup + 100;
        while (Time.realtimeSinceStartup < timeout)
        {
            yield return new WaitForSecondsRealtime(1);
            var labels = FindObjectsOfType<UILabel>();
            if (!labels.Any(l => l.text == "離開遊戲" || l.text == "退出")) continue;
            yield return new WaitForSecondsRealtime(4);
            var font = labels.Select(l => l.bitmapFont).FirstOrDefault(f => f != null && f.name == "CHT 12");
            if (font != null)
            {
                var table = Resources.Load<GJL>("Locales/lng_zh_cn").dict;
                int missing = table.Values.SelectMany(t => t).Distinct().Count(c =>
                    !char.IsControl(c) && font.bmFont.GetGlyph(c) == null);
                var icons = new[] { "(en)", "(hp)", "(sci)", "(X)", "(gld)" };
                Logger.LogInfo($"Missing glyphs {missing}, atlas {font.texture.width}x{font.texture.height}");
                var source = Resources.Load<UIFont>("ngui_fonts/ch_jp_12");
                var chinese = table.Values.SelectMany(t => t).Distinct().Where(FontAtlas.IsChinese).ToArray();
                int replaced = chinese.Count(c => source.bmFont.GetGlyph(c) != null);
                int invalid = chinese.Count(c =>
                {
                    var glyph = font.bmFont.GetGlyph(c);
                    return glyph == null || glyph.y < source.texture.height ||
                        glyph.y + glyph.height > font.texture.height || glyph.x + glyph.width > font.texture.width ||
                        glyph.advance != 12 || glyph.width != 12 || glyph.height != 12 ||
                        glyph.offsetX != 0 || glyph.offsetY != 0;
                });
                Logger.LogInfo($"Nightgazer cells: {chinese.Length} total, {replaced} previously present, {invalid} invalid.");
                int lost = source.symbols.Count(sym => sym.Validate(source.atlas) &&
                    !font.symbols.Any(s => s.sequence == sym.sequence && s.spriteName == sym.spriteName && s.Validate(font.atlas)));
                Logger.LogInfo($"Lost symbols {lost} of {source.symbols.Count}");
                foreach (string s in icons)
                    Logger.LogInfo(s + " -> " + font.MatchSymbol(s, 0, s.Length)?.spriteName);
                Logger.LogInfo(string.Join(" / ", labels.Where(l => l.bitmapFont == font).Select(l => l.text).Take(25)));
            }
            else Logger.LogError("Expanded font not in use");
            ScreenCapture.CaptureScreenshot(Path.Combine(Paths.GameRootPath, "GraveyardKeeper-CHT", "menu-bitmap.png"));
            yield return new WaitForSecondsRealtime(2);
            var menu = FindObjectsOfType<MonoBehaviour>().FirstOrDefault(m => m.GetType().Name == "MainMenuGUI");
            if (menu != null)
            {
                menu.SendMessage("OnPressedOptions");
                yield return new WaitForSecondsRealtime(2);
                Logger.LogInfo($"vsync_on = {GJL.L("vsync_on")}, enabled = {GJL.L("enabled")}");
                ScreenCapture.CaptureScreenshot(Path.Combine(Paths.GameRootPath, "GraveyardKeeper-CHT", "options-v1.2.1.png"));
                yield return new WaitForSecondsRealtime(2);
            }
            break;
        }
        Logger.LogInfo("Smoke test finished");
        Application.Quit();
    }
}
