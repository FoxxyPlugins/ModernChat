using System.Numerics;
using Dalamud.Bindings.ImGui;
using ModernChat.Core;
using ModernChat.Ui;

namespace ModernChat.Preview;

/// <summary>Runs ImGui without a window and draws its triangles into a picture.</summary>
public sealed unsafe class Screen
{
    private readonly Dictionary<ulong, (int Width, int Height, byte[] Rgba)> textures = [];
    private readonly int width, height;

    public ImFontPtr IconFont { get; }
    public ImTextureID Emoji { get; } = new(100ul);

    public Screen(int width, int height, float fontSize, string textFont, string iconFont, string emoji, string inter, string? game, TextFont font)
    {
        (this.width, this.height) = (width, height);
        ImGui.CreateContext();
        var io = ImGui.GetIO();
        io.IniFilename = null;
        io.DisplaySize = new Vector2(width, height);
        io.DeltaTime = 1 / 60f;
        io.BackendFlags |= ImGuiBackendFlags.RendererHasVtxOffset;
        ushort[] text = [0x20, 0xFFFE, 0], icons = [0xF000, 0xF8FF, 0];
        fixed (ushort* textRange = text, iconRange = icons)
        {
            var letters = Letters(io, inter, fontSize, textFont, textRange, game, font);
            IconFont = io.Fonts.AddFontFromFileTTF(iconFont, fontSize, null, iconRange);
            io.Fonts.Build();
            letters?.Write(io.Fonts);
            Console.WriteLine($"  ~ moved down by {ModernChat.Ui.Glyphs.CenterTilde(io.Fonts.Fonts[0])}");
        }

        byte* pixels = null;
        int w = 0, h = 0, size = 0;
        for (var i = 0; i < io.Fonts.Textures.Size; i++)
        {
            io.Fonts.GetTexDataAsRGBA32(i, &pixels, &w, &h, &size);
            var id = (ulong)(i + 1);
            textures[id] = (w, h, new Span<byte>(pixels, w * h * 4).ToArray());
            io.Fonts.SetTexID(i, new ImTextureID(id));
        }

        textures[Emoji.Handle] = Png.Read(emoji);
    }

    /// <summary>As Fonts.cs does it in the game, with the other font in place of the game's.</summary>
    private static GameLetters? Letters(ImGuiIOPtr io, string inter, float size, string other, ushort* range, string? game, TextFont font)
    {
        GameFont Read(string name) => new(File.ReadAllBytes($"{game}/{name}.fdt"), i => File.ReadAllBytes($"{game}/font{i + 1}.tex"), sign => Glyphs.Within(Ui.Inter.Letters, sign));
        GameLetters? drawn = null;
        fixed (ushort* nothing = Ui.Inter.Nothing, letters = Ui.Inter.Letters)
        {
            var made = io.Fonts.AddFontFromFileTTF(inter, size, null, nothing);
            var merge = ImGui.ImFontConfig();
            merge.MergeMode = true;
            merge.GlyphOffset = new Vector2(0, Ui.Inter.Down(size));
            if (font == TextFont.Inter) io.Fonts.AddFontFromFileTTF(inter, size * Ui.Inter.LineToLetters, merge, letters);
            else drawn = new GameLetters(io.Fonts, made, Read(font switch { TextFont.Jupiter => "Jupiter_46", TextFont.Miedinger => "MiedingerMid_36", TextFont.TrumpGothic => "TrumpGothic_68", _ => "AXIS_36" }), Read("AXIS_36"), size, GameLetters.Caps(font));
            if (drawn != null) range = Keep(GameLetters.Others(drawn.Signs));
            merge.GlyphOffset = Vector2.Zero;
            io.Fonts.AddFontFromFileTTF(other, size, merge, range);
        }

        return drawn;
    }

    /// <summary>ImGui reads the ranges later, so they have to stay where they are.</summary>
    private static ushort* Keep(ushort[] ranges) => (ushort*)System.Runtime.InteropServices.GCHandle.Alloc(ranges, System.Runtime.InteropServices.GCHandleType.Pinned).AddrOfPinnedObject();

    /// <summary>The longest a screen took to build since this was last reset, in milliseconds.</summary>
    public double Slowest { get; set; }

    public void Frame(Action draw)
    {
        ImGui.NewFrame();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        draw();
        Slowest = Math.Max(Slowest, clock.Elapsed.TotalMilliseconds);
        ImGui.Render();
    }

    public void Save(string path)
    {
        var image = new float[width * height * 3];
        // A dusk-like backdrop, so the see-through background shows.
        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                var t = y / (float)height;
                var i = (y * width + x) * 3;
                (image[i], image[i + 1], image[i + 2]) = (0.20f + 0.10f * t, 0.27f + 0.05f * t, 0.34f - 0.08f * t);
            }

        var data = ImGui.GetDrawData();
        for (var n = 0; n < data.CmdListsCount; n++)
        {
            var list = new ImDrawListPtr(data.CmdLists[n]);
            for (var c = 0; c < list.CmdBuffer.Size; c++)
            {
                var command = list.CmdBuffer[c];
                if (!textures.TryGetValue(command.TextureId.Handle, out var texture)) continue;
                for (var e = 0; e < command.ElemCount; e += 3)
                {
                    ImDrawVert V(int k) => list.VtxBuffer[(int)(list.IdxBuffer[(int)command.IdxOffset + e + k] + command.VtxOffset)];
                    Triangle(image, V(0), V(1), V(2), command.ClipRect, texture);
                }
            }
        }

        Png.Write(path, width, height, image);
    }

    private void Triangle(float[] image, ImDrawVert a, ImDrawVert b, ImDrawVert c, Vector4 clip, (int Width, int Height, byte[] Rgba) texture)
    {
        var area = (b.Pos.X - a.Pos.X) * (c.Pos.Y - a.Pos.Y) - (b.Pos.Y - a.Pos.Y) * (c.Pos.X - a.Pos.X);
        if (area == 0) return;
        if (area < 0) (b, c, area) = (c, b, -area);
        var x0 = (int)MathF.Max(MathF.Max(clip.X, 0), MathF.Floor(MathF.Min(a.Pos.X, MathF.Min(b.Pos.X, c.Pos.X))));
        var y0 = (int)MathF.Max(MathF.Max(clip.Y, 0), MathF.Floor(MathF.Min(a.Pos.Y, MathF.Min(b.Pos.Y, c.Pos.Y))));
        var x1 = (int)MathF.Min(MathF.Min(clip.Z, width), MathF.Ceiling(MathF.Max(a.Pos.X, MathF.Max(b.Pos.X, c.Pos.X))));
        var y1 = (int)MathF.Min(MathF.Min(clip.W, height), MathF.Ceiling(MathF.Max(a.Pos.Y, MathF.Max(b.Pos.Y, c.Pos.Y))));
        Vector4 ca = Color(a.Col), cb = Color(b.Col), cc = Color(c.Col);

        // Edges shared by two triangles belong to one of them only (top-left rule), or see-through shapes get seams.
        static bool Owns(Vector2 from, Vector2 to) => to.Y < from.Y || to.Y == from.Y && to.X > from.X;
        bool oa = Owns(b.Pos, c.Pos), ob = Owns(c.Pos, a.Pos), oc = Owns(a.Pos, b.Pos);
        for (var y = y0; y < y1; y++)
            for (var x = x0; x < x1; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                var wa = Edge(b.Pos, c.Pos, p);
                var wb = Edge(c.Pos, a.Pos, p);
                var wc = Edge(a.Pos, b.Pos, p);
                if (wa < 0 || wb < 0 || wc < 0 || wa == 0 && !oa || wb == 0 && !ob || wc == 0 && !oc) continue;
                wa /= area;
                wb /= area;
                wc /= area;
                var color = (ca * wa + cb * wb + cc * wc) * Sample(texture, a.Uv * wa + b.Uv * wb + c.Uv * wc);
                if (color.W <= 0) continue;
                var i = (y * width + x) * 3;
                image[i] += (color.X - image[i]) * color.W;
                image[i + 1] += (color.Y - image[i + 1]) * color.W;
                image[i + 2] += (color.Z - image[i + 2]) * color.W;
            }
    }

    private static float Edge(Vector2 a, Vector2 b, Vector2 p) => (b.X - a.X) * (p.Y - a.Y) - (b.Y - a.Y) * (p.X - a.X);
    private static Vector4 Color(uint c) => new((c & 255) / 255f, (c >> 8 & 255) / 255f, (c >> 16 & 255) / 255f, (c >> 24) / 255f);

    private static Vector4 Sample((int Width, int Height, byte[] Rgba) t, Vector2 uv)
    {
        var x = uv.X * t.Width - 0.5f;
        var y = uv.Y * t.Height - 0.5f;
        int x0 = (int)MathF.Floor(x), y0 = (int)MathF.Floor(y);
        float fx = x - x0, fy = y - y0;
        Vector4 At(int px, int py)
        {
            var i = (Math.Clamp(py, 0, t.Height - 1) * t.Width + Math.Clamp(px, 0, t.Width - 1)) * 4;
            return new Vector4(t.Rgba[i], t.Rgba[i + 1], t.Rgba[i + 2], t.Rgba[i + 3]) / 255f;
        }

        return Vector4.Lerp(Vector4.Lerp(At(x0, y0), At(x0 + 1, y0), fx), Vector4.Lerp(At(x0, y0 + 1), At(x0 + 1, y0 + 1), fx), fy);
    }
}
