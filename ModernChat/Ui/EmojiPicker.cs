using System.Numerics;
using Dalamud.Bindings.ImGui;
using ModernChat.Core;

namespace ModernChat.Ui;

public sealed class EmojiPicker(IChatHost host, string id)
{
    private Action<EmojiInfo>? picked;
    private bool open;
    private string search = "";
    private string? jump;

    public static readonly string[] Quick = ["+1", "heart", "joy", "open_mouth", "cry", "tada"];

    public void Open(Action<EmojiInfo> onPick)
    {
        picked = onPick;
        search = "";
        open = true;
    }

    /// <summary>Call once a frame from the window that owns it.</summary>
    public void Draw()
    {
        if (open) ImGui.OpenPopup(id);
        var cell = Theme.Px(27);
        const int columns = 9;
        ImGui.SetNextWindowSize(new Vector2(cell * columns + Theme.Px(22), Theme.Px(260)));
        if (!ImGui.BeginPopup(id)) return;
        ImGui.SetNextItemWidth(-1);
        if (open) ImGui.SetKeyboardFocusHere();
        open = false;
        ImGui.InputTextWithHint("##search", "Search emoji", ref search, 40);

        if (search.Length == 0)
            foreach (var category in Emoji.Categories)
            {
                var first = Emoji.All.First(e => e.Category == category);
                var at = ImGui.GetCursorScreenPos();
                if (ImGui.InvisibleButton(category, new Vector2(Theme.Px(24)))) jump = category;
                if (ImGui.IsItemHovered())
                {
                    ImGui.GetWindowDrawList().AddRectFilled(at, at + new Vector2(Theme.Px(24)), Theme.Col(Theme.Raised), Theme.Px(6));
                    Theme.Tip(category);
                }

                Theme.DrawEmoji(host, ImGui.GetWindowDrawList(), first, at + new Vector2(Theme.Px(3)), Theme.Px(18));
                ImGui.SameLine(0, Theme.Px(4));
            }

        ImGui.NewLine();
        ImGui.BeginChild("##grid", Vector2.Zero);
        if (search.Length > 0) Grid(Emoji.Search(search).Take(200).ToList(), cell, columns);
        else
        {
            var recent = host.Settings.RecentEmoji.Select(Emoji.Find).OfType<EmojiInfo>().ToList();
            if (recent.Count > 0)
            {
                ImGui.TextDisabled("Used lately");
                Grid(recent, cell, columns);
            }

            foreach (var category in Emoji.Categories)
            {
                if (jump == category)
                {
                    ImGui.SetScrollHereY(0);
                    jump = null;
                }

                ImGui.TextDisabled(category);
                Grid(Emoji.All.Where(e => e.Category == category).ToList(), cell, columns);
            }
        }

        ImGui.EndChild();
        ImGui.EndPopup();
    }

    private void Grid(List<EmojiInfo> list, float cell, int columns)
    {
        // One space for the whole grid and only the rows in view drawn: there are almost two thousand.
        var start = ImGui.GetCursorScreenPos();
        var rows = (list.Count + columns - 1) / columns;
        ImGui.Dummy(new Vector2(cell * columns, rows * cell));
        var top = ImGui.GetWindowPos().Y;
        var bottom = top + ImGui.GetWindowHeight();
        var hovered = ImGui.IsWindowHovered();
        var draw = ImGui.GetWindowDrawList();
        for (var row = Math.Max(0, (int)((top - start.Y) / cell)); row < rows && start.Y + row * cell < bottom; row++)
            for (var i = row * columns; i < Math.Min(list.Count, (row + 1) * columns); i++)
            {
                var at = start + new Vector2(i % columns * cell, row * cell);
                if (hovered && Theme.Hit(at, at + new Vector2(cell)))
                {
                    draw.AddRectFilled(at, at + new Vector2(cell), Theme.Col(Theme.Raised), Theme.Px(6));
                    Theme.Hand();
                    Theme.Tip(list[i].Code);
                    if (ImGui.IsMouseClicked(ImGuiMouseButton.Left))
                    {
                        host.Settings.UsedEmoji(list[i].Name);
                        host.Save();
                        picked?.Invoke(list[i]);
                        if (!ImGui.GetIO().KeyShift) closing = true;
                    }
                }

                Theme.DrawEmoji(host, draw, list[i], at + new Vector2(Theme.Px(3)), Theme.Px(21));
            }

        if (!closing) return;
        closing = false;
        ImGui.CloseCurrentPopup();
    }

    private bool closing;
}
