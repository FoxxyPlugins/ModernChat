using System.Numerics;
using Dalamud.Bindings.ImGui;
using ModernChat.Core;

namespace ModernChat.Ui;

/// <summary>What to choose someone with, inside a pop-up: a box for any name, your friends and the people you wrote with.</summary>
public sealed class PeoplePicker(IChatHost host)
{
    private string name = "";
    private bool showRecent;
    private PlayerId? picked;
    private Func<PlayerId, bool> without = _ => false;

    /// <summary>Only the people written with, the last one first. Gives back who was clicked.</summary>
    public PlayerId? Recent()
    {
        without = _ => false;
        RecentList("");
        return Taken();
    }

    /// <summary>Gives back who was chosen, when someone was.</summary>
    /// <param name="button">What the button next to the name box says.</param>
    /// <param name="leaveOut">Who not to list.</param>
    public PlayerId? Choose(string button, Func<PlayerId, bool>? leaveOut = null)
    {
        without = leaveOut ?? (_ => false);
        if (ImGui.IsWindowAppearing())
        {
            name = "";
            ImGui.SetKeyboardFocusHere();
        }

        ImGui.SetNextItemWidth(Theme.Px(200));
        var go = ImGui.InputTextWithHint("##name", "Name, or First Last@World", ref name, 60, ImGuiInputTextFlags.EnterReturnsTrue);
        var player = PlayerId.Parse(name);
        ImGui.SameLine();
        ImGui.BeginDisabled(player == null);
        go |= Theme.PrimaryButton(button);
        ImGui.EndDisabled();
        if (go && player != null)
        {
            picked = player;
            name = "";
        }

        if (Choice("Friends", !showRecent)) showRecent = false;
        ImGui.SameLine(0, 1);
        if (Choice("Recent messages", showRecent)) showRecent = true;
        if (!showRecent)
        {
            ImGui.SameLine();
            ImGui.SetCursorPosX(MathF.Max(ImGui.GetCursorPosX(), Theme.Px(238)));
            var updated = host.Friends.Updated is { } at ? $"Refresh. Last updated at {at.ToLocalTime().ToString(host.Settings.Clock24 ? "HH:mm:ss" : "h:mm:ss tt", System.Globalization.CultureInfo.InvariantCulture)}" : "Refresh";
            if (Theme.IconButton(host, "##refresh", Icons.Refresh, updated, host.Friends.Status == FriendStatus.Loading)) host.Friends.Want(DateTime.UtcNow, true);
        }

        if (showRecent) RecentList(name);
        else FriendsList(name);
        return Taken();
    }

    private PlayerId? Taken()
    {
        var who = picked;
        picked = null;
        return who;
    }

    private static bool Choice(string label, bool on)
    {
        ImGui.PushStyleColor(ImGuiCol.Button, on ? Theme.Vec(Theme.Accent, 0.18f) : Vector4.Zero);
        ImGui.PushStyleColor(ImGuiCol.Text, Theme.Vec(on ? Theme.Accent : Theme.Muted));
        var clicked = ImGui.Button(label);
        ImGui.PopStyleColor(2);
        return clicked;
    }

    private void RecentList(string filter)
    {
        var s = host.Settings;
        var people = host.Book.Recent().Where(p => !without(p.Player) && Matches(p.Player, filter)).ToList();
        People(people.Count, filter.Length > 0 ? "Nobody by that name." : "No messages yet.", i =>
        {
            var (player, last) = people[i];
            var at = last.LocalDateTime;
            var when = at.ToString(at.Date == DateTime.Today ? s.Clock24 ? "HH:mm" : "h:mm tt" : at.Year == DateTime.Today.Year ? "d MMM" : "d MMM yyyy", System.Globalization.CultureInfo.InvariantCulture);
            return (player, Names.Color(s, player, Channel.Tell), when, 0);
        });
    }

    private void FriendsList(string filter)
    {
        var list = host.Friends;
        list.Want(DateTime.UtcNow);
        var found = list.Friends.Where(f => !without(f.Player) && Matches(f.Player, filter)).ToList();
        var empty = filter.Length > 0 && list.Friends.Count > 0 ? "Nobody by that name."
            : list.Status == FriendStatus.Ready && list.Updated != null ? "Your friend list is empty." : "Loading your friends...";
        People(found.Count, empty, i =>
        {
            var friend = found[i];
            return (friend.Player, friend.Online ? Names.Color(host.Settings, friend.Player, Channel.Tell) : Theme.Faint, friend.Online ? "" : "offline", friend.Group);
        }, list.Friends.Any(f => f.Group > 0));
        var problem = list.Status switch
        {
            FriendStatus.Blocked => "Can't refresh in a duty or cutscene.",
            FriendStatus.Refused or FriendStatus.NoAnswer => "The game isn't answering. Trying again.",
            _ => null,
        };
        if (problem != null) ImGui.TextDisabled(problem);
    }

    private string GroupName(int group) =>
        host.Me is { } me && host.Settings.FriendGroups.TryGetValue(me.Key, out var names) && names.TryGetValue(group, out var name)
            ? name
            : $"Friend group {group}. Open the game's friend list once to load its name.";

    private bool Matches(PlayerId player, string filter) => filter.Trim() is not { Length: > 0 } text
        || player.Key.Contains(text, StringComparison.OrdinalIgnoreCase)
        || host.Settings.Person(player)?.Nickname.Contains(text, StringComparison.OrdinalIgnoreCase) == true;

    /// <summary>A scrolling list of names with something small on the right. A click picks one.</summary>
    private void People(int count, string empty, Func<int, (PlayerId Player, uint Color, string Note, int Group)> row, bool groups = false)
    {
        if (count == 0)
        {
            ImGui.TextDisabled(empty);
            return;
        }

        var height = Theme.Px(19);
        var font = Theme.Px(15);
        var left = Theme.Px(groups ? 20 : 4);
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, Vector2.Zero);
        var small = Theme.Px(12.5f);
        float NoteWidth(string note) => note.Length > 0 ? Theme.TextWidth(note, small) + Theme.Px(8) : 0;
        // As wide as the longest name, so that none is cut off.
        var widest = Enumerable.Range(0, count).Select(row).Max(r => left + Theme.TextWidth(Names.Full(host.Settings, r.Player), font) + NoteWidth(r.Note)) + Theme.Px(6);
        if (count > 10) widest += ImGui.GetStyle().ScrollbarSize;
        ImGui.BeginChild("##people", new Vector2(Math.Clamp(widest, Theme.Px(250), Theme.Px(480)), MathF.Min(count, 10) * height));
        var top = ImGui.GetScrollY();
        // Only the rows in view: a friend list can have two hundred.
        var first = Math.Max(0, (int)(top / height));
        var last = Math.Min(count, first + 12);
        ImGui.Dummy(new Vector2(1, first * height));
        for (var i = first; i < last; i++)
        {
            var (player, color, note, group) = row(i);
            var at = ImGui.GetCursorScreenPos();
            var width = ImGui.GetContentRegionAvail().X;
            var clicked = ImGui.InvisibleButton(player.Key, new Vector2(width, height));
            var draw = ImGui.GetWindowDrawList();
            if (ImGui.IsItemHovered())
            {
                draw.AddRectFilled(at, at + new Vector2(width, height), Theme.Col(Theme.Accent, 0.18f), Theme.Bend(3));
                Theme.Hand();
                if (group > 0 && ImGui.GetMousePos().X < at.X + left) Theme.Tip(GroupName(group));
                else if (!host.Settings.StreamerMode) Theme.Tip(player.Key);
            }

            var noteWidth = NoteWidth(note);
            if (group > 0) Theme.DrawGroup(draw, group, at + new Vector2(left / 2, height / 2), Theme.Px(10), Theme.Col(Theme.Muted));

            Theme.DrawText(draw, at + new Vector2(left, 0), font, Theme.Col(color), Theme.Fit(Names.Full(host.Settings, player), width - noteWidth - left - Theme.Px(4), font));
            if (note.Length > 0) Theme.DrawText(draw, at + new Vector2(width - noteWidth + Theme.Px(2), Theme.Px(2)), small, Theme.Col(Theme.Faint), note);
            if (clicked) picked = player;
        }

        ImGui.Dummy(new Vector2(1, (count - last) * height));
        ImGui.EndChild();
        ImGui.PopStyleVar();
    }
}
