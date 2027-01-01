using System.Numerics;
using Dalamud.Bindings.ImGui;
using ModernChat.Core;

namespace ModernChat.Ui;

public sealed class EmojiPicker(IChatHost host, string id)
{
    private const int Columns = 9;
    private Action<EmojiInfo>? picked;
    private bool open, closing;
    private string search = "";
    private string? jump;
    private EmojiSource source;
    private (EmojiSource Source, int Version, List<(string Name, List<EmojiInfo> List)> Groups) shown = (default, -1, []);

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
        ImGui.SetNextWindowSize(new Vector2(cell * Columns + Theme.Px(22), Theme.Px(300)));
        if (!Menus.Begin(id)) return;
        ImGui.SetNextItemWidth(-1);
        if (open) ImGui.SetKeyboardFocusHere();
        open = false;
        ImGui.InputTextWithHint("##search", "Search all emoji and emotes", ref search, 40);

        if (search.Length == 0)
        {
            Sources();
            Categories();
        }

        ImGui.BeginChild(search.Length > 0 ? "##found" : $"##grid{source}", Vector2.Zero);
        if (search.Length > 0) Grid(Emoji.Search(search).Take(200).ToList(), cell);
        else
        {
            var recent = host.Settings.RecentEmoji.Select(Emoji.Find).OfType<EmojiInfo>().ToList();
            if (recent.Count > 0 && source == EmojiSource.Standard)
            {
                ImGui.TextDisabled("Used lately");
                Grid(recent, cell);
            }

            foreach (var (category, list) in Groups())
            {
                if (jump == category)
                {
                    ImGui.SetScrollY(ImGui.GetCursorPosY());
                    jump = null;
                }

                ImGui.TextDisabled(category);
                Grid(list, cell);
            }
        }

        ImGui.EndChild();
        ImGui.EndPopup();
    }

    /// <summary>Standard emoji, the game's and BetterTTV's, side by side.</summary>
    private void Sources()
    {
        var there = Enum.GetValues<EmojiSource>().Where(s => Emoji.From(s).Count > 0).ToList();
        if (!there.Contains(source)) source = EmojiSource.Standard;
        if (there.Count == 1) return;
        var width = ImGui.GetContentRegionAvail().X / there.Count;
        var start = ImGui.GetCursorScreenPos();
        var height = Theme.Px(20);
        var draw = ImGui.GetWindowDrawList();
        for (var i = 0; i < there.Count; i++)
        {
            var at = start + new Vector2(i * width, 0);
            ImGui.SetCursorScreenPos(at);
            if (ImGui.InvisibleButton($"##source{i}", new Vector2(width, height))) source = there[i];
            var on = there[i] == source;
            if (ImGui.IsItemHovered())
            {
                draw.AddRectFilled(at, at + new Vector2(width, height), Theme.Col(Theme.Raised), Theme.Bend(4));
                Theme.Hand();
            }

            var label = there[i] switch { EmojiSource.Game => "FFXIV", EmojiSource.BetterTtv => BetterTtv.Category, _ => "Emoji" };
            var size = Theme.Px(14);
            Theme.DrawText(draw, at + new Vector2((width - Theme.TextWidth(label, size)) / 2, Theme.Px(1)), size, Theme.Col(on ? Theme.Accent : Theme.Muted), label);
            if (on) draw.AddRectFilled(at + new Vector2(Theme.Px(6), height - Theme.Px(2)), at + new Vector2(width - Theme.Px(6), height), Theme.Col(Theme.Accent), Theme.Px(1));
        }
    }

    /// <summary>A small picture for each category, to go straight to it.</summary>
    private void Categories()
    {
        var groups = Groups();
        if (groups.Count < 2) return;
        var side = new Vector2(Theme.Px(24));
        for (var i = 0; i < groups.Count; i++)
        {
            var (category, list) = groups[i];
            if (i > 0) ImGui.SameLine(0, Theme.Px(4));
            var at = ImGui.GetCursorScreenPos();
            if (ImGui.InvisibleButton(category, side)) jump = category;
            if (ImGui.IsItemHovered())
            {
                ImGui.GetWindowDrawList().AddRectFilled(at, at + side, Theme.Col(Theme.Raised), Theme.Bend(6));
                Theme.Tip(category);
            }

            Theme.DrawEmoji(host, ImGui.GetWindowDrawList(), list[0], at + new Vector2(Theme.Px(3)), Theme.Px(18));
        }
    }

    private List<(string Name, List<EmojiInfo> List)> Groups()
    {
        if (shown.Source != source || shown.Version != Emoji.Version)
            shown = (source, Emoji.Version, Emoji.From(source).GroupBy(e => e.Category).Select(g => (g.Key, g.ToList())).ToList());
        return shown.Groups;
    }

    private void Grid(List<EmojiInfo> list, float cell)
    {
        // One space for the whole grid and only the rows in view drawn: there are almost two thousand.
        var start = ImGui.GetCursorScreenPos();
        var rows = (list.Count + Columns - 1) / Columns;
        ImGui.Dummy(new Vector2(cell * Columns, rows * cell));
        var top = ImGui.GetWindowPos().Y;
        var bottom = top + ImGui.GetWindowHeight();
        var hovered = ImGui.IsWindowHovered();
        var draw = ImGui.GetWindowDrawList();
        for (var row = Math.Max(0, (int)((top - start.Y) / cell)); row < rows && start.Y + row * cell < bottom; row++)
            for (var i = row * Columns; i < Math.Min(list.Count, (row + 1) * Columns); i++)
            {
                var at = start + new Vector2(i % Columns * cell, row * cell);
                if (hovered && Theme.Hit(at, at + new Vector2(cell)))
                {
                    draw.AddRectFilled(at, at + new Vector2(cell), Theme.Col(Theme.Raised), Theme.Bend(6));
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
}
