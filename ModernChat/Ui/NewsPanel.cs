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
        var text = ImGui.GetFontSize();
        var title = MathF.Round(text * 1.35f);
        var (pad, inside, row, dot) = (Theme.Px(18), Theme.Px(14), MathF.Round(text * 1.5f), Theme.Px(14));
        var width = MathF.Max(Theme.Px(270), ImGui.CalcTextSize(News.Help).X);
        // A line under another of the same news stands closer to it.
        var tight = MathF.Round(text * 1.2f);
        var lines = News.Lines.Select(l => Theme.Wrap(l, width - dot - inside * 2, text)).ToList();
        var left = start.X + pad;
        var y = start.Y + Theme.Px(18);

        // The picture is 160 pixels wide and turns soft above that.
        var logo = MathF.Min(Theme.Px(72), 160);
        if (host.Logo is { } picture)
        {
            var at = new Vector2(MathF.Round(left + (width - logo) / 2), y);
            draw.AddImage(picture, at, at + new Vector2(logo));
        }

        y += logo + Theme.Px(8);
        Theme.DrawText(draw, new Vector2(left + (width - Theme.TextWidth("ModernChat", title)) / 2, y), title, Theme.Col(Theme.Text), "ModernChat");
        y += title + Theme.Px(14);

        var card = inside * 2 + text + lines.Sum(l => row + tight * (l.Count - 1));
        draw.AddRectFilled(new Vector2(left, y), new Vector2(left + width, y + card), Theme.Col(Theme.Surface), Theme.Px(6));
        var line = y + inside;
        Theme.DrawText(draw, new Vector2(left + inside, line), text, Theme.Col(Theme.Muted), News.Heading);
        foreach (var news in lines)
        {
            line += row;
            draw.AddCircleFilled(new Vector2(left + inside + Theme.Px(3), line + text * 0.56f), Theme.Px(2.5f), Theme.Col(Theme.Accent), 16);
            for (var i = 0; i < news.Count; i++)
            {
                if (i > 0) line += tight;
                Theme.DrawText(draw, new Vector2(left + inside + dot, line), text, Theme.Col(Theme.Text), news[i]);
            }
        }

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
}
