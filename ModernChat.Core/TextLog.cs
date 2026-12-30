using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace ModernChat.Core;

/// <summary>
/// How a message is written in a text file, one line each, to be read by people and by ModernChat:
/// <code>
/// [2026-12-25 20:26:13] Aria Starling@Cactuar: see you at 8
/// [2026-12-25 20:26:20] * Nell Ashdown@Gilgamesh waves
/// [2026-12-25 20:26:31] &lt;Merchant&gt; welcome!
/// [2026-12-25 20:26:40] -- You obtain a [Potion](item:4551).
/// [2026-12-25 20:26:52] -- &lt;#F2A0C8>[Some plugin]&lt;/#> done
/// [2026-12-25 20:27:03] -- {ToYou Healing} You recover 411 HP.
/// </code>
/// </summary>
public static partial class TextLog
{
    private const string Clock = "yyyy-MM-dd HH:mm:ss";

    [GeneratedRegex(@"^\[(?<time>[\d\- :]{19})\] (?:\* (?<doer>\S+ [^\s@]+@\p{L}+) |(?<player>[^\s:@]+ [^\s:@]+@\p{L}+): |<(?<speaker>[^>]*)> |-- )(?<text>.*)$")]
    private static partial Regex Line { get; }

    [GeneratedRegex(@"\[(?<name>[^\[\]]*)\]\((?<kind>item|map|help|quest|achievement|status|listing|partyfinder):(?<data>[\d,\-]*)\)")]
    private static partial Regex GameLink { get; }

    [GeneratedRegex("<#(?<color>[0-9A-F]{6})>(?<text>.*?)</#>")]
    private static partial Regex Colored { get; }

    /// <summary>In front of a line of the battle log, for a tab's filter.</summary>
    [GeneratedRegex(@"^\{(?<who>[A-Za-z]+) (?<what>[A-Za-z]+)\} ")]
    private static partial Regex Fight { get; }

    public static string Write(ChatLine line)
    {
        var text = new StringBuilder();
        foreach (var run in line.Runs)
        {
            var written = run.Link switch
            {
                LinkKind.None or LinkKind.Url => run.Text,
                _ => $"[{run.Text}]({run.Link.ToString().ToLowerInvariant()}:{run.Data})",
            };
            text.Append(run.Color is { } color ? $"<#{color:X6}>{written}</#>" : written);
        }

        // The game's own lines start with their text, whoever they are about.
        var said = line.IsWritten || line.Channel is Channel.Npc or Channel.GameMaster;
        var who = !said ? "-- "
            : line.Player is { } player && PlayerId.Parse(player.Key) == player ? line.Action ? $"* {player.Key} " : $"{player.Key}: "
            : (line.Player?.Name ?? line.Speaker) is { Length: > 0 } speaker ? $"<{speaker.Replace('>', ' ')}> "
            : "-- ";
        if (line.Battle is { } battle) who += $"{{{battle.Who} {battle.What}}} ";
        return $"[{line.Time.LocalDateTime.ToString(Clock, CultureInfo.InvariantCulture)}] {who}{text.ToString().ReplaceLineEndings(" ")}";
    }

    /// <summary>Null for anything that isn't a message, such as a line cut short by a crash or a note someone added.</summary>
    public static ChatLine? Read(string written, Channel channel, PlayerId me, PlayerId? with = null)
    {
        var match = Line.Match(written);
        if (!match.Success || !DateTime.TryParseExact(match.Groups["time"].Value, Clock, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var time)) return null;
        var action = match.Groups["doer"].Success;
        var player = PlayerId.Parse(action ? match.Groups["doer"].Value : match.Groups["player"].Value);
        var text = match.Groups["text"].Value;
        BattleKind? battle = null;
        if (channel == Channel.Battle && Fight.Match(text) is { Success: true } fight && Enum.TryParse(fight.Groups["who"].Value, out BattleWho who) && Enum.TryParse(fight.Groups["what"].Value, out BattleWhat what))
        {
            battle = new(who, what);
            text = text[fight.Length..];
        }

        return new ChatLine
        {
            Time = time,
            Channel = channel,
            Player = player,
            With = with,
            Speaker = match.Groups["speaker"].Value,
            Own = player == me || player == null && channel.IsOwnWithoutLink(action, match.Groups["speaker"].Value),
            Action = action,
            Runs = Runs(text),
            Battle = battle,
        };
    }

    private static List<Run> Runs(string text)
    {
        var runs = new List<Run>();
        var at = 0;
        foreach (Match match in Colored.Matches(text))
        {
            runs.AddRange(Linked(text[at..match.Index], null));
            runs.AddRange(Linked(match.Groups["text"].Value, uint.Parse(match.Groups["color"].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture)));
            at = match.Index + match.Length;
        }

        runs.AddRange(Linked(text[at..], null));
        return runs;
    }

    private static List<Run> Linked(string text, uint? color)
    {
        var runs = new List<Run>();
        var at = 0;
        foreach (Match match in GameLink.Matches(text))
        {
            runs.AddRange(Links.Find(text[at..match.Index], color));
            runs.Add(new(match.Groups["name"].Value, Enum.Parse<LinkKind>(match.Groups["kind"].Value, true), match.Groups["data"].Value, color));
            at = match.Index + match.Length;
        }

        runs.AddRange(Links.Find(text[at..], color));
        return runs;
    }

    /// <summary>Replaces a file whole, so that a crash halfway leaves the old one.</summary>
    public static void Save(string file, IEnumerable<string> lines)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllLines(file + ".tmp", lines, Encoding.UTF8);
        File.Move(file + ".tmp", file, true);
    }
}
