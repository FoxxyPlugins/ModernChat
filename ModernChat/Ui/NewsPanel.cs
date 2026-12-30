using System.Numerics;
using Dalamud.Bindings.ImGui;
using ModernChat.Core;

namespace ModernChat.Ui;

/// <summary>What is new, shown once after an update.</summary>
public static class NewsPanel
{
    // Discord's own color, so that the button is known at a glance.
    private const uint Blurple = 0x5865F2;

    /// <summary>True once it is closed.</summary>
    public static bool Draw(IChatHost host)
    {
        var draw = ImGui.GetWindowDrawList();
        var start = ImGui.GetCursorScreenPos();
        var screen = ImGui.GetMainViewport().Size - new Vector2(Theme.Px(24));
        var text = ImGui.GetFontSize();
        var title = MathF.Round(text * 1.35f);
        var pad = Theme.Px(18);
        var width = MathF.Min(MathF.Max(Theme.Px(620), ImGui.CalcTextSize(News.Help).X), screen.X - pad * 2);
        var left = start.X + pad;
        var y = start.Y + pad;

        // The news get what is left of the screen's height. On a very low one they need the logo's place more.
        var room = screen.Y - pad * 2 - title - Theme.Px(14) * 2 - text - Theme.Px(10) - Theme.Px(30);
        var logo = MathF.Min(Theme.Px(72), 160);
        if (room - logo - Theme.Px(8) < text * 8) logo = 0;
        else room -= logo + Theme.Px(8);
        if (logo > 0)
        {
            // The picture is 160 pixels wide and turns soft above that.
            if (host.Logo is { } picture)
            {
                var at = new Vector2(MathF.Round(left + (width - logo) / 2), y);
                draw.AddImage(picture, at, at + new Vector2(logo));
            }

            y += logo + Theme.Px(8);
        }

        Theme.DrawText(draw, new Vector2(left + (width - Theme.TextWidth("ModernChat", title)) / 2, y), title, Theme.Col(Theme.Text), "ModernChat");
        y += title + Theme.Px(14);

        var bar = ImGui.GetStyle().ScrollbarSize;
        var news = News.For(host.Settings.NewsSeen);
        var all = Lines(host, news, null, default, width);
        var card = MathF.Max(MathF.Min(all, room), text * 3);
        var scrolls = all > card;
        ImGui.SetCursorScreenPos(new Vector2(left, y));
        ImGui.PushStyleColor(ImGuiCol.ChildBg, Theme.Vec(Theme.Surface));
        // Easier to see than elsewhere, since nobody expects more below.
        ImGui.PushStyleColor(ImGuiCol.ScrollbarGrab, Theme.Vec(Theme.Muted));
        ImGui.PushStyleVar(ImGuiStyleVar.ChildRounding, Theme.Px(6));
        ImGui.BeginChild("##news", new Vector2(width, card), false, scrolls ? ImGuiWindowFlags.None : ImGuiWindowFlags.NoScrollbar);
        var inner = width - (scrolls ? bar : 0);
        var top = ImGui.GetCursorScreenPos();
        ImGui.Dummy(new Vector2(1, Lines(host, news, ImGui.GetWindowDrawList(), top, inner)));
        ImGui.EndChild();
        ImGui.PopStyleVar();
        ImGui.PopStyleColor(2);

        y += card + Theme.Px(14);
        Theme.DrawText(draw, new Vector2(left + (width - ImGui.CalcTextSize(News.Help).X) / 2, y), text, Theme.Col(Theme.Muted), News.Help);
        y += text + Theme.Px(10);
        var gap = Theme.Px(8);
        var button = new Vector2(MathF.Floor((width - gap) / 2), Theme.Px(30));
        ImGui.SetCursorScreenPos(new Vector2(left, y));
        ImGui.PushStyleColor(ImGuiCol.Button, Theme.Vec(Blurple));
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, Theme.Vec(0x6D78F5));
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, Theme.Vec(0x4752C4));
        ImGui.PushStyleColor(ImGuiCol.Text, Theme.Vec(0xFFFFFF));
        if (ImGui.Button("Join Discord", button)) host.OpenLink(new Run(News.Discord, LinkKind.Url, News.Discord));
        ImGui.PopStyleColor(4);
        ImGui.SetCursorScreenPos(new Vector2(left + width - button.X, y));
        var closed = ImGui.Button("Close", button);
        // The window takes its size from this.
        ImGui.SetCursorScreenPos(start);
        ImGui.Dummy(new Vector2(width + pad * 2, y + button.Y + Theme.Px(18) - start.Y));
        return closed;
    }

    /// <summary>Draws the news, or only measures them.</summary>
    /// <returns>How high they are.</returns>
    private static float Lines(IChatHost host, IReadOnlyList<(string Heading, IReadOnlyList<(string Name, string Text)> Lines)> news, ImDrawListPtr? draw, Vector2 at, float width)
    {
        var text = ImGui.GetFontSize();
        var (inside, dot) = (Theme.Px(14), Theme.Px(14));
        // A line under another of the same news stands closer to it than the next news.
        var (tight, apart) = (MathF.Round(text * 1.2f), MathF.Round(text * 0.4f));
        var y = inside;
        foreach (var (heading, lines) in news)
        {
            if (y > inside) y += apart * 2;
            if (draw is { } d) Theme.DrawText(d, at + new Vector2(inside, y), text, Theme.Col(Theme.Muted), heading);
            y += tight + apart;
            foreach (var (name, rest) in lines)
            {
                if (name == News.Small)
                {
                    y += Remark(host, rest, draw, at + new Vector2(inside + dot, y - apart), width - dot - inside * 2) + apart * 0.5f;
                    continue;
                }

                if (draw is { } spot) spot.AddCircleFilled(at + new Vector2(inside + Theme.Px(3), y + text * 0.56f), Theme.Px(2.5f), Theme.Col(Theme.Accent), 16);
                var wrapped = Theme.Wrap($"{name} {rest}".Trim(), width - dot - inside * 2, text);
                for (var i = 0; i < wrapped.Count; i++, y += tight)
                {
                    if (draw is not { } list) continue;
                    var place = at + new Vector2(inside + dot, y);
                    Theme.DrawText(list, place, text, Theme.Col(Theme.Text), wrapped[i]);
                    if (i == 0 && name.Length > 0 && wrapped[0].StartsWith(name)) Theme.DrawText(list, place + new Vector2(1, 0), text, Theme.Col(Theme.Text), name);
                }

                y += apart;
            }
        }

        return y - apart - (tight - text) + inside;
    }

    /// <summary>A remark in small letters right under the news it belongs to. Emoji show as pictures.</summary>
    /// <returns>How high it is.</returns>
    private static float Remark(IChatHost host, string text, ImDrawListPtr? draw, Vector2 at, float width)
    {
        var size = MathF.Round(ImGui.GetFontSize() * 0.85f);
        var tight = MathF.Round(size * 1.2f);
        var lines = Theme.Wrap(text, width, size);
        for (var i = 0; draw is { } list && i < lines.Count; i++)
        {
            var place = at + new Vector2(0, i * tight);
            foreach (var part in Emoji.Split(lines[i], false))
            {
                if (part.Emoji is { } emoji) Theme.DrawEmoji(host, list, emoji, place, tight);
                else Theme.DrawText(list, place, size, Theme.Col(Theme.Muted), part.Text);
                place.X += part.Emoji != null ? tight : Theme.TextWidth(part.Text, size);
            }
        }

        return lines.Count * tight;
    }
}
