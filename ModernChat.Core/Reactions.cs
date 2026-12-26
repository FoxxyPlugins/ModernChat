using System.Text;
using System.Text.RegularExpressions;

namespace ModernChat.Core;

/// <param name="Emoji">The emoji's name, without colons.</param>
public sealed record Reaction(string Emoji, string Quote, bool Removed);

/// <summary>
/// Reactions travel as ordinary chat, like: Reacted ♥ to "see you at 8". Someone without ModernChat can
/// read that; ModernChat hides the line and puts the emoji under the message it quotes.
/// </summary>
public static partial class Reactions
{
    private const int QuoteLength = 40;

    [GeneratedRegex("""^(Reacted|Removed) (\S+) (?:to|from) "(.*)"$""")]
    private static partial Regex Pattern { get; }

    /// <summary>The same for everyone: in a shared channel, some have ModernChat and others don't.</summary>
    public static string Write(string emoji, string text, bool remove)
    {
        var shown = Emoji.Find(emoji) is { } known ? Plain.Exact(known) : $":{emoji}:";
        return remove ? $"Removed {shown} from \"{Quote(text)}\"" : $"Reacted {shown} to \"{Quote(text)}\"";
    }

    public static Reaction? Read(string text)
    {
        var match = Pattern.Match(text.Trim());
        if (!match.Success) return null;
        // Before 0.6 they were sent as :names:, and those are still in the saved messages.
        var shown = match.Groups[2].Value;
        if ((shown is [':', _, .., ':'] ? Emoji.Find(shown[1..^1]) : Plain.Read(shown)) is not { } emoji) return null;
        return new(emoji.Name, match.Groups[3].Value, match.Groups[1].Value == "Removed");
    }

    /// <summary>
    /// The start of a message as a reaction quotes it. Both sides work it out from their own copy, so anything
    /// the game could change on the way is left out: its private symbols, and the angle brackets of placeholders like &lt;t&gt;.
    /// </summary>
    public static string Quote(string text) => Cut(Plain.Text(Markdown.Split(text)));

    private static string Cut(string text)
    {
        var clean = new StringBuilder();
        foreach (var c in text)
        {
            if (c is '<' or '>' || char.IsControl(c) || char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.PrivateUse) continue;
            var next = c == '"' ? '\'' : char.IsWhiteSpace(c) ? ' ' : c;
            if (next == ' ' && (clean.Length == 0 || clean[^1] == ' ')) continue;
            clean.Append(next);
        }

        var quote = clean.ToString().TrimEnd();
        if (quote.Length <= QuoteLength) return quote;
        var cut = char.IsHighSurrogate(quote[QuoteLength - 1]) ? QuoteLength - 1 : QuoteLength;
        return quote[..cut].TrimEnd() + "...";
    }

    /// <summary>Puts a reaction on the newest line it quotes. False when no line fits.</summary>
    public static bool Apply(IReadOnlyList<ChatLine> lines, ChatLine from, Reaction reaction)
    {
        if (from.Player is not { } who) return false;
        for (var i = lines.Count - 1; i >= 0; i--)
        {
            var line = lines[i];
            if (line.Channel != from.Channel || line.Group != from.Group || line.Group == null && line.With != from.With || line.Player == null
                || Quote(line.Text) != reaction.Quote && Cut(Emoji.ToCodes(line.Text)) != reaction.Quote) continue;
            var people = line.Reactions.GetValueOrDefault(reaction.Emoji);
            if (reaction.Removed)
            {
                if (people == null || !people.Remove(who)) continue;
                if (people.Count == 0) line.Reactions.Remove(reaction.Emoji);
            }
            else
            {
                if (people == null) line.Reactions[reaction.Emoji] = people = [];
                if (!people.Contains(who)) people.Add(who);
            }

            line.Revision++;
            return true;
        }

        return false;
    }
}
