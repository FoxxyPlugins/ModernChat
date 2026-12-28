using System.Buffers.Binary;

namespace ModernChat.Core;

/// <summary>A moving picture as one sheet with all its frames, so that it is a single picture for the graphics card.</summary>
/// <param name="Ends">When each frame is over, in milliseconds from the start.</param>
public sealed record GifSheet(int Width, int Height, int Columns, int SheetWidth, int SheetHeight, byte[] Rgba, int[] Ends)
{
    /// <summary>The frame to show, a while after the start.</summary>
    public int FrameAt(long milliseconds)
    {
        var at = (int)(milliseconds % Ends[^1]);
        var frame = Array.BinarySearch(Ends, at);
        return frame >= 0 ? frame + 1 : ~frame;
    }
}

/// <summary>Reads GIF pictures. The files come from strangers, so everything in them is checked.</summary>
public static class Gif
{
    private const int LargestSide = 256, LargestSheet = 2048, MostFrames = 900;

    public static bool Is(ReadOnlySpan<byte> data) => data.StartsWith("GIF87a"u8) || data.StartsWith("GIF89a"u8);

    /// <summary>Null when it is broken or too large.</summary>
    public static GifSheet? Read(ReadOnlySpan<byte> data)
    {
        if (!Is(data) || data.Length < 13) return null;
        int width = BinaryPrimitives.ReadUInt16LittleEndian(data[6..]), height = BinaryPrimitives.ReadUInt16LittleEndian(data[8..]);
        if (width is 0 or > LargestSide || height is 0 or > LargestSide) return null;
        var columns = LargestSheet / width;
        var most = Math.Min(MostFrames, columns * (LargestSheet / height));
        var frames = new List<byte[]>();
        var ends = new List<int>();
        try
        {
            var at = 13;
            var shared = Colors(data, data[10], ref at);
            var canvas = new byte[width * height * 4];
            int delay = 0, clear = -1, after = 0;
            while (at < data.Length && frames.Count < most)
            {
                var kind = data[at++];
                if (kind == 0x21)
                {
                    if (data[at++] == 0xF9 && data[at] >= 4)
                    {
                        after = data[at + 1] >> 2 & 7;
                        delay = BinaryPrimitives.ReadUInt16LittleEndian(data[(at + 2)..]) * 10;
                        clear = (data[at + 1] & 1) != 0 ? data[at + 4] : -1;
                    }

                    while (data[at] != 0) at += data[at] + 1;
                    at++;
                }
                else if (kind == 0x2C)
                {
                    int left = BinaryPrimitives.ReadUInt16LittleEndian(data[at..]), top = BinaryPrimitives.ReadUInt16LittleEndian(data[(at + 2)..]),
                        wide = BinaryPrimitives.ReadUInt16LittleEndian(data[(at + 4)..]), high = BinaryPrimitives.ReadUInt16LittleEndian(data[(at + 6)..]);
                    var flags = data[at + 8];
                    at += 9;
                    var colors = (flags & 0x80) != 0 ? Colors(data, flags, ref at) : shared;
                    if (left + wide > width || top + high > height || wide == 0 || high == 0) return null;
                    var before = after == 3 ? (byte[])canvas.Clone() : null;
                    Paint(canvas, width, left, top, wide, high, Unpack(data, ref at, wide * high), colors, clear, (flags & 0x40) != 0);
                    frames.Add((byte[])canvas.Clone());
                    // Browsers show very short frames for a tenth of a second.
                    ends.Add((ends.Count > 0 ? ends[^1] : 0) + (delay < 20 ? 100 : delay));
                    if (before != null) canvas = before;
                    else if (after == 2)
                        for (var y = top; y < top + high; y++) canvas.AsSpan((y * width + left) * 4, wide * 4).Clear();
                    (delay, clear, after) = (0, -1, 0);
                }
                else break;
            }
        }
        catch (Exception e) when (e is IndexOutOfRangeException or ArgumentException)
        {
            // Cut off in the middle: what is whole can still be shown.
        }

        return frames.Count == 0 ? null : Sheet(frames, ends, width, height, columns);
    }

    private static GifSheet Sheet(List<byte[]> frames, List<int> ends, int width, int height, int columns)
    {
        columns = Math.Min(columns, frames.Count);
        var rows = (frames.Count + columns - 1) / columns;
        var stride = width * columns * 4;
        var sheet = new byte[stride * height * rows];
        for (var i = 0; i < frames.Count; i++)
            for (var y = 0; y < height; y++)
                frames[i].AsSpan(y * width * 4, width * 4).CopyTo(sheet.AsSpan((i / columns * height + y) * stride + i % columns * width * 4));
        return new(width, height, columns, width * columns, height * rows, sheet, [.. ends]);
    }

    private static byte[] Colors(ReadOnlySpan<byte> data, byte flags, ref int at)
    {
        if ((flags & 0x80) == 0) return [];
        var size = 3 * (2 << (flags & 7));
        at += size;
        return data.Slice(at - size, size).ToArray();
    }

    private static void Paint(byte[] canvas, int width, int left, int top, int wide, int high, byte[] pixels, byte[] colors, int clear, bool laced)
    {
        var from = 0;
        foreach (var (first, step) in laced ? [(0, 8), (4, 8), (2, 4), (1, 2)] : ((int, int)[])[(0, 1)])
            for (var y = first; y < high; y += step)
                for (var x = 0; x < wide; x++)
                {
                    int color = pixels[from++], to = ((top + y) * width + left + x) * 4;
                    if (color == clear || color * 3 + 2 >= colors.Length) continue;
                    (canvas[to], canvas[to + 1], canvas[to + 2], canvas[to + 3]) = (colors[color * 3], colors[color * 3 + 1], colors[color * 3 + 2], 255);
                }
    }

    /// <summary>The colors of a frame, which are packed with LZW.</summary>
    private static byte[] Unpack(ReadOnlySpan<byte> data, ref int at, int count)
    {
        var smallest = data[at++];
        if (smallest is < 1 or > 8) throw new ArgumentException("Not a GIF");
        var output = new byte[count];
        Span<short> parent = stackalloc short[4096];
        Span<byte> last = stackalloc byte[4096], stack = stackalloc byte[4097];
        int reset = 1 << smallest, end = reset + 1, next = end + 1, size = smallest + 1, bits = 0, held = 0, old = -1, done = 0;
        byte first = 0;
        for (var i = 0; i < reset; i++) last[i] = (byte)i;
        var over = false;
        while (data[at] != 0)
        {
            var block = data.Slice(at + 1, data[at]);
            at += block.Length + 1;
            foreach (var part in block)
            {
                bits |= part << held;
                held += 8;
                while (held >= size && !over)
                {
                    var code = bits & (1 << size) - 1;
                    bits >>= size;
                    held -= size;
                    if (code == reset)
                    {
                        (next, size, old) = (end + 1, smallest + 1, -1);
                        continue;
                    }

                    if (code == end || code > next || code == next && old < 0)
                    {
                        over = true;
                        break;
                    }

                    var (depth, walk) = (0, code);
                    if (code == next && old >= 0) (stack[depth++], walk) = (first, old);
                    while (walk > end)
                    {
                        stack[depth++] = last[walk];
                        walk = parent[walk];
                    }

                    stack[depth++] = first = last[walk];
                    while (depth > 0 && done < count) output[done++] = stack[--depth];
                    if (old >= 0 && next < 4096)
                    {
                        (parent[next], last[next]) = ((short)old, first);
                        if (++next == 1 << size && size < 12) size++;
                    }

                    old = code;
                }

                if (over) held = bits = 0;
            }
        }

        at++;
        return output;
    }
}
