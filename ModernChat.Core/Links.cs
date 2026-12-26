using System.Text.RegularExpressions;

namespace ModernChat.Core;

public static partial class Links
{
    [GeneratedRegex("""https?://[^\s<>"]+""", RegexOptions.IgnoreCase)]
    private static partial Regex Url { get; }

    /// <summary>Marks web addresses in plain text as links. Closing punctuation stays outside.</summary>
    public static IEnumerable<Run> Find(string text, uint? color = null)
    {
        var at = 0;
        foreach (Match match in Url.Matches(text))
        {
            var url = match.Value.TrimEnd('.', ',', '!', '?', ')', ']', ';', ':', '\'');
            if (!Uri.TryCreate(url, UriKind.Absolute, out _)) continue;
            if (match.Index > at) yield return new(text[at..match.Index], Color: color);
            yield return new(url, LinkKind.Url, url, color);
            at = match.Index + url.Length;
        }

        if (at < text.Length) yield return new(text[at..], Color: color);
    }
}
