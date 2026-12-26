using System.Buffers.Binary;
using System.Text;

namespace ModernChat.Core;

/// <summary>A letter drawn at some size. X and Y are from where the letter starts on the line it stands on, so Y is mostly negative.</summary>
public sealed record Letter(int X, int Y, int Width, int Height, int Advance, byte[] Pixels);

/// <summary>
/// One of the game's fonts, read from its own files. They are pictures in a few sizes, which get rough or blurred at any
/// other. This takes the largest pictures and makes them smaller, which stays sharp.
/// </summary>
public sealed class GameFont
{
    private const int Side = 1024, TextureHeader = 80;
    private const uint FourBits = 0x1440;
    /// <summary>Thin lines get faint when they are made smaller. Below 1 brings them back.</summary>
    private const float Bolder = 0.75f;

    private sealed record Picture(int Left, int Top, int Width, int Height, int Advance, byte[] Pixels);

    private readonly Dictionary<int, Picture> letters = [];
    private readonly Dictionary<(int Left, int Right), int> pairs = [];
    private readonly float foot, caps;

    /// <param name="list">The .fdt file, which says where each letter is.</param>
    /// <param name="texture">The pictures: font1.tex is 0.</param>
    /// <param name="wanted">Which letters to keep.</param>
    public GameFont(byte[] list, Func<int, byte[]> texture, Func<int, bool> wanted)
    {
        int Int(int at) => BinaryPrimitives.ReadInt32LittleEndian(list.AsSpan(at));
        int Short(int at) => BinaryPrimitives.ReadUInt16LittleEndian(list.AsSpan(at));
        var (table, kerning) = (Int(8), Int(12));
        var textures = new Dictionary<int, byte[]>();
        for (var i = 0; i < Int(table + 4); i++)
        {
            var at = table + 32 + i * 16;
            var sign = Sign(Int(at));
            if (!wanted(sign)) continue;
            var index = Short(at + 6);
            if (!textures.TryGetValue(index / 4, out var pixels))
            {
                pixels = textures[index / 4] = texture(index / 4);
                if (pixels.Length < TextureHeader + Side * Side * 2 || BinaryPrimitives.ReadUInt32LittleEndian(pixels.AsSpan(4)) != FourBits) throw new InvalidDataException("The game's font pictures have another format");
            }

            letters[sign] = Cut(pixels, Short(at + 8), Short(at + 10), list[at + 12], list[at + 13], (sbyte)list[at + 15], (sbyte)list[at + 14], index % 4);
        }

        var count = Math.Min(Int(table + 8), Int(kerning + 4));
        for (var i = 0; i < count; i++)
        {
            var at = kerning + 16 + i * 16;
            var pair = (Sign(Int(at)), Sign(Int(at + 4)));
            if (Int(at + 12) != 0 && letters.ContainsKey(pair.Item1) && letters.ContainsKey(pair.Item2)) pairs[pair] = Int(at + 12);
        }

        var h = letters['H'];
        (foot, caps) = (h.Top + h.Height, h.Height);
    }

    public IReadOnlyCollection<int> Signs => letters.Keys;

    /// <summary>The scale at which capital letters are this high.</summary>
    public float ScaleFor(float height) => height / caps;

    /// <summary>How much closer or farther two letters stand, where it is more than a pixel's rounding.</summary>
    public IEnumerable<(int Left, int Right, int By)> Pairs(float scale) =>
        pairs.Select(p => (p.Key.Left, p.Key.Right, By: (int)MathF.Round(p.Value * scale))).Where(p => p.By != 0);

    public Letter? Draw(int sign, float scale)
    {
        if (!letters.TryGetValue(sign, out var p)) return null;
        var advance = Math.Max(1, (int)MathF.Round(p.Advance * scale));
        if (p.Width == 0) return new Letter(0, -1, 1, 1, advance, [0]);
        var top = p.Top - foot;
        int x = (int)MathF.Floor(p.Left * scale), y = (int)MathF.Floor(top * scale + 0.001f);
        var width = Math.Max(1, (int)MathF.Ceiling((p.Left + p.Width) * scale) - x);
        var height = Math.Max(1, (int)MathF.Ceiling((top + p.Height) * scale - 0.001f) - y);
        var across = Weights(width, x, p.Left, p.Width, scale);
        var down = Weights(height, y, top, p.Height, scale);
        var pixels = new byte[width * height];
        for (var row = 0; row < height; row++)
            for (var column = 0; column < width; column++)
            {
                var sum = 0f;
                foreach (var (v, part) in down[row])
                    foreach (var (u, share) in across[column])
                        sum += p.Pixels[v * p.Width + u] * part * share;
                pixels[row * width + column] = (byte)Math.Clamp(MathF.Round(MathF.Pow(sum / 255, Bolder) * 255), 0, 255);
            }

        return new Letter(x, y, width, height, advance, pixels);
    }

    /// <summary>How much of each pixel of the picture goes into each one that is drawn.</summary>
    private static List<(int At, float Share)>[] Weights(int count, int first, float start, int length, float scale)
    {
        var all = new List<(int, float)>[count];
        var half = MathF.Max(1, 1 / scale) / 2;
        for (var i = 0; i < count; i++)
        {
            all[i] = [];
            var middle = (first + i + 0.5f) / scale - start;
            for (var at = Math.Max(0, (int)MathF.Floor(middle - half)); at < length && at < middle + half; at++)
            {
                var share = MathF.Min(at + 1, middle + half) - MathF.Max(at, middle - half);
                if (share > 0) all[i].Add((at, share / (half * 2)));
            }
        }

        return all;
    }

    /// <summary>One letter without the empty space around it.</summary>
    private static Picture Cut(byte[] texture, int x, int y, int width, int height, int down, int next, int channel)
    {
        // Four letters share each place, one in each color.
        var shift = channel switch { 0 => 8, 1 => 4, 2 => 0, _ => 12 };
        int Pixel(int column, int row)
        {
            var at = TextureHeader + ((y + row) * Side + x + column) * 2;
            return x + column < Side && y + row < Side ? ((texture[at] | texture[at + 1] << 8) >> shift & 15) * 17 : 0;
        }

        int left = width, right = 0, top = height, bottom = 0;
        for (var row = 0; row < height; row++)
            for (var column = 0; column < width; column++)
                if (Pixel(column, row) > 0)
                    (left, right, top, bottom) = (Math.Min(left, column), Math.Max(right, column + 1), Math.Min(top, row), Math.Max(bottom, row + 1));
        if (right == 0) return new Picture(0, 0, 0, 0, width + next, []);
        var pixels = new byte[(right - left) * (bottom - top)];
        for (var row = top; row < bottom; row++)
            for (var column = left; column < right; column++)
                pixels[(row - top) * (right - left) + column - left] = (byte)Pixel(column, row);
        return new Picture(left, top + down, right - left, bottom - top, width + next, pixels);
    }

    /// <summary>The list has the bytes of UTF-8 as one number.</summary>
    private static int Sign(int utf8)
    {
        Span<byte> bytes = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(bytes, utf8);
        var from = 0;
        while (from < 3 && bytes[from] == 0) from++;
        return Rune.DecodeFromUtf8(bytes[from..], out var rune, out _) == System.Buffers.OperationStatus.Done ? rune.Value : 0;
    }
}
