using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace GraveyardKeeperCHT;

// Forward longest match within each OpenCC dictionary group. The matching
// alphabet is Chinese, so symbols, format parameters and tags delimit words.
internal sealed class Rules
{
    readonly Dictionary<string, string> words;
    readonly Dictionary<char, int> lengths = new();

    internal Rules(string name)
    {
        string resource = "TraditionalChinese.Tables." + name + ".bin";
        using var stream = typeof(Rules).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidDataException("Missing resource " + resource);
        using var reader = new BinaryReader(stream, new UTF8Encoding(false, true));
        // GKTB header, version, count and length-prefixed UTF-8 string pairs.
        if (reader.ReadUInt32() != 0x42544B47 || reader.ReadUInt16() != 1)
            throw new InvalidDataException("Unsupported table format in " + resource);
        int count = reader.ReadInt32();
        if (count < 0 || count > (stream.Length - stream.Position) / 4)
            throw new InvalidDataException("Invalid entry count in " + resource);
        words = new Dictionary<string, string>(count, StringComparer.Ordinal);
        for (int i = 0; i < count; i++)
        {
            string key = reader.ReadString();
            string value = reader.ReadString();
            if (key.Length == 0 || value.Length == 0)
                throw new InvalidDataException("Empty key or value in " + resource);
            words.Add(key, value);
            lengths.TryGetValue(key[0], out int n);
            lengths[key[0]] = Math.Max(n, key.Length);
        }
        if (stream.Position != stream.Length)
            throw new InvalidDataException("Trailing data in " + resource);
    }

    internal bool Find(string key, out string value) => words.TryGetValue(key, out value);

    internal string Apply(string s)
    {
        var output = new StringBuilder(s.Length);
        for (int i = 0; i < s.Length;)
        {
            lengths.TryGetValue(s[i], out int max);
            int n = Math.Min(max, s.Length - i);
            string match = null;
            while (n > 0 && !Find(s.Substring(i, n), out match)) n--;
            if (n == 0) output.Append(s[i++]);
            else
            {
                output.Append(match);
                i += n;
            }
        }
        return output.ToString();
    }
}

internal static class Translation
{
    static readonly Rules St = new("ST");
    static readonly Rules Tw = new("TWVariants");
    static readonly Rules Post = new("post-overrides");
    static readonly Rules Lines = new("lines");

    // External language keys are local to each mod, never GJL IDs.
    internal static string ConvertText(string value) =>
        string.IsNullOrEmpty(value) ? value : Post.Apply(Tw.Apply(St.Apply(value)));

    internal static Dictionary<string, string> Load(Dictionary<string, string> original)
    {
        var result = new Dictionary<string, string>(original.Count);
        foreach (var pair in original)
            result.Add(pair.Key, Lines.Find(pair.Key, out string manual)
                ? manual : ConvertText(pair.Value));
        return result;
    }
}
