using System.Numerics;
using Dalamud.Bindings.ImGui;
using ModernChat.Core;

namespace ModernChat.Ui;

/// <summary>Finds messages in everything that was said, or only in some channels.</summary>
public sealed class SearchPage(IChatHost host, ChatView view)
{
    private readonly HashSet<Channel> filters = [];
    private string text = "";
    private ChatSearch? asked;
    private List<ChatLine>? hits;
    private bool typing;
    private bool fresh;

    public PlayerId? Only
    {
        get;
        set
        {
            field = value;
            (asked, hits) = (null, null);
        }
    }

    public void Draw()
    {
        ChatView.PageHeader(host, "Search", Icons.Back, "Back to chat", () => view.Toggle(Page.Search));
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(Theme.Px(6), Theme.Px(5)));
        ImGui.BeginChild("##search", Vector2.Zero, false, ImGuiWindowFlags.AlwaysUseWindowPadding);
        ImGui.PopStyleVar();
        Box();

        if (Only is { } only)
        {
            ImGui.PushTextWrapPos(0);
            ImGui.TextDisabled($"Only messages with {Names.Full(host.Settings, only)}.");
            ImGui.PopTextWrapPos();
            ImGui.SameLine();
            if (ImGui.GetContentRegionAvail().X < ButtonWidth("Search everyone")) ImGui.NewLine();
            if (ImGui.SmallButton(ImGui.GetContentRegionAvail().X < ButtonWidth("Search everyone") ? "Everyone" : "Search everyone")) Only = null;
        }

        if (asked is { } search)
        {
            if (hits == null) ImGui.TextDisabled("Searching...");
            else if (hits.Count == 0) Note($"No messages with \"{search.Text}\"{(search.Only.Count == 0 ? "" : " in " + Listed(search.Only))}.");
            else
            {
                // Scrolls on its own, so that the box and its filters stay in view.
                ImGui.BeginChild("##hits", Vector2.Zero);
                if (fresh) ImGui.SetScrollY(0);
                fresh = false;
                for (var i = 0; i < hits.Count; i++) Hit(hits[i], i);
                if (hits.Count == ChatSearch.Most) Note($"These are the newest {ChatSearch.Most}. More words or a filter find older ones.");
                ImGui.EndChild();
            }
        }

        ImGui.EndChild();
    }

    /// <summary>The box to type in with the filters inside it, on a line of their own where it is narrow, and the button.</summary>
    private void Box()
    {
        // The button is as wide as its text, which depends on the font. In a very narrow window it goes below the box.
        var room = ImGui.GetContentRegionAvail().X;
        var beside = room - ButtonWidth("Search") - ImGui.GetStyle().ItemSpacing.X;
        var width = beside >= Theme.Px(60) ? beside : room;
        var chips = ChatSearch.Filters.Sum(c => Theme.ChipWidth(c.Info().Short) + Theme.Px(3));
        var inline = width - chips >= Theme.Px(140);
        var line = ImGui.GetFrameHeight();
        var row = Theme.Px(21);
        var lines = inline ? 1 : Rows(width - Theme.Px(6));
        var min = ImGui.GetCursorScreenPos();
        var max = min + new Vector2(width, inline ? line : line + row * lines);
        var draw = ImGui.GetWindowDrawList();
        draw.AddRectFilled(min, max, Theme.Col(Theme.Surface), Theme.Bend(4));
        draw.AddRect(min, max, typing ? Theme.Col(Theme.Accent, 0.7f) : Theme.Col(Theme.Line), Theme.Bend(4));

        ImGui.PushStyleColor(ImGuiCol.FrameBg, 0);
        ImGui.PushStyleColor(ImGuiCol.FrameBgHovered, 0);
        ImGui.PushStyleColor(ImGuiCol.FrameBgActive, 0);
        ImGui.SetNextItemWidth(inline ? width - chips : width);
        if (ImGui.IsWindowAppearing()) ImGui.SetKeyboardFocusHere();
        var go = ImGui.InputTextWithHint("##text", filters.Count == 0 ? "Search everything" : "Search " + Listed(filters), ref text, 100, ImGuiInputTextFlags.EnterReturnsTrue);
        typing = ImGui.IsItemActive();
        ImGui.PopStyleColor(3);

        var at = inline ? new Vector2(max.X - chips, min.Y + (line - Theme.Px(20)) / 2) : new Vector2(min.X + Theme.Px(4), min.Y + line - Theme.Px(1));
        var start = at.X;
        foreach (var channel in ChatSearch.Filters)
        {
            var info = channel.Info();
            var wide = Theme.ChipWidth(info.Short) + Theme.Px(3);
            if (!inline && at.X > start && at.X + wide > max.X) at = new Vector2(start, at.Y + row);
            ImGui.SetCursorScreenPos(at);
            var on = filters.Contains(channel);
            if (Theme.Chip(host, info.Short, on, host.Settings.ColorOf(channel), on ? "Click to take this filter off" : $"Only {info.Name}. You can pick several."))
            {
                if (!filters.Remove(channel)) filters.Add(channel);
                if (asked != null) go = true;
            }

            at.X += wide;
        }

        // Next to the box at its top, or below it.
        ImGui.SetCursorScreenPos(width < room ? new Vector2(max.X + ImGui.GetStyle().ItemSpacing.X, min.Y) : new Vector2(min.X, max.Y + ImGui.GetStyle().ItemSpacing.Y));
        if (Theme.PrimaryButton("Search")) go = true;
        if (width < room)
        {
            ImGui.SetCursorScreenPos(min);
            ImGui.Dummy(max - min);
        }

        if (go) Search();
    }

    private static int Rows(float width)
    {
        var (rows, x) = (1, 0f);
        foreach (var channel in ChatSearch.Filters)
        {
            var wide = Theme.ChipWidth(channel.Info().Short) + Theme.Px(3);
            if (x > 0 && x + wide > width) (rows, x) = (rows + 1, 0);
            x += wide;
        }

        return rows;
    }

    private void Search()
    {
        if (text.Trim().Length == 0) return;
        var search = new ChatSearch(text.Trim(), [.. filters], Only);
        (asked, hits) = (search, null);
        // Only the last one asked for counts: a filter can change while an earlier search is on its way.
        host.Search(search, found =>
        {
            if (ReferenceEquals(asked, search)) (hits, fresh) = (found, true);
        });
    }

    private static string Listed(IReadOnlyCollection<Channel> channels) => string.Join(", ", ChatSearch.Filters.Where(channels.Contains).Select(c => c.Info().Short));

    private static void Note(string note)
    {
        ImGui.PushTextWrapPos(0);
        ImGui.TextDisabled(note);
        ImGui.PopTextWrapPos();
    }

    private static float ButtonWidth(string label) => ImGui.CalcTextSize(label).X + ImGui.GetStyle().FramePadding.X * 2;

    private void Hit(ChatLine line, int index)
    {
        var s = host.Settings;
        var at = ImGui.GetCursorScreenPos();
        var size = new Vector2(ImGui.GetContentRegionAvail().X, Theme.Px(36));
        var direct = line is { Channel: Channel.Tell, Group: null, With: not null };
        var tab = direct ? null : ChatSearch.TabFor(s.Tabs, line);
        var clicked = ImGui.InvisibleButton($"##hit{index}", size);
        var over = ImGui.IsItemHovered();
        // Far down the list nothing has to be drawn.
        if (!ImGui.IsItemVisible()) return;
        if (clicked && direct) view.Show(line.With!.Value);
        else if (clicked && tab != null) view.Show(tab);
        var draw = ImGui.GetWindowDrawList();
        draw.AddRectFilled(at, at + size, Theme.Col(over ? Theme.Raised : Theme.Surface), Theme.Bend(4));
        if (over)
        {
            if (direct || tab != null) Theme.Hand();
            Theme.Tip(Markdown.Split(line.Text));
        }

        var when = line.Time.LocalDateTime.ToString(s.Clock24 ? "d MMM yyyy HH:mm" : "d MMM yyyy h:mm tt", System.Globalization.CultureInfo.InvariantCulture);
        // The day alone where there is no room for more.
        if (size.X - Theme.TextWidth(when, Theme.Px(13)) < Theme.Px(90)) when = line.Time.LocalDateTime.ToString("d MMM", System.Globalization.CultureInfo.InvariantCulture);
        var whenAt = size.X - Theme.TextWidth(when, Theme.Px(13)) - Theme.Px(6);
        Theme.DrawText(draw, at + new Vector2(whenAt, Theme.Px(2)), Theme.Px(13), Theme.Col(Theme.Faint), when);

        // A direct message is under the other person's name, whoever wrote it. Everything else is under its writer's, with where it was said.
        var who = direct ? line.With : line.Player;
        var place = direct ? "DM" : line.Group is { } code ? s.Shared(code)?.Name ?? "Group" : host.ShellName(line.Channel) is { Length: > 0 } shell ? shell : line.Channel.Info().Name;
        var tint = Theme.Col(Names.Tint(s, line.Channel));
        var x = Theme.Px(6);
        var name = who is { } player ? Names.Full(s, player) : line.Speaker;
        if (name.Length > 0)
        {
            name = Theme.Fit(name, MathF.Max(0, whenAt - x - Theme.Px(8)), Theme.Px(15));
            Theme.DrawText(draw, at + new Vector2(x, 0), Theme.Px(15), who is { } writer ? Theme.Col(Names.Color(s, writer, line.Channel)) : tint, name);
            x += Theme.TextWidth(name, Theme.Px(15)) + Theme.Px(6);
        }

        if (whenAt - x > Theme.Px(24)) Theme.DrawText(draw, at + new Vector2(x, Theme.Px(2)), Theme.Px(13), tint, Theme.Fit(place, whenAt - x - Theme.Px(8), Theme.Px(13)));
        Theme.DrawText(draw, at + new Vector2(Theme.Px(6), Theme.Px(17)), Theme.Px(15), Theme.Col(Theme.Text), Theme.Fit((direct && line.Own ? "You: " : "") + Markdown.Plain(line), size.X - Theme.Px(12), Theme.Px(15)));
    }
}
