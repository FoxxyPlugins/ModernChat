using System.Numerics;
using Dalamud.Bindings.ImGui;
using ModernChat.Core;

namespace ModernChat.Ui;

/// <summary>One open conversation: its heading, messages and the box to type in. Used by the main window and by pop-outs.</summary>
public sealed class ChatPane
{
    private readonly IChatHost host;
    private readonly EmojiPicker picker;
    private readonly MessageList messages;
    private readonly PersonCard card;
    private readonly PeoplePicker people;
    private readonly Dictionary<string, string> drafts = [];
    private Conversation? shown;

    public ChatPane(IChatHost host, Action<PlayerId> message)
    {
        this.host = host;
        picker = new EmojiPicker(host, "##picker");
        card = new PersonCard(host, message);
        messages = new MessageList(host, picker, card);
        people = new PeoplePicker(host);
        Composer = new Composer(host, picker);
    }

    public Composer Composer { get; }
    public PersonCard Card => card;

    /// <summary>What the close button does, when it isn't closing the main window.</summary>
    public Action? OnClose { get; init; }

    /// <summary>An RP window, with a text size of its own.</summary>
    public bool Large { get; init; }

    /// <summary>Whether the newest message is in view.</summary>
    public bool AtBottom => messages.AtBottom;

    public void Draw(Conversation conversation, TabSettings? tab, bool popout)
    {
        if (shown != conversation)
        {
            if (shown != null) drafts[shown.Id] = Composer.Text;
            Composer.Switch(drafts.GetValueOrDefault(conversation.Id, ""));
            shown = conversation;
        }

        if (conversation.With is { } partner) host.LookUp(partner);
        foreach (var member in conversation.Members) host.LookUp(member);
        Header(conversation, tab, popout);
        if (tab is { Group: true, IsShared: false, InviteAll: false }) ShareBar(tab);
        var size = new Vector2(ImGui.GetContentRegionAvail().X, ImGui.GetContentRegionAvail().Y - Composer.Height);
        var min = ImGui.GetCursorScreenPos();
        messages.Draw(conversation, tab, size);
        if (!messages.AtBottom) JumpDown(conversation, min + size);
        ImGui.SetCursorScreenPos(min + new Vector2(0, size.Y));
        Composer.Draw(conversation, tab);
        picker.Draw();
        card.Draw();
    }

    private void Header(Conversation conversation, TabSettings? tab, bool popout)
    {
        var s = host.Settings;
        var at = ImGui.GetCursorScreenPos();
        var width = ImGui.GetContentRegionAvail().X;
        var height = Theme.Px(22);
        var draw = ImGui.GetWindowDrawList();
        draw.AddLine(at + new Vector2(0, height - 1), at + new Vector2(width, height - 1), Theme.Col(Theme.Line));
        var group = tab is { Group: true } ? tab : null;
        var canPopOut = !popout && group == null;
        var buttons = Theme.Px(20) * (2 + (canPopOut ? 1 : 0) + (conversation.With != null ? 2 : group != null ? 1 : 0) + (conversation.Rp ? 1 : 0));
        // The options stand next to the buttons, or below the name where there is no room for them.
        var ownRow = conversation.Rp && width - buttons - RpWidth() < Theme.Px(130) + (Large ? Theme.TextWidth(Lead, Theme.Px(15)) : 0);
        if (conversation.Rp && !ownRow) buttons += RpWidth();
        var room = width - Theme.Px(12) - buttons;

        string title, below;
        var titleColor = conversation.With is { } who ? Names.Color(s, who, Channel.Tell) : Theme.Text;
        if (conversation.With is { } with)
        {
            title = Names.Display(s, with);
            var note = (s.Person(with)?.Note ?? "").ReplaceLineEndings(" ");
            below = s.StreamerMode ? "" : note.Length > 0 ? note : with.World;
        }
        else
        {
            title = tab!.Name;
            below = group == null ? "" : (!group.IsShared ? "" : host.GroupOnline(group) ? "Shared: " : "Shared, connecting: ") + string.Join(", ", group.Members().Select(p => Names.Display(s, p)));
        }

        var left = at.X + Theme.Px(6);
        var size = Theme.Px(15);
        if (Large)
        {
            var lead = Theme.Fit(Lead, room - MathF.Min(Theme.TextWidth(title, size), room / 2), size);
            Theme.DrawText(draw, new Vector2(left, at.Y + Theme.Px(1.5f)), size, Theme.Col(Theme.Muted), lead);
            left += Theme.TextWidth(lead, size);
            room -= Theme.TextWidth(lead, size);
        }

        title = Theme.Fit(title, room, size);
        var titleWidth = Theme.TextWidth(title, size);
        Theme.DrawText(draw, new Vector2(left, at.Y + Theme.Px(1.5f)), size, Theme.Col(titleColor), title);
        if (below.Length > 0 && room - titleWidth > Theme.Px(40))
            Theme.DrawText(draw, new Vector2(left + titleWidth + Theme.Px(6), at.Y + Theme.Px(3.5f)), Theme.Px(13), Theme.Col(Theme.Muted), Theme.Fit(below, room - titleWidth - Theme.Px(6), Theme.Px(13)));

        ImGui.SetCursorScreenPos(new Vector2(at.X + width - buttons - Theme.Px(2), at.Y + 1));
        if (conversation.Rp && !ownRow) RpOptions(conversation, group);
        if (conversation.Rp)
        {
            if (Theme.IconButton(host, "##people", Icons.Party, group != null ? "People in this group chat" : "Add people: starts a group chat")) ImGui.OpenPopup("##peoplemenu");
            PeopleMenu(conversation, group);
            ImGui.SameLine(0, 0);
        }

        if (conversation.With is { } person)
        {
            HasIt(person);
            ImGui.SameLine(0, 0);
            var rule = s.Person(person)?.Alert ?? AlertRule.Default;
            var (icon, tip) = rule switch
            {
                AlertRule.Always => (Icons.Bell, "Always alerts you. Click to mute."),
                AlertRule.Never => (Icons.BellOff, "Muted. Click for the usual rules."),
                _ => (Icons.Bell, "Usual alerts. Click to always be alerted."),
            };
            if (Theme.IconButton(host, "##bell", icon, tip, rule == AlertRule.Always))
            {
                s.EditPerson(person, p => p.Alert = rule switch { AlertRule.Default => AlertRule.Always, AlertRule.Always => AlertRule.Never, _ => AlertRule.Default });
                host.Save();
            }

            ImGui.SameLine(0, 0);
            var rp = s.Person(person)?.RpMode == true;
            if (Theme.IconButton(host, "##rp", Icons.Masks, rp ? "RP mode is on. Click to close it." : "RP mode: a larger window with their Say, emotes and party messages too", rp)) host.SetRpMode(person, !rp);

            // A click on the name opens the player's options.
            if (Theme.Hit(new Vector2(left, at.Y), new Vector2(left + titleWidth, at.Y + height)) && ImGui.IsWindowHovered())
            {
                Theme.Hand();
                Theme.Tip("Player options");
                if (ImGui.IsMouseClicked(ImGuiMouseButton.Left)) card.Open(person);
                if (ImGui.IsMouseClicked(ImGuiMouseButton.Right)) ImGui.OpenPopup("##name");
            }

            if (ImGui.BeginPopup("##name"))
            {
                PersonCard.CheckItem(host, person);
                if (ImGui.Selectable("Player options...")) card.Open(person);
                ImGui.EndPopup();
            }
        }
        else if (Theme.IconButton(host, "##bell", tab!.Alert ? Icons.Bell : Icons.BellOff, tab.Alert ? "Alerts for every message here. Click to stop." : "No alerts for this tab. Click to be alerted for every message here.", tab.Alert))
        {
            tab.Alert = !tab.Alert;
            host.Save();
        }

        if (group != null)
        {
            if (Theme.Hit(new Vector2(left, at.Y), new Vector2(left + titleWidth, at.Y + height)) && ImGui.IsWindowHovered())
            {
                Theme.Hand();
                Theme.Tip("Rename");
                if (ImGui.IsMouseClicked(ImGuiMouseButton.Left) || ImGui.IsMouseClicked(ImGuiMouseButton.Right)) ImGui.OpenPopup("##rename");
            }

            ImGui.SetNextWindowPos(new Vector2(left - Theme.Px(6), at.Y + height + Theme.Px(2)), ImGuiCond.Appearing);
            if (ImGui.BeginPopup("##rename"))
            {
                Rename(host, group);
                ImGui.EndPopup();
            }

            ImGui.SameLine(0, 0);
            if (Theme.IconButton(host, "##rp", Icons.Masks, group.RpMode ? "RP mode is on. Click to close it." : "RP mode: this group chat in a larger window", group.RpMode)) host.SetRpMode(group, !group.RpMode);
        }

        if (canPopOut)
        {
            ImGui.SameLine(0, 0);
            if (Theme.IconButton(host, "##popout", Icons.PopOut, "Open in its own window")) host.PopOut(conversation);
        }

        ImGui.SameLine(0, 0);
        if (Theme.IconButton(host, "##close", Icons.Close, Large ? "Close this RP chat" : popout ? "Close this window" : "Close ModernChat")) (OnClose ?? host.Close)();

        ImGui.SetCursorScreenPos(at + new Vector2(0, height));
        if (!ownRow) return;
        ImGui.SetCursorScreenPos(at + new Vector2(Theme.Px(4), height));
        RpOptions(conversation, group);
        draw.AddLine(at + new Vector2(0, height * 2 - 1), at + new Vector2(width, height * 2 - 1), Theme.Col(Theme.Line));
        ImGui.SetCursorScreenPos(at + new Vector2(0, height * 2));
    }

    /// <summary>ModernChat's own icon: green for someone who has it. Grey opens the question to them, so that a stray click sends nothing.</summary>
    private void HasIt(PlayerId player)
    {
        var s = host.Settings;
        var has = s.HasModernChat(player);
        var side = new Vector2(Theme.Px(20));
        var at = ImGui.GetCursorScreenPos();
        var clicked = ImGui.InvisibleButton("##has", side);
        var over = ImGui.IsItemHovered();
        var draw = ImGui.GetWindowDrawList();
        if (over && !has) draw.AddRectFilled(at, at + side, Theme.Col(Theme.Raised), Theme.Px(4));
        Theme.DrawLogo(draw, at + side / 2, Theme.Px(13), Theme.Col(has ? Theme.Green : over ? Theme.Text : Theme.Muted));
        if (over)
        {
            if (!has) Theme.Hand();
            Theme.Tip(has ? "Has ModernChat" : s.Asked.Contains(player.Key) ? "Asked, no answer yet. Click to ask again." : "No ModernChat found. Click to ask them.");
        }

        if (clicked && !has) ImGui.OpenPopup("##ask");
        if (!ImGui.BeginPopup("##ask")) return;
        if (has) ImGui.CloseCurrentPopup();
        PersonCard.CheckItem(host, player);
        ImGui.EndPopup();
    }

    private const string Lead = "ModernChat - RP Mode - ";

    /// <summary>A box in a menu for the name of a group chat. Enter closes the menu.</summary>
    public static void Rename(IChatHost host, TabSettings group)
    {
        if (ImGui.IsWindowAppearing()) ImGui.SetKeyboardFocusHere();
        ImGui.SetNextItemWidth(Theme.Px(170));
        var name = group.Name;
        var done = ImGui.InputTextWithHint("##name", "Name of the group chat", ref name, 30, ImGuiInputTextFlags.EnterReturnsTrue | ImGuiInputTextFlags.AutoSelectAll);
        // With that flag the text comes back with every edit all the same.
        if (name != group.Name && name.Trim().Length > 0) group.Name = name;
        if (ImGui.IsItemDeactivatedAfterEdit()) host.GroupRenamed(group);
        if (!done) return;
        group.Name = group.Name.Trim();
        host.GroupRenamed(group);
        ImGui.CloseCurrentPopup();
    }

    /// <summary>Who is in a group chat, and a list to add someone from.</summary>
    private void PeopleMenu(Conversation conversation, TabSettings? group)
    {
        ImGui.SetNextWindowPos(new Vector2(ImGui.GetItemRectMin().X, ImGui.GetItemRectMax().Y + Theme.Px(3)), ImGuiCond.Appearing);
        if (!ImGui.BeginPopup("##peoplemenu")) return;
        if (group != null)
        {
            var members = group.Members().ToList();
            // Only the one who started a shared chat says who is in it.
            var mine = !group.IsShared || group.Owner == host.Me?.Key;
            foreach (var player in members)
            {
                ImGui.PushID(player.Key);
                // The last one stays: a group chat with nobody would be empty.
                ImGui.BeginDisabled(members.Count == 1 || !mine);
                if (Theme.IconButton(host, "##remove", Icons.Close, "Take out of this group chat")) host.ChangeGroup(group, player, false);
                ImGui.EndDisabled();
                ImGui.SameLine(0, Theme.Px(2));
                ImGui.TextColored(Theme.Vec(Names.Color(host.Settings, player, Channel.Tell)), Names.Display(host.Settings, player));
                if (group.IsShared)
                {
                    ImGui.SameLine(0, Theme.Px(6));
                    ImGui.TextDisabled(group.Owner == player.Key ? "started it" : group.Joined.Contains(player.Key) ? "joined" : group.Invited.Contains(player.Key) ? "invited" : "gets direct messages");
                }

                ImGui.PopID();
            }

            ImGui.Separator();
            Sharing(group, members, mine);
            if (!mine)
            {
                ImGui.EndPopup();
                return;
            }
        }
        else ImGui.TextDisabled($"Start a group chat with {Names.Display(host.Settings, conversation.With!.Value)} and...");

        if (people.Choose("Add", p => p == host.Me || p == conversation.With || group?.Has(p) == true) is { } who && who != host.Me && who != conversation.With)
        {
            // It stays open in a group chat, to add several.
            if (group != null) host.ChangeGroup(group, who, true);
            else
            {
                host.StartGroup([conversation.With!.Value, who]);
                ImGui.CloseCurrentPopup();
            }
        }

        ImGui.EndPopup();
    }

    private const string ShareTip = "They get a pop-up. Whoever joins has this group chat too, and sees every message.\nThe others keep getting ordinary direct messages.";

    /// <summary>For a group chat from before they could be shared: says that only this person has it.</summary>
    private void ShareBar(TabSettings group)
    {
        var ready = group.Members().Where(host.Settings.HasModernChat).ToList();
        if (ready.Count == 0) return;
        var at = ImGui.GetCursorScreenPos();
        var width = ImGui.GetContentRegionAvail().X;
        var height = Theme.Px(26);
        var draw = ImGui.GetWindowDrawList();
        draw.AddRectFilled(at, at + new Vector2(width, height), Theme.Col(Theme.Accent, 0.12f));
        var button = ready.Count == 1 ? $"Invite {Names.Display(host.Settings, ready[0])}" : $"Invite {ready.Count} people";
        var side = ImGui.CalcTextSize(button).X + ImGui.GetStyle().FramePadding.X * 2;
        Theme.DrawText(draw, at + new Vector2(Theme.Px(6), Theme.Px(5)), Theme.Px(13), Theme.Col(Theme.Text), Theme.Fit("Only you have this group chat.", width - side - Theme.Px(16), Theme.Px(13)));
        ImGui.SetCursorScreenPos(at + new Vector2(width - side - Theme.Px(4), (height - ImGui.GetFrameHeight()) / 2));
        if (Theme.PrimaryButton(button)) host.ShareGroup(group);
        if (ImGui.IsItemHovered()) Theme.Tip(ShareTip);
        ImGui.SetCursorScreenPos(at + new Vector2(0, height));
    }

    /// <summary>The part of the people menu that makes a group chat the same for everyone in it.</summary>
    private void Sharing(TabSettings group, List<PlayerId> members, bool mine)
    {
        var s = host.Settings;
        var waiting = members.Where(p => s.HasModernChat(p) && !group.Joined.Contains(p.Key)).ToList();
        if (mine && waiting.Count > 0)
        {
            var again = waiting.All(p => group.Invited.Contains(p.Key));
            if (Theme.PrimaryButton(again ? "Invite again" : waiting.Count == 1 ? $"Invite {Names.Display(s, waiting[0])}" : $"Invite the {waiting.Count} with ModernChat")) host.ShareGroup(group);
            if (ImGui.IsItemHovered()) Theme.Tip(ShareTip);
            if (group.IsShared) ImGui.SameLine();
        }
        else if (mine && !group.IsShared) ImGui.TextDisabled("Can be shared once someone here has ModernChat.");
        else if (!mine) ImGui.TextDisabled(group.Has(PlayerId.Parse(group.Owner) ?? default) ? $"Only {Names.Display(s, PlayerId.Parse(group.Owner)!.Value)} can change who is here." : "The one who started it left.");

        if (group.IsShared && ImGui.Button("Leave"))
        {
            host.LeaveGroup(group);
            ImGui.CloseCurrentPopup();
        }

        if (group.IsShared && ImGui.IsItemHovered()) Theme.Tip("Tells the others. The tab stays, only for you.");
        ImGui.Separator();
    }

    private static readonly (Channel Channel, string Name)[] Options = [(Channel.Say, "Say"), (Channel.Emote, "Emote"), (Channel.Tell, "Tell"), (Channel.Party, "Party")];

    private const string Italics = "*/em*";

    private float RpWidth() => (Large ? Theme.TextWidth(SizeLabel, Theme.Px(13)) + Theme.Px(13) : 0) + Options.Sum(o => Theme.TextWidth(o.Name, Theme.Px(13)) + Theme.Px(13)) + Theme.TextWidth(Italics, Theme.Px(13)) + Theme.Px(13) + Theme.Px(12);

    /// <summary>What is shown of the people here: each can be turned off.</summary>
    private void RpOptions(Conversation conversation, TabSettings? group)
    {
        var hidden = conversation.With is { } with ? host.Settings.Person(with)?.RpHidden ?? RpLines.None : RpLines.None;
        foreach (var (channel, name) in Options)
        {
            var on = group != null ? group.Channels.Contains(channel) : !hidden.HasFlag(RpStory.Kind(channel));
            if (Chip(name, on, channel.Info().Color, on ? $"{name} is shown here. Click to leave it out." : $"{name} is left out. Click to show it here."))
            {
                if (group != null)
                {
                    if (!group.Channels.Remove(channel)) group.Channels.Add(channel);
                    host.Book.ResetTab(group);
                }
                else host.Settings.EditPerson(conversation.With!.Value, p => p.RpHidden ^= RpStory.Kind(channel));

                host.Save();
            }

        }

        // This one is about what is sent, so it stands a little apart.
        ImGui.SetCursorScreenPos(ImGui.GetCursorScreenPos() + new Vector2(Theme.Px(4), 0));
        var real = group?.RealEmotes ?? host.Settings.Person(conversation.With!.Value)?.RealEmotes == true;
        if (Chip(Italics, !real, Theme.Accent, real
            ? "/em is a real emote here: everyone nearby sees it. Click to send it as *italics* instead."
            : "/em is sent as *italics* here, only to where you are writing. Click to use real emotes."))
        {
            if (group != null) group.RealEmotes = !real;
            else host.Settings.EditPerson(conversation.With!.Value, p => p.RealEmotes = !real);
            host.Save();
        }

        ImGui.SetCursorScreenPos(ImGui.GetCursorScreenPos() + new Vector2(Theme.Px(4), 0));
        if (Large) TextSize();
        ImGui.SetCursorScreenPos(ImGui.GetCursorScreenPos() + new Vector2(Theme.Px(4), 0));
    }

    /// <summary>A small button that is lit while it is on. Returns whether it was clicked.</summary>
    private bool Chip(string name, bool on, uint tint, string tip)
    {
        var draw = ImGui.GetWindowDrawList();
        var size = Theme.Px(13);
        var at = ImGui.GetCursorScreenPos();
        var box = new Vector2(Theme.TextWidth(name, size) + Theme.Px(10), Theme.Px(18));
        var clicked = ImGui.InvisibleButton("##rp-" + name, box + new Vector2(0, Theme.Px(2)));
        var over = ImGui.IsItemHovered();
        var min = at + new Vector2(0, Theme.Px(1));
        if (on || over) draw.AddRectFilled(min, min + box, on ? Theme.Col(tint, over ? 0.28f : 0.18f) : Theme.Col(Theme.Raised), Theme.Px(3));
        var color = !on ? Theme.Muted : host.Settings.IsLight ? Theme.Text : Names.Fit(host.Settings, tint);
        Theme.DrawText(draw, min + new Vector2(Theme.Px(5), (box.Y - size) / 2 - Theme.Px(1.5f)), size, Theme.Col(color), name);
        if (over)
        {
            Theme.Hand();
            Theme.Tip(tip);
        }

        ImGui.SameLine(0, Theme.Px(3));
        return clicked;
    }

    private static readonly int[] Sizes = [.. Enumerable.Range(8, 13), 24, 28];
    private string SizeLabel => $"{host.Settings.RpFontSize} pt";

    /// <summary>The text size of RP windows. A list and not two buttons, because those would move away under the mouse as the text grows.</summary>
    private void TextSize()
    {
        var draw = ImGui.GetWindowDrawList();
        var size = Theme.Px(13);
        var label = SizeLabel;
        var at = ImGui.GetCursorScreenPos();
        var box = new Vector2(Theme.TextWidth(label, size) + Theme.Px(10), Theme.Px(18));
        if (ImGui.InvisibleButton("##rp-size", box + new Vector2(0, Theme.Px(2)))) ImGui.OpenPopup("##rp-sizes");
        var over = ImGui.IsItemHovered();
        var min = at + new Vector2(0, Theme.Px(1));
        if (over) draw.AddRectFilled(min, min + box, Theme.Col(Theme.Raised), Theme.Px(3));
        draw.AddRect(min, min + box, Theme.Col(Theme.Line), Theme.Px(3));
        Theme.DrawText(draw, min + new Vector2(Theme.Px(5), (box.Y - size) / 2 - Theme.Px(1.5f)), size, Theme.Col(Theme.Text), label);
        if (over)
        {
            Theme.Hand();
            Theme.Tip("Font size in RP mode");
        }

        ImGui.SetNextWindowPos(at + new Vector2(0, Theme.Px(22)), ImGuiCond.Appearing);
        if (ImGui.BeginPopup("##rp-sizes"))
        {
            // It stays open, to try a few.
            foreach (var points in Sizes.Append(host.Settings.RpFontSize).Distinct().Order())
                if (ImGui.Selectable($"{points} pt", points == host.Settings.RpFontSize, ImGuiSelectableFlags.DontClosePopups))
                {
                    host.Settings.RpFontSize = points;
                    host.Save();
                }

            ImGui.EndPopup();
        }

        ImGui.SameLine(0, 0);
    }

    private void JumpDown(Conversation conversation, Vector2 corner)
    {
        // Its own small child, so it sits above the messages and takes the click first.
        var side = Theme.Px(22);
        ImGui.SetCursorScreenPos(corner - new Vector2(side + Theme.Px(12), side + Theme.Px(5)));
        ImGui.BeginChild("##jump", new Vector2(side), false, ImGuiWindowFlags.NoScrollbar);
        var at = ImGui.GetCursorScreenPos();
        if (ImGui.InvisibleButton("##down", new Vector2(side))) messages.ToBottom();
        var draw = ImGui.GetWindowDrawList();
        draw.AddCircleFilled(at + new Vector2(side / 2), side / 2, Theme.Col(conversation.Unread > 0 ? Theme.Accent : Theme.Raised), 32);
        Theme.DrawIcon(host, draw, Icons.Down, at + new Vector2(side / 2), Theme.Px(10), Theme.Col(conversation.Unread > 0 ? Theme.OnAccent : Theme.Text));
        if (ImGui.IsItemHovered())
        {
            Theme.Hand();
            Theme.Tip(conversation.Unread > 0 ? $"{conversation.Unread} new" : "Newest messages");
        }

        ImGui.EndChild();
    }
}
