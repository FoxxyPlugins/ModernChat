using System.Numerics;
using Dalamud.Bindings.ImGui;
using ModernChat.Core;

namespace ModernChat.Ui;

/// <summary>
/// An item in the chat, in the style of the game's item window. It is ModernChat's own and drawn from scratch, so nothing in the
/// game moves. Its colors are the game's, whatever ModernChat looks like.
/// </summary>
public static unsafe class ItemPopup
{
    private const uint Top = 0x3A3A3C, Bottom = 0x1D1D1F, Rim = 0x8C877B, Inner = 0x101011, Light = 0xEEEAE0, Dim = 0xB4AFA5, Title = 0xD3BE8C, Line = 0x5D584E, More = 0x8FD9F2, High = 0xE8D27A;

    /// <summary>Call in every frame the mouse is on the item.</summary>
    public static void Draw(IChatHost host, ItemCard card)
    {
        var chat = ImGuiP.GetCurrentWindow().Handle->RootWindow;
        var screen = ImGui.GetWindowViewport();
        var size = new Vector2(Theme.Px(360), 0);
        size.Y = new Sheet(host, default, Vector2.Zero, size.X).Paint(card);
        var from = chat->Pos - screen.Pos;
        var mouse = ImGui.GetMousePos() - screen.Pos;
        var place = TipPlace.Beside(new Box(from.X, from.Y, from.X + chat->Size.X, from.Y + chat->Size.Y), mouse.X, mouse.Y, size.X, size.Y, screen.Size.X, screen.Size.Y);
        // Outside of the game's window, the chat is all there is of the screen it knows about. ImGui finds a place at the mouse then.
        if (place == null && screen.ID == ImGui.GetMainViewport().ID) place = TipPlace.Near(mouse.X, mouse.Y, size.X, size.Y, screen.Size.X, screen.Size.Y, Theme.Px(14));
        if (place is { } found) ImGui.SetNextWindowPos(screen.Pos + new Vector2(MathF.Round(found.X), MathF.Round(found.Y)));
        ImGui.SetNextWindowSize(size);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0);
        ImGui.PushStyleVar(ImGuiStyleVar.PopupBorderSize, 0);
        ImGui.PushStyleColor(ImGuiCol.PopupBg, 0);
        ImGui.BeginTooltip();
        var at = ImGui.GetWindowPos();
        var draw = ImGui.GetWindowDrawList();
        Frame(draw, at, at + size);
        new Sheet(host, draw, at, size.X).Paint(card);
        // So that the window is as large as what is drawn in it.
        ImGui.Dummy(size);
        ImGui.EndTooltip();
        ImGui.PopStyleColor();
        ImGui.PopStyleVar(3);
    }

    private static void Frame(ImDrawListPtr draw, Vector2 min, Vector2 max)
    {
        var round = Theme.Px(6);
        var one = MathF.Max(1, Theme.Px(1));
        draw.AddRectFilled(min, max, Theme.Col(Bottom), round);
        // A color that changes can't have round corners, so it stays clear of them.
        var inset = new Vector2(one * 2, round);
        draw.AddRectFilledMultiColor(min + inset, new Vector2(max.X - inset.X, MathF.Min(max.Y - round, min.Y + Theme.Px(150))), Theme.Col(Top), Theme.Col(Top), Theme.Col(Bottom), Theme.Col(Bottom));
        draw.AddRectFilled(min + new Vector2(one * 2), new Vector2(max.X - one * 2, min.Y + round), Theme.Col(Top), round - one, ImDrawFlags.RoundCornersTop);
        draw.AddRect(min, max, Theme.Col(Rim), round, ImDrawFlags.None, one);
        draw.AddRect(min + new Vector2(one), max - new Vector2(one), Theme.Col(Inner), round - one, ImDrawFlags.None, one);
    }

    /// <summary>Goes down the popup. Without something to draw on, it only finds out how high it gets.</summary>
    private sealed class Sheet(IChatHost host, ImDrawListPtr draw, Vector2 at, float width)
    {
        private readonly float edge = Theme.Px(12), small = Theme.Px(14), usual = Theme.Px(15.5f), big = Theme.Px(22);
        private float y;

        private float Inside => width - edge * 2;

        public float Paint(ItemCard card)
        {
            y = Theme.Px(10);
            Head(card);
            if (card.Main.Count > 0) Main(card.Main);
            if (card.Level.Length > 0) Worn(card);
            if (card.Description.Length > 0)
            {
                foreach (var line in Theme.Wrap(card.Description, Inside, usual))
                {
                    Text(edge, usual, Light, line);
                    y += usual * 1.25f;
                }

                y += Theme.Px(6);
            }

            foreach (var part in card.Parts) Part(part);
            if (card.Foot.Length > 0)
            {
                Rule();
                Right(small, Dim, card.Foot);
                y += small * 1.3f;
            }

            return MathF.Round(y + Theme.Px(8));
        }

        private void Head(ItemCard card)
        {
            var icon = Theme.Px(52);
            if (!draw.IsNull)
            {
                var min = at + new Vector2(edge, y);
                draw.AddRectFilled(min, min + new Vector2(icon), Theme.Col(Inner), Theme.Px(6));
                if (host.GameIcon(card.Icon) is { } picture) draw.AddImageRounded(picture, min, min + new Vector2(icon), Vector2.Zero, Vector2.One, 0xFFFFFFFF, Theme.Px(6));
                draw.AddRect(min, min + new Vector2(icon), Theme.Col(Rim), Theme.Px(6));
            }

            var top = y;
            var left = edge + icon + Theme.Px(10);
            if (card.Marks.Length > 0)
            {
                Right(small, Dim, card.Marks);
                y += small * 1.25f;
            }

            var name = Theme.Px(18);
            var badge = card.HighQuality ? Theme.Px(26) : 0;
            var lines = Theme.Wrap(card.Name, width - edge - left - badge, name);
            // Next to the middle of the picture when there is nothing else.
            if (card.Marks.Length == 0) y += MathF.Max(0, (icon - lines.Count * name * 1.2f - (card.Category.Length > 0 ? small * 1.25f : 0)) / 2);
            for (var i = 0; i < lines.Count; i++)
            {
                Text(left, name, card.Color, lines[i]);
                if (card.HighQuality && i == lines.Count - 1) Badge(left + Theme.TextWidth(lines[i], name) + Theme.Px(6), name);
                y += name * 1.2f;
            }

            if (card.Category.Length > 0)
            {
                Text(left, small, Dim, card.Category);
                y += small * 1.25f;
            }

            y = MathF.Max(y, top + icon) + Theme.Px(8);
        }

        private void Badge(float x, float line)
        {
            if (draw.IsNull) return;
            var size = Theme.Px(11);
            var min = at + new Vector2(x, y + line * 0.6f - Theme.Px(7));
            draw.AddRect(min, min + new Vector2(Theme.TextWidth("HQ", size) + Theme.Px(6), Theme.Px(14)), Theme.Col(High), Theme.Px(7));
            Theme.DrawText(draw, min + new Vector2(Theme.Px(3), Theme.Px(7) - size * 0.6f), size, Theme.Col(High), "HQ");
        }

        /// <summary>The big numbers, in boxes from the right as the game has them.</summary>
        private void Main(IReadOnlyList<ItemFigure> figures)
        {
            var gap = Theme.Px(6);
            var box = (Inside - gap * 2) / 3;
            var high = small * 1.3f + big * 1.2f + Theme.Px(6);
            for (var i = 0; i < figures.Count; i++)
            {
                var x = width - edge - (figures.Count - i) * box - (figures.Count - i - 1) * gap;
                var letters = Theme.Px(13);
                // Some languages have long words for these.
                letters *= MathF.Min(1, box / Theme.TextWidth(figures[i].Name, letters));
                Text(x + box - Theme.TextWidth(figures[i].Name, letters), letters, Dim, figures[i].Name);
                if (!draw.IsNull) draw.AddRectFilled(at + new Vector2(x, y + small * 1.3f), at + new Vector2(x + box, y + high), Theme.Col(Inner, 0.75f), Theme.Px(4));
                Text(x + box - Theme.TextWidth(figures[i].Value, big) - Theme.Px(6), big, figures[i].Better ? More : Light, figures[i].Value, small * 1.3f + Theme.Px(3));
            }

            y += high + Theme.Px(8);
        }

        private void Worn(ItemCard card)
        {
            if (!draw.IsNull) draw.AddRectFilled(at + new Vector2(edge, y), at + new Vector2(width - edge, y + usual * 1.5f), Theme.Col(Line, 0.45f), Theme.Px(3));
            Text(edge + Theme.Px(6), usual, Light, card.Level, usual * 0.13f);
            y += usual * 1.5f + Theme.Px(5);
            var from = Theme.TextWidth(card.From, usual);
            Right(usual, Light, card.From);
            foreach (var line in Theme.Wrap(card.Jobs, Inside - from - Theme.Px(12), usual))
            {
                Text(edge, usual, Light, line);
                y += usual * 1.25f;
            }

            y += Theme.Px(6);
        }

        private void Part(ItemPart part)
        {
            Text(edge, small, Title, part.Title);
            y += small * 1.3f;
            Rule();
            var line = usual * 1.28f;
            var column = part.Wide ? Inside : (Inside - Theme.Px(14)) / 2;
            var x = 0f;
            foreach (var figure in part.Figures)
            {
                var value = Theme.TextWidth(figure.Value, usual);
                // Long ones, such as what a meal gives, take a line of their own.
                var wide = !part.Wide && Theme.TextWidth(figure.Name, usual) + value + Theme.Px(6) > column;
                if (wide && x > 0) (x, y) = (0, y + line);
                var room = wide ? Inside : column;
                Text(edge + x, usual, Dim, Theme.Fit(figure.Name, room - value - Theme.Px(6), usual));
                Text(edge + x + room - value, usual, figure.Better ? More : Light, figure.Value);
                if (part.Wide || wide || x > 0) (x, y) = (0, y + line);
                else x = column + Theme.Px(14);
            }

            if (x > 0) y += line;
            if (part.Slots > 0)
            {
                var ring = Theme.Px(7);
                for (var i = 0; i < part.Slots && !draw.IsNull; i++)
                {
                    var center = at + new Vector2(edge + ring + i * ring * 2.7f, y + ring + Theme.Px(1));
                    draw.AddCircleFilled(center, ring, Theme.Col(Inner));
                    draw.AddCircle(center, ring, Theme.Col(Rim), 0, MathF.Max(1, Theme.Px(1.5f)));
                }

                y += ring * 2 + Theme.Px(3);
            }

            y += Theme.Px(7);
        }

        private void Rule()
        {
            if (!draw.IsNull) draw.AddLine(at + new Vector2(edge, MathF.Round(y) + 0.5f), at + new Vector2(width - edge, MathF.Round(y) + 0.5f), Theme.Col(Line));
            y += Theme.Px(5);
        }

        private void Right(float size, uint color, string text) => Text(width - edge - Theme.TextWidth(text, size), size, color, text);

        private void Text(float x, float size, uint color, string text, float down = 0)
        {
            if (!draw.IsNull) Theme.DrawText(draw, at + new Vector2(x, y + down), size, Theme.Col(color), text);
        }
    }
}
