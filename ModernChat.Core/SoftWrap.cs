using System.Text;

namespace ModernChat.Core;

/// <summary>
/// Wraps the text in an input box, which ImGui's own boxes can't. Line breaks are put in to make it fit and taken out
/// again before anyone else sees the text. Which breaks those are is remembered by position, and followed through edits.
/// </summary>
public sealed class SoftWrap
{
    private string shown = "";
    private List<int> soft = [];
    private (float Width, float Size) fitted;

    /// <summary>For text that comes from elsewhere: all its line breaks are real.</summary>
    public void Reset() => (shown, soft, fitted) = ("", [], default);

    /// <summary>The text without the breaks that were only put in to fit.</summary>
    public string Plain(string text)
    {
        Follow(text);
        return soft.Count == 0 ? text : string.Concat(text.Where((_, i) => !soft.Contains(i)));
    }

    /// <summary>Where a place in the box is in the text without those breaks.</summary>
    public int PlainAt(string text, int at)
    {
        Follow(text);
        return at - soft.Count(p => p < at);
    }

    /// <summary>Wraps again after an edit or a new size. The cursor keeps its place in the words.</summary>
    /// <param name="size">The text size, only to notice when it changes.</param>
    public (string Text, int Cursor) Fit(string text, int cursor, float width, float size, Func<char, float> measure)
    {
        if (text == shown && fitted == (width, size)) return (text, cursor);
        fitted = (width, size);

        // Backspace at the start of a wrapped line takes out the break, but means the space in front of it.
        var gone = text.Length == shown.Length - 1 ? soft.FirstOrDefault(p => p == cursor && p > 0 && shown.Remove(p, 1) == text, -1) : -1;
        if (gone > 0)
        {
            Follow(text);
            text = text.Remove(gone - 1, 1);
            cursor--;
        }

        Follow(text);
        var at = cursor - soft.Count(p => p < cursor);
        var plain = Plain(text);
        var result = new StringBuilder(plain.Length + 8);
        soft = [];
        var used = 0f;
        var space = -1;
        var place = at;
        for (var i = 0; i < plain.Length; i++)
        {
            var c = plain[i];
            result.Append(c);
            if (c == '\n')
            {
                (used, space) = (0, -1);
                continue;
            }

            used += measure(c);
            // A space may stick out: it is not seen.
            if (c == ' ') space = i + 1;
            else if (used > width && space > 0)
            {
                var position = space + soft.Count;
                result.Insert(position, '\n');
                soft.Add(position);
                if (at >= space) place++;
                used = 0;
                for (var j = space; j <= i; j++) used += measure(plain[j]);
                space = -1;
            }
        }

        shown = result.ToString();
        return (shown, place);
    }

    /// <summary>Moves the remembered breaks along with an edit, which changes one stretch of the text.</summary>
    private void Follow(string text)
    {
        if (text == shown) return;
        var same = 0;
        var most = Math.Min(text.Length, shown.Length);
        while (same < most && text[same] == shown[same]) same++;
        var end = 0;
        while (end < most - same && text[^(end + 1)] == shown[^(end + 1)]) end++;
        soft = soft.Where(p => p < same || p >= shown.Length - end).Select(p => p < same ? p : p + text.Length - shown.Length).ToList();
        shown = text;
        fitted = default;
    }
}
