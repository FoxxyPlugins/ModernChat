using System.Numerics;
using Dalamud.Bindings.ImGui;
using ModernChat.Core;

namespace ModernChat.Ui;

/// <summary>Colors (0xRRGGBB) and the small drawing helpers every screen shares.</summary>
public static class Theme
{
    public static uint Rail, Back, Surface, Raised, Line, Text, Muted, Faint, Accent, OnAccent, Danger, Green, Border, Frame;
    public static float Scale = 1;
    /// <summary>How see-through the window is.</summary>
    public static float Opacity = 1;
    /// <summary>The round corners and the frame of a window.</summary>
    public static float Rounding, Edge;
    /// <summary>The line around boxes and buttons in the settings.</summary>
    public static float FrameEdge;
    /// <summary>How round ModernChat's own boxes are, next to how they are in its own look.</summary>
    private static float bend = 1;
    /// <summary>How see-through everything is.</summary>
    private static float fade = 1;
    /// <summary>The title bar of the window in use and of the others, for windows that have one. Not there in ModernChat's own look.</summary>
    public static (Tone Active, Tone Other)? TitleBar;

    public static float Px(float value) => MathF.Round(value * Scale);
    /// <summary>The round corners of a box in a window.</summary>
    public static float Bend(float value) => MathF.Round(value * Scale * bend);

    public static void Use(ChatSettings s)
    {
        (Rail, Back, Surface, Raised, Line, Text, Muted, Faint, Danger, Border, Frame) = s.IsLight
            ? (0xE9ECEFu, ChatSettings.LightBack, 0xECEFF2u, 0xDDE2E7u, 0xD5DAE0u, 0x1C2127u, 0x59636Eu, 0x8A939Du, 0xC93C44u, 0xC3CAD2u, 0xFFFFFFu)
            : (0x101317u, ChatSettings.DarkBack, 0x20252Cu, 0x2C333Cu, 0x272D35u, 0xE4E8ECu, 0x929CA8u, 0x626C78u, 0xE5646Bu, 0x39424Du, 0x20252Cu);
        Green = Contrast.Ensure(0x4CC97Au, Back);
        Scale = ImGui.GetFontSize() / 17f;
        (Opacity, Rounding, Edge, FrameEdge, bend, fade, TitleBar) = (s.Opacity, Px(5), 1, 1, 1, 1, null);
        if (s.MatchDalamud) Dalamud(s);
        else
        {
            if (s.Background is { } back) Around(back, s.IsLight);
            // Light colors are deepened on a light background until they can be read as text.
            Accent = Names.Fit(s, s.Accent);
        }

        OnAccent = Luminance(Accent) > 0.45f ? 0x0D1114u : 0xFFFFFFu;
    }

    /// <summary>
    /// The colors and shapes of Dalamud's windows. Outside of a window's own drawing, ImGui's style is the one picked in Dalamud,
    /// so a change there shows at once. This has to run before anything of ModernChat's is pushed.
    /// </summary>
    private static void Dalamud(ChatSettings s)
    {
        var style = ImGui.GetStyle();
        Tone Of(ImGuiCol id) => style.Colors[(int)id] is var c ? new Tone(FromVec(new Vector3(c.X, c.Y, c.Z)), c.W) : default;
        var back = Of(ImGuiCol.WindowBg);
        var shades = new OtherStyle(back, Of(ImGuiCol.Text), Of(ImGuiCol.TextDisabled), Of(ImGuiCol.FrameBg), Of(ImGuiCol.FrameBgHovered), Of(ImGuiCol.Separator), Of(ImGuiCol.Border),
            [Of(ImGuiCol.CheckMark), Of(ImGuiCol.SliderGrabActive), Of(ImGuiCol.ButtonActive), Of(ImGuiCol.TabActive), Of(ImGuiCol.HeaderActive), Of(ImGuiCol.TitleBgActive)]).Shades();
        s.SetDalamudBack(shades.Back);
        (Back, Rail, Surface, Raised, Line, Border, Text, Muted, Accent) = shades;
        Frame = Surface;
        Faint = Contrast.Mix(Back, Muted, 0.8f);
        Danger = Contrast.Ensure(0xE5646Bu, Back);
        Green = Contrast.Ensure(0x4CC97Au, Back);
        (Opacity, Rounding, Edge, FrameEdge) = (back.Alpha, style.WindowRounding, style.WindowBorderSize, style.FrameBorderSize);
        // Dalamud's own style has 4, as boxes have here.
        (bend, fade, TitleBar) = (Math.Clamp(style.FrameRounding / 4, 0, 2), style.Alpha, (Of(ImGuiCol.TitleBgActive), Of(ImGuiCol.TitleBg)));
    }

    /// <summary>The strip with the tabs, along the left side of the window.</summary>
    public static void DrawRail(Vector2 at, float width, float height) => ImGui.GetWindowDrawList().AddRectFilled(
        at + new Vector2(Edge), at + new Vector2(width, height - Edge), Col(Rail, Opacity), Rounding, ImDrawFlags.RoundCornersLeft);

    /// <summary>The theme's shades again, made from another background: the same steps lighter or darker than it.</summary>
    private static void Around(uint back, bool light)
    {
        uint Shade(float by) => Contrast.Mix(back, light ? 0 : 0xFFFFFFu, by);
        Back = back;
        Rail = Contrast.Mix(back, 0, light ? 0.06f : 0.28f);
        (Surface, Raised, Line, Border) = (Shade(0.05f), Shade(0.11f), Shade(0.09f), Shade(0.2f));
        Frame = light ? Contrast.Mix(back, 0xFFFFFF, 0.6f) : Surface;
        Text = Contrast.Ensure(Text, back);
        Muted = Contrast.Ensure(Contrast.Mix(back, Text, 0.6f), back);
        Faint = Contrast.Mix(back, Text, 0.55f);
        Danger = Contrast.Ensure(Danger, back);
        Green = Contrast.Ensure(Green, back);
    }

    private static float Luminance(uint c) => ((c >> 16 & 255) * 0.299f + (c >> 8 & 255) * 0.587f + (c & 255) * 0.114f) / 255f;

    public static uint Col(uint rgb, float alpha = 1) =>
        (uint)(Math.Clamp(alpha * fade, 0, 1) * 255) << 24 | (rgb & 255) << 16 | (rgb & 0xFF00) | rgb >> 16 & 255;

    public static Vector4 Vec(uint rgb, float alpha = 1) => new((rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f, alpha);
    public static uint FromVec(Vector3 v) => (uint)MathF.Round(v.X * 255) << 16 | (uint)MathF.Round(v.Y * 255) << 8 | (uint)MathF.Round(v.Z * 255);

    /// <summary>Makes ImGui's own controls match. Dispose to undo.</summary>
    public static IDisposable Push(ChatSettings s)
    {
        Use(s);
        // ImGui's own controls look like everywhere else in Dalamud then. Only what ModernChat draws itself is taken out.
        (ImGuiCol, uint, float)[] colors = s.MatchDalamud ?
        [
            (ImGuiCol.ChildBg, 0, 0), (ImGuiCol.ScrollbarBg, 0, 0), (ImGuiCol.ResizeGrip, 0, 0), (ImGuiCol.ResizeGripHovered, 0, 0), (ImGuiCol.ResizeGripActive, 0, 0),
        ] :
        [
            (ImGuiCol.WindowBg, Back, Opacity), (ImGuiCol.ChildBg, 0, 0), (ImGuiCol.PopupBg, Surface, 1), (ImGuiCol.Border, Border, 1),
            (ImGuiCol.Text, Text, 1), (ImGuiCol.TextDisabled, Muted, 1),
            (ImGuiCol.FrameBg, Frame, 1), (ImGuiCol.FrameBgHovered, Raised, 1), (ImGuiCol.FrameBgActive, Raised, 1),
            (ImGuiCol.Button, Raised, 1), (ImGuiCol.ButtonHovered, Accent, 0.35f), (ImGuiCol.ButtonActive, Accent, 0.5f),
            (ImGuiCol.Header, Accent, 0.22f), (ImGuiCol.HeaderHovered, Accent, 0.18f), (ImGuiCol.HeaderActive, Accent, 0.3f),
            (ImGuiCol.CheckMark, Accent, 1), (ImGuiCol.SliderGrab, Accent, 1), (ImGuiCol.SliderGrabActive, Accent, 1),
            (ImGuiCol.ScrollbarBg, 0, 0), (ImGuiCol.ScrollbarGrab, Raised, 1), (ImGuiCol.ScrollbarGrabHovered, Faint, 1), (ImGuiCol.ScrollbarGrabActive, Muted, 1),
            (ImGuiCol.Separator, Line, 1), (ImGuiCol.ResizeGrip, 0, 0), (ImGuiCol.ResizeGripHovered, 0, 0), (ImGuiCol.ResizeGripActive, 0, 0),
            (ImGuiCol.TextSelectedBg, Accent, 0.35f), (ImGuiCol.TitleBg, Rail, 1), (ImGuiCol.TitleBgActive, Rail, 1),
        ];
        foreach (var (id, rgb, alpha) in colors) ImGui.PushStyleColor(id, Vec(rgb, alpha));
        var style = ImGui.GetStyle();
        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, Rounding);
        ImGui.PushStyleVar(ImGuiStyleVar.ChildRounding, 0);
        ImGui.PushStyleVar(ImGuiStyleVar.PopupRounding, s.MatchDalamud ? style.PopupRounding : Px(5));
        ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, s.MatchDalamud ? style.FrameRounding : Px(4));
        ImGui.PushStyleVar(ImGuiStyleVar.ScrollbarRounding, s.MatchDalamud ? style.ScrollbarRounding : Px(6));
        ImGui.PushStyleVar(ImGuiStyleVar.ScrollbarSize, Px(6));
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, Edge);
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(Px(6), Px(2)));
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(Px(6), Px(4)));
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(Px(7), Px(6)));
        ImGui.PushStyleVar(ImGuiStyleVar.ItemInnerSpacing, new Vector2(Px(6), Px(3)));
        return new Undo(() =>
        {
            ImGui.PopStyleVar(11);
            ImGui.PopStyleColor(colors.Length);
        });
    }

    /// <summary>Scroll bars that are easy to see and grab, for pages with a lot on them. The chat keeps its thin ones.</summary>
    public static IDisposable ClearScrollbars()
    {
        // ImGui draws the part to grab up to 3 pixels smaller on each side.
        ImGui.PushStyleVar(ImGuiStyleVar.ScrollbarSize, Px(10) + 6);
        ImGui.PushStyleColor(ImGuiCol.ScrollbarBg, Vec(Muted, 0.18f));
        ImGui.PushStyleColor(ImGuiCol.ScrollbarGrab, Vec(Muted));
        ImGui.PushStyleColor(ImGuiCol.ScrollbarGrabHovered, Vec(Accent));
        ImGui.PushStyleColor(ImGuiCol.ScrollbarGrabActive, Vec(Accent));
        return new Undo(() =>
        {
            ImGui.PopStyleColor(4);
            ImGui.PopStyleVar();
        });
    }

    public sealed class Undo(Action action) : IDisposable
    {
        public void Dispose() => action();
    }

    public static bool Hit(Vector2 min, Vector2 max)
    {
        var mouse = ImGui.GetMousePos();
        return mouse.X >= min.X && mouse.X < max.X && mouse.Y >= min.Y && mouse.Y < max.Y;
    }

    public static void Hand() => ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);

    public static float TextWidth(string text, float size) => ImGui.CalcTextSize(text).X * size / ImGui.GetFontSize();

    public static void DrawText(ImDrawListPtr draw, Vector2 at, float size, uint color, string text) =>
        draw.AddText(ImGui.GetFont(), size, new Vector2(MathF.Round(at.X), MathF.Round(at.Y)), color, text);

    /// <summary>
    /// Formatted text. The game's plugin fonts have no bold or italic, so bold is drawn twice a little apart and
    /// italic is the same letters leaned over.
    /// </summary>
    public static void DrawStyled(ImDrawListPtr draw, Vector2 at, float size, uint color, string text, float width, TextStyle style)
    {
        if (style.HasFlag(TextStyle.Code)) draw.AddRectFilled(at - new Vector2(1, 0), at + new Vector2(width + 1, size * 1.2f), Col(Raised), Px(2));
        var first = draw.VtxBuffer.Size;
        DrawText(draw, at, size, color, text);
        if (style.HasFlag(TextStyle.Bold)) DrawText(draw, at + new Vector2(1, 0), size, color, text);
        if (style.HasFlag(TextStyle.Italic))
        {
            var foot = at.Y + size;
            for (var i = first; i < draw.VtxBuffer.Size; i++) draw.VtxBuffer.Ref(i).Pos.X += (foot - draw.VtxBuffer[i].Pos.Y) * 0.2f;
        }

        var thick = MathF.Max(1, MathF.Round(size / 16));
        if (style.HasFlag(TextStyle.Underline)) draw.AddLine(at + new Vector2(0, size * 1.12f), at + new Vector2(width, size * 1.12f), color, thick);
        if (style.HasFlag(TextStyle.Strike)) draw.AddLine(at + new Vector2(0, size * 0.66f), at + new Vector2(width, size * 0.66f), color, thick);
    }

    /// <summary>Text on one line, ended with "..." where it would pass the width.</summary>
    public static string Fit(string text, float width, float size)
    {
        if (TextWidth(text, size) <= width) return text;
        var low = 0;
        var high = text.Length;
        while (low < high)
        {
            var middle = (low + high + 1) / 2;
            if (TextWidth(text[..middle] + "...", size) <= width) low = middle;
            else high = middle - 1;
        }

        return text[..low].TrimEnd() + "...";
    }

    public static void DrawIcon(IChatHost host, ImDrawListPtr draw, string icon, Vector2 center, float size, uint color)
    {
        using var _ = host.IconFont();
        var box = ImGui.CalcTextSize(icon) * size / ImGui.GetFontSize();
        draw.AddText(ImGui.GetFont(), size, new Vector2(MathF.Round(center.X - box.X / 2), MathF.Round(center.Y - box.Y / 2)), color, icon);
    }

    /// <summary>ModernChat's icon in one color: a speech bubble with tabs on the left.</summary>
    public static void DrawLogo(ImDrawListPtr draw, Vector2 center, float size, uint color)
    {
        var line = MathF.Max(1, size * 0.1f);
        var min = new Vector2(MathF.Round(center.X - size * 0.5f), MathF.Round(center.Y - size * 0.5f)) + new Vector2(line / 2);
        var max = min + new Vector2(MathF.Round(size) - line, MathF.Round(size * 0.84f) - line);
        var split = MathF.Round(min.X + size * 0.3f) + line / 2;
        draw.AddRect(min, max, color, size * 0.2f, ImDrawFlags.None, line);
        draw.AddLine(new Vector2(split, min.Y), new Vector2(split, max.Y), color, line);
        draw.AddLine(new Vector2(min.X, (min.Y + max.Y) / 2), new Vector2(split, (min.Y + max.Y) / 2), color, line);
        draw.AddTriangleFilled(new Vector2(min.X + size * 0.17f, max.Y), new Vector2(min.X + size * 0.17f, max.Y + size * 0.22f), new Vector2(min.X + size * 0.46f, max.Y), color);
    }

    public static bool IconButton(IChatHost host, string id, string icon, string tip, bool on = false, float side = 20, uint? color = null)
    {
        var size = new Vector2(Px(side));
        var at = ImGui.GetCursorScreenPos();
        var clicked = ImGui.InvisibleButton(id, size);
        var hovered = ImGui.IsItemHovered();
        var draw = ImGui.GetWindowDrawList();
        if (hovered || on) draw.AddRectFilled(at, at + size, hovered ? Col(Raised) : Col(Accent, 0.16f), Bend(4));
        DrawIcon(host, draw, icon, at + size / 2, Px(side * 0.6f), Col(on ? Accent : color ?? (hovered ? Text : Muted)));
        if (hovered)
        {
            Hand();
            Tip(tip);
        }

        return clicked;
    }

    public static float ChipWidth(string name) => TextWidth(name, Px(13)) + Px(10);

    /// <summary>A small button that is lit while it is on. Returns whether it was clicked.</summary>
    public static bool Chip(IChatHost host, string name, bool on, uint tint, string tip)
    {
        var draw = ImGui.GetWindowDrawList();
        var size = Px(13);
        var at = ImGui.GetCursorScreenPos();
        var box = new Vector2(ChipWidth(name), Px(18));
        var clicked = ImGui.InvisibleButton("##chip-" + name, box + new Vector2(0, Px(2)));
        var over = ImGui.IsItemHovered();
        var min = at + new Vector2(0, Px(1));
        if (on || over) draw.AddRectFilled(min, min + box, on ? Col(tint, over ? 0.28f : 0.18f) : Col(Raised), Bend(3));
        var color = !on ? Muted : host.Settings.IsLight ? Text : Names.Fit(host.Settings, tint);
        DrawText(draw, min + new Vector2(Px(5), (box.Y - size) / 2 - Px(1.5f)), size, Col(color), name);
        if (over)
        {
            Hand();
            Tip(tip);
        }

        ImGui.SameLine(0, Px(3));
        return clicked;
    }

    public static bool PrimaryButton(string label)
    {
        ImGui.PushStyleColor(ImGuiCol.Button, Vec(Accent));
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, Vec(Accent, 0.85f));
        ImGui.PushStyleColor(ImGuiCol.Text, Vec(OnAccent));
        var clicked = ImGui.Button(label);
        ImGui.PopStyleColor(3);
        return clicked;
    }

    /// <summary>Red, for what can't be undone.</summary>
    public static bool DangerButton(string label)
    {
        ImGui.PushStyleColor(ImGuiCol.Button, Vec(Danger));
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, Vec(Danger, 0.85f));
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, Vec(Danger, 0.7f));
        ImGui.PushStyleColor(ImGuiCol.Text, Vec(Contrast.IsLight(Danger) ? 0x0D1114u : 0xFFFFFFu));
        var clicked = ImGui.Button(label);
        ImGui.PopStyleColor(4);
        return clicked;
    }

    public static void Tip(string text)
    {
        if (text.Length == 0) return;
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(Px(6), Px(3)));
        ImGui.BeginTooltip();
        ImGui.PushTextWrapPos(Px(320));
        ImGui.TextUnformatted(text);
        ImGui.PopTextWrapPos();
        ImGui.EndTooltip();
        ImGui.PopStyleVar();
    }

    public static void DrawEmoji(IChatHost host, ImDrawListPtr draw, EmojiInfo emoji, Vector2 at, float size)
    {
        if (emoji.Source != EmojiSource.Standard)
        {
            if (host.Picture(emoji) is not { } picture)
            {
                draw.AddRectFilled(at + new Vector2(size * 0.1f), at + new Vector2(size * 0.9f), Col(Muted, 0.25f), size * 0.2f);
                return;
            }

            if (emoji.Source == EmojiSource.Sign)
            {
                draw.AddImage(picture.Texture, at, at + new Vector2(size * emoji.Shape, size), picture.From, picture.To);
                return;
            }

            // Not all of them are square. They keep their shape, in the middle of the same space.
            var room = new Vector2(MathF.Min(1, picture.Shape), MathF.Min(1, 1 / picture.Shape)) * size;
            var corner = at + (new Vector2(size) - room) / 2;
            draw.AddImage(picture.Texture, corner, corner + room, picture.From, picture.To);
            return;
        }

        if (host.EmojiSheet is not { } sheet)
        {
            DrawText(draw, at, size * 0.6f, Col(Muted), emoji.Code);
            return;
        }

        // 62 by 62 cells of 34 pixels: a 32 pixel picture with a clear edge around it.
        const float side = 2108f;
        var from = new Vector2(emoji.X * 34 + 1, emoji.Y * 34 + 1) / side;
        draw.AddImage(sheet, at, at + new Vector2(size), from, from + new Vector2(32 / side));
    }

    /// <summary>The symbol of a friend group, 1 to 7. Drawn as a shape because not every font has them.</summary>
    public static void DrawGroup(ImDrawListPtr draw, int group, Vector2 center, float size, uint color)
    {
        var r = size / 2;
        Vector2 At(float x, float y) => center + new Vector2(x, y) * r;
        void Dot(float x, float y, float radius) => draw.AddCircleFilled(At(x, y), radius * r, color, 16);
        void Triangle(Vector2 a, Vector2 b, Vector2 c) => draw.AddTriangleFilled(a, b, c, color);
        switch (group)
        {
            case 1:
                // Five points around a pentagon.
                Vector2 Spoke(int i, float radius) => At(MathF.Sin(i * MathF.PI / 5) * radius, -MathF.Cos(i * MathF.PI / 5) * radius);
                for (var i = 0; i < 10; i += 2) Triangle(Spoke(i, 1.1f), Spoke(i + 1, 0.46f), Spoke(i + 9, 0.46f));
                for (var i = 1; i < 10; i += 2) Triangle(center, Spoke(i, 0.48f), Spoke(i + 2, 0.48f));
                break;
            case 2:
                Dot(0, 0, 0.85f);
                break;
            case 3:
                Triangle(At(0, -0.9f), At(1, 0.8f), At(-1, 0.8f));
                break;
            case 4:
                draw.AddQuadFilled(At(0, -1.05f), At(0.8f, 0), At(0, 1.05f), At(-0.8f, 0), color);
                break;
            case 5:
                Dot(-0.45f, -0.35f, 0.52f);
                Dot(0.45f, -0.35f, 0.52f);
                Triangle(At(-0.92f, -0.1f), At(0.92f, -0.1f), At(0, 1));
                break;
            case 6:
                Dot(-0.45f, 0.2f, 0.5f);
                Dot(0.45f, 0.2f, 0.5f);
                Triangle(At(0, -1.05f), At(0.9f, 0), At(-0.9f, 0));
                Triangle(At(0, 0.1f), At(0.4f, 1), At(-0.4f, 1));
                break;
            case 7:
                Dot(0, -0.5f, 0.47f);
                Dot(-0.5f, 0.2f, 0.47f);
                Dot(0.5f, 0.2f, 0.47f);
                Triangle(At(0, -0.4f), At(0.4f, 1), At(-0.4f, 1));
                break;
        }
    }

    /// <summary>Whether someone in a group chat is online: a green dot, or an empty one.</summary>
    public static void DrawOnline(ImDrawListPtr draw, Vector2 center, bool online)
    {
        if (online) draw.AddCircleFilled(center, Px(3.5f), Col(Green), 16);
        else draw.AddCircle(center, Px(3), Col(Faint), 16, MathF.Max(1, Px(1)));
    }

    public static void DrawBadge(ImDrawListPtr draw, Vector2 rightCenter, int count, bool strong)
    {
        var text = count > 99 ? "99+" : count.ToString();
        var size = Px(12);
        var width = MathF.Max(TextWidth(text, size) + Px(8), Px(15));
        var min = rightCenter - new Vector2(width, Px(7.5f));
        draw.AddRectFilled(min, min + new Vector2(width, Px(15)), strong ? Col(Accent) : Col(Raised), Px(7.5f));
        DrawText(draw, new Vector2(min.X + (width - TextWidth(text, size)) / 2, rightCenter.Y - size * 0.56f), size, strong ? Col(OnAccent) : Col(Muted), text);
    }

    /// <summary>The lines a text takes in this width. A word that is too long on its own is cut.</summary>
    public static List<string> Wrap(string text, float width, float size)
    {
        var lines = new List<string>();
        foreach (var part in text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var now = "";
            foreach (var word in part.Split(' '))
            {
                var longer = now.Length == 0 ? word : now + " " + word;
                if (now.Length > 0 && TextWidth(longer, size) > width)
                {
                    lines.Add(now);
                    now = word;
                }
                else now = longer;
            }

            lines.Add(Fit(now, width, size));
        }

        return lines;
    }
}

/// <summary>Font Awesome glyphs, as the icon font has them.</summary>
public static class Icons
{
    public const string General = "\uf086", Party = "\uf0c0", Hash = "\uf292", Gear = "\uf013", Search = "\uf002", Plus = "\uf067", Close = "\uf00d",
        Smile = "\uf118", Send = "\uf1d8", Bell = "\uf0f3", BellOff = "\uf1f6", PopOut = "\uf35d", Pin = "\uf08d", Copy = "\uf0c5", Down = "\uf078",
        More = "\uf141", Trash = "\uf1f8", Hidden = "\uf070", Shuffle = "\uf074", User = "\uf007", Back = "\uf060", Up = "\uf077", Note = "\uf249", Play = "\uf04b", Recent = "\uf1da", Refresh = "\uf021", Masks = "\uf630", Keyboard = "\uf11c";
}
