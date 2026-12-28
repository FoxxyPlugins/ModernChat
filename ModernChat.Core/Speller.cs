using System.Reflection;
using System.Text.RegularExpressions;

namespace ModernChat.Core;

/// <summary>A word that is not in any dictionary, and where it is in the text.</summary>
public readonly record struct Misspelling(int Start, string Word);

/// <summary>
/// Checks spelling, on this computer only. Names, commands and links are left alone, and so are capitals: people write
/// chat in lower case. The word list is loaded in the background; until it is there, nothing is wrong.
/// </summary>
public sealed partial class Speller(ChatSettings settings, Func<IEnumerable<string>> names)
{
    private sealed record Entry(string Word, string Lower, int Rank);

    private sealed record Lists(HashSet<string> Known, List<Entry> Offered);

    private const int Silent = 5;
    private static readonly Lazy<Lists> Dictionary = new(Load);
    private static readonly string[] Endings = ["'s", "'d", "'ll", "'ve", "'re"];
    private volatile HashSet<string> game = [];
    private HashSet<string> people = [];
    private DateTime peopleRead;
    private Task? loading;

    /// <summary>Words of the game itself, such as places and actions. Never wrong, and never offered.</summary>
    public void Learn(IEnumerable<string> texts) => game = Split(texts);

    /// <summary>Whether people write this without meaning an emote.</summary>
    public bool IsOrdinary(string word) => Dictionary.Value.Known.Contains(word) || game.Contains(word) || Drawn().IsMatch(word);

    /// <summary>Waits for the word list.</summary>
    public static void Prepare() => _ = Dictionary.Value;

    /// <summary>What is misspelled in a message.</summary>
    /// <param name="cursor">Where someone is typing: the word that ends there is not finished yet. Otherwise -1.</param>
    public List<Misspelling> Check(string text, int cursor = -1)
    {
        var wrong = new List<Misspelling>();
        if (!settings.SpellCheck) return wrong;
        if (!Dictionary.IsValueCreated)
        {
            loading ??= Task.Run(Prepare);
            return wrong;
        }

        var phrases = Phrases.Find(text);
        foreach (Match match in Tokens().Matches(text))
        {
            var word = match.Groups["word"];
            if (phrases.Any(p => match.Index < p.End && match.Index + match.Length > p.Start)) continue;
            if (!word.Success || word.Index + word.Length == cursor) continue;
            if (!IsRight(word.Value, text, word.Index)) wrong.Add(new(word.Index, word.Value));
        }

        return wrong;
    }

    /// <summary>Whether the list is there. A check before that has to be done again.</summary>
    public bool IsReady => Dictionary.IsValueCreated;

    /// <summary>Adds a word to someone's own dictionary.</summary>
    public void Add(string word)
    {
        word = Plain(word);
        if (!settings.Words.Contains(word, StringComparer.OrdinalIgnoreCase)) settings.Words.Add(word);
    }

    private bool IsRight(string word, string text, int at)
    {
        word = Plain(word);
        if (word.Length < 2 || word.Any(c => char.IsDigit(c))) return true;
        // Other languages: there is no list for them.
        if (word.Any(c => c != '\'' && !char.IsAsciiLetter(c))) return true;
        // Sooo, hmmm and hahaha are written as they are meant.
        if (Drawn().IsMatch(word)) return true;
        // "W-what", "th-the" and "re-read".
        var end = at + word.Length;
        if (word.Length < 4 && (end < text.Length && text[end] == '-' || at > 0 && text[at - 1] == '-')) return true;
        if (Knows(word) || Emoji.Word(word) != null) return true;
        foreach (var ending in Endings)
            if (word.EndsWith(ending, StringComparison.OrdinalIgnoreCase) && Knows(word[..^ending.Length])) return true;
        // Nothin' and goin'.
        return end < text.Length && text[end] is '\'' or '\u2019' && word.EndsWith("in", StringComparison.OrdinalIgnoreCase) && Knows(word + "g");
    }

    private bool Knows(string word) =>
        Dictionary.Value.Known.Contains(word) || game.Contains(word) || settings.Words.Contains(word, StringComparer.OrdinalIgnoreCase) || People().Contains(word);

    private HashSet<string> People()
    {
        if (DateTime.UtcNow - peopleRead < TimeSpan.FromSeconds(5)) return people;
        peopleRead = DateTime.UtcNow;
        return people = Split(names());
    }

    /// <summary>The likeliest words someone meant. Takes a moment, so not for the game's own thread.</summary>
    public static List<string> Suggest(string word, int count = 5)
    {
        word = Plain(word);
        var ending = "";
        if (word.EndsWith("'s", StringComparison.OrdinalIgnoreCase)) (word, ending) = (word[..^2], word[^2..]);
        var typed = word.ToLowerInvariant();
        var lists = Dictionary.Value;
        var most = typed.Length < 5 ? 1.6 : 2.2;
        var found = new List<(string Word, double Cost)>();
        foreach (var entry in lists.Offered)
        {
            if (Math.Abs(entry.Lower.Length - typed.Length) > 2) continue;
            var cost = Distance(typed, entry.Lower, most);
            if (cost <= most) found.Add((entry.Word, cost + entry.Rank * 0.25 + (entry.Lower[0] == typed[0] ? 0 : 0.5)));
        }

        // Alot and infact are two words.
        var common = lists.Offered.Where(e => e.Rank == 0).Select(e => e.Lower).ToHashSet();
        for (var i = 1; i < typed.Length; i++)
            if ((i > 1 || typed[0] is 'a' or 'i') && typed.Length - i > 1 && common.Contains(typed[..i]) && common.Contains(typed[i..]))
                found.Add(($"{typed[..i]} {typed[i..]}", 0.75));

        var capital = char.IsUpper(word[0]);
        var shout = word.Length > 1 && word.All(c => !char.IsLower(c));
        return found.OrderBy(f => f.Cost).ThenBy(f => f.Word.Length)
            .Select(f => (shout ? f.Word.ToUpperInvariant() : capital ? char.ToUpperInvariant(f.Word[0]) + f.Word[1..] : f.Word) + ending)
            .Distinct(StringComparer.OrdinalIgnoreCase).Take(count).ToList();
    }

    /// <summary>How far apart two words are. Slips that are easy to make count for less.</summary>
    private static double Distance(string typed, string word, double most)
    {
        Span<double> before = stackalloc double[word.Length + 1], last = stackalloc double[word.Length + 1], row = stackalloc double[word.Length + 1];
        for (var j = 1; j <= word.Length; j++) last[j] = last[j - 1] + Missing(word, j - 1);
        for (var i = 1; i <= typed.Length; i++)
        {
            row[0] = i;
            var least = row[0];
            for (var j = 1; j <= word.Length; j++)
            {
                var (a, b) = (typed[i - 1], word[j - 1]);
                var cost = last[j - 1] + (a == b ? 0 : IsVowel(a) && IsVowel(b) ? 0.7 : 1);
                cost = Math.Min(cost, last[j] + (i > 1 && typed[i - 2] == a ? 0.6 : 1));
                cost = Math.Min(cost, row[j - 1] + Missing(word, j - 1));
                if (i > 1 && j > 1 && a == word[j - 2] && b == typed[i - 2]) cost = Math.Min(cost, before[j - 2] + 0.6);
                row[j] = cost;
                least = Math.Min(least, cost);
            }

            if (least > most) return double.MaxValue;
            var spare = before;
            before = last;
            last = row;
            row = spare;
        }

        return last[word.Length];
    }

    /// <summary>What it costs to have left out a letter: less for one of a pair, and for an apostrophe.</summary>
    private static double Missing(string word, int at) => word[at] == '\'' ? 0.3 : at > 0 && word[at - 1] == word[at] ? 0.6 : 1;

    private static bool IsVowel(char c) => c is 'a' or 'e' or 'i' or 'o' or 'u' or 'y';

    private static string Plain(string word) => word.Replace('\u2019', '\'');

    private static HashSet<string> Split(IEnumerable<string> texts)
    {
        var words = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var text in texts)
            foreach (Match match in Words().Matches(text))
                words.Add(Plain(match.Value));
        return words;
    }

    private static Lists Load()
    {
        var known = new HashSet<string>(200_000, StringComparer.OrdinalIgnoreCase);
        var offered = new List<Entry>(200_000);
        var rank = 0;
        foreach (var line in Lines("ModernChat.words.txt"))
        {
            if (line.Length == 0) rank++;
            else if (known.Add(line) && rank < Silent) offered.Add(new(line, line.ToLowerInvariant(), rank));
        }

        foreach (var line in Lines("ModernChat.chat.txt"))
            if (!line.StartsWith('#')) known.UnionWith(line.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return new(known, offered);
    }

    private static IEnumerable<string> Lines(string name)
    {
        using var reader = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream(name)!);
        while (reader.ReadLine() is { } line) yield return line;
    }

    /// <summary>Commands, `code`, &lt;t&gt;, :emoji: and links first, so that no words are looked for in them.</summary>
    [GeneratedRegex(@"\A\s*/\S+|`[^`\n]*`|<[^<>\s]{1,20}>|:[a-zA-Z0-9_+-]{2,}:|(?<!\S)\S*(?:://|www\.|@|\w[._\\/]\w)\S*|(?<word>[\p{L}\p{M}\d]+(?:['’][\p{L}\p{M}\d]+)*)")]
    private static partial Regex Tokens();

    [GeneratedRegex(@"[\p{L}\p{M}]+(?:['’][\p{L}\p{M}]+)*")]
    private static partial Regex Words();

    [GeneratedRegex(@"(.)\1\1|^[bmw]*[aeo]?(?:h+[aeiou]+){2,}h*$", RegexOptions.IgnoreCase)]
    private static partial Regex Drawn();
}
