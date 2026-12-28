using System.Numerics;
using ModernChat.Core;

namespace ModernChat.Ui;

/// <summary>
/// The game's auto-translate phrases that fit what is being typed. Tab opens the list, as in the game's own chat, and typing on
/// narrows it. Tab, Enter or a click puts the marked phrase in the line.
/// </summary>
public sealed class PhrasePopup(IChatHost host)
{
    private readonly PickList list = new("##ModernChatPhrases");
    private IReadOnlyList<Phrase> found = [];
    private string before = "", typed = "";

    public bool Open => list.Found != null;
    public bool HasItems => list.Chosen != null;
    public bool Pressed => list.Pressed;
    public bool Keys() => list.Keys();
    public void Close() => list.Show(null, true);

    /// <param name="text">The line, without the breaks that only make it fit, and the cursor in it.</param>
    public void Start(string text, int cursor)
    {
        if (!host.Settings.SuggestPhrases) return;
        var start = host.Phrases.Start(text[..cursor]);
        before = text[..start];
        Search(text[start..cursor]);
    }

    /// <summary>Call while someone is typing. It closes when they go on somewhere else, or with something that is no phrase.</summary>
    public void Update(string text, int cursor)
    {
        if (!Open) return;
        if (cursor < before.Length || !text.StartsWith(before, StringComparison.Ordinal))
        {
            Close();
            return;
        }

        var now = text[before.Length..cursor];
        if (now == typed) return;
        if (now.Contains('\n') || now.Contains(Phrases.Open) || !HasItems && now.StartsWith(typed, StringComparison.Ordinal)) Close();
        else Search(now);
    }

    private void Search(string what)
    {
        typed = what;
        found = host.Phrases.Search(what);
        var all = what.Trim().Length == 0;
        list.Show(new(found.Select(p => all ? new Suggestion("", p.Text, "", Heading: p.Category) : new Suggestion("", p.Text, "", p.Category)).ToList(),
            host.Phrases.IsReady ? "No auto-translate phrase like that" : "The auto-translate phrases are still loading"), true);
    }

    /// <summary>The line with the marked phrase in place of what was typed, and the cursor behind it.</summary>
    /// <param name="item">Another one than the marked one.</param>
    public (string Text, int Cursor)? Fill(string text, int? item = null)
    {
        if ((item ?? list.Chosen) is not { } chosen) return null;
        var phrase = found[chosen];
        host.Phrases.Pick(phrase);
        var rest = text[Math.Min(before.Length + typed.Length, text.Length)..];
        var start = before + Phrases.Write(phrase.Text) + " ";
        if (rest.StartsWith(' ')) rest = rest[1..];
        Close();
        return (start + rest, start.Length);
    }

    /// <param name="min">The box it belongs to.</param>
    /// <returns>The number of the one that was clicked.</returns>
    public int? Draw(Vector2 min, Vector2 max) => list.Draw(min, max);
}
