namespace ModernChat.Core;

/// <summary>Keeps text readable on any background (WCAG 2 contrast). Colors are 0xRRGGBB.</summary>
public static class Contrast
{
    /// <summary>What WCAG asks for normal text.</summary>
    public const float Readable = 4.5f;

    public static float Between(uint a, uint b)
    {
        var (x, y) = (Light(a), Light(b));
        return (MathF.Max(x, y) + 0.05f) / (MathF.Min(x, y) + 0.05f);
    }

    /// <summary>Whether black reads better on it than white.</summary>
    public static bool IsLight(uint color) => Between(color, 0) > Between(color, 0xFFFFFF);

    public static uint Mix(uint from, uint to, float by)
    {
        uint Part(int shift)
        {
            float a = from >> shift & 255, b = to >> shift & 255;
            return (uint)MathF.Round(a + (b - a) * by) << shift;
        }

        return Part(16) | Part(8) | Part(0);
    }

    /// <summary>The color, moved towards black or white only as far as it takes to read it.</summary>
    public static uint Ensure(uint color, uint background)
    {
        var end = IsLight(background) ? 0u : 0xFFFFFFu;
        for (var by = 0f; by < 1; by += 0.1f)
            if (Mix(color, end, by) is var mixed && Between(mixed, background) >= Readable) return mixed;
        return end;
    }

    private static float Light(uint c)
    {
        static float Part(uint part)
        {
            var v = (part & 255) / 255f;
            return v <= 0.04045f ? v / 12.92f : MathF.Pow((v + 0.055f) / 1.055f, 2.4f);
        }

        return 0.2126f * Part(c >> 16) + 0.7152f * Part(c >> 8) + 0.0722f * Part(c);
    }
}
