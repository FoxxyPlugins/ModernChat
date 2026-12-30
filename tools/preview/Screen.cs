using System.Numerics;
using Dalamud.Bindings.ImGui;
using ModernChat.Core;
using ModernChat.Game;
using ModernChat.Ui;

namespace ModernChat.Preview;

/// <summary>Runs ImGui without a window and draws its triangles into a picture.</summary>
public sealed unsafe class Screen
{
    private readonly Dictionary<ulong, (int Width, int Height, byte[] Rgba)> textures = [];
    private readonly int width, height;

    public Fonts Fonts { get; }
    public ImTextureID Emoji { get; } = new(100ul);
    public ImTextureID Logo { get; } = new(101ul);

    public Screen(int width, int height, float fontSize, string textFont, string iconFont, string emoji, string? game, TextFont font)
    {
        (this.width, this.height) = (width, height);
        ImGui.CreateContext();
        var io = ImGui.GetIO();
        io.IniFilename = null;
        io.DisplaySize = new Vector2(width, height);
        io.DeltaTime = 1 / 60f;
        io.BackendFlags |= ImGuiBackendFlags.RendererHasVtxOffset;
        // The plugin's own font code, on a stand-in for Dalamud's atlas.
        var atlas = new Atlas(textFont, iconFont);
        Fonts = new Fonts(atlas.Ui, path => game == null ? throw new FileNotFoundException(path) : Blank(path, File.ReadAllBytes(Path.Combine(game, Path.GetFileName(path)))), (e, said) => Console.WriteLine($"  {said} {e?.Message}"));
        do Fonts.Use(fontSize, font);
        while (atlas.Build());
        // The game's arrows around auto-translate phrases. Inter has other signs in their place.
        for (var i = 0; i < io.Fonts.Fonts.Size; i++)
        {
            io.Fonts.Fonts[i].AddRemapChar(Phrases.Open, '\u203A');
            io.Fonts.Fonts[i].AddRemapChar(Phrases.Close, '\u2039');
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
        textures[Logo.Handle] = Png.Read(Path.Combine(Path.GetDirectoryName(emoji)!, "logo.png"));
    }

    private readonly Dictionary<string, (ImTextureID Texture, float Shape, GifSheet? Moving)?> pictures = [];

    /// <summary>Emotes that the plugin gets elsewhere. PICTURES is a folder with them, by number or id.</summary>
    public EmojiPicture? Picture(EmojiInfo emoji)
    {
        var name = emoji.Source == EmojiSource.Sign ? "fonticon" : emoji.Source == EmojiSource.Game ? emoji.Icon.ToString() : emoji.Id;
        if (!pictures.TryGetValue(name, out var picture)) pictures[name] = picture = Load(name);
        if (picture is not { } found) return null;
        if (emoji.Source == EmojiSource.Sign)
            return new(found.Texture, new Vector2(emoji.X / GameSigns.Width, emoji.Y / GameSigns.Height),
                new Vector2((emoji.X + emoji.Width) / GameSigns.Width, (emoji.Y + emoji.Height) / GameSigns.Height), emoji.Shape);
        if (found.Moving is not { } moving) return new(found.Texture, Vector2.Zero, Vector2.One, found.Shape);
        var frame = moving.Ends.Length / 3;
        var size = new Vector2((float)moving.Width / moving.SheetWidth, (float)moving.Height / moving.SheetHeight);
        var from = new Vector2(frame % moving.Columns, frame / moving.Columns) * size;
        return new(found.Texture, from, from + size, found.Shape);
    }

    private (ImTextureID, float, GifSheet?)? Load(string name)
    {
        if (Environment.GetEnvironmentVariable("PICTURES") is not { } folder) return null;
        var texture = new ImTextureID(1000ul + (ulong)pictures.Count);
        var file = Path.Combine(folder, name);
        if (File.Exists(file + ".gif") && Gif.Read(File.ReadAllBytes(file + ".gif")) is { } moving)
        {
            textures[texture.Handle] = (moving.SheetWidth, moving.SheetHeight, moving.Rgba);
            return (texture, (float)moving.Width / moving.Height, moving);
        }

        if (!File.Exists(file + ".png")) return null;
        var still = textures[texture.Handle] = Png.Read(file + ".png");
        return (texture, (float)still.Width / still.Height, null);
    }

    /// <summary>With BLANK set, the game's pictures of letters are empty, to see what the plugin does then.</summary>
    private static byte[] Blank(string path, byte[] data)
    {
        if (path.EndsWith(".tex") && Environment.GetEnvironmentVariable("BLANK") != null) data.AsSpan(80).Clear();
        return data;
    }

    /// <summary>The longest a screen took to build since this was last reset, in milliseconds.</summary>
    public double Slowest { get; set; }

    public void Frame(Action draw)
    {
        ImGui.NewFrame();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        using (Fonts.PushText()) draw();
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
