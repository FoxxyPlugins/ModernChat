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
        var down = MathF.Round((letter->Y0 + letter->Y1 - tilde->Y0 - tilde->Y1) / 2);
        tilde->Y0 += down;
        tilde->Y1 += down;
        return down;
    }
}
