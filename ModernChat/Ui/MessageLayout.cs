using System.Numerics;
using ModernChat.Core;

namespace ModernChat.Ui;

/// <summary>One word, emoji or link, placed relative to the top left of the message text.</summary>
public readonly record struct Atom(Vector2 At, float Width, string Text, EmojiInfo? Emoji, Run? Link, TextStyle Style = TextStyle.None, uint? Color = null, Mention? Mention = null);

/// <summary>Breaks a message into words and emoji, wrapped to a width.</summary>
public sealed class MessageLayout
{
    public List<Atom> Atoms { get; } = [];
    public float Height { get; }
    public float EmojiSize { get; }
    public float LineHeight { get; }

    /// <summary>Where the last line ends.</summary>
    public float End { get; }

    /// <param name="firstIndent">Room left on the first line, for a name in front.</param>
    /// <param name="words">What to show in place of the line's own words.</param>
    public MessageLayout(ChatLine line, float width, float firstIndent, float fontSize, bool faces, bool bigEmoji, bool markdown, IReadOnlyList<Run>? words = null)
    {
        var runs = words ?? line.Runs;
        // Formatting and faces like :) are only read in what people write, not in the game's own lines.
        var talk = line.IsWritten;
        var pieces = talk ? Markdown.Parse(runs, markdown) : runs.Select(r => new StyledText(r.Text, TextStyle.None, r.Link == LinkKind.None ? null : r, r.Color)).ToList();
        var parts = pieces.SelectMany(piece => piece.Link == null && !piece.Style.HasFlag(TextStyle.Code)
            ? Emoji.Split(piece.Text, faces && talk).SelectMany(p => p.Emoji != null || !talk
                ? [(p.Text, p.Emoji, piece.Link, piece.Style, piece.Color, (Mention?)null)]
                : Mentions.Split(p.Text).Select(m => (m.Text, p.Emoji, piece.Link, piece.Style, piece.Color, m.Mention)))
            : [(piece.Text, null, piece.Link, piece.Style, piece.Color, null)])
            .SelectMany(p => p is { Emoji: null, Link: null or { Link: LinkKind.Roll } } ? GameSigns.Split(p.Text).Select(s => (s.Text, Emoji: s.Sign, p.Link, p.Style, p.Color, p.Mention)) : [p]).ToList();
        var count = parts.Count(p => p.Emoji is { Source: not EmojiSource.Sign });
        var big = bigEmoji && count is > 0 and <= 6 && parts.All(p => p.Emoji != null || string.IsNullOrWhiteSpace(p.Text));

        EmojiSize = MathF.Round(big ? fontSize * 1.6f : fontSize * 1.1f);
        LineHeight = MathF.Round(big ? EmojiSize + 1 : fontSize * 1.2f);
        var x = firstIndent;
        var y = 0f;

        void Break()
        {
            x = 0;
            y += LineHeight;
        }

        void Word(string word, Run? link, TextStyle style, uint? color, Mention? mention, float with = 0)
        {
            var size = Theme.TextWidth(word, fontSize);
            if (x + size + (size + with < width ? with : 0) > width && x > 0) Break();
            while (size > width && word.Length > 1)
            {
                // Longer than a whole line, like a web address: cut where it runs out of room.
                var cut = word.Length;
                while (cut > 1 && Theme.TextWidth(word[..cut], fontSize) > width) cut = Math.Max(1, Math.Min(cut - 1, (int)(cut * width / Theme.TextWidth(word[..cut], fontSize)) + 1));
                Atoms.Add(new(new(x, y), Theme.TextWidth(word[..cut], fontSize), word[..cut], null, link, style, color, mention));
                word = word[cut..];
                size = Theme.TextWidth(word, fontSize);
                Break();
            }

            Atoms.Add(new(new(x, y), size, word, null, link, style, color, mention));
            x += size + (style.HasFlag(TextStyle.Bold) ? 1 : 0);
        }

        // What stands right behind one of the game's signs stays on its line, like the number behind the dice.
        float Behind(int at)
        {
            var wide = 0f;
            for (; at < parts.Count; at++)
            {
                if (parts[at].Emoji is { } next)
                {
                    if (next.Source != EmojiSource.Sign) break;
                    wide += MathF.Round(EmojiSize * next.Shape) + 1;
                    continue;
                }

                var end = parts[at].Text.IndexOfAny([' ', '\n']);
                wide += Theme.TextWidth(end < 0 ? parts[at].Text : parts[at].Text[..end], fontSize);
                if (end >= 0) break;
            }

            return wide;
        }

        for (var part = 0; part < parts.Count; part++)
        {
            var (text, emoji, link, style, color, mention) = parts[part];
            if (emoji != null)
            {
                var wide = MathF.Round(EmojiSize * emoji.Shape);
                var with = emoji.Source == EmojiSource.Sign && text[0] != Phrases.Close ? Behind(part + 1) : 0;
                if (x + wide + (wide + with < width ? with : 0) > width && x > 0) Break();
                Atoms.Add(new(new(x, y), wide, text, emoji, link));
                x += wide + 1;
                continue;
            }

            for (var i = 0; i < text.Length;)
            {
                var end = i;
                if (text[i] == '\n')
                {
                    Break();
                    i++;
                    continue;
                }

                var space = text[i] == ' ';
                while (end < text.Length && text[end] != '\n' && text[end] == ' ' == space) end++;
                if (space)
                {
                    // Where a line or box runs through the words, the space between them has it too.
                    var gap = Theme.TextWidth(text[i..end], fontSize);
                    if ((link != null || mention != null || (style & (TextStyle.Underline | TextStyle.Strike | TextStyle.Code)) != 0) && x > 0) Atoms.Add(new(new(x, y), gap, text[i..end], null, link, style, color, mention));
                    if (x > 0) x += gap;
                }
                else Word(text[i..end], link, style, color, mention, link?.Link == LinkKind.Roll && end == text.Length ? Behind(part + 1) : 0);

                i = end;
            }
        }

        Height = y + LineHeight;
        End = x;
    }
}
