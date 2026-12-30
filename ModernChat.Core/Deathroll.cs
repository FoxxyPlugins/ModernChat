using System.Text.RegularExpressions;

namespace ModernChat.Core;

/// <summary>
/// In Deathroll everyone rolls with the last number as the new highest one, until someone gets a 1. Behind a roll of someone else
/// stands a button that does that.
/// </summary>
public static partial class Deathroll
{
    /// <summary>The highest number the game takes.</summary>
    private const int Highest = 999;

    // Around a roll in a channel stand signs of the game's font, and in French the space in front of a ! is a special one.
    private const string Gap = @"[\s\p{Co}]*", More = @"(?<more>\s*\[[^\[\]]{1,40}\]\s*)?\z";

    /// <summary>What the game writes in the log for a /random of someone else. Its line for an own one has other words: "You roll".</summary>
    [GeneratedRegex(@"\A(?:Random! (?<who>.+?) rolls an?" + Number + @"(?: \(out of \d+\))?\." +
        @"|(?!Du )(?<who>.+?) würfelt eine" + Number + @"\." +
        @"|(?!Du )(?<who>.+?) hat mit dem \d+-seitigen Würfel eine" + Number + @" gewürfelt!" +
        @"|(?!Vous )(?<who>.+?) jette les dés et obtient" + Number + @"\s?!" +
        @"|Lancer d'un dé \d+\s?! (?!Vous )(?<who>.+?) obtient un" + Number + @"\s?!" +
        @"|(?:\d+面)?ダイス！\s?(?<who>.+?)は、" + Number + "を出した！)" + More)]
    private static partial Regex Random { get; }

    /// <summary>What it writes in a channel for a /dice, as the words of who rolled.</summary>
    [GeneratedRegex(@"\A" + Gap + @"(?:(?:Random!|Würfeln!|Lancer de dé\s?!|ダイス！)" + Gap + @"(?:\(1-\d+\)|MAX\d+\s)?|Lancer d'un dé \d+\s?!)" + Gap + Number + Gap + More)]
    private static partial Regex Dice { get; }

    private const string Number = @"[\s\p{Co}]*(?<number>\d{1,4})";

    /// <summary>What a click on the button sends.</summary>
    /// <param name="Prefix">The command of the channel it goes to.</param>
    /// <param name="Command">The roll itself.</param>
    public readonly record struct Next(string Prefix, string Command);

    /// <summary>The roll that comes after this one. Null when the line is no roll of someone else, or one that nothing can follow.</summary>
    public static Next? After(ChatLine line, PlayerId? me) => Find(line, me)?.Next;

    /// <summary>The words of the line with the button behind them, in place of the one of another plugin, which does nothing here. Null when it gets none.</summary>
    public static IReadOnlyList<Run>? WithButton(ChatLine line, PlayerId? me)
    {
        if (Find(line, me) is not { } found) return null;
        var runs = new List<Run>();
        var left = found.Length;
        foreach (var run in line.Runs)
        {
            if (left <= 0) break;
            runs.Add(run.Text.Length <= left ? run : run with { Text = run.Text[..left] });
            left -= run.Text.Length;
        }

        return [.. runs, new(" "), new($"[Roll\u00A0{GameSigns.Dice}]", LinkKind.Roll, found.Next.Command, 0xE1C500)];
    }

    private static (Next Next, int Length)? Find(ChatLine line, PlayerId? me)
    {
        if (line.Own || line.Group != null || me != null && line.Player == me) return null;
        var log = line.Channel == Channel.Roll;
        // Only where the game has /dice; anyone can write the same words elsewhere.
        if (!log && !Rolls(line.Channel)) return null;
        if ((log ? Random : Dice).Match(line.Text) is not { Success: true } match) return null;
        // In Japanese an own roll has the same words, with one's own name.
        if (log && match.Groups["who"].Value == me?.Name) return null;
        if (int.Parse(match.Groups["number"].Value) is not (>= 2 and <= Highest and var number)) return null;
        var length = match.Groups["more"] is { Success: true } more ? more.Index : line.Text.Length;
        return (log ? new(Outgoing.Prefix(Channel.Say), $"/random {number}") : new(Outgoing.Prefix(line.Channel), $"/dice {number}"), length);
    }

    private static bool Rolls(Channel channel) => channel is Channel.Party or Channel.Alliance or Channel.FreeCompany or Channel.PvpTeam or (>= Channel.Linkshell1 and <= Channel.CrossLinkshell8);
}
