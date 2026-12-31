using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using ModernChat.Core;
using ModernChat.Ui;

namespace ModernChat;

/// <summary>A window with ModernChat's look and no title bar: its own heading moves and closes it.</summary>
public abstract class ChatWindow : Window
{
    protected PluginHost Host { get; }
    private readonly Corner corner = new();
    private IDisposable? font, theme;
    private DateTime drawn;
    private bool docked;

    protected ChatWindow(string name, PluginHost host, Vector2 size, Vector2 smallest)
        : base(name, ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse | ImGuiWindowFlags.NoCollapse)
    {
        Host = host;
        Size = size;
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints { MinimumSize = smallest, MaximumSize = new Vector2(4000) };
        // A chat window stays put when Escape closes the game's own windows.
        RespectCloseHotkey = false;
    }

    /// <summary>Really on screen, not only open: the game hides windows in cutscenes.</summary>
    public bool Visible => IsOpen && DateTime.UtcNow - drawn < TimeSpan.FromSeconds(0.5);

    public override void PreDraw()
    {
        font = Host.PushFont(Rp);
        theme = Theme.Push(Host.Settings);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        corner.Before();
    }

    public override void Draw()
    {
        ImGui.PopStyleVar();
        corner.After(true);
        padded = false;
        drawn = DateTime.UtcNow;
        Id = ImGuiP.GetCurrentWindow().ID;
        // A dock can be there without a sign of it, when the other window in it is closed.
        if (ImGui.IsWindowDocked() is var now && now != docked) Plugin.Log.Information("{Window} is {State}", GetType().Name, (docked = now) ? "docked" : "not docked any more");
        Content();
        if (InUse()) Host.InUse();
        if (Typing) Typed = DateTime.UtcNow;
        if ((Flags & (ImGuiWindowFlags.NoResize | ImGuiWindowFlags.AlwaysAutoResize)) == 0) Corner.Outline();
        if (Typing || (ImGui.IsMouseClicked(ImGuiMouseButton.Left) || ImGui.IsMouseClicked(ImGuiMouseButton.Right)) && ImGui.IsWindowHovered(ImGuiHoveredFlags.RootAndChildWindows | ImGuiHoveredFlags.AllowWhenBlockedByActiveItem)) Use();
    }

    /// <summary>ImGui's own id for it, once drawn.</summary>
    public uint Id { get; private set; }

    /// <summary>When it was last clicked or typed in.</summary>
    public DateTime Used { get; private set; }
    public void Use() => Used = DateTime.UtcNow;

    /// <summary>When its box last had the keyboard.</summary>
    public DateTime Typed { get; private set; }
    protected virtual bool Typing => false;

    /// <summary>Out of sight by itself for now, though it is open.</summary>
    protected virtual bool Hidden => false;
    private bool returning;

    /// <summary>Only there while a character is in the game: not on the title screen, at character select or while logging in.</summary>
    protected virtual bool NeedsCharacter => true;

    /// <summary>The next time it shows, the keyboard stays where it is.</summary>
    protected void ShowQuietly() => returning = true;

    public override bool DrawConditions()
    {
        if (Hidden || NeedsCharacter && Host.Me == null)
        {
            returning = true;
            return false;
        }

        // Coming back must not take the keyboard from what someone is typing elsewhere.
        if (returning) Flags |= ImGuiWindowFlags.NoFocusOnAppearing;
        return true;
    }

    /// <summary>Someone does something with it: types, moves the mouse over it, or has one of its menus open.</summary>
    private static bool InUse()
    {
        var io = ImGui.GetIO();
        if (ImGui.IsWindowHovered(ImGuiHoveredFlags.RootAndChildWindows | ImGuiHoveredFlags.AllowWhenBlockedByActiveItem | ImGuiHoveredFlags.AllowWhenBlockedByPopup)
            && (io.MouseDelta != Vector2.Zero || io.MouseWheel != 0 || ImGui.IsAnyMouseDown())) return true;
        return ImGui.IsWindowFocused(ImGuiFocusedFlags.RootAndChildWindows) && (ImGui.IsAnyItemActive() || ImGui.IsPopupOpen("", ImGuiPopupFlags.AnyPopup));
    }

    private bool padded = true;

    protected abstract void Content();

    /// <summary>Drawn in RP mode's own text size.</summary>
    protected virtual bool Rp => false;

    public override void PostDraw()
    {
        // When the window was not drawn, its padding is still waiting to be undone.
        if (padded)
        {
            ImGui.PopStyleVar();
            corner.After(false);
        }

        if (returning)
        {
            returning = false;
            Flags &= ~ImGuiWindowFlags.NoFocusOnAppearing;
        }

        padded = true;
        theme?.Dispose();
        font?.Dispose();
    }
}

public sealed class MainWindow(PluginHost host) : ChatWindow("ModernChat###ModernChatMain", host, new Vector2(480, 270), new Vector2(240, 120))
{
    public ChatView View { get; } = new(host);
    protected override bool Typing => View.Typing;
    protected override bool Hidden => Host.Hide is { Away: true } or { Idle: true };

    public override void Update()
    {
        // Starts where the game's own chat is: the bottom left corner.
        if (Position == null && ImGui.GetMainViewport().Size is { Y: > 400 } screen)
        {
            Position = new Vector2(12, screen.Y - 300 * Dalamud.Interface.Utility.ImGuiHelpers.GlobalScale - 30);
            PositionCondition = ImGuiCond.FirstUseEver;
        }

        const ImGuiWindowFlags locked = ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoResize;
        Flags = Host.Settings.LockWindow ? Flags | locked : Flags & ~locked;
    }

    protected override void Content() => View.Draw();
}

/// <summary>Settings have a window of their own, so the chat can stay small and show each change.</summary>
public sealed class SettingsWindow : ChatWindow
{
    public SettingsWindow(PluginHost host, ChatView view) : base("ModernChat settings###ModernChatSettings", host, new Vector2(440, 460), new Vector2(320, 240)) =>
        Page = new SettingsPage(host, view, () => IsOpen = false);

    public SettingsPage Page { get; }

    /// <summary>Dalamud's plugin list can open them on the title screen too.</summary>
    protected override bool NeedsCharacter => false;

    protected override void Content() => Page.Draw();
}

/// <summary>One conversation in a window of its own.</summary>
public sealed class PopoutWindow : ChatWindow
{
    private readonly ChatPane pane;
    private readonly TabSettings? tab;
    private readonly PlayerId? person;

    /// <summary>Which of the places for new windows it started in.</summary>
    public int Place { get; }

    /// <param name="quiet">Opened by itself, so the keyboard stays where it is.</param>
    public PopoutWindow(PluginHost host, TabSettings? tab, PlayerId? person, int place, bool quiet) : base($"ModernChat###ModernChat-{person?.Key ?? tab!.Id}", host, new Vector2(340, 240), new Vector2(200, 110))
    {
        (this.tab, this.person, Place) = (tab, person, place);
        if (quiet) ShowQuietly();
        pane = new ChatPane(host, host.ShowPerson) { OnClose = () => IsOpen = false };
        IsOpen = true;
    }

    protected override bool Hidden => Host.Hide is { Away: true } or { Idle: true };
    private Conversation Conversation => person is { } player ? Host.Book.With(player) : Host.Book.Tab(tab!);

    public bool Shows(Conversation conversation) => person != null ? conversation.With == person && !conversation.Rp : conversation.Id == tab!.Id;
    public bool IsReading(Conversation conversation) => Visible && pane.AtBottom && Shows(conversation);
    public Composer Composer => pane.Composer;
    private PopoutSettings? Chosen => Host.Settings.Popout(Conversation.Id);
    /// <summary>Whether there is a box to type in.</summary>
    public bool HasBox => Chosen?.NoBox != true;
    protected override bool Typing => HasBox && pane.Composer.Active;

    public override void Update()
    {
        if (tab != null && !Host.Settings.Tabs.Contains(tab))
        {
            IsOpen = false;
            return;
        }

        const ImGuiWindowFlags locked = ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoResize;
        Flags = Chosen?.Pinned == true ? Flags | locked : Flags & ~locked;
        if (Position != null || ImGui.GetMainViewport() is not { Size.Y: > 400 } screen) return;
        // Several at once start one beside the other, each with its heading in reach. A window that was moved before stays there.
        Position = screen.Pos + screen.Size * new Vector2(0.3f, 0.2f) + new Vector2(Place % 8 * 30, Place % 8 * 26 + Place / 8 * 8) * Dalamud.Interface.Utility.ImGuiHelpers.GlobalScale;
        PositionCondition = ImGuiCond.FirstUseEver;
    }

    protected override void Content()
    {
        var conversation = Conversation;
        if (pane.AtBottom) ChatBook.Read(conversation);
        pane.Draw(conversation, tab, true);
    }
}

/// <summary>RP mode: everything someone says and does, and the direct messages with them, in a larger window, with room to read and to write long posts.</summary>
public sealed class RpWindow(PluginHost host) : ChatWindow("RP###ModernChatRp", host, new Vector2(720, 480), new Vector2(300, 200))
{
    public RpView View { get; } = new(host, host.ShowPerson);
    protected override bool Rp => true;
    protected override bool Typing => View.Composer.Active;
    /// <summary>Not when idle: long posts take a while to read.</summary>
    protected override bool Hidden => Host.Hide.Away;

    public override void Update()
    {
        View.Update();
        if (View.IsEmpty) IsOpen = false;
        WindowName = $"ModernChat - RP Mode - {View.Title}###ModernChatRp";
        if (Position != null || ImGui.GetMainViewport().Size is not { Y: > 400 } screen) return;
        Position = screen * new Vector2(0.3f, 0.25f);
        PositionCondition = ImGuiCond.FirstUseEver;
    }

    protected override void Content() => View.Draw();
}

/// <summary>An invite to a group chat. It waits in the middle of the screen until it is answered.</summary>
public sealed class AskWindow : ChatWindow
{
    private static int number;
    public GroupInvite Invite { get; }

    public AskWindow(PluginHost host, GroupInvite invite) : base($"ModernChat###ModernChat-ask-{++number}", host, new Vector2(300, 90), Vector2.One)
    {
        Invite = invite;
        Size = null;
        Flags |= ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoFocusOnAppearing;
        BgAlpha = 1;
        IsOpen = true;
    }

    public override bool DrawConditions() => Host.IsNext(this) && base.DrawConditions();

    public override void Update()
    {
        if (Position != null) return;
        var screen = ImGui.GetMainViewport();
        Position = screen.Pos + screen.Size * new Vector2(0.4f, 0.3f);
        PositionCondition = ImGuiCond.Appearing;
    }

    protected override void Content()
    {
        if (AskPanel.Draw(Host, Invite) is not { } yes) return;
        IsOpen = false;
        Host.Answer(Invite, yes);
    }
}

/// <summary>What is new after an update, in the middle of the screen until it is closed.</summary>
public sealed class NewsWindow : ChatWindow
{
    public NewsWindow(PluginHost host) : base("ModernChat###ModernChat-news", host, new Vector2(300, 200), Vector2.One)
    {
        Size = null;
        Flags |= ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoSavedSettings;
        BgAlpha = 1;
        IsOpen = true;
    }

    public override void PreDraw()
    {
        base.PreDraw();
        var screen = ImGui.GetMainViewport();
        ImGui.SetNextWindowPos(screen.Pos + screen.Size / 2, ImGuiCond.Appearing, new Vector2(0.5f));
    }

    protected override void Content()
    {
        if (NewsPanel.Draw(Host)) IsOpen = false;
    }
}
