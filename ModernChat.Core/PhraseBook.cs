namespace ModernChat.Core;

/// <summary>One of the phrases the game shows to everyone in their own language.</summary>
/// <param name="Category">What the game lists it under.</param>
/// <param name="Group">With <paramref name="Key"/>, what is sent in place of the text.</param>
public sealed record Phrase(string Text, string Category, uint Group, uint Key);

/// <summary>All auto-translate phrases, in the order of the game's own list.</summary>
public sealed class PhraseBook
{
    // How many words back a phrase can begin.
    private const int MostWords = 8;
    private volatile IReadOnlyList<Phrase> phrases = [];
    private volatile Dictionary<string, Phrase> named = [];
    private readonly Dictionary<string, Phrase> picked = new(StringComparer.Ordinal);

    /// <summary>Whether the list is there. It is read in the background.</summary>
    public bool IsReady => phrases.Count > 0;

    public void Learn(IEnumerable<Phrase> list)
    {
        var read = list.Select(p => p with { Text = p.Text.Trim() }).Where(p => p.Text.Length > 0 && !p.Text.Contains('\n')).DistinctBy(p => (p.Text, p.Category)).ToList();
        named = read.DistinctBy(p => p.Text).ToDictionary(p => p.Text);
        phrases = read;
    }

    /// <summary>The phrase with this text. Some are in two categories: then the one picked last.</summary>
    public Phrase? Find(string text) => picked.GetValueOrDefault(text) ?? named.GetValueOrDefault(text);

    public void Pick(Phrase phrase) => picked[phrase.Text] = phrase;

    /// <summary>The phrases that fit what was typed, the best first. Everything there is for nothing typed.</summary>
    public IReadOnlyList<Phrase> Search(string typed)
    {
        typed = typed.TrimStart();
        if (typed.Length == 0) return phrases;
        // A letter or two would be somewhere in nearly all of them.
        var worst = typed.Length < 3 ? 2 : 3;
        return phrases.Select(p => (Phrase: p, Fit: CommandHelp.Fits(p.Text, typed))).Where(p => p.Fit >= 0 && p.Fit <= worst).OrderBy(p => p.Fit).Select(p => p.Phrase).ToList();
    }

    /// <summary>Where the phrase someone is typing begins: as many words back as still are the beginning of one, or else the last word.</summary>
    /// <param name="before">The text up to the cursor.</param>
    public int Start(string before)
    {
        var starts = new List<int>();
        for (var i = before.Length - 1; i >= 0 && before[i] is not ('\n' or Phrases.Open or Phrases.Close) && starts.Count < MostWords; i--)
            if (before[i] != ' ' && (i == 0 || before[i - 1] is ' ' or '\n' or Phrases.Close or '(' or '"')) starts.Add(i);
        foreach (var start in Enumerable.Reverse(starts))
            if (phrases.Any(p => p.Text.StartsWith(before[start..], StringComparison.OrdinalIgnoreCase))) return start;
        return starts.Count > 0 && before[^1] != ' ' ? starts[0] : before.Length;
    }
}
