using System.Text.RegularExpressions;

namespace ModernChat.Core;

/// <summary>Someone named with an @ in a message, such as "@Aria", "@Aria Starling" or "@Aria Starling@Cactuar".</summary>
/// <param name="Text">As it was written.</param>
public sealed record Mention(string Text, string First, string? Last, string? World);

public static partial class Mentions
{
    // Not in the middle of a word, so that a mail address isn't one. The last name needs its capital, or "@Aria are you there" would be about an Aria Are.
    [GeneratedRegex(@"(?<![\w@.])@(?<first>\p{L}[\p{L}'\-]+)(?: (?<last>\p{Lu}[\p{L}'\-]+))?(?:@(?<world>\p{L}+))?")]
    private static partial Regex Pattern { get; }

    /// <summary>Cuts text into what is a mention and what isn't. Whether there is such a person is for <see cref="Who"/> to say.</summary>
    public static IEnumerable<(string Text, Mention? Mention)> Split(string text)
    {
        var at = 0;
        foreach (Match match in Pattern.Matches(text))
        {
            if (match.Index > at) yield return (text[at..match.Index], null);
            string? Part(string name) => match.Groups[name] is { Success: true } group ? group.Value : null;
            yield return (match.Value, new(match.Value, match.Groups["first"].Value, Part("last"), Part("world")));
            at = match.Index + match.Length;
        }

        if (at < text.Length) yield return (text[at..], null);
    }

    /// <summary>Who is meant. The likeliest circle of people that has someone of that name counts; several in it can share a first name.</summary>
    /// <param name="circles">The likeliest first, such as the people in the conversation.</param>
    /// <returns>Whole says that the last name was part of it, and not just the next word of the message.</returns>
    public static (IReadOnlyList<PlayerId> People, bool Whole) Who(Mention mention, params IEnumerable<PlayerId>[] circles)
    {
        var known = circles.Select(c => c.Distinct().Where(p => mention.World == null || Same(p.World, mention.World)).ToList()).ToList();
        if (mention.Last is { } last)
            foreach (var circle in known)
                if (circle.Where(p => Same(p.Name, $"{mention.First} {last}")).ToList() is { Count: > 0 } found) return (found, true);

        foreach (var circle in known)
            if (circle.Where(p => Same(p.FirstName, mention.First)).ToList() is { Count: > 0 } found) return (found, false);

        return ([], false);
    }

    /// <summary>The same name in any case, also as in "@Aria's" and with a dash behind it.</summary>
    private static bool Same(string name, string written)
    {
        bool Is(string text) => name.Equals(text, StringComparison.OrdinalIgnoreCase);
        return Is(written) || Is(written.TrimEnd('\'', '-')) || written.EndsWith("'s", StringComparison.OrdinalIgnoreCase) && Is(written[..^2]);
    }
}
