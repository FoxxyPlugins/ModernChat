using System.Numerics;
using Dalamud.Bindings.ImGui;
using ModernChat.Core;

namespace ModernChat.Ui;

/// <summary>A list above the chat line to pick from, while the keyboard stays in the box.</summary>
/// <param name="id">The name of its window.</param>
public sealed class PickList(string id)
{
    private const int MostRows = 9;
    // What is on screen, line by line: a heading, or the number of a suggestion.
    private readonly List<(string Heading, int Item)> rows = [];
    private int chosen, first, shown;
    private (Vector2 Min, Vector2 Max) place;
    private int drawnAt;

    public Suggestions? Found { get; private set; }

    /// <summary>The number of the marked one, if there is any.</summary>
    public int? Chosen => Found is { Items.Count: > 0 } ? chosen : null;

    /// <summary>A click on the list, which takes the keyboard from the box before the list is drawn.</summary>
    public bool Pressed => Found != null && drawnAt >= ImGui.GetFrameCount() - 1 && ImGui.IsMouseClicked(ImGuiMouseButton.Left) && Theme.Hit(place.Min, place.Max);

    /// <param name="fresh">For another text: the mark goes back to the first one. Otherwise it stays on the same one.</param>
    public void Show(Suggestions? found, bool fresh)
    {
        var kept = !fresh && Chosen is { } mark ? Found!.Items[mark].Text : null;
        Found = found;
        if (fresh) (chosen, first) = (0, 0);
        rows.Clear();
        if (found == null) return;
        var heading = "";
        for (var i = 0; i < found.Items.Count; i++)
        {
            var item = found.Items[i];
            if (item.Heading != heading) rows.Add((heading = item.Heading, -1));
            rows.Add(("", i));
            if (item.Text == kept) chosen = i;
        }

        chosen = Math.Clamp(chosen, 0, Math.Max(0, found.Items.Count - 1));
    }

    /// <summary>Up and down move the mark. False when they are free for something else.</summary>
    public bool Keys()
    {
        var by = ImGui.IsKeyPressed(ImGuiKey.UpArrow) ? -1 : ImGui.IsKeyPressed(ImGuiKey.DownArrow) ? 1 : 0;
        if (by == 0 || Chosen == null) return false;
        chosen = (chosen + by + Found!.Items.Count) % Found.Items.Count;
        var row = rows.FindIndex(r => r.Item == chosen);
        // The heading above the first one comes along.
        var top = row > 0 && rows[row - 1].Item < 0 ? row - 1 : row;
        if (top < first) first = top;
        else if (row >= first + shown) first = row - shown + 1;
        return true;
    }

    /// <param name="min">The box it belongs to.</param>
    /// <returns>The number of the one that was clicked.</returns>
    public int? Draw(Vector2 min, Vector2 max)
    {
        if (Found == null) return null;
        var (from, to) = Menus.Screen(min);
        var (row, text, small, pad) = (Theme.Px(19), Theme.Px(14), Theme.Px(12), Theme.Px(3));
        var width = MathF.Min(Math.Clamp(max.X - min.X, Theme.Px(300), Theme.Px(460)), to.X - from.X);
        var notes = rows.Count == 0 ? Theme.Wrap(Found!.Note, width - Theme.Px(14), small) : [];
        var count = Math.Max(rows.Count, notes.Count);
        // Above the line, or below it where there is more room.
        var gap = Theme.Px(3);
        var (above, below) = (min.Y - from.Y - gap, to.Y - max.Y - gap);
        var up = above >= Math.Min(count, MostRows) * row + pad * 2 || above >= below;
        shown = Math.Clamp((int)(((up ? above : below) - pad * 2) / row), 1, Math.Min(count, MostRows));
        var size = new Vector2(width, shown * row + pad * 2);
        var at = new Vector2(Math.Clamp(min.X, from.X, MathF.Max(from.X, to.X - width)), up ? min.Y - gap - size.Y : max.Y + gap);
        place = (at, at + size);
        drawnAt = ImGui.GetFrameCount();

        ImGui.SetNextWindowPos(at);
        ImGui.SetNextWindowSize(size);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowMinSize, Vector2.One);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, Theme.Px(4));
        ImGui.PushStyleColor(ImGuiCol.WindowBg, Theme.Vec(Theme.Surface));
        // A window of its own, so that clicks and the wheel don't reach what is under it.
        ImGui.Begin(id, ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.NoFocusOnAppearing
            | ImGuiWindowFlags.NoNav | ImGuiWindowFlags.NoScrollWithMouse | ImGuiWindowFlags.NoDocking);
        ImGuiP.BringWindowToDisplayFront(ImGuiP.GetCurrentWindow());
        ImGui.PopStyleColor();
        ImGui.PopStyleVar(3);
        var draw = ImGui.GetWindowDrawList();
        var over = Theme.Hit(at, at + size);
        int? picked = null;
        string? tip = null;
        if (rows.Count == 0)
            for (var i = 0; i < shown; i++) Theme.DrawText(draw, at + new Vector2(Theme.Px(7), pad + i * row + Theme.Px(2)), small, Theme.Col(Theme.Muted), notes[i]);
        else
        {
            if (over) first -= (int)MathF.Round(ImGui.GetIO().MouseWheel * 3);
            first = Math.Clamp(first, 0, rows.Count - shown);
            var visible = rows.Skip(first).Take(shown).ToList();
            var items = Found!.Items;
            var names = MathF.Min(width * 0.55f, visible.Where(r => r.Item >= 0).Select(r => Theme.TextWidth(items[r.Item].Label, text)).DefaultIfEmpty().Max());
            for (var i = 0; i < visible.Count; i++)
            {
                var y = at.Y + pad + i * row;
                var left = at.X + pad;
                var right = at.X + width - pad - (rows.Count > shown ? Theme.Px(6) : 0);
                if (visible[i].Item < 0)
                {
                    Theme.DrawText(draw, new Vector2(left + Theme.Px(4), y + Theme.Px(3)), small, Theme.Col(Theme.Accent), Theme.Fit(visible[i].Heading, right - left - Theme.Px(8), small));
                    continue;
                }

                var item = items[visible[i].Item];
                var hovered = over && Theme.Hit(new Vector2(left, y), new Vector2(right, y + row));
                var marked = visible[i].Item == chosen;
                if (marked || hovered) draw.AddRectFilled(new Vector2(left, y), new Vector2(right, y + row), marked ? Theme.Col(Theme.Raised) : Theme.Col(Theme.Raised, 0.6f), Theme.Bend(3));
                var x = left + Theme.Px(item.Heading.Length > 0 ? 10 : 4);
                right -= Theme.Px(5);
                if (marked)
                {
                    right -= Theme.TextWidth("Tab", small);
                    Theme.DrawText(draw, new Vector2(right, y + Theme.Px(3)), small, Theme.Col(Theme.Accent), "Tab");
                    right -= Theme.Px(8);
                }

                if (item.Tag.Length > 0)
                {
                    var tag = Theme.Fit(item.Tag, width * 0.3f, small);
                    right -= Theme.TextWidth(tag, small);
                    Theme.DrawText(draw, new Vector2(right, y + Theme.Px(3)), small, Theme.Col(Theme.Faint), tag);
                    right -= Theme.Px(8);
                }

                // With nothing to say about it, the name can have all the room.
                var label = Theme.Fit(item.Label, item.Help.Length > 0 ? names : right - x, text);
                Theme.DrawText(draw, new Vector2(x, y + Theme.Px(1.5f)), text, Theme.Col(Theme.Text), label);
                x += names + Theme.Px(10);
                var help = item.Help.Length > 0 && right - x > Theme.Px(24) ? Theme.Fit(item.Help, right - x, small) : "";
                Theme.DrawText(draw, new Vector2(x, y + Theme.Px(3)), small, Theme.Col(Theme.Muted), help);
                if (!hovered) continue;
                Theme.Hand();
                if (help != item.Help) tip = item.Help;
                else if (label != item.Label) tip = item.Label;
                if (ImGui.IsMouseClicked(ImGuiMouseButton.Left)) picked = visible[i].Item;
            }

            if (rows.Count > shown)
            {
                var track = size.Y - pad * 2;
                var thumb = MathF.Max(Theme.Px(14), track * shown / rows.Count);
                var top = at.Y + pad + (track - thumb) * first / (rows.Count - shown);
                draw.AddRectFilled(new Vector2(at.X + width - Theme.Px(6), top), new Vector2(at.X + width - Theme.Px(3), top + thumb), Theme.Col(Theme.Faint), Theme.Px(2));
            }
        }

        ImGui.End();
        if (tip != null) Theme.Tip(tip);
        return picked;
    }
}
