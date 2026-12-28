using System.Text;
using System.Text.RegularExpressions;

namespace ModernChat.Core;

/// <summary>
/// The game's auto-translate phrases inside a text. While it is being written, and in messages that came in, a phrase stands
/// between the two arrows the game draws around it. Nobody can type those, so everything between them is a phrase.
/// </summary>
public static partial class Phrases
{
    public const char Open = '\uE040', Close = '\uE041';

    // Signs nobody uses, one for each phrase of a message while the rest of it is worked on.
    private const int Stand = 0xF0000;

    [GeneratedRegex("\uE040([^\uE040\uE041]*)\uE041")]
    private static partial Regex Pattern { get; }

    public static string Write(string phrase) => $"{Open}{phrase}{Close}";

    /// <summary>Where the phrases are, with their arrows.</summary>
    public static List<(int Start, int End)> Find(string text) =>
        text.Contains(Open) ? Pattern.Matches(text).Select(m => (m.Index, m.Index + m.Length)).ToList() : [];

    // The box puts line breaks in to make it fit, and the game shows a space inside each arrow.
    private static string Name(Match match) => match.Groups[1].Value.Replace("\n", "").Trim();

    /// <summary>A text cut into what was typed and the names of the phrases in between.</summary>
    public static IEnumerable<(string Text, bool Phrase)> Split(string text)
    {
        var at = 0;
        foreach (Match match in Pattern.Matches(text))
        {
            if (match.Index > at) yield return (text[at..match.Index], false);
            yield return (Name(match), true);
            at = match.Index + match.Length;
        }

        if (at < text.Length) yield return (text[at..], false);
    }

    /// <summary>A text with a single sign in place of each phrase, so that nothing changes them or cuts them in two.</summary>
    public sealed class Held
    {
        private readonly List<string> phrases = [];

        public Held(string text) => Text = text.Contains(Open) ? Pattern.Replace(text, m =>
        {
            phrases.Add(Write(Name(m)));
            return char.ConvertFromUtf32(Stand + phrases.Count - 1);
        }) : text;

        public string Text { get; }

        private string? Phrase(Rune rune) => rune.Value - Stand is >= 0 and var i && i < phrases.Count ? phrases[i] : null;

        /// <summary>Puts the phrases back.</summary>
        public string Release(string text) => phrases.Count == 0 ? text : string.Concat(text.EnumerateRunes().Select(r => Phrase(r) ?? r.ToString()));

        /// <summary>The bytes a sign takes up once the phrases are back. What the game sends for a phrase is never longer than its name with the arrows.</summary>
        public int Bytes(Rune rune) => Phrase(rune) is { } phrase ? Outgoing.Bytes(phrase) : rune.Utf8SequenceLength;

        public int Bytes(string text) => phrases.Count == 0 ? Outgoing.Bytes(text) : text.EnumerateRunes().Sum(Bytes);
    }

    /// <summary>Changes a text, but not the phrases in it.</summary>
    public static string Around(string text, Func<string, string> change)
    {
        var held = new Held(text);
        return held.Release(change(held.Text));
    }

    /// <summary>A phrase is one piece: when an edit takes away or puts in something inside it, the rest of it goes too.</summary>
    public static (string Text, int Cursor) Tidy(string before, string text, int cursor)
    {
        if (text == before) return (text, cursor);
        var phrases = Find(before);
        if (phrases.Count == 0) return (text, cursor);
        var most = Math.Min(text.Length, before.Length);
        var same = 0;
        while (same < most && text[same] == before[same]) same++;
        var end = 0;
        while (end < most - same && text[^(end + 1)] == before[^(end + 1)]) end++;
        // What was there from here to there is now something else.
        var (from, to) = (same, before.Length - end);
        var last = text.Length - end;
        foreach (var (start, stop) in Enumerable.Reverse(phrases))
        {
            if (from >= stop || to <= start || from <= start && to >= stop) continue;
            if (stop > to) (text, cursor) = Cut(last, last + stop - to);
            if (start < from) (text, cursor) = Cut(start, from);
        }

        return (text, cursor);

        (string, int) Cut(int a, int b) => (text.Remove(a, b - a), cursor <= a ? cursor : Math.Max(a, cursor - (b - a)));
    }

    /// <summary>Keeps the cursor out of phrases: it goes over them in one step, and to the nearer end from elsewhere.</summary>
    /// <param name="was">Where the cursor was before.</param>
    public static int Step(string text, int cursor, int was)
    {
        foreach (var (start, end) in Find(text))
            if (cursor > start && cursor < end) return was == start ? end : was == end ? start : cursor - start < end - cursor ? start : end;
        return cursor;
    }
}
