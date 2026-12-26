using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ModernChat.Core;

/// <summary>One emoji and where its picture sits on the sheet.</summary>
public sealed record EmojiInfo(IReadOnlyList<string> Names, int X, int Y, string Category)
{
    public string Name => Names[0];
    public string Code => $":{Name}:";
}

/// <summary>A piece of text, or an emoji in its place.</summary>
public readonly record struct TextPart(string Text, EmojiInfo? Emoji);

/// <summary>
/// The standard emoji. The game's chat drops real emoji characters, so they travel as :names: and are
/// drawn as pictures again here.
/// </summary>
public static class Emoji
{
    private sealed record Entry(
        [property: JsonPropertyName("n")] string[] Names, [property: JsonPropertyName("u")] string Unified,
        [property: JsonPropertyName("q")] string? Plain, [property: JsonPropertyName("s")] string[]? Skins,
        [property: JsonPropertyName("x")] int X, [property: JsonPropertyName("y")] int Y, [property: JsonPropertyName("c")] string Category);

    // Only faces people type on purpose, and only when they stand alone.
    private static readonly Dictionary<string, string> Faces = new()
    {
        [":)"] = "slightly_smiling_face", [":-)"] = "slightly_smiling_face", [":("] = "disappointed", [":-("] = "disappointed",
        [":D"] = "smile", [":-D"] = "smile", ["xD"] = "laughing", ["XD"] = "laughing", [";)"] = "wink", [";-)"] = "wink",
        [":P"] = "stuck_out_tongue", [":p"] = "stuck_out_tongue", [":-P"] = "stuck_out_tongue", [":O"] = "open_mouth", [":o"] = "open_mouth",
        [":'("] = "cry", ["<3"] = "heart", ["</3"] = "broken_heart", [":|"] = "neutral_face", [":*"] = "kissing_heart",
    };

    private static readonly Dictionary<string, EmojiInfo> ByName = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, EmojiInfo> ByText = [];
    private static readonly HashSet<char> Starts = [];
    private static readonly int LongestText;

    public static IReadOnlyList<EmojiInfo> All { get; }
    public static IReadOnlyList<string> Categories { get; }

    static Emoji()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("ModernChat.emoji.json")!;
        var all = new List<EmojiInfo>();
        foreach (var e in JsonSerializer.Deserialize<Entry[]>(stream)!)
        {
            var info = new EmojiInfo(e.Names, e.X, e.Y, e.Category);
            all.Add(info);
            foreach (var name in e.Names) ByName.TryAdd(name, info);
            foreach (var code in (string?[])[e.Unified, e.Plain, .. e.Skins ?? []])
                if (code != null) ByText.TryAdd(FromCodes(code), info);
        }

        // Plain digits, # and * are only emoji together with their keycap; (c), (r) and (tm) read better as text.
        foreach (var plain in ByText.Keys.Where(k => k.Length == 1 && k[0] < 0x2190 && k[0] != '\u203C' && k[0] != '\u2049').ToList()) ByText.Remove(plain);
        foreach (var text in ByText.Keys) Starts.Add(text[0]);
        LongestText = ByText.Keys.Max(k => k.Length);
        All = all;
        Categories = all.Select(e => e.Category).Distinct().ToList();
    }

    public static EmojiInfo? Find(string name) => ByName.GetValueOrDefault(name);

    /// <summary>Emoji whose name has the query in it, names that start with it first.</summary>
    public static IEnumerable<EmojiInfo> Search(string query)
    {
        query = query.Trim().Trim(':').Replace(' ', '_');
        if (query.Length == 0) return All;
        return All.Select(e => (Emoji: e, Rank: e.Names.Min(n => Rank(n, query)))).Where(x => x.Rank < 3).OrderBy(x => x.Rank).Select(x => x.Emoji);
    }

    private static int Rank(string name, string query) =>
        name.Equals(query, StringComparison.OrdinalIgnoreCase) ? 0
        : name.StartsWith(query, StringComparison.OrdinalIgnoreCase) ? 1
        : name.Contains(query, StringComparison.OrdinalIgnoreCase) ? 2 : 3;

    /// <summary>Splits text into plain stretches and emoji (:names:, real emoji characters and, if asked, faces like :) ).</summary>
    public static List<TextPart> Split(string text, bool faces = true)
    {
        var parts = new List<TextPart>();
        var plain = new StringBuilder();
        for (var i = 0; i < text.Length;)
        {
            var (emoji, length) = At(text, i, faces);
            if (emoji == null)
            {
                plain.Append(text[i++]);
                continue;
            }

            if (plain.Length > 0) parts.Add(new(plain.ToString(), null));
            plain.Clear();
            parts.Add(new(text.Substring(i, length), emoji));
            i += length;
        }

        if (plain.Length > 0) parts.Add(new(plain.ToString(), null));
        return parts;
    }

    /// <summary>Turns real emoji characters into :names:, which the game lets through.</summary>
    public static string ToCodes(string text)
    {
        if (!text.Any(Starts.Contains)) return text;
        var result = new StringBuilder();
        for (var i = 0; i < text.Length;)
        {
            var (emoji, length) = Character(text, i);
            if (emoji == null) result.Append(text[i++]);
            else
            {
                result.Append(length == 1 && Plain.Shows(text[i]) ? text[i..(i + 1)] : emoji.Code);
                i += length;
            }
        }

        return result.ToString();
    }

    private static (EmojiInfo?, int) At(string text, int i, bool faces)
    {
        if (text[i] == ':')
        {
            var end = i + 1;
            while (end < text.Length && (char.IsAsciiLetterOrDigit(text[end]) || text[end] is '_' or '-' or '+')) end++;
            // At least one letter or sign, so "12:30:45" stays a time (":100:" is spelled out as the one exception).
            if (end < text.Length && text[end] == ':' && end > i + 1)
            {
                var name = text[(i + 1)..end];
                if ((name == "100" || !name.All(char.IsAsciiDigit)) && Find(name) is { } named) return (named, end + 1 - i);
            }
        }

        if (faces && (i == 0 || char.IsWhiteSpace(text[i - 1])))
        {
            var end = i;
            while (end < text.Length && end - i < 4 && !char.IsWhiteSpace(text[end])) end++;
            if ((end == text.Length || char.IsWhiteSpace(text[end])) && Faces.TryGetValue(text[i..end], out var face)) return (Find(face), end - i);
        }

        return Character(text, i);
    }

    private static (EmojiInfo?, int) Character(string text, int i)
    {
        if (!Starts.Contains(text[i])) return (null, 0);
        for (var length = Math.Min(LongestText, text.Length - i); length > 0; length--)
            if (ByText.TryGetValue(text.Substring(i, length), out var emoji)) return (emoji, length);
        return (null, 0);
    }

    private static string FromCodes(string codes) => string.Concat(codes.Split('-').Select(c => char.ConvertFromUtf32(Convert.ToInt32(c, 16))));
}
