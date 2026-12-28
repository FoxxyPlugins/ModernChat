namespace ModernChat.Core;

/// <summary>A place on screen where a game window covers the chat: all of it for the mouse, and the parts its picture really fills.</summary>
public sealed record Cover(Box Around, IReadOnlyList<Box> Parts)
{
    public Cover(Box all) : this(all, [all]) { }
}

/// <summary>
/// The picture the game draws a window's frame with: nine pieces, where the corners keep their size and the others are
/// stretched. It has an empty edge and round corners, so it fills less than the window's place on screen.
/// </summary>
public sealed class WindowFrame
{
    /// <summary>How solid each dot of a picture is. <paramref name="Dots"/> is 2 for the game's high resolution pictures.</summary>
    public sealed record Picture(byte[] Solid, int Width, int Height, int Dots);

    /// <summary>A part of a picture, in the game's units.</summary>
    public readonly record struct Piece(Picture Picture, int Left, int Top, int Width, int Height)
    {
        /// <param name="x">0 to 1 over the width.</param>
        /// <param name="y">0 to 1 over the height.</param>
        public byte At(float x, float y)
        {
            var (dotX, dotY) = ((int)((Left + x * Width) * Picture.Dots), (int)((Top + y * Height) * Picture.Dots));
            return dotX < 0 || dotY < 0 || dotX >= Picture.Width || dotY >= Picture.Height ? (byte)0 : Picture.Solid[dotY * Picture.Width + dotX];
        }

        public byte Most()
        {
            byte most = 0;
            for (var y = 0; y < Height * Picture.Dots; y++)
                for (var x = 0; x < Width * Picture.Dots; x++)
                    most = Math.Max(most, At((x + 0.5f) / (Width * Picture.Dots), (y + 0.5f) / (Height * Picture.Dots)));
            return most;
        }
    }

    private readonly Piece[] pieces;
    private readonly int limit;

    /// <param name="pieces">Nine, row by row.</param>
    public WindowFrame(IReadOnlyList<Piece> pieces)
    {
        if (pieces.Count != 9) throw new ArgumentException("A frame has nine pieces.", nameof(pieces));
        this.pieces = [.. pieces];
        // Some frames are see-through all over, so half of the most solid place counts as covered.
        limit = Math.Max(1, (this.pieces.Max(p => p.Most()) + 1) / 2);
    }

    /// <summary>One picture, cut in nine at these distances from its edges.</summary>
    public static WindowFrame Cut(Piece whole, int left, int top, int right, int bottom)
    {
        int[] widths = [left, whole.Width - left - right, right], heights = [top, whole.Height - top - bottom, bottom];
        var pieces = new List<Piece>();
        for (var row = 0; row < 3; row++)
            for (var column = 0; column < 3; column++)
                pieces.Add(new(whole.Picture, whole.Left + widths[..column].Sum(), whole.Top + heights[..row].Sum(), widths[column], heights[row]));
        return new(pieces);
    }

    /// <summary>What the frame fills when it is drawn over this place, in whole pixels. Everything if that can't be told.</summary>
    public IReadOnlyList<Box> Fill(Box place, float scale)
    {
        var (first, last) = ((int)MathF.Round(place.Top), (int)MathF.Round(place.Bottom));
        float top = pieces[0].Height * scale, bottom = pieces[6].Height * scale, left = pieces[0].Width * scale, right = pieces[2].Width * scale;
        if (scale <= 0 || place.Right - place.Left < left + right || place.Bottom - place.Top < top + bottom) return [place];

        var found = new List<Box>();
        // The rows between the corners are all the same.
        var (middle, under) = ((int)MathF.Ceiling(place.Top + top), (int)MathF.Floor(place.Bottom - bottom));
        for (var y = first; y < last; y++)
        {
            var end = y + 1;
            var (row, down, half) = (3, 0.5f, 0f);
            if (y < middle) (row, down, half) = (0, (y + 0.5f - place.Top) / top, 0.25f / top);
            else if (y >= under) (row, down, half) = (6, (y + 0.5f - place.Bottom + bottom) / bottom, 0.25f / bottom);
            else end = under;

            if (Row(place, row, down - half, down + half, left, right) is var (from, to) && to > from)
            {
                if (found.Count > 0 && found[^1] is var above && above.Left == from && above.Right == to && above.Bottom == y) found[^1] = above with { Bottom = end };
                else found.Add(new(from, y, to, end));
            }

            y = end - 1;
        }

        return found.Count == 0 ? [place] : found;
    }

    /// <summary>The first and last pixel of a row that the frame fills.</summary>
    private (float From, float To) Row(Box place, int row, float upper, float lower, float left, float right)
    {
        var (from, to) = ((int)MathF.Round(place.Left), (int)MathF.Round(place.Right));
        while (from < to && !Solid(from)) from++;
        while (to > from && !Solid(to - 1)) to--;
        return (from, to);

        // The four quarters of a pixel together, since the pictures have two dots for each.
        bool Solid(int x) => At(x + 0.25f, upper) + At(x + 0.25f, lower) + At(x + 0.75f, upper) + At(x + 0.75f, lower) >= limit * 4;

        int At(float x, float down)
        {
            var (column, over) = x < place.Left + left ? (0, (x - place.Left) / left)
                : x >= place.Right - right ? (2, (x - place.Right + right) / right)
                : (1, 0.5f);
            return pieces[row + column].At(Math.Clamp(over, 0, 0.9999f), Math.Clamp(down, 0, 0.9999f));
        }
    }
}
