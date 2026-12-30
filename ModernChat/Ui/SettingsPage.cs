using System.Numerics;
using Dalamud.Bindings.ImGui;
using ModernChat.Core;

namespace ModernChat.Ui;

public sealed class SettingsPage(IChatHost host, ChatView view, Action close)
{
    private static readonly string[] Sections = ["General", "Tabs", "Look", "Sending", "Names", "Alerts", "People", "History", "About"];
    private TabSettings? editing;
    private string newKeyword = "";
    private string newPerson = "";
    private PlayerId? openPerson;
    private PlayerId? deleting;
    private bool deletingChannels;
    private bool recolored;

    public string Section { get; set; } = "General";

    public void EditTab(TabSettings tab) => (editing, Section) = (tab, "Tabs");

    public void Draw()
    {
        ChatView.PageHeader(host, "ModernChat settings", Icons.Close, "Close settings", close, right: true);
        var start = ImGui.GetCursorScreenPos();
        ImGui.SetCursorScreenPos(start + new Vector2(Theme.Px(6), Theme.Px(5)));
        foreach (var name in Sections)
        {
            var on = Section == name;
            // A second row where the font is too wide for one.
            var wide = ImGui.CalcTextSize(name).X + ImGui.GetStyle().FramePadding.X * 2;
            if (ImGui.GetContentRegionAvail().X < wide)
            {
                ImGui.NewLine();
                ImGui.SetCursorPosX(ImGui.GetCursorPosX() + Theme.Px(6));
            }

            ImGui.PushStyleColor(ImGuiCol.Button, on ? Theme.Vec(Theme.Accent, 0.18f) : Vector4.Zero);
            ImGui.PushStyleColor(ImGuiCol.Text, Theme.Vec(on ? Theme.Accent : Theme.Muted));
            if (ImGui.Button(name)) Section = name;
            ImGui.PopStyleColor(2);
            ImGui.SameLine(0, 1);
        }

        ImGui.NewLine();
        using var bars = Theme.ClearScrollbars();
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(Theme.Px(10), Theme.Px(4)));
        ImGui.BeginChild("##section" + Section, Vector2.Zero, false, ImGuiWindowFlags.AlwaysUseWindowPadding);
        ImGui.PopStyleVar();
        ImGui.PushStyleVar(ImGuiStyleVar.FrameBorderSize, Theme.FrameEdge);
        switch (Section)
        {
            case "General": General(); break;
            case "Tabs": Tabs(); break;
            case "Look": Look(); break;
            case "Sending": Sending(); break;
            case "Names": NamesSection(); break;
            case "Alerts": AlertsSection(); break;
            case "People": People(); break;
            case "History": HistorySection(); break;
            case "About": About(); break;
        }

        ImGui.PopStyleVar();

        ImGui.EndChild();
    }

    private void Toggle(string label, bool value, Action<bool> set, string? help = null)
    {
        var beside = ImGui.GetFrameHeight() + ImGui.GetStyle().ItemInnerSpacing.X;
        var wraps = beside + ImGui.CalcTextSize(label).X > ImGui.GetContentRegionAvail().X;
        var clicked = ImGui.Checkbox(wraps ? $"##{label}" : label, ref value);
        if (wraps)
        {
            // A checkbox's own label would be cut off.
            ImGui.SameLine(0, ImGui.GetStyle().ItemInnerSpacing.X);
            ImGui.AlignTextToFramePadding();
            ImGui.PushTextWrapPos(0);
            ImGui.TextUnformatted(label);
            ImGui.PopTextWrapPos();
            if (ImGui.IsItemClicked()) (clicked, value) = (true, !value);
        }

        if (clicked)
        {
            set(value);
            host.Save();
        }

        if (help == null) return;
        ImGui.Indent(beside);
        Help(help);
        ImGui.Unindent(beside);
    }

    private static void Help(string text)
    {
        ImGui.PushStyleColor(ImGuiCol.Text, Theme.Vec(Theme.Muted));
        ImGui.PushTextWrapPos(0);
        ImGui.TextUnformatted(text);
        ImGui.PopTextWrapPos();
        ImGui.PopStyleColor();
    }

    private static void Title(string text)
    {
        ImGui.Dummy(new Vector2(0, Theme.Px(4)));
        ImGui.PushStyleColor(ImGuiCol.Text, Theme.Vec(Theme.Accent));
        ImGui.TextUnformatted(text);
        ImGui.PopStyleColor();
    }

    private void General()
    {
        var s = host.Settings;
        Title("The game's chat window");
        Toggle("Disable In-Game Chat", s.ReplaceGameChat, x => s.ReplaceGameChat = x,
            "The game's chat stays hidden, also when you close ModernChat. Turn this off to have the game's chat back.");
        Toggle("Stay Open in Cutscenes and GPose", s.ShowInCutscenes, x => s.ShowInCutscenes = x);
        Title("Auto-Hide");
        Toggle("Hide in Combat", s.HideInCombat, x => s.HideInCombat = x);
        Toggle("Hide in Duties", s.HideInDuties, x => s.HideInDuties = x);
        Toggle("Hide when Idle", s.HideWhenIdle, x => s.HideWhenIdle = x);
        if (s.HideWhenIdle)
        {
            var beside = ImGui.GetFrameHeight() + ImGui.GetStyle().ItemInnerSpacing.X;
            ImGui.Indent(beside);
            var seconds = s.IdleSeconds;
            ImGui.SetNextItemWidth(Theme.Px(100));
            // Counts when done, like the font size.
            if (ImGui.InputInt("Seconds until it hides", ref seconds, 5, 0, "%d", ImGuiInputTextFlags.EnterReturnsTrue) || ImGui.IsItemDeactivatedAfterEdit())
                Set(() => s.IdleSeconds = Math.Clamp(seconds, AutoHide.ShortestIdle, AutoHide.LongestIdle));
            ImGui.Unindent(beside);
        }

        Title("Messages");
        Toggle("Reactions", s.ShowReactions, x => s.ShowReactions = x);
        Toggle("Enable Roll button for Deathroll", s.Deathroll, x => s.Deathroll = x);
        Title("Typing");
        Toggle("Keep typing after sending", s.KeepTyping, x => s.KeepTyping = x, "Otherwise the keyboard goes back to your character. Enter in an empty box does the same.");
        Title("Window");
        Toggle("Stay behind the game's windows", s.BehindGame, x => s.BehindGame = x, "The game's windows and menus cover the chat where they overlap.");
        Toggle("Lock Main Window current Place and Size", s.LockWindow, x => s.LockWindow = x);
        Toggle("Open Every New Tell in a Pop-Out", s.PopOutTells, x => s.PopOutTells = x);
    }

    private void Tabs()
    {
        var s = host.Settings;
        if (editing == null || !s.Tabs.Contains(editing)) editing = s.Tabs[0];
        Help("A tab can mix any channels. Direct messages always get their own place in the sidebar too.");
        foreach (var tab in s.Tabs.ToList())
        {
            ImGui.PushID(tab.Id);
            var on = tab == editing;
            if (on) ImGui.PushStyleColor(ImGuiCol.Button, Theme.Vec(Theme.Accent, 0.3f));
            if (ImGui.Button(tab.Name.Length > 0 ? tab.Name : "(no name)")) editing = tab;
            if (on) ImGui.PopStyleColor();
            if (ImGui.BeginPopupContextItem("##menu"))
            {
                // Without Shift a click does nothing, and the menu stays to say why.
                ImGui.PushStyleColor(ImGuiCol.Text, Theme.Vec(Theme.Danger));
                if (ImGui.Selectable("Delete tab", false, ImGui.GetIO().KeyShift && s.Tabs.Count > 1 ? ImGuiSelectableFlags.None : ImGuiSelectableFlags.DontClosePopups)) Delete(tab);
                ImGui.PopStyleColor();
                DeleteTip();
                ImGui.EndPopup();
            }

            ImGui.PopID();
            ImGui.SameLine(0, Theme.Px(5));
            if (ImGui.GetContentRegionAvail().X < Theme.Px(110)) ImGui.NewLine();
        }

        if (ImGui.Button("+ New tab"))
        {
            editing = new TabSettings { Channels = [Channel.FreeCompany], SendTo = Channel.FreeCompany };
            s.Tabs.Add(editing);
            host.Save();
        }

        if (!s.Tabs.Contains(editing)) editing = s.Tabs[0];
        var edit = editing;
        ImGui.Separator();
        ImGui.PushID(edit.Id);
        var name = edit.Name;
        ImGui.SetNextItemWidth(Theme.Px(220));
        if (ImGui.InputText("Name", ref name, 30)) edit.Name = name;
        if (ImGui.IsItemDeactivatedAfterEdit()) host.Save();
        ImGui.SetNextItemWidth(Theme.Px(220));
        if (ImGui.BeginCombo("Typing here sends to", edit.SendTo.Info().Name))
        {
            foreach (var channel in Channels.Sendable)
                if (ImGui.Selectable(channel.Name, channel.Channel == edit.SendTo))
                {
                    edit.SendTo = channel.Channel;
                    host.Save();
                }

            ImGui.EndCombo();
        }

        ImGui.BeginDisabled(!edit.Closed && s.Tabs.Count(t => !t.Closed) == 1);
        Toggle("Show in the sidebar", !edit.Closed, v => edit.Closed = !v);
        ImGui.EndDisabled();
        Toggle("Alert me for every message here", edit.Alert, v => edit.Alert = v);
        Toggle("Count unread messages", edit.ShowUnread, v => edit.ShowUnread = v);

        if (edit.Group) Help($"A group chat: only lines from {string.Join(", ", edit.Members().Select(p => Names.Full(s, p)))} and your own." + (edit.IsShared ? " Deleting it means that you leave." : ""));

        var index = s.Tabs.IndexOf(edit);
        ImGui.BeginDisabled(index == 0);
        if (ImGui.Button("Move up")) Move(index, -1);
        ImGui.EndDisabled();
        ImGui.SameLine();
        ImGui.BeginDisabled(index == s.Tabs.Count - 1);
        if (ImGui.Button("Move down")) Move(index, 1);
        ImGui.EndDisabled();
        ImGui.SameLine();
        ImGui.BeginDisabled(s.Tabs.Count == 1);
        if (Theme.DangerButton("Delete tab")) Delete(edit);
        ImGui.EndDisabled();
        DeleteTip();

        ImGui.Dummy(new Vector2(0, Theme.Px(2)));
        Help("Click a color to change that channel's text, in every tab.\nRight-click the color to go back to the game's default color.");
        foreach (var (group, title) in ((ChannelGroup, string)[])[(ChannelGroup.Chat, "Chat"), (ChannelGroup.Linkshells, "Linkshells"), (ChannelGroup.CrossLinkshells, "Cross-world linkshells"), (ChannelGroup.Game, "From the game")])
        {
            Title(title);
            ImGui.SameLine();
            ImGui.PushID(title);
            var all = Channels.All.Where(c => c.Group == group).ToList();
            var full = all.All(c => edit.Channels.Contains(c.Channel));
            if (ImGui.SmallButton(full ? "None" : "All"))
            {
                foreach (var channel in all)
                    if (full) edit.Channels.Remove(channel.Channel);
                    else edit.Channels.Add(channel.Channel);
                Changed(edit);
            }

            if (group == ChannelGroup.Game && edit.IsGeneral)
            {
                ImGui.SameLine(0, Theme.Px(5));
                if (ImGui.SmallButton("Default"))
                {
                    edit.ResetGame();
                    Changed(edit);
                }
            }

            // The title says already which linkshells they are.
            static string Label(ChannelInfo channel) => channel.Name.Replace("Cross-world ", "");
            var wide = all.Max(c => ImGui.CalcTextSize(Label(c)).X) + ImGui.GetFrameHeight() * 2 + Theme.Px(24);
            var columns = Math.Max(1, (int)(ImGui.GetContentRegionAvail().X / wide));
            if (ImGui.BeginTable("##channels", columns))
            {
                foreach (var channel in all)
                {
                    ImGui.TableNextColumn();
                    ChannelColor(channel.Channel);
                    ImGui.SameLine(0, Theme.Px(5));
                    var on = edit.Channels.Contains(channel.Channel);
                    if (!ImGui.Checkbox(Label(channel), ref on)) continue;
                    if (on) edit.Channels.Add(channel.Channel);
                    else edit.Channels.Remove(channel.Channel);
                    Changed(edit);
                }

                ImGui.EndTable();
            }

            ImGui.PopID();
        }

        if (!edit.Group && edit.Channels.Contains(Channel.Battle)) BattleGrid(edit);

        ImGui.Dummy(new Vector2(0, Theme.Px(4)));
        ImGui.BeginDisabled(s.ChannelColors.Count == 0);
        if (ImGui.Button("Use the game's colors for all")) Set(s.ChannelColors.Clear);
        ImGui.EndDisabled();
        ImGui.PopID();
        // Once the mouse lets go, and not for every step of a drag through the colors.
        if (!recolored || ImGui.IsAnyItemActive()) return;
        recolored = false;
        host.Save();
    }

    private static readonly (BattleWho Who, string Name)[] BattleColumns =
    [
        (BattleWho.ByYou, "By you"), (BattleWho.ToYou, "To you"), (BattleWho.Party, "Party"), (BattleWho.Alliance, "Alliance"), (BattleWho.Others, "Others"),
        (BattleWho.Enemies, "Enemies"), (BattleWho.Npcs, "NPCs"),
    ];

    private static readonly (BattleWhat What, string Name)[] BattleRows =
    [
        (BattleWhat.Damage, "Damage"), (BattleWhat.Misses, "Misses"), (BattleWhat.Actions, "Actions and casts"), (BattleWhat.Items, "Items used"), (BattleWhat.Healing, "Healing"),
        (BattleWhat.Buffs, "Buffs"), (BattleWhat.Debuffs, "Debuffs"), (BattleWhat.Endings, "Effects ending"), (BattleWhat.Defeats, "Defeats"),
    ];

    /// <summary>Which lines of the battle log a tab shows. Where it doesn't fit it scrolls sideways, and what the rows are stays in sight.</summary>
    private void BattleGrid(TabSettings tab)
    {
        Title("Battle log");
        ImGui.SameLine();
        if (ImGui.SmallButton(tab.ShowsAllBattle ? "None##battle" : "All##battle"))
        {
            var show = !tab.ShowsAllBattle;
            foreach (var (what, _) in BattleRows) tab.ShowBattle(what, BattleWho.All, show);
            Changed(tab);
        }

        var pad = new Vector2(Theme.Px(9), Theme.Px(2));
        var box = ImGui.GetFrameHeight();
        var names = BattleRows.Max(r => ImGui.CalcTextSize(r.Name).X);
        var widths = BattleColumns.Select(c => MathF.Max(ImGui.CalcTextSize(c.Name).X, box)).ToArray();
        var needed = names + widths.Sum() + pad.X * 2 * (widths.Length + 1);
        var narrow = needed > ImGui.GetContentRegionAvail().X;
        var height = (box + pad.Y * 2) * (BattleRows.Length + 1) + (narrow ? ImGui.GetStyle().ScrollbarSize : 0);
        ImGui.PushStyleVar(ImGuiStyleVar.CellPadding, pad);
        var flags = ImGuiTableFlags.SizingFixedFit | ImGuiTableFlags.RowBg | ImGuiTableFlags.PadOuterX | ImGuiTableFlags.NoSavedSettings;
        if (ImGui.BeginTable("##battlegrid", widths.Length + 1, narrow ? flags | ImGuiTableFlags.ScrollX : flags | ImGuiTableFlags.NoHostExtendX, new Vector2(0, narrow ? height : 0)))
        {
            ImGui.TableSetupColumn("##what", ImGuiTableColumnFlags.WidthFixed, names);
            for (var i = 0; i < widths.Length; i++) ImGui.TableSetupColumn(BattleColumns[i].Name, ImGuiTableColumnFlags.WidthFixed, widths[i]);
            if (narrow) ImGui.TableSetupScrollFreeze(1, 0);
            ImGui.TableNextRow(ImGuiTableRowFlags.None, box + pad.Y * 2);
            ImGui.TableNextColumn();
            for (var i = 0; i < widths.Length; i++)
            {
                ImGui.TableNextColumn();
                ImGui.SetCursorPosX(ImGui.GetCursorPosX() + (widths[i] - ImGui.CalcTextSize(BattleColumns[i].Name).X) / 2);
                var who = BattleColumns[i].Who;
                if (!AllOrNone(BattleColumns[i].Name)) continue;
                var show = BattleRows.Any(r => !tab.ShowsBattle(r.What, who));
                foreach (var (what, _) in BattleRows) tab.ShowBattle(what, who, show);
                Changed(tab);
            }

            foreach (var (what, name) in BattleRows)
            {
                ImGui.TableNextRow(ImGuiTableRowFlags.None, box + pad.Y * 2);
                ImGui.TableNextColumn();
                if (AllOrNone(name))
                {
                    tab.ShowBattle(what, BattleWho.All, !tab.ShowsBattle(what, BattleWho.All));
                    Changed(tab);
                }

                for (var i = 0; i < widths.Length; i++)
                {
                    ImGui.TableNextColumn();
                    ImGui.SetCursorPosX(ImGui.GetCursorPosX() + (widths[i] - box) / 2);
                    var on = tab.ShowsBattle(what, BattleColumns[i].Who);
                    if (!ImGui.Checkbox($"##{what}{i}", ref on)) continue;
                    tab.ShowBattle(what, BattleColumns[i].Who, on);
                    Changed(tab);
                }
            }

            ImGui.EndTable();
        }

        ImGui.PopStyleVar();
    }

    /// <summary>The name of a row or column, which switches all of it.</summary>
    private static bool AllOrNone(string name)
    {
        ImGui.AlignTextToFramePadding();
        var at = ImGui.GetCursorScreenPos();
        var over = ImGui.IsWindowHovered() && ImGui.IsMouseHoveringRect(at, at + new Vector2(ImGui.CalcTextSize(name).X, ImGui.GetFrameHeight()));
        ImGui.PushStyleColor(ImGuiCol.Text, Theme.Vec(over ? Theme.Accent : Theme.Text));
        ImGui.TextUnformatted(name);
        ImGui.PopStyleColor();
        if (!ImGui.IsItemHovered()) return false;
        Theme.Tip("Click for all or none");
        return ImGui.IsItemClicked();
    }

    /// <summary>A small square with a channel's text color, which opens the color picker.</summary>
    private void ChannelColor(Channel channel)
    {
        var s = host.Settings;
        var now = Theme.Vec(s.ColorOf(channel));
        var rgb = new Vector3(now.X, now.Y, now.Z);
        if (ImGui.ColorEdit3($"##color{channel}", ref rgb, ImGuiColorEditFlags.NoInputs | ImGuiColorEditFlags.NoLabel | ImGuiColorEditFlags.NoTooltip | ImGuiColorEditFlags.NoOptions))
        {
            s.ChannelColors[channel] = Theme.FromVec(rgb);
            recolored = true;
        }

        if (!ImGui.IsItemHovered()) return;
        Theme.Tip("Text Color");
        if (ImGui.IsMouseClicked(ImGuiMouseButton.Right) && s.ChannelColors.Remove(channel)) recolored = true;
    }

    /// <summary>Only with Shift held, so that no tab goes by a stray click.</summary>
    private void Delete(TabSettings tab)
    {
        if (!ImGui.GetIO().KeyShift || host.Settings.Tabs.Count == 1) return;
        // Whoever joined first has it then, if anyone can.
        if (host.Me is { } me && SharedGroups.Heirs(host.Settings, tab, me).FirstOrDefault() is { Name: not null } next) host.LeaveGroup(tab, next);
        if (tab.Group) host.DeleteGroup(tab);
        else host.Settings.DeleteTab(tab);
        host.Book.ResetTab(tab);
        host.Save();
    }

    private void DeleteTip()
    {
        if (!ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) return;
        if (host.Settings.Tabs.Count == 1) Theme.Tip("The last tab can't be deleted.");
        else if (!ImGui.GetIO().KeyShift) Theme.Tip("Hold Shift and click to delete");
    }

    private void Changed(TabSettings tab)
    {
        host.Book.ResetTab(tab);
        host.Save();
    }

    private void Move(int index, int by)
    {
        var tabs = host.Settings.Tabs;
        (tabs[index], tabs[index + by]) = (tabs[index + by], tabs[index]);
        host.Save();
    }

    private void FontSize(string label, int size, Action<int> set)
    {
        ImGui.SetNextItemWidth(Theme.Px(100));
        // Typed sizes count when done, or "14" would first be 1.
        if (ImGui.InputInt(label, ref size, 1, 0, "%d", ImGuiInputTextFlags.EnterReturnsTrue) || ImGui.IsItemDeactivatedAfterEdit())
            Set(() => set(Math.Clamp(size, ChatSettings.SmallestFont, ChatSettings.LargestFont)));
    }

    private static string FontName(TextFont font) => font switch
    {
        TextFont.Inter => "Inter (clean)",
        TextFont.Axis => "Axis (the game's chat)",
        TextFont.Jupiter => "Jupiter (job names, capitals)",
        TextFont.Miedinger => "Miedinger (gauges, capitals)",
        TextFont.TrumpGothic => "Trump Gothic (titles, narrow)",
        _ => "Same as Dalamud",
    };

    private void Look()
    {
        var s = host.Settings;
        Title("Theme");
        if (ImGui.RadioButton("Dark", s is { LightTheme: false, OtherBack: null })) Set(() => (s.LightTheme, s.Background, s.MatchDalamud) = (false, null, false));
        ImGui.SameLine();
        if (ImGui.RadioButton("Light", s is { LightTheme: true, OtherBack: null })) Set(() => (s.LightTheme, s.Background, s.MatchDalamud) = (true, null, false));
        ImGui.SameLine();
        if (ImGui.RadioButton("Match Dalamud", s.MatchDalamud)) Set(() => s.MatchDalamud = true);
        // Dalamud's style has all of the other colors in it.
        if (!s.MatchDalamud) OwnColors(s);
        ImGui.SetNextItemWidth(Theme.Px(220));
        if (ImGui.BeginCombo("Font", FontName(s.Font), ImGuiComboFlags.HeightLargest))
        {
            foreach (var font in Enum.GetValues<TextFont>())
                if (ImGui.Selectable(FontName(font), font == s.Font)) Set(() => s.Font = font);
            ImGui.EndCombo();
        }

        if (host.FontFailed) Help("This font could not be shown, so the text is in Inter.");
        FontSize("Font size", s.FontSize, x => s.FontSize = x);
        FontSize("Font size in RP-Mode", s.RpFontSize, x => s.RpFontSize = x);

        Title("Messages");
        Toggle("Show the time", s.ShowTimestamps, x => s.ShowTimestamps = x);
        if (!s.ShowTimestamps) Toggle("Show the time on message hover", s.TimeOnHover, x => s.TimeOnHover = x);
        Toggle("24-hour clock", s.Clock24, x => s.Clock24 = x);
        Toggle("Turn faces like :) into emoji", s.Faces, x => s.Faces = x);
        Toggle("Show Markdown (works on your side for all players)", s.Markdown, x => s.Markdown = x, "**bold**, *italic*, __underline__, ~~strikethrough~~ and `code`.");
        Toggle("Show messages that contain only an Emoji larger", s.BigEmoji, x => s.BigEmoji = x);
        Toggle("BetterTTV emotes", s.BetterTtv, host.UseBetterTtv);
    }

    private void OwnColors(ChatSettings s)
    {
        foreach (var back in (uint[])[0x161A1F, 0x141B2E, 0x211830, 0x13221B, 0x2B161B, 0x2A2018, 0xF1E7D0])
        {
            if (ImGui.ColorButton($"##back{back:X}", Theme.Vec(back), ImGuiColorEditFlags.NoTooltip, new Vector2(Theme.Px(25), Theme.Px(24)))) Set(() => s.Background = back);
            ImGui.SameLine(0, Theme.Px(5));
        }

        var b = Theme.Vec(Theme.Back);
        var color = new Vector3(b.X, b.Y, b.Z);
        if (ImGui.ColorEdit3("Background color", ref color, ImGuiColorEditFlags.NoInputs)) s.Background = Theme.FromVec(color);
        if (ImGui.IsItemDeactivatedAfterEdit()) host.Save();
        foreach (var accent in (uint[])[ChatSettings.DefaultAccent, 0x7FB7F0, 0x7CCB9A, 0xE5B567, 0xEE8D6B, 0xEB87A9])
        {
            if (ImGui.ColorButton($"##{accent:X}", Theme.Vec(accent), ImGuiColorEditFlags.NoTooltip, new Vector2(Theme.Px(30), Theme.Px(24)))) Set(() => s.Accent = accent);
            ImGui.SameLine(0, Theme.Px(5));
        }

        var v = Theme.Vec(s.Accent);
        var rgb = new Vector3(v.X, v.Y, v.Z);
        if (ImGui.ColorEdit3("Accent color", ref rgb, ImGuiColorEditFlags.NoInputs)) s.Accent = Theme.FromVec(rgb);
        if (ImGui.IsItemDeactivatedAfterEdit()) host.Save();
        ImGui.SetNextItemWidth(Theme.Px(220));
        var opacity = s.Opacity * 100;
        if (ImGui.SliderFloat("Background opacity", ref opacity, 30, 100, "%.0f%%")) s.Opacity = opacity / 100;
        if (ImGui.IsItemDeactivatedAfterEdit()) host.Save();
    }

    private void Sending()
    {
        var s = host.Settings;
        Title("People without ModernChat");
        Help("They get plain text: no Markdown, no line breaks, and only emoji that the game can show.");
        Toggle("Find other ModernChat users automatically", s.FindOthers, x => s.FindOthers = x,
            "ModernChat checks whether a character has it, under a scrambled ID instead of the name. When you open a DM or GroupChat, or are in a party, the server is asked about the people in it. Turn this off and your characters are taken out, nobody is looked up any more, and you can't invite or be invited to group chats. Group chats you are in and tells to people who are offline go through the server either way.");
        Toggle("Let people invite me to group chats", s.GroupInvites, x => s.GroupInvites = x);
        Toggle("Keep tells for people who are offline", s.KeepTells, x => s.KeepTells = x);
        Toggle("Full formatting in other shared channels", s.FormatInGroups, x => s.FormatInGroups = x, "For groups where everyone has ModernChat. Party chat does this by itself. Say, yell and shout always stay plain.");

        Title("Commands");
        Toggle("Suggest plugin commands after a /", s.SuggestCommands, x => s.SuggestCommands = x, "Tab or a click fills one in. Nothing runs until you send it.");
        Toggle("Turn /dice into /random in Say", s.RandomInSay, x => s.RandomInSay = x, "/dice only works in Party, Free Company, Alliance, PvP Team and linkshell chats. With this on, /dice in Say rolls /random instead, which everyone nearby can see.");

        Title("Auto-translate");
        Toggle("Find auto-translate phrases with Tab", s.SuggestPhrases, x => s.SuggestPhrases = x, "Type the start of a phrase and press Tab. Tab, Enter or a click puts the marked one in. Everyone reads it in their own language.");

        Title("Spelling");
        Toggle("Underline misspelled words", s.SpellCheck, x => s.SpellCheck = x, "English only. Right-click an underlined word for better ones, or to add it to your dictionary. Checked on your PC, nothing is sent anywhere.");
        if (s.Words.Count == 0) return;
        ImGui.TextUnformatted("My dictionary");
        foreach (var word in s.Words.ToList())
        {
            if (ImGui.Button($"{word}  x##{word}")) Set(() => s.Words.Remove(word));
            ImGui.SameLine(0, Theme.Px(5));
            if (ImGui.GetContentRegionAvail().X < Theme.Px(100)) ImGui.NewLine();
        }

        ImGui.NewLine();
    }

    private void Set(Action change)
    {
        change();
        host.Save();
    }

    private void NamesSection()
    {
        var s = host.Settings;
        Title("Name colors");
        if (ImGui.RadioButton("A random color for each person", s.NameColors == NameColorMode.Random)) Set(() => s.NameColors = NameColorMode.Random);
        if (s.NameColors == NameColorMode.Random)
        {
            ImGui.SameLine();
            if (ImGui.SmallButton("Shuffle")) Set(() => s.ColorSeed++);
        }

        if (ImGui.RadioButton("The channel's color", s.NameColors == NameColorMode.Channel)) Set(() => s.NameColors = NameColorMode.Channel);
        Help("Click anyone's name in chat to pick a color just for them to override these settings.");

        Title("How names look");
        foreach (var (style, label) in ((NameStyle, string)[])[(NameStyle.Full, "Full name"), (NameStyle.First, "First name"), (NameStyle.Initials, "Initials")])
        {
            if (ImGui.RadioButton(label, s.NameStyle == style)) Set(() => s.NameStyle = style);
            ImGui.SameLine();
        }

        ImGui.NewLine();
        Toggle("Show full name in Settings and Menus", s.FullNamesInMenus, x => s.FullNamesInMenus = x);
        Toggle("Show the home world", s.ShowWorld, x => s.ShowWorld = x);
        Toggle("Streamer mode", s.StreamerMode, x => s.StreamerMode = x);
        Help("Streamer mode shows only initials, except for names inside messages.");
    }

    private void AlertsSection()
    {
        var s = host.Settings;
        Title("Alert me about");
        Toggle("Every direct message", s.AlertOnDirectMessages, x => s.AlertOnDirectMessages = x);
        Help("For certain people only: turn this off, then click their name and choose \"Always alert me\".");
        ImGui.TextUnformatted("Words, such as your name");
        ImGui.SetNextItemWidth(Theme.Px(220));
        var add = ImGui.InputTextWithHint("##keyword", "Add a word", ref newKeyword, 40, ImGuiInputTextFlags.EnterReturnsTrue);
        ImGui.SameLine();
        if ((ImGui.Button("Add") || add) && newKeyword.Trim().Length > 0)
        {
            if (!s.Keywords.Contains(newKeyword.Trim(), StringComparer.OrdinalIgnoreCase)) s.Keywords.Add(newKeyword.Trim());
            newKeyword = "";
            host.Save();
        }

        foreach (var word in s.Keywords.ToList())
        {
            if (ImGui.Button($"{word}  x##{word}")) Set(() => s.Keywords.Remove(word));
            ImGui.SameLine(0, Theme.Px(5));
            if (ImGui.GetContentRegionAvail().X < Theme.Px(100)) ImGui.NewLine();
        }

        if (s.Keywords.Count > 0) ImGui.NewLine();

        Title("How");
        Toggle("Play a sound", s.AlertSound, x => s.AlertSound = x);
        if (s.AlertSound)
        {
            ImGui.SameLine();
            ImGui.SetNextItemWidth(Theme.Px(130));
            if (PersonCard.SoundCombo(host, "##sound", s.Sound, false) is { } sound) Set(() => s.Sound = sound);
        }

        Toggle("Flash the taskbar", s.AlertFlash, x => s.AlertFlash = x);
        Toggle("Open for direct messages", s.OpenOnDirectMessage, x => s.OpenOnDirectMessage = x);
        Toggle("Stay quiet in combat", s.QuietInCombat, x => s.QuietInCombat = x, "People set to \"Always alert me\" still come through.");
        LinkPearl();
    }

    /// <summary>Only for those who have Aetherphone, since it would mean nothing to anyone else.</summary>
    private void LinkPearl()
    {
        var state = host.LinkPearl;
        if (state == LinkPearlState.Missing) return;
        Title("LinkPearl in Aetherphone");
        if (state == LinkPearlState.Unknown)
        {
            Help("This version of Aetherphone can't be changed from here. In LinkPearl's own settings, turn on \"Pause notifications\".");
            if (ImGui.Button("Open LinkPearl")) host.OpenLinkPearl();
            return;
        }

        var off = state == LinkPearlState.Off;
        if (ImGui.Button(off ? "Turn LinkPearl On" : "Turn off LinkPearl")) host.TurnOffLinkPearl(!off);
        Help(off
            ? "LinkPearl is off. Turning it back on brings back the settings you had."
            : "Stops the notifications, sounds, pop-ups, unread number, hotkey and right-click entry. The rest of your Aetherphone stays as is. Click Turn On to re-enable.");
    }

    private void People()
    {
        var s = host.Settings;
        Help("This list contains Everyone you have given: a Color, Alert, Nickname or Note.");
        ImGui.Dummy(new Vector2(0, Theme.Px(6)));
        ImGui.TextUnformatted("Manually Add Person to List:");
        var add = ImGui.CalcTextSize("Add").X + ImGui.GetStyle().FramePadding.X * 2 + ImGui.GetStyle().ItemSpacing.X;
        ImGui.SetNextItemWidth(MathF.Min(Theme.Px(240), ImGui.GetContentRegionAvail().X - add));
        ImGui.InputTextWithHint("##person", "First Last@World", ref newPerson, 60);
        ImGui.SameLine();
        var typed = PlayerId.Parse(newPerson);
        ImGui.BeginDisabled(typed == null);
        if (ImGui.Button("Add") && typed is { } added)
        {
            openPerson = added;
            newPerson = "";
        }

        ImGui.EndDisabled();
        var list = s.People.Where(p => p.Value is not { Closed: true } || p.Value.Color != null || p.Value.Alert != 0 || p.Value.Nickname.Length + p.Value.Note.Length > 0)
            .Select(p => PlayerId.Parse(p.Key)).OfType<PlayerId>().ToList();
        if (openPerson is { } extra && !list.Contains(extra)) list.Insert(0, extra);
        foreach (var player in list)
        {
            ImGui.PushStyleColor(ImGuiCol.Text, Theme.Vec(Names.Color(s, player, Channel.Tell)));
            var open = ImGui.Selectable($"{Names.Full(s, player)}##{player.Key}", openPerson == player);
            ImGui.PopStyleColor();
            if (open) openPerson = openPerson == player ? null : player;
            if (openPerson != player) continue;
            ImGui.Indent(Theme.Px(12));
            PersonCard.DrawOptions(host, player);
            ImGui.Unindent(Theme.Px(12));
            ImGui.Separator();
        }
    }

    private void HistorySection()
    {
        var s = host.Settings;
        ImGui.Dummy(new Vector2(0, Theme.Px(4)));
        if (ImGui.Button("Search"))
        {
            view.OpenSearch(null);
            host.ShowMain();
        }

        Help("Opens the Chat's Search Feature.");
        Title("Saved on this PC");
        Toggle("Direct messages", s.SaveHistory, x => s.SaveHistory = x, "One plain text file for each person.");
        Toggle("Channels", s.SaveChannels, x => s.SaveChannels = x, "The last 500 messages of each, in one text file for each channel. Messages from your RP partners are kept longer up to 10,000 lines of the general chat logs. (This is to help keep those RP chats complete as they aren't copied, just filtered.)");

        Title("Location");
        ImGui.PushTextWrapPos(0);
        ImGui.TextUnformatted(host.HistoryFolder);
        ImGui.PopTextWrapPos();
        if (ImGui.Button("Open")) host.OpenHistoryFolder();
        ImGui.BeginDisabled(host.HistoryMoving);
        ImGui.SameLine();
        if (ImGui.Button("Change location")) host.PickHistoryFolder();
        if (s.HistoryFolder.Length > 0)
        {
            ImGui.SameLine();
            if (ImGui.Button("Use default")) host.ResetHistoryFolder();
        }

        ImGui.EndDisabled();
        Help(host.HistoryMoving ? "Moving your messages..." : host.HistoryNote.Length > 0 ? host.HistoryNote : "Changing it also moves everything saved so far.");

        Title("Delete saved channels");
        if (deletingChannels)
        {
            if (Theme.DangerButton("Delete for good##channels"))
            {
                host.DeleteChannels();
                deletingChannels = false;
            }

            ImGui.SameLine();
            if (ImGui.Button("Keep##channels")) deletingChannels = false;
        }
        else if (ImGui.Button("Delete all channels")) deletingChannels = true;

        Title("Delete someone's history");
        foreach (var conversation in host.Book.Direct.OrderBy(c => c.With!.Value.Name).ToList())
        {
            var player = conversation.With!.Value;
            ImGui.PushID(player.Key);
            if (deleting == player)
            {
                if (Theme.DangerButton("Delete for good"))
                {
                    host.DeleteHistory(player);
                    deleting = null;
                }

                ImGui.SameLine();
                if (ImGui.Button("Keep")) deleting = null;
            }
            else if (ImGui.Button("Delete")) deleting = player;

            ImGui.SameLine();
            ImGui.TextUnformatted(Names.Full(s, player));
            ImGui.PopID();
        }
    }

    private void About()
    {
        Title("ModernChat");
        ImGui.TextUnformatted($"Version {typeof(SettingsPage).Assembly.GetName().Version?.ToString(3)}, by Robbie");
        Title("Your data");
        Help("Chat logs and data are never loaded or read by anything except ModernChat on your own PC. Nobody from the development team would ever ask to see them for any reason.");
        ImGui.Dummy(new Vector2(0, Theme.Px(3)));
        Help("Everything except group chats and tells to people who are offline is ordinary game chat: the FFXIV client sends and receives it, and ModernChat sends it nowhere else.");
        ImGui.Dummy(new Vector2(0, Theme.Px(3)));
        Help("Messages in a group chat go through the ModernChat server. They are encrypted on your PC, and only the people in that chat can read them. The server deletes each message as soon as everyone has it. When someone is offline, it keeps the message for them for up to 7 days, and then deletes it.");
        ImGui.Dummy(new Vector2(0, Theme.Px(3)));
        Help("A tell to someone who is offline waits on the server if you both have ModernChat and have written to each other before. It is encrypted on your PC, and only the two of you can read it. The server doesn't know who it is from or for. It deletes the tell when they have it, when you take it back, or after 14 days. The first time you two write, ModernChat sends one hidden tell with the key for this. You can turn this off in Sending.");
        ImGui.Dummy(new Vector2(0, Theme.Px(3)));
        Help("Invites to a group chat go through the server too, encrypted on your PC for the person you invite. The server keeps an invite until they answer it, for up to 14 days, and only knows it by scrambled codes. While you play, ModernChat stays connected to the server to get invites and messages, and the people in your group chats see that you are online. If you decline, nobody is told. The first time, ModernChat sends one tell between the two of you that it hides, to check that you are who you say.");
        ImGui.Dummy(new Vector2(0, Theme.Px(3)));
        Help("The server also keeps: for each group chat, its name and members, encrypted, and which of the unnamed members joined, until everyone left or nobody used it for 90 days. And for each character with ModernChat, a scrambled code without the name and a public key to encrypt invites with, for 30 days after they last played.");
        ImGui.Dummy(new Vector2(0, Theme.Px(3)));
        Help("To know who has ModernChat, the server is asked about the people in your direct messages, group chats and party, also by scrambled codes. It keeps no record of who asked about whom. You can turn this off in Sending.");
        ImGui.Dummy(new Vector2(0, Theme.Px(3)));
        Help("It runs at Cloudflare, which sees IP addresses as every website does. Cloudflare can keep backup copies of what was stored for up to 30 days, encrypted in the same way. What was said is saved on your own PC only, if that is on in the settings.");
        ImGui.Dummy(new Vector2(0, Theme.Px(3)));
        Help("BetterTTV's emotes come from betterttv.net. It sees your IP address, as every website does, and which emote pictures are loaded, but nothing that is said. You can turn this off in Look.");
        Title("Made with");
        Credit("Emoji pictures", "Twemoji, © Twitter, Inc and other contributors", "CC BY 4.0", "https://creativecommons.org/licenses/by/4.0/");
        Credit("FFXIV emotes", "Pictures from your own game files", "© SQUARE ENIX", "https://na.finalfantasyxiv.com/");
        Credit("BetterTTV emotes", "Made by BetterTTV's users, who own them", "betterttv.com", "https://betterttv.com/emotes/top");
        Credit("Font", "Inter, © The Inter Project Authors", "SIL Open Font License 1.1", "https://scripts.sil.org/OFL");
        Credit("Spelling words", "SCOWL, © Kevin Atkinson and others. License in words-license.txt.", "wordlist.aspell.net", "http://wordlist.aspell.net/");
    }

    /// <summary>What it is, who made it, and its license, which opens in the browser.</summary>
    private void Credit(string what, string from, string license, string address)
    {
        ImGui.TextUnformatted(what);
        Help(from);
        ImGui.PushStyleColor(ImGuiCol.Text, Theme.Vec(Theme.Accent));
        ImGui.TextUnformatted(license);
        ImGui.PopStyleColor();
        if (ImGui.IsItemHovered())
        {
            Theme.Hand();
            ImGui.SetTooltip(address);
        }

        if (ImGui.IsItemClicked()) host.OpenLink(new Run(license, LinkKind.Url, address));
        ImGui.Dummy(new Vector2(0, Theme.Px(3)));
    }
}
