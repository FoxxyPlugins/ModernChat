using System.Numerics;
using Dalamud.Bindings.ImGui;
using ModernChat.Core;

namespace ModernChat.Ui;

/// <summary>The left side: combined tabs on top, people below a line, buttons at the bottom. One short row each.</summary>
public sealed class Sidebar(IChatHost host, ChatView view)
{
    private readonly PeoplePicker people = new(host), members = new(host);
    private readonly List<PlayerId> chosen = [];
    private bool openNew, openGroup;
    private Vector2 at, size;

    public void Draw(Vector2 size)
    {
        ImGui.BeginChild("##sidebar", size, false, ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse);
        var foot = Theme.Px(22);
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, Vector2.Zero);
        ImGui.SetCursorPos(new Vector2(Theme.Px(2), Theme.Px(2)));
        ImGui.BeginChild("##list", new Vector2(size.X - Theme.Px(4), size.Y - foot - Theme.Px(2)), false, ImGuiWindowFlags.NoScrollbar);
        foreach (var tab in host.Settings.Tabs.Where(t => !t.Closed).ToList()) TabRow(tab);
        var direct = host.Book.Sidebar().ToList();
        if (direct.Count > 0)
        {
            var at = ImGui.GetCursorScreenPos() + new Vector2(Theme.Px(4), Theme.Px(3));
            ImGui.GetWindowDrawList().AddLine(at, at + new Vector2(ImGui.GetContentRegionAvail().X - Theme.Px(8), 0), Theme.Col(Theme.Line));
            ImGui.Dummy(new Vector2(0, Theme.Px(6)));
        }

        foreach (var conversation in direct) PersonRow(conversation);
        ImGui.EndChild();
        ImGui.PopStyleVar();
        Buttons(size, foot);
        ImGui.EndChild();
    }

    private void Buttons(Vector2 size, float height)
    {
        // As many as fit; the first ones matter most.
        var room = (int)((size.X - Theme.Px(2)) / Theme.Px(20));
        ImGui.SetCursorPos(new Vector2(Theme.Px(2), size.Y - height + 1));
        if (Theme.IconButton(host, "##settings", Icons.Gear, "Settings")) host.ShowSettings();
        ImGui.SameLine(0, 0);
        if (Theme.IconButton(host, "##add", Icons.Plus, "Message someone, start a group chat, or add a tab")) ImGui.OpenPopup("##addmenu");
        if (ImGui.BeginPopup("##addmenu"))
        {
            if (ImGui.Selectable("Message someone")) openNew = true;
            if (ImGui.Selectable("Group chat")) openGroup = true;
            if (ImGui.Selectable("New tab")) host.ShowSettings(NewTab());
            ImGui.EndPopup();
        }

        NewMessage();
        NewGroup();
        if (room < 3) return;
        ImGui.SetCursorPos(new Vector2(Theme.Px(42), size.Y - height + 1));
        if (Theme.IconButton(host, "##recent", Icons.Recent, "Recent messages: open someone's tab again")) ImGui.OpenPopup("##recentmenu");
        RecentMenu();
        if (room < 4) return;
        ImGui.SetCursorPos(new Vector2(Theme.Px(62), size.Y - height + 1));
        if (Theme.IconButton(host, "##history", Icons.Search, "Search saved messages", view.Page == Page.Search)) view.Toggle(Page.Search);
        if (room < 5) return;
        ImGui.SameLine(0, 0);
        if (!Theme.IconButton(host, "##streamer", Icons.Hidden, host.Settings.StreamerMode ? "Streamer mode: names are shown as initials" : "Hide names (streamer mode)", host.Settings.StreamerMode)) return;
        host.Settings.StreamerMode = !host.Settings.StreamerMode;
        host.Save();
    }

    private TabSettings NewTab()
    {
        var tab = new TabSettings { Channels = [Channel.FreeCompany], SendTo = Channel.FreeCompany };
        host.Settings.Tabs.Add(tab);
        host.Save();
        return tab;
    }

    /// <summary>The part all kinds of row share. True when clicked.</summary>
    internal static bool Row(string id, string name, uint color, bool selected, int unread, bool strong)
    {
        var at = ImGui.GetCursorScreenPos();
        var size = new Vector2(ImGui.GetContentRegionAvail().X, Theme.Px(19));
        var clicked = ImGui.InvisibleButton(id, size);
        var hovered = ImGui.IsItemHovered();
        var draw = ImGui.GetWindowDrawList();
        if (selected || hovered) draw.AddRectFilled(at, at + size, selected ? Theme.Col(Theme.Accent, 0.2f) : Theme.Col(Theme.Text, 0.06f), Theme.Px(3));
        var font = Theme.Px(15);
        var room = size.X - Theme.Px(8) - (unread > 0 ? Theme.Px(unread > 99 ? 32 : unread > 9 ? 25 : 18) : 0);
        var fitted = Theme.Fit(name, room, font);
        Theme.DrawText(draw, at + new Vector2(Theme.Px(4), 0), font, Theme.Col(color), fitted);
        if (unread > 0) Theme.DrawBadge(draw, at + new Vector2(size.X - Theme.Px(2), size.Y / 2), unread, strong);
        if (!hovered) return clicked;
        Theme.Hand();
        if (fitted != name) Theme.Tip(name);
        return clicked;
    }

    private void TabRow(TabSettings tab)
    {
        var conversation = host.Book.Tab(tab);
        var selected = view.IsShown(conversation);
        // Quiet badge for tabs, strong for direct messages: those are the ones waiting for an answer.
        if (Row(tab.Id, tab.Name, selected || conversation.Unread > 0 ? Theme.Text : Theme.Muted, selected, conversation.Unread, tab.Alert)) view.Show(tab);
        if (!ImGui.BeginPopupContextItem("##menu" + tab.Id)) return;
        // One always stays, so that there is something to show.
        ImGui.BeginDisabled(host.Settings.Tabs.Count(t => !t.Closed) == 1);
        if (ImGui.Selectable("Close"))
        {
            tab.Closed = true;
            host.Save();
        }

        ImGui.EndDisabled();
        ImGui.Separator();
        if (tab.Group && ImGui.Selectable("RP mode", tab.RpMode)) host.SetRpMode(tab, !tab.RpMode);
        if (tab.Group) ChatPane.Rename(host, tab);
        if (ImGui.Selectable("Edit tab")) host.ShowSettings(tab);
        if (ImGui.Selectable("Mark as read")) ChatBook.Read(conversation);
        if (ImGui.Selectable("Open in its own window")) host.PopOut(conversation);
        ImGui.EndPopup();
    }

    private void PersonRow(Conversation conversation)
    {
        var s = host.Settings;
        var player = conversation.With!.Value;
        var person = s.Person(player);
        var muted = person?.Alert == AlertRule.Never;
        if (Row(conversation.Id, Names.Display(s, player), Names.Color(s, player, Channel.Tell), view.IsShown(conversation), conversation.Unread, !muted)) view.Show(player);
        if (ImGui.IsItemClicked(ImGuiMouseButton.Middle)) Close(player);
        if (!ImGui.BeginPopupContextItem("##menu" + conversation.Id)) return;
        if (ImGui.Selectable("Close")) Close(player);
        ImGui.Separator();
        if (ImGui.Selectable(person?.Pinned == true ? "Unpin" : "Pin to the top")) Edit(player, p => p.Pinned = !p.Pinned);
        if (ImGui.Selectable("RP mode", person?.RpMode == true)) host.SetRpMode(player, person?.RpMode != true);
        PersonCard.CheckItem(host, player);
        if (ImGui.Selectable("Player options...")) view.OpenCard(player);
        if (ImGui.Selectable("Open in its own window")) host.PopOut(conversation);
        if (ImGui.Selectable("Mark as read")) ChatBook.Read(conversation);
        ImGui.EndPopup();
    }

    private void Edit(PlayerId player, Action<PersonSettings> edit)
    {
        host.Settings.EditPerson(player, edit);
        host.Save();
    }

    private void Close(PlayerId player)
    {
        Edit(player, p => p.Closed = true);
        view.Closed(player);
    }

    private void NewMessage()
    {
        if (openNew) ImGui.OpenPopup("##newdm");
        openNew = false;
        if (!ImGui.BeginPopup("##newdm")) return;
        if (people.Choose("Open") is { } player) Pick(player);
        ImGui.EndPopup();
    }

    /// <summary>Picks the people for a group chat. It starts as an ordinary tab; RP mode is a button there.</summary>
    private void NewGroup()
    {
        if (openGroup)
        {
            chosen.Clear();
            size = default;
            ImGui.OpenPopup("##newgroup");
        }

        openGroup = false;
        // It grows with everyone added, and the chat is often at the bottom of the screen.
        var screen = ImGui.GetMainViewport();
        var over = at.Y + size.Y - screen.WorkPos.Y - screen.WorkSize.Y;
        if (size.Y > 0 && over > 0) ImGui.SetNextWindowPos(new Vector2(at.X, MathF.Max(screen.WorkPos.Y, at.Y - over)));
        if (!ImGui.BeginPopup("##newgroup")) return;
        (at, size) = (ImGui.GetWindowPos(), ImGui.GetWindowSize());
        ImGui.TextDisabled(chosen.Count == 0 ? "Who is in the group chat?" : "In the group chat:");
        foreach (var player in chosen.ToList())
        {
            ImGui.PushID(player.Key);
            if (Theme.IconButton(host, "##remove", Icons.Close, "Leave out")) chosen.Remove(player);
            ImGui.PopID();
            ImGui.SameLine(0, Theme.Px(2));
            ImGui.TextColored(Theme.Vec(Names.Color(host.Settings, player, Channel.Tell)), Names.Display(host.Settings, player));
        }

        ImGui.BeginDisabled(chosen.Count == 0);
        if (Theme.PrimaryButton("Start group chat"))
        {
            host.StartGroup(chosen.ToList(), false);
            ImGui.CloseCurrentPopup();
        }

        ImGui.EndDisabled();

        ImGui.Separator();
        if (chosen.Count >= SharedGroups.Most) ImGui.TextDisabled("That is as many as fit.");
        else if (members.Choose("Add", p => p == host.Me || chosen.Contains(p)) is { } who && who != host.Me && !chosen.Contains(who)) chosen.Add(who);
        ImGui.EndPopup();
    }

    private void RecentMenu()
    {
        if (!ImGui.BeginPopup("##recentmenu")) return;
        var closed = host.Settings.Tabs.Where(t => t.Closed).ToList();
        if (closed.Count > 0)
        {
            ImGui.TextDisabled("Closed tabs");
            foreach (var tab in closed)
                if (ImGui.Selectable($"{tab.Name}##{tab.Id}"))
                    view.Show(tab);
            ImGui.Separator();
        }

        ImGui.TextDisabled("Recent messages");
        if (people.Recent() is { } player) Pick(player);
        ImGui.EndPopup();
    }

    private void Pick(PlayerId player)
    {
        view.Show(player);
        ImGui.CloseCurrentPopup();
    }
}
