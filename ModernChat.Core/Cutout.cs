namespace ModernChat.Core;

/// <summary>A rectangle on screen.</summary>
public readonly record struct Box(float Left, float Top, float Right, float Bottom)
{
    public bool IsEmpty => Right <= Left || Bottom <= Top;
    public bool Overlaps(Box other) => Left < other.Right && other.Left < Right && Top < other.Bottom && other.Top < Bottom;
    /// <summary>The part of it that is inside another.</summary>
    public Box Within(Box other) => new(MathF.Max(Left, other.Left), MathF.Max(Top, other.Top), MathF.Min(Right, other.Right), MathF.Min(Bottom, other.Bottom));
    public bool Contains(float x, float y) => x >= Left && x < Right && y >= Top && y < Bottom;

    /// <summary>How far a point is from it, squared. 0 inside.</summary>
    public float Distance(float x, float y)
    {
        var (dx, dy) = (MathF.Max(0, MathF.Max(Left - x, x - Right)), MathF.Max(0, MathF.Max(Top - y, y - Bottom)));
        return dx * dx + dy * dy;
    }
}

/// <summary>What is left of a rectangle after others are cut out of it.</summary>
public static class Cutout
{
    public static List<Box> Without(Box whole, IReadOnlyList<Box> holes)
    {
        var left = new List<Box>();
        if (!whole.IsEmpty) left.Add(whole);
        foreach (var hole in holes)
        {
            if (hole.IsEmpty || !left.Exists(b => b.Overlaps(hole))) continue;
            var next = new List<Box>();
            foreach (var box in left)
            {
                if (!box.Overlaps(hole))
                {
                    next.Add(box);
                    continue;
                }

                // Above and below over the full width, and what is beside it in between.
                var (top, bottom) = (MathF.Max(box.Top, hole.Top), MathF.Min(box.Bottom, hole.Bottom));
                foreach (var part in (ReadOnlySpan<Box>)[box with { Bottom = top }, box with { Top = bottom }, new(box.Left, top, hole.Left, bottom), new(hole.Right, top, box.Right, bottom)])
                    if (!part.IsEmpty) next.Add(part);
            }

            left = next;
        }

        return left;
    }
}
