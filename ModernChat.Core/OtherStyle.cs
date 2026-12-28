namespace ModernChat.Core;

/// <summary>A color (0xRRGGBB) that may be see-through.</summary>
public readonly record struct Tone(uint Rgb, float Alpha = 1)
{
    public uint On(uint back) => Contrast.Mix(back, Rgb, Alpha);
}

/// <summary>What ModernChat takes over from the style of Dalamud's windows.</summary>
/// <param name="Accents">Colors that can stand out, the most fitting first. Such a style has no accent color of its own.</param>
public sealed record OtherStyle(Tone Back, Tone Text, Tone Muted, Tone Field, Tone Hovered, Tone Line, Tone Border, IReadOnlyList<Tone> Accents)
{
    /// <summary>From here on a color is one, and not a grey.</summary>
    private const int Colorful = 38;

    /// <summary>The colors for ModernChat's own drawing. What can't be read is changed as far as it needs to be.</summary>
    public Shades Shades()
    {
        var back = Back.Rgb;
        var end = Contrast.IsLight(back) ? 0u : 0xFFFFFFu;
        var text = Contrast.Ensure(Text.On(back), back);
        // Text is written on these, so a shade it can't be read on is swapped for one near the background.
        uint Under(Tone tone, float by) => tone.On(back) is var shade && Contrast.Between(text, shade) >= Contrast.Readable ? shade : Contrast.Mix(back, end, by);
        var field = Under(Field, 0.05f);
        var hovered = Under(Hovered, 0.11f);
        if (hovered == back || hovered == field) hovered = Contrast.Mix(field, end, 0.08f);
        return new Shades(back, Contrast.Mix(back, 0, end == 0 ? 0.06f : 0.28f), field, hovered, Line.On(back), Border.On(back),
            text, Contrast.Ensure(Muted.On(back), back), Accent(back));
    }

    private uint Accent(uint back)
    {
        var found = Accents.FirstOrDefault(a => Spread(a.Rgb) >= Colorful, Accents[0]).Rgb;
        if (Contrast.Between(found, back) >= Contrast.Readable) return found;
        // Dark colors are made brighter first: only mixed with white, a dark red would end up a greyish pink.
        if (!Contrast.IsLight(back)) found = Bright(found);
        return Contrast.Ensure(found, back);
    }

    private static uint Highest(uint c) => Math.Max(c >> 16 & 255, Math.Max(c >> 8 & 255, c & 255));
    private static uint Spread(uint c) => Highest(c) - Math.Min(c >> 16 & 255, Math.Min(c >> 8 & 255, c & 255));

    private static uint Bright(uint c)
    {
        const uint most = 235;
        var high = Highest(c);
        return high is 0 or >= most ? c : (c >> 16 & 255) * most / high << 16 | (c >> 8 & 255) * most / high << 8 | (c & 255) * most / high;
    }
}

public sealed record Shades(uint Back, uint Rail, uint Surface, uint Raised, uint Line, uint Border, uint Text, uint Muted, uint Accent);
