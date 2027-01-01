using System.Text.RegularExpressions;

namespace ModernChat.Core;

/// <summary>
/// How versions before 0.70.25 showed in a direct message that they are ModernChat: one gap between two words is a little
/// different. It is only read and taken out any more, never sent: other plugins that wait for "good morning" missed it with two
/// spaces. The server says who has ModernChat, see <see cref="Presence"/>.
/// </summary>
public static partial class Mark
{
    /// <summary>The gap that can carry a mark. Not after a sentence, where many people type two spaces, not at a line break's slashes, and not inside an auto-translate phrase.</summary>
    [GeneratedRegex(@"(?<=[^\s/.!?])(?:  |[ \u3000\u00A0])(?=[^\s/])(?![^\uE040\uE041]*\uE041)")]
    private static partial Regex Gap { get; }

    /// <summary>Whether a message has the mark. Null when it has no place for one, which says nothing about its writer.</summary>
    public static bool? Has(string text) => Gap.Match(text) is { Success: true } gap ? gap.Value != " " : null;

    /// <summary>The same as <see cref="Has"/>, and makes the gap an ordinary one again.</summary>
    public static bool? Take(List<Run> runs)
    {
        var gap = Gap.Match(string.Concat(runs.Select(r => r.Text)));
        if (!gap.Success) return null;
        if (gap.Value == " ") return false;
        var start = 0;
        for (var i = 0; i < runs.Count; start += runs[i++].Text.Length)
        {
            var at = gap.Index - start;
            if (at >= runs[i].Text.Length) continue;
            // Names of items can have any spaces in them.
            if (runs[i].Link != LinkKind.None || at + gap.Length > runs[i].Text.Length) return false;
            runs[i] = runs[i] with { Text = string.Concat(runs[i].Text.AsSpan(0, at), " ", runs[i].Text.AsSpan(at + gap.Length)) };
            return true;
        }

        return false;
    }
}
