using System.Text;
using System.Text.RegularExpressions;

namespace ModernChat.Core;

/// <summary>Turns what was typed into lines the game accepts: a channel command in front, 500 bytes at most.</summary>
public static partial class Outgoing
{
    public const int LineLimit = 500;

    public static string Prefix(Channel channel) => (channel == Channel.Emote ? "/em" : channel.Info().Command) is { } command
        ? command + " "
        : throw new ArgumentException($"{channel} can't be typed in", nameof(channel));

    public static string Prefix(PlayerId player) => $"/tell {player.Key} ";

    /// <summary>
    /// The lines to send. Long text is cut at spaces and numbered: (1/2), (2/2). Text that starts with a slash is a
    /// game command and goes as it is, unless it is the command of a channel: then what follows is cut the same way.
    /// </summary>
    /// <param name="formatted">Whether messages behind this prefix keep their formatting, or go as plain text. Without it they all keep it.</param>
    /// <param name="mark">Put this <see cref="Mark"/> in direct messages.</param>
    public static List<string> Lines(string prefix, string text, Func<string, bool>? formatted = null, MarkKind? mark = null)
    {
        text = text.Replace('\0', ' ').Trim();
        if (text.Length == 0) return [];
        if (text[0] == '/')
        {
            if (Address(text) is { } address) (prefix, text) = (address, text[address.Length..].Trim());
            else
            {
                if (Roll(prefix, text) is { } roll) return roll.Length > 0 ? [roll] : [];
                text = Phrases.Around(text, t => Emoji.ToCodes(string.Join(' ', t.Split((char[])['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))));
                return Bytes(text) <= LineLimit ? [text] : [];
            }
        }

        // A reaction quotes a message and is only recognized word for word.
        var held = new Phrases.Held(text);
        if (Reactions.Read(text) == null) text = formatted?.Invoke(prefix) == false ? Plain.Text(held.Text) : Emoji.ToCodes(Markdown.Join(held.Text));
        if (!Direct.IsMatch(prefix)) mark = null;
        string Marked(string part) => mark is { } kind ? Mark.Put(held.Release(part), kind) : held.Release(part);
        var limit = LineLimit - (mark == null ? 0 : Mark.Room);
        if (Bytes(prefix) + held.Bytes(text) <= limit) return [prefix + Marked(text)];
        var room = limit - Bytes(prefix) - NumberRoom;
        var parts = new List<string>();
        while (held.Bytes(text) > room)
        {
            // Bold that runs on past the cut is closed here and opened again in the next part.
            var spans = Markdown.Find(text);
            var cut = Cut(text, spans.Count > 0 ? room - MarkRoom : room, held);
            var open = spans.Where(s => s.Open + s.Mark.Length < cut && s.Close >= cut).Select(s => s.Mark).ToList();
            parts.Add(TrimBreaks(text[..cut]) + string.Concat(Enumerable.Reverse(open)));
            text = string.Concat(open) + TrimBreaks(text[cut..]);
        }

        if (text.Length > 0) parts.Add(text);
        return parts.Select((part, i) => prefix + Marked($"{part} ({i + 1}/{parts.Count})")).ToList();
    }

    [GeneratedRegex(@"\A\s*/dice(?:\s+(\d+))?\s*\z", RegexOptions.IgnoreCase)]
    private static partial Regex Dice { get; }

    /// <summary>
    /// "/dice" without a channel rolls in the one the game's own chat is on, which can be another than the tab's, so the tab's is named.
    /// The channels it can't name stay out of the line, see <see cref="RollsIn"/>. Empty where nothing can be rolled, null for any other text.
    /// </summary>
    private static string? Roll(string prefix, string text)
    {
        if (Dice.Match(text) is not { Success: true } dice) return null;
        var limit = dice.Groups[1].Success ? " " + dice.Groups[1].Value : "";
        return Channels.FromCommand(prefix) switch
        {
            Channel.Party or Channel.Alliance or Channel.FreeCompany or Channel.PvpTeam or (>= Channel.Linkshell1 and <= Channel.CrossLinkshell8)
                => $"/dice {Channels.FromCommand(prefix)!.Value.Info().Command![1..]}{limit}",
            _ => Nearby(prefix) != null ? "/dice" + limit : "",
        };
    }

    private static Channel? Nearby(string prefix) => Emote.IsMatch(prefix + "_") ? Channel.Say
        : Channels.FromCommand(prefix) is (Channel.Say or Channel.Yell or Channel.Shout or Channel.NoviceNetwork) and var channel ? channel : null;

    /// <summary>The channel the game's own chat has to be on for a "/dice" that names none, so that the game answers as it does there. Null for any other line.</summary>
    public static Channel? RollsIn(string prefix, string line) => Dice.IsMatch(line) ? Nearby(prefix) : null;

    /// <summary>A "/dice" that names no channel as "/random", with the same highest number.</summary>
    public static string Random(string line) => Dice.Replace(line, m => m.Groups[1].Success ? $"/random {m.Groups[1].Value}" : "/random");

    /// <summary>Whether this is a roll that can't be made where the prefix sends to.</summary>
    public static bool NoDice(string prefix, string text) => Roll(prefix, text) is "";

    [GeneratedRegex(@"\A\s*/(?:em|emote)(?:\s+|\z)", RegexOptions.IgnoreCase)]
    private static partial Regex EmoteCommand { get; }

    [GeneratedRegex(@"(?<!\*)\*(?!\*)")]
    private static partial Regex LoneStar { get; }

    /// <summary>"/em waves" as "*waves*". Null for any other text, and empty when nothing follows the command.</summary>
    public static string? Italics(string text)
    {
        if (EmoteCommand.Match(text) is not { Success: true } command) return null;
        var lines = text[command.Length..].Split('\n').Select(l => LoneStar.Replace(l, "").Trim());
        return string.Join('\n', lines.Select(l => l.Length == 0 ? "" : $"*{l}*")).Trim();
    }

    // " (12/34)", and one of each mark.
    private const int NumberRoom = 8, MarkRoom = 10;

    [GeneratedRegex(@"^/(?:em|emote)\s+(?=\S)", RegexOptions.IgnoreCase)]
    private static partial Regex Emote { get; }

    [GeneratedRegex(@"^/(?:t|tell)\s+\S+\s+[^\s@]+@\S+\s+(?=\S)", RegexOptions.IgnoreCase)]
    private static partial Regex Tell { get; }

    [GeneratedRegex(@"^/(?:r|reply)\s+(?=\S)", RegexOptions.IgnoreCase)]
    private static partial Regex Answer { get; }

    /// <summary>The prefixes of direct messages.</summary>
    [GeneratedRegex(@"^/(?:t|tell|r|reply)\s", RegexOptions.IgnoreCase)]
    private static partial Regex Direct { get; }

    /// <summary>Who a prefix sends to, when it names one person.</summary>
    public static PlayerId? Recipient(string prefix) =>
        prefix.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries) is [var command, var name] && command.ToLowerInvariant() is ("/t" or "/tell") ? PlayerId.Parse(name) : null;

    [GeneratedRegex(@"^(?:\s*/{2,5}(?=\s))?\s*|\s*(?:(?<=\s)/{2,5})?\s*$")]
    private static partial Regex EdgeBreaks { get; }

    /// <summary>The "/p " or "/tell First Last@World " a text begins with, when a message follows it.</summary>
    private static string? Address(string text)
    {
        if (Tell.Match(text) is { Success: true } tell) return tell.Value;
        if (Answer.Match(text) is { Success: true } answer) return answer.Value;
        if (Emote.Match(text) is { Success: true } emote) return emote.Value;
        var space = text.IndexOfAny([' ', '\n']);
        return space > 0 && Channels.FromCommand(text[..space]) != null ? text[..space] + " " : null;
    }

    /// <summary>A line without the command in front.</summary>
    public static string Body(string line) => line[(Address(line)?.Length ?? 0)..];

    private static string TrimBreaks(string text) => EdgeBreaks.Replace(text, "");

    /// <summary>How much of the text fits, up to a space where there is one.</summary>
    private static int Cut(string text, int room, Phrases.Held held)
    {
        var cut = 0;
        for (int i = 0, used = 0; i < text.Length;)
        {
            Rune.DecodeFromUtf16(text.AsSpan(i), out var rune, out var size);
            used += held.Bytes(rune);
            if (used > room) break;
            i += size;
            cut = i;
        }

        var space = text.LastIndexOf(' ', Math.Min(cut, text.Length - 1));
        return space > cut / 2 ? space : cut;
    }

    public static int Bytes(string text) => Encoding.UTF8.GetByteCount(text);
}
