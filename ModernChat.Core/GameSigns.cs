using System.Buffers.Binary;

namespace ModernChat.Core;

/// <summary>
/// The colored signs the game draws inside its chat lines: the dice of a roll and the arrows around phrases. In a text each is
/// one of the letters the game's font has for it, so that it can be saved, and drawn even without its picture.
/// </summary>
public static class GameSigns
{
    public const char Dice = '\uE03E';

    /// <summary>The picture with all of them, and its size.</summary>
    public const string Texture = "common/font/fonticon_ps5.tex", List = "common/font/gfdata.gfd";
    public const float Width = 512, Height = 1024;

    // The larger drawings are below the small ones, twice as big.
    private const int Below = 341;

    private static readonly (uint Icon, char Sign, string Name)[] Known = [(54, Phrases.Open, "phrase begins"), (55, Phrases.Close, "phrase ends"), (73, Dice, "dice")];

    private static Dictionary<char, EmojiInfo> pictures = [];

    /// <summary>The letter for one of the game's icons, or null for the many that are left out.</summary>
    public static char? Letter(uint icon) => Known.FirstOrDefault(k => k.Icon == icon) is { Icon: > 0 } known ? known.Sign : null;

    /// <summary>Reads where the pictures are.</summary>
    /// <param name="list">The game's gfdata.gfd.</param>
    public static void Read(ReadOnlySpan<byte> list)
    {
        const int header = 16, size = 16;
        var found = new Dictionary<char, EmojiInfo>();
        var count = list.Length < header ? 0 : Math.Min(BinaryPrimitives.ReadInt32LittleEndian(list[8..]), (list.Length - header) / size);
        for (var i = 0; i < count; i++)
        {
            var entry = list.Slice(header + i * size, size);
            var (icon, left, top, width, height) = (Number(entry, 0), Number(entry, 1), Number(entry, 2), Number(entry, 3), Number(entry, 4));
            if (width == 0 || height == 0) continue;
            foreach (var known in Known)
                if (known.Icon == icon)
                    found[known.Sign] = new EmojiInfo([known.Name], left * 2, top * 2 + Below, "") { Source = EmojiSource.Sign, Icon = known.Icon, Width = width * 2, Height = height * 2 };
        }

        pictures = found;
    }

    private static int Number(ReadOnlySpan<byte> entry, int at) => BinaryPrimitives.ReadUInt16LittleEndian(entry[(at * 2)..]);

    /// <summary>A text cut into words and signs that have a picture. The spaces that stand inside the arrows are left out, as in the game.</summary>
    public static IEnumerable<(string Text, EmojiInfo? Sign)> Split(string text)
    {
        var from = 0;
        for (var i = 0; i < text.Length; i++)
        {
            if (!pictures.TryGetValue(text[i], out var sign)) continue;
            var end = text[i] == Phrases.Close && i > from && text[i - 1] == ' ' ? i - 1 : i;
            if (end > from) yield return (text[from..end], null);
            yield return (text[i].ToString(), sign);
            if (text[i] == Phrases.Open && i + 1 < text.Length && text[i + 1] == ' ') i++;
            from = i + 1;
        }

        if (from < text.Length) yield return (text[from..], null);
    }
}
