using System;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;
using static GraveyardKeeperCHT.BitmapGlyphs;

namespace GraveyardKeeperCHT;

internal static class FontAtlas
{
    internal static bool IsChinese(char c) =>
        (c >= 0x3400 && c <= 0x9fff) || (c >= 0xf900 && c <= 0xfaff) ||
        (c >= 0x3001 && c <= 0x303f) || (c >= 0xff01 && c <= 0xff60) || c == '…';

    internal static UIFont Build(UIFont source, char[] text, Action<string> log)
    {
        var font = new BitmapGlyphs();
        var rendered = text.Where(font.Contains).OrderBy(c => c).ToArray();
        log($"Embedded Nightgazer 12 bitmap: {rendered.Length}/{text.Count(IsChinese)} glyphs.");
        if (rendered.Length == 0) return source;
        var texture = source.texture;
        int width = texture.width, height = texture.height;
        var rect = source.uvRect;
        if (Mathf.RoundToInt(rect.width * width) != source.texWidth ||
            Mathf.RoundToInt(rect.height * height) != source.texHeight || source.defaultSize != Size)
            throw new InvalidOperationException("Unexpected NGUI bitmap metrics.");
        int columns = width / Cell;
        int extra = ((rendered.Length + columns - 1) / columns) * Cell;
        var strip = new Color32[width * extra];
        for (int i = 0; i < rendered.Length; i++)
            font.Draw(rendered[i], strip, width, i % columns * Cell + 1, i / columns * Cell + 1);

        var copy = Object.Instantiate(source);
        Texture2D sheet = null;
        Material material = null;
        try
        {
            // Sprites use top-left coordinates. Preserve all original pixels at
            // the top, then append the new strip at the bottom in Unity space.
            sheet = new Texture2D(width, height + extra, TextureFormat.RGBA32, false)
                { name = "CHT Atlas", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var previous = RenderTexture.active;
            var rt = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
            try
            {
                Graphics.Blit(texture, rt);
                RenderTexture.active = rt;
                sheet.ReadPixels(new Rect(0, 0, width, height), 0, extra, false);
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
            }
            sheet.SetPixels32(0, 0, width, extra, strip);
            sheet.Apply(false, true);
            material = new Material(source.material) { mainTexture = sheet };
            var atlas = copy.gameObject.AddComponent<UIAtlas>();
            atlas.spriteList = source.atlas.spriteList;
            atlas.pixelSize = source.atlas.pixelSize;
            atlas.spriteMaterial = material;

            // Use whole-sheet UVs for text. The original BMSymbol definitions
            // still resolve via the cloned atlas with its new texture height.
            var bm = copy.bmFont;
            bm.spriteName = null;
            bm.texWidth = width;
            bm.texHeight = sheet.height;
            foreach (var glyph in bm.glyphs)
            {
                glyph.x += Mathf.RoundToInt(rect.xMin * width);
                glyph.y += Mathf.RoundToInt((1f - rect.yMax) * height);
            }
            for (int i = 0; i < rendered.Length; i++)
            {
                var glyph = bm.GetGlyph(rendered[i], true);
                glyph.x = i % columns * Cell + 1;
                glyph.y = height + i / columns * Cell + 1;
                // Replaced glyphs used to be trimmed to their ink bounds.
                // The 12x12 bitmap cells already include side bearings and baseline.
                glyph.offsetX = glyph.offsetY = 0;
                glyph.kerning = null;
                glyph.width = glyph.height = glyph.advance = Size;
                glyph.channel = 15;
            }
            copy.atlas = atlas;
            copy.name = "CHT 12";
            Object.DontDestroyOnLoad(copy.gameObject);
            return copy;
        }
        catch
        {
            Object.Destroy(copy.gameObject);
            if (material != null) Object.Destroy(material);
            if (sheet != null) Object.Destroy(sheet);
            throw;
        }
    }
}
