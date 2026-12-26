namespace ModernChat.Ui;

/// <summary>The font that comes with ModernChat.</summary>
public static class Inter
{
    /// <summary>What is taken from it: the letters. Symbols and other scripts come from the game's font.</summary>
    public static readonly ushort[] Letters = [0x20, 0x24F, 0x2B0, 0x4FF, 0x1E00, 0x1FFF, 0x2010, 0x2027, 0x2030, 0x2055, 0x2070, 0x209C, 0x20A0, 0x20BF, 0x2122, 0x2122, 0];

    /// <summary>Everything else.</summary>
    public static readonly ushort[] Others = Without(Letters);

    /// <summary>
    /// ImGui takes a size for the height of a line, and this font has much air in its lines.
    /// This much larger, its letters are as large as those of the game's font at the same size.
    /// </summary>
    public const float LineToLetters = (1984 + 494) / 2048f;

    /// <summary>How far the letters move down in a line of this height, so they stand in its middle.</summary>
    public static float Down(float size) => MathF.Round(size * 0.05f);

    /// <summary>A sign that can't be seen, to start a font that the letters are then added to in their own size.</summary>
    public static readonly ushort[] Nothing = [0x200B, 0x200B, 0];

    private static ushort[] Without(ushort[] ranges)
    {
        var left = new List<ushort>();
        var from = 0x20;
        for (var i = 0; ranges[i] != 0; i += 2)
        {
            if (ranges[i] > from) left.AddRange([(ushort)from, (ushort)(ranges[i] - 1)]);
            from = ranges[i + 1] + 1;
        }

        return [.. left, (ushort)from, 0xFFFE, 0];
    }
}
