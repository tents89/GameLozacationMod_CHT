using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;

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
    static string Digest(Dictionary<string, string> table)
    {
        using var bytes = new MemoryStream();
        using var writer = new BinaryWriter(bytes);
        writer.Write(typeof(Translation).Module.ModuleVersionId.ToString());
        foreach (var item in table.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            writer.Write(item.Key);
            writer.Write(item.Value);
        }
        writer.Flush();
        bytes.Position = 0;
        using var hash = SHA256.Create();
        return Convert.ToBase64String(hash.ComputeHash(bytes));
    }

    sealed class Cache
    {
        public string Source, Checksum;
        public Dictionary<string, string> Text;
    }

    internal static Dictionary<string, string> Load(Dictionary<string, string> original,
        string path, string version, Action<string> log)
    {
        string source = version + "/" + Digest(original);
        try
        {
            if (File.Exists(path))
            {
                var cache = JsonConvert.DeserializeObject<Cache>(File.ReadAllText(path));
                if (cache?.Source == source && cache.Text?.Count == original.Count &&
                    original.Keys.All(cache.Text.ContainsKey) && cache.Checksum == Digest(cache.Text))
                {
                    log("Loaded translation cache.");
                    return cache.Text;
                }
            }
        }
        catch (Exception e) { log("Ignoring unreadable cache: " + e.Message); }

        var st = new Rules("ST");
        var tw = new Rules("TWVariants");
        var post = new Rules("post-overrides");
        var lines = new Rules("lines");
        var result = new Dictionary<string, string>(original.Count);
        foreach (var pair in original)
            result.Add(pair.Key, lines.Find(pair.Key, out string manual)
                ? manual : post.Apply(tw.Apply(st.Apply(pair.Value))));

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var entry = new Cache { Source = source, Text = result, Checksum = Digest(result) };
            File.WriteAllText(path, JsonConvert.SerializeObject(entry));
            log("Built translation cache.");
        }
        catch (Exception e) { log("Cannot save cache: " + e.Message); }
        return result;
    }
}
