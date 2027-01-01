using System.Numerics;
using Dalamud.Bindings.ImGui;
using ModernChat.Core;

namespace ModernChat.Ui;

public enum Page { Chat, Search }

/// <summary>The whole main window: sidebar on the left, a conversation or a page on the right.</summary>
public sealed class ChatView
{
    private readonly IChatHost host;
    private readonly Sidebar sidebar;
    private readonly ChatPane pane;
    private readonly SearchPage search;
    private readonly Splitter splitter;
    private TabSettings? tab;
    private PlayerId? person;

    public ChatView(IChatHost host)
    {
        this.host = host;
        sidebar = new Sidebar(host, this);
        pane = new ChatPane(host, Write);
        search = new SearchPage(host, this);
        splitter = new Splitter(host);
    }

    public Page Page { get; private set; }

    public Conversation Current => person is { } player ? host.Book.With(player) : host.Book.Tab(CurrentTab);

    private TabSettings CurrentTab => tab != null && host.Settings.Tabs.Contains(tab) && !tab.Closed ? tab : host.Settings.Tabs.FirstOrDefault(t => !t.Closed) ?? host.Settings.Tabs[0];

    /// <summary>Whether new lines in this conversation are being seen right now, given that the window is open.</summary>
    public bool IsReading(Conversation conversation) => Page == Page.Chat && pane.AtBottom && conversation == Current;

    /// <summary>Whether the direct messages with someone are open.</summary>
    public bool IsDirect => Page == Page.Chat && person != null;

    public bool IsShown(Conversation conversation) => Page == Page.Chat && conversation == Current;

    /// <summary>Reading a tab leaves the keyboard with the game; opening a person is for writing to them.</summary>
    public void Show(TabSettings which)
    {
        if (which.Closed)
        {
            which.Closed = false;
            host.Save();
        }

        Go(() => (tab, person) = (which, null));
    }

    public bool Typing => pane.Composer.Active;
    public Composer Composer => pane.Composer;

    public void Show(PlayerId player) => Show(player, true);

    /// <summary>Starts writing to someone, here or in a window of their own.</summary>
    public void Write(PlayerId player)
    {
        if (host.Settings.PopOutTells) host.ShowPerson(player);
        else Show(player);
    }

    /// <param name="type">Take the keyboard to write to them.</param>
    public void Show(PlayerId player, bool type)
    {
        if (host.Settings.Person(player)?.Closed == true)
        {
            host.Settings.EditPerson(player, p => p.Closed = false);
            host.Save();
        }

        host.Book.With(player);
        Go(() => person = player);
        if (type) pane.Composer.Focus();
    }

    private void Go(Action change)
    {
        change();
        Page = Page.Chat;
        ChatBook.Open(Current);
    }

    public void Closed(PlayerId player)
    {
        if (person == player) person = null;
    }

    public void Toggle(Page page) => Page = Page == page ? Page.Chat : page;

    /// <summary>Takes the keyboard after the game's own chat key was pressed.</summary>
    public void Type(string start = "", bool slash = true)
    {
        Page = Page.Chat;
        pane.Composer.OpenFromKey(start, slash);
    }

    public void OpenSearch(PlayerId? only)
    {
        search.Only = only;
        Page = Page.Search;
    }

    public void OpenCard(PlayerId player)
    {
        Show(player);
        pane.Card.Open(player);
    }

    public void Draw()
    {
        var s = host.Settings;
        var at = ImGui.GetWindowPos();
        var size = ImGui.GetWindowSize();
        var side = Splitter.Side(s.TabsWidth, size.X);
        Theme.DrawRail(at, side, size.Y);

        ImGui.SetCursorPos(Vector2.Zero);
        sidebar.Draw(new Vector2(side, size.Y));
        ImGui.SetCursorPos(new Vector2(side, 0));
        ImGui.BeginChild("##right", new Vector2(size.X - side, size.Y), false, ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse);
        switch (Page)
        {
            case Page.Search: search.Draw(); break;
            default:
                if (pane.AtBottom) ChatBook.Read(Current);
                pane.Draw(Current, person == null ? CurrentTab : null, false);
                break;
        }

        ImGui.EndChild();
        splitter.Draw(at, side, size.Y, w => s.TabsWidth = w);
    }

    /// <summary>The heading of a page that isn't a conversation.</summary>
    internal static void PageHeader(IChatHost host, string title, string icon, string tip, Action back, bool right = false)
    {
        var at = ImGui.GetCursorScreenPos();
        var width = ImGui.GetContentRegionAvail().X;
        var height = Theme.Px(22);
        var draw = ImGui.GetWindowDrawList();
        var text = Theme.Text;
        // It is the title bar of a window of its own then.
        if (right && Theme.TitleBar is var (active, other))
        {
            var bar = ImGui.IsWindowFocused(ImGuiFocusedFlags.RootAndChildWindows) ? active : other;
            draw.AddRectFilled(at + new Vector2(Theme.Edge), at + new Vector2(width - Theme.Edge, height), Theme.Col(bar.Rgb, bar.Alpha), Theme.Rounding, ImDrawFlags.RoundCornersTop);
            text = Contrast.Ensure(text, bar.On(Theme.Back));
        }
        else draw.AddLine(at + new Vector2(0, height - 1), at + new Vector2(width, height - 1), Theme.Col(Theme.Line));
        ImGui.SetCursorScreenPos(at + new Vector2(right ? width - Theme.Px(22) : Theme.Px(2), 1));
        if (Theme.IconButton(host, "##back", icon, tip)) back();
        Theme.DrawText(draw, at + new Vector2(Theme.Px(right ? 6 : 26), Theme.Px(1.5f)), Theme.Px(15), Theme.Col(text), title);
        ImGui.SetCursorScreenPos(at + new Vector2(0, height));
    }
}
