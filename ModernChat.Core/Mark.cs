using System.Text.RegularExpressions;

namespace ModernChat.Core;

/// <summary>What the gap after the first words of a marked message looks like.</summary>
public enum MarkKind { DoubleSpace, WideSpace, HardSpace }

/// <summary>
/// How ModernChat users recognize each other without a server: in their direct messages, one gap between two words
/// is a little different. It is in the middle because the game takes spaces off the end.
/// </summary>
public static partial class Mark
{
    /// <summary>The most bytes a mark adds.</summary>
    public const int Room = 2;

    /// <summary>The gap that can carry a mark. Not after a sentence, where many people type two spaces, not at a line break's slashes, and not inside an auto-translate phrase.</summary>
    [GeneratedRegex(@"(?<=[^\s/.!?])(?:  |[ \u3000\u00A0])(?=[^\s/])(?![^\uE040\uE041]*\uE041)")]
    private static partial Regex Gap { get; }

    public static string Text(MarkKind kind) => kind switch { MarkKind.WideSpace => "\u3000", MarkKind.HardSpace => "\u00A0", _ => "  " };

    /// <summary>Marks a message. One without a fitting gap, such as a single word, stays as it is.</summary>
    public static string Put(string text, MarkKind kind) => Gap.Replace(text, Text(kind), 1);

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
