using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace GraveyardKeeperCHT;

// tools/build_bitmap.py writes a BMP code point and 144 pixels per record.
// Pixel 0 is the least significant bit of byte 0, at the top left.
internal sealed class BitmapGlyphs
{
    internal const int Size = 12, Cell = Size + 2;
    const int RecordSize = 2 + Size * Size / 8;
#if WQY_BITMAP
    internal const string Family = "WenQuanYi";
#else
    internal const string Family = "Nightgazer";
#endif
    const string Resource = "TraditionalChinese.Font." + Family + "12.bin";
    readonly byte[] records;
    readonly Dictionary<char, int> offsets;

    internal BitmapGlyphs()
    {
        using var stream = typeof(BitmapGlyphs).Assembly.GetManifestResourceStream(Resource)
            ?? throw new InvalidDataException("Missing resource " + Resource);
        using var input = new BinaryReader(stream);
        if (input.ReadUInt32() != 0x3231474e || input.ReadUInt16() != 1) // NG12, version 1
            throw new InvalidDataException($"Unknown {Family} bitmap format.");
        int count = input.ReadUInt16();
        if (count == 0 || stream.Length != 8 + count * RecordSize)
            throw new InvalidDataException($"Invalid {Family} bitmap length.");
        records = input.ReadBytes(count * RecordSize);
        offsets = new Dictionary<char, int>(count);
        for (int i = 0; i < records.Length; i += RecordSize)
            offsets.Add((char)(records[i] | records[i + 1] << 8), i + 2);
    }

    internal bool Contains(char c) => offsets.ContainsKey(c);

    internal void Draw(char code, Color32[] strip, int width, int left, int top)
    {
        int offset = offsets[code];
        var white = new Color32(255, 255, 255, 255);
        // NGUI coordinates start at the top, Unity texture data at the bottom.
        int dest = strip.Length - (top + 1) * width + left;
        for (int y = 0; y < Size; y++, dest -= width)
        {
            for (int x = 0; x < Size; x++)
            {
                int bit = y * Size + x;
                if ((records[offset + (bit >> 3)] & (1 << (bit & 7))) != 0)
                    strip[dest + x] = white;
            }
        }
    }
}
