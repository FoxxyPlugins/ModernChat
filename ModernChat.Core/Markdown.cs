using System.Text;
using System.Text.RegularExpressions;

namespace ModernChat.Core;

[Flags]
public enum TextStyle { None = 0, Bold = 1, Italic = 2, Underline = 4, Strike = 8, Code = 16 }

/// <param name="Link">Set when the text is a link from the game or a web address.</param>
public sealed record StyledText(string Text, TextStyle Style, Run? Link = null, uint? Color = null);

/// <summary>
/// Formatting inside messages. A chat line in the game is one line of plain text, so both parts travel as
/// characters anyone can read: Markdown as it was typed, and a line break as " // " (a blank line as " /// ").
/// </summary>
public static partial class Markdown
{
    /// <summary>A pair of marks: where the opening and the closing one start.</summary>
    public readonly record struct Span(int Open, int Close, string Mark, TextStyle Style);

    /// <summary>Stands for a link while looking for marks: whatever its name has in it, it counts as one letter.</summary>
    private const char Link = '\uFFFC';

    // Longest first, or "**" would be read as two "*".
    private static readonly (string Mark, TextStyle Style)[] Marks =
    [
        ("***", TextStyle.Bold | TextStyle.Italic), ("**", TextStyle.Bold), ("__", TextStyle.Underline), ("~~", TextStyle.Strike),
        ("`", TextStyle.Code), ("*", TextStyle.Italic), ("_", TextStyle.Italic),
    ];

    [GeneratedRegex(@"(?<=\S) (/{2,5}) (?=\S)")]
    private static partial Regex Break { get; }

    /// <summary>Puts text of several lines on one.</summary>
    public static string Join(string text)
    {
        var joined = new StringBuilder();
        var breaks = 0;
        foreach (var line in text.ReplaceLineEndings("\n").Split('\n').Select(l => l.Trim()))
        {
            if (line.Length > 0)
            {
                if (joined.Length > 0) joined.Append(' ').Append('/', Math.Min(breaks, 4) + 1).Append(' ');
                joined.Append(line);
                breaks = 0;
            }

            breaks++;
        }

        return joined.ToString();
    }

    /// <summary>Gives a message its line breaks back.</summary>
    public static string Split(string text) => Break.Replace(text, m => new string('\n', m.Groups[1].Length - 1));

    /// <summary>The words alone, on one line, for places that can't show formatting.</summary>
    public static string Plain(ChatLine line) => line.IsWritten
        ? string.Concat(Parse(line.Runs, true).Select(p => p.Text)).ReplaceLineEndings(" ")
        : line.Text;

    /// <summary>The message in pieces of one style each, without the marks.</summary>
    public static List<StyledText> Parse(IReadOnlyList<Run> runs, bool styled)
    {
        var flat = string.Concat(runs.Select(r => r.Link == LinkKind.None ? r.Text : Link.ToString()));
        var colors = new uint?[flat.Length];
        var start = 0;
        foreach (var run in runs)
        {
            var length = run.Link == LinkKind.None ? run.Text.Length : 1;
            Array.Fill(colors, run.Color, start, length);
            start += length;
        }

        var styles = new TextStyle[flat.Length];
        var skip = new bool[flat.Length];
        if (styled)
            foreach (var span in Find(flat))
            {
                for (var i = span.Open; i < span.Close + span.Mark.Length; i++)
                    if (i < span.Open + span.Mark.Length || i >= span.Close) skip[i] = true;
                    else styles[i] |= span.Style;
            }

        var breaks = Break.Matches(flat).ToDictionary(m => m.Index);
        var pieces = new List<StyledText>();
        var text = new StringBuilder();
        var style = TextStyle.None;
        uint? color = null;
        void Flush()
        {
            if (text.Length > 0) pieces.Add(new(text.ToString(), style, null, color));
            text.Clear();
        }

        var links = new Queue<Run>(runs.Where(r => r.Link != LinkKind.None));
        for (var i = 0; i < flat.Length; i++)
        {
            if (breaks.TryGetValue(i, out var found))
            {
                text.Append('\n', found.Groups[1].Length - 1);
                i += found.Length - 1;
                continue;
            }

            if (skip[i]) continue;
            if (styles[i] != style || colors[i] != color) Flush();
            (style, color) = (styles[i], colors[i]);
            // A real one of these in somebody's text has no link waiting and is shown as it is.
            if (flat[i] == Link && links.TryDequeue(out var link))
            {
                Flush();
                pieces.Add(new(link.Text, style, link, color));
            }
            else text.Append(flat[i]);
        }

        Flush();
        return pieces;
    }

    /// <summary>All pairs of marks, outer ones before those inside them.</summary>
    public static List<Span> Find(string text)
    {
        var spans = new List<Span>();
        Find(text, 0, text.Length, spans);
        return spans;
    }

    private static void Find(string text, int from, int to, List<Span> spans)
    {
        for (var i = from; i < to; i++)
        {
            if (text[i] is not ('*' or '_' or '~' or '`')) continue;
            var found = false;
            foreach (var (mark, style) in Marks)
            {
                if (!Is(text, i, to, mark) || Closing(text, i, from, to, mark) is not { } close) continue;
                spans.Add(new(i, close, mark, style));
                if (style != TextStyle.Code) Find(text, i + mark.Length, close, spans);
                i = close + mark.Length - 1;
                found = true;
                break;
            }

            // Marks that belong together are given up together: the rest of "***" is not a "**".
            if (!found)
                while (i + 1 < to && text[i + 1] == text[i]) i++;
        }
    }

    private static bool Is(string text, int at, int to, string mark) => at + mark.Length <= to && string.CompareOrdinal(text, at, mark, 0, mark.Length) == 0;

    /// <summary>
    /// Where the closing mark is. Marks only count at the edge of words and around something with letters in it,
    /// so that "5 * 3 * 2", some_file_name, :raised_hand: and (*^_^*) stay as they are.
    /// </summary>
    private static int? Closing(string text, int open, int from, int to, string mark)
    {
        var first = open + mark.Length;
        if (open > from && char.IsLetterOrDigit(text[open - 1]) || first >= to || text[first] == ' ') return null;
        var letters = false;
        for (var i = first; i < to; i++)
        {
            // *a **b** c*: the inner pair is stepped over, up to its own last mark in "***".
            if (mark is "*" or "_" && i > first && text[i - 1] == ' ' && Is(text, i, to, mark + mark) && Closing(text, i, first, to, mark + mark) is { } inner)
            {
                while (text[inner - 1] == mark[0]) inner--;
                i = inner + 1;
                letters = true;
                continue;
            }

            if (letters && text[i - 1] != ' ' && Is(text, i, to, mark))
            {
                var end = i + mark.Length;
                // In a longer row of the same mark the last ones close: **a *b*** ends with "*" and then "**".
                while (end < to && text[end] == mark[0]) end++;
                if (end == to || !char.IsLetterOrDigit(text[end])) return end - mark.Length;
                i = end - 1;
                continue;
            }

            letters |= char.IsLetterOrDigit(text[i]) || char.IsSurrogate(text[i]) || text[i] == Link;
        }

        return null;
    }
}
