using Dalamud.Bindings.ImGui;

namespace ModernChat.Ui;

/// <summary>Small corrections to the text font.</summary>
public static class Glyphs
{
    /// <summary>Many fonts put ~ up high, as an accent. Here it goes to the middle of the small letters, where it is used as a dash or a wave.</summary>
    /// <returns>How far it moved down.</returns>
    public static unsafe float CenterTilde(ImFontPtr font)
    {
        var tilde = font.FindGlyphNoFallback('~');
        var letter = font.FindGlyphNoFallback('x');
        if (tilde == null || letter == null) return 0;
        // The game's own pictures are all as high as the line, whatever is in them. In its usual font the ~ is this far above the middle.
        var pictures = tilde->Y0 == letter->Y0 && tilde->Y1 == letter->Y1;
        var down = MathF.Round(pictures ? font.FontSize * 0.32f : (letter->Y0 + letter->Y1 - tilde->Y0 - tilde->Y1) / 2);
        tilde->Y0 += down;
        tilde->Y1 += down;
        return down;
    }

    /// <summary>Puts signs from another font on this one's line.</summary>
    /// <param name="line">Where the letters stand in the font they came from.</param>
    public static unsafe void Lower(ImFontPtr font, IEnumerable<int> signs, float line, float scale)
    {
        var letter = font.FindGlyphNoFallback('H');
        if (letter == null) return;
        // Whole pixels, or they get blurry.
        var down = MathF.Round((letter->Y1 - line) * scale) / scale;
        if (down == 0) return;
        foreach (var sign in signs)
        {
            var glyph = font.FindGlyphNoFallback((ushort)sign);
            if (glyph == null) continue;
            glyph->Y0 += down;
            glyph->Y1 += down;
        }
    }

    /// <summary>Whether a finished font shows letters: in the line, not much larger than it, and with something drawn in them.</summary>
    public static unsafe bool Readable(ImFontPtr font, ImFontAtlasPtr atlas)
    {
        foreach (var sign in "Hae0")
        {
            var glyph = font.FindGlyphNoFallback(sign);
            if (glyph == null) return false;
            var line = font.FontSize;
            if (glyph->X1 <= glyph->X0 || glyph->X1 - glyph->X0 > line * 2 || glyph->Y0 < -line * 0.3f || glyph->Y1 > line * 1.3f || glyph->AdvanceX <= 0) return false;
            byte* pixels = null;
            int width = 0, height = 0;
            atlas.GetTexDataAsAlpha8((int)glyph->TextureIndex, ref pixels, ref width, ref height);
            var strongest = 0;
            for (var y = (int)MathF.Round(glyph->V0 * height); y < (int)MathF.Round(glyph->V1 * height); y++)
                for (var x = (int)MathF.Round(glyph->U0 * width); x < (int)MathF.Round(glyph->U1 * width); x++)
                    strongest = Math.Max(strongest, pixels[y * width + x]);
            if (strongest < 100) return false;
        }

        return true;
    }

    public static bool Within(ushort[] ranges, int sign)
    {
        for (var i = 0; ranges[i] != 0; i += 2)
            if (sign >= ranges[i] && sign <= ranges[i + 1]) return true;
        return false;
    }
}
