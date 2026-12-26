using System.Numerics;
using Dalamud.Bindings.ImGui;
using ModernChat.Core;

namespace ModernChat.Ui;

/// <summary>Puts letters of the game's fonts into a font that is being made.</summary>
public sealed unsafe class GameLetters
{
    /// <summary>The game has other signs in place of some of these, such as crosses for ~ and ^. They come from its usual font.</summary>
    private const string Usual = "#@^`{}~";

    private readonly List<(int Rect, Letter Letter)> placed = [];

    /// <summary>How high the capital letters are in a line that is 1 high, so each font can be read well.</summary>
    public static float Caps(TextFont font) => font switch
    {
        TextFont.Jupiter => 0.76f,
        TextFont.Miedinger => 0.6f,
        TextFont.TrumpGothic => 0.8f,
        _ => 0.62f,
    };

    /// <summary>What the font has now. Everything else has to come from somewhere else.</summary>
    public HashSet<int> Signs { get; } = [];

    /// <param name="line">The height of a line, in pixels of the screen.</param>
    /// <param name="caps">See <see cref="Caps"/>.</param>
    public GameLetters(ImFontAtlasPtr atlas, ImFontPtr into, GameFont font, GameFont usual, float line, float caps)
    {
        // Capital letters stand in the middle, so the foot is half their height below it.
        var foot = MathF.Round(line * (0.49f + caps / 2));
        foreach (var (from, signs) in new[] { (usual, Usual.Select(c => (int)c)), (font, font.Signs) })
        {
            // A small ~ would be as flat as a dash.
            var scale = from.ScaleFor(MathF.Round(line * caps));
            foreach (var sign in signs)
            {
                if (Signs.Contains(sign) || from.Draw(sign, sign == '~' ? scale * 1.35f : scale) is not { } letter) continue;
                Signs.Add(sign);
                placed.Add((atlas.AddCustomRectFontGlyph(into, (ushort)sign, letter.Width, letter.Height, letter.Advance, new Vector2(letter.X, foot + letter.Y)), letter));
            }
        }

        foreach (var (left, right, by) in font.Pairs(font.ScaleFor(MathF.Round(line * caps))))
            if (!Usual.Contains((char)left) && !Usual.Contains((char)right)) into.AddKerningPair((ushort)left, (ushort)right, by);
    }

    /// <summary>Call once the places are known, before the pictures go to the graphics card.</summary>
    public void Write(ImFontAtlasPtr atlas)
    {
        foreach (var (id, letter) in placed)
        {
            var place = atlas.GetCustomRectByIndex(id);
            byte* pixels = null;
            int width = 0, height = 0;
            atlas.GetTexDataAsAlpha8((int)place->TextureIndex, ref pixels, ref width, ref height);
            for (var row = 0; row < letter.Height; row++)
                letter.Pixels.AsSpan(row * letter.Width, letter.Width).CopyTo(new Span<byte>(pixels + (place->Y + row) * width + place->X, letter.Width));
        }
    }

    /// <summary>All signs but these, as ranges for ImGui.</summary>
    public static ushort[] Others(IReadOnlySet<int> signs)
    {
        var ranges = new List<ushort>();
        for (var sign = 0x21; sign < 0xFFFF; sign++)
        {
            if (signs.Contains(sign)) continue;
            var from = sign;
            while (sign + 1 < 0xFFFF && !signs.Contains(sign + 1)) sign++;
            ranges.AddRange([(ushort)from, (ushort)sign]);
        }

        return [.. ranges, 0];
    }
}
