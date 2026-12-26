using System.Numerics;
using Dalamud.Bindings.ImGui;
using ModernChat.Core;

namespace ModernChat.Ui;

/// <summary>
/// The RP window: every person and group chat in RP mode has a tab, on the left as in the main window. With only one
/// of them there is no list, so that all the room goes to the story.
/// </summary>
public sealed class RpView
{
    /// <summary>One person, or one group chat.</summary>
    private sealed record Entry(PlayerId? Player, TabSettings? Group);

    private readonly IChatHost host;
    private readonly ChatPane pane;
    private readonly Splitter splitter;
    private readonly List<Entry> tabs = [];
    private Entry? current;

    public RpView(IChatHost host, Action<PlayerId> message)
    {
        this.host = host;
        splitter = new Splitter(host);
        pane = new ChatPane(host, message) { Large = true, OnClose = () => End(current) };
        pane.Composer.Lines = 4;
    }

    public Composer Composer => pane.Composer;
    /// <summary>Whose tab is open.</summary>
    public string Title => current?.Player is { } player ? Names.Display(host.Settings, player) : current?.Group?.Name ?? "";
    public bool IsEmpty => tabs.Count == 0;
    public bool Has(PlayerId player) => tabs.Any(t => t.Player == player);

    /// <summary>Whether the direct messages with someone show up in one of the tabs.</summary>
    public bool ShowsTells(PlayerId player) => tabs.Any(t => ShowsTells(t, player));

    /// <summary>Adds a tab, if it isn't there yet.</summary>
    /// <param name="show">Go to it. Otherwise only the first one is shown.</param>
    public void Open(PlayerId? player, TabSettings? group, bool show)
    {
        var tab = tabs.FirstOrDefault(t => t.Player == player && t.Group == group);
        if (tab == null) tabs.Add(tab = new Entry(player, group));
        if (show || current == null) Go(tab);
    }

    public void Close(PlayerId? player, TabSettings? group)
    {
        var at = tabs.FindIndex(t => t.Player == player && t.Group == group);
        if (at < 0) return;
        var shown = tabs[at] == current;
        tabs.RemoveAt(at);
        if (!shown) return;
        current = null;
        if (tabs.Count > 0) Go(tabs[Math.Min(at, tabs.Count - 1)]);
    }

    public void Clear()
    {
        tabs.Clear();
        current = null;
    }

    /// <summary>Group chats that were deleted go.</summary>
    public void Update()
    {
        foreach (var tab in tabs.Where(t => t.Group != null && !host.Settings.Tabs.Contains(t.Group)).ToList()) Close(null, tab.Group);
    }

    /// <summary>Goes to someone just written to, unless their messages are in view already or something is being typed.</summary>
    public void Follow(PlayerId player)
    {
        if (current == null || ShowsTells(current, player) || pane.Composer.Active) return;
        if (tabs.FirstOrDefault(t => t.Player == player) is { } tab) Go(tab);
    }

    // A direct message that is left out here has not been read.
    public bool IsReading(Conversation conversation) => current is { } tab && pane.AtBottom && (conversation.Rp
        ? tab.Group != null ? conversation.Id == tab.Group.Id : conversation.With == tab.Player
        : conversation.With is { } with && ShowsTells(tab, with));

    public void Draw()
    {
        if (current is not { } tab) return;
        var at = ImGui.GetWindowPos();
        var size = ImGui.GetWindowSize();
        var side = tabs.Count > 1 ? Splitter.Side(host.Settings.RpTabsWidth, size.X) : 0;
        if (side > 0)
        {
            ImGui.GetWindowDrawList().AddRectFilled(at + Vector2.One, at + new Vector2(side, size.Y - 1), Theme.Col(Theme.Rail, host.Settings.Opacity), Theme.Px(5), ImDrawFlags.RoundCornersLeft);
            ImGui.SetCursorPos(new Vector2(Theme.Px(2), Theme.Px(2)));
            ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, Vector2.Zero);
            ImGui.BeginChild("##rptabs", new Vector2(side - Theme.Px(4), size.Y - Theme.Px(4)), false, ImGuiWindowFlags.NoScrollbar);
            foreach (var each in tabs.ToList()) Row(each);
            ImGui.EndChild();
            ImGui.PopStyleVar();
        }

        // A click may have changed or closed it.
        tab = current ?? tab;
        ImGui.SetCursorPos(new Vector2(side, 0));
        ImGui.BeginChild("##rpright", new Vector2(size.X - side, size.Y), false, ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse);
        var conversation = Of(tab);
        if (IsReading(conversation)) ChatBook.Read(conversation);
        if (tab.Player is { } player && host.Book.With(player) is var direct && IsReading(direct)) ChatBook.Read(direct);
        pane.Draw(conversation, tab.Group, true);
        ImGui.EndChild();
        if (side > 0) splitter.Draw(at, side, size.Y, w => host.Settings.RpTabsWidth = w);
    }

    private void Row(Entry tab)
    {
        var s = host.Settings;
        var conversation = Of(tab);
        var name = tab.Player is { } player ? Names.Display(s, player) : tab.Group!.Name;
        var color = tab.Player is { } person ? Names.Color(s, person, Channel.Tell) : tab == current || conversation.Unread > 0 ? Theme.Text : Theme.Muted;
        if (Sidebar.Row(conversation.Id, name, color, tab == current, conversation.Unread, true)) Go(tab);
        if (ImGui.IsItemClicked(ImGuiMouseButton.Middle)) End(tab);
        if (!ImGui.BeginPopupContextItem("##menu" + conversation.Id)) return;
        if (tab.Group is { } group) ChatPane.Rename(host, group);
        if (ImGui.Selectable("Close")) End(tab);
        if (ImGui.Selectable("Mark as read")) ChatBook.Read(conversation);
        ImGui.EndPopup();
    }

    /// <summary>Ends RP mode for one tab. The others stay.</summary>
    private void End(Entry? tab)
    {
        if (tab?.Group is { } group) host.SetRpMode(group, false);
        else if (tab?.Player is { } player) host.SetRpMode(player, false);
    }

    private void Go(Entry tab)
    {
        current = tab;
        ChatBook.Open(Of(tab));
    }

    private Conversation Of(Entry tab) => tab.Group != null ? host.Book.Tab(tab.Group) : host.Book.Rp(tab.Player!.Value);

    private bool ShowsTells(Entry tab, PlayerId player) =>
        tab.Group?.ShowsTells(player) ?? tab.Player == player && host.Settings.Person(player)?.RpHidden.HasFlag(RpLines.Tell) != true;
}
