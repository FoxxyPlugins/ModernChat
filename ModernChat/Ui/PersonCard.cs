using System.Numerics;
using Dalamud.Bindings.ImGui;
using ModernChat.Core;

namespace ModernChat.Ui;

/// <summary>The pop-up for one player: message them, their color, alerts, nickname and note.</summary>
public sealed class PersonCard(IChatHost host, Action<PlayerId> message)
{
    private static readonly SoftWrap NoteWrap = new();
    private static readonly ImGui.ImGuiInputTextCallbackDelegate OnNote = (scoped ref ImGuiInputTextCallbackData data) =>
    {
        WrapBox.Fit(NoteWrap, ref data, noteWidth);
        return 0;
    };

    private static PlayerId? noteOf;
    private static string noteText = "", noteShown = "";
    private static float noteWidth;
    private static bool noteActive;

    private PlayerId player;
    private bool open;

    public void Open(PlayerId who) => (player, open) = (who, true);

    /// <summary>Opens the direct messages with someone, ready to type.</summary>
    public void Message(PlayerId who) => message(who);

    public void Draw()
    {
        if (open) ImGui.OpenPopup("##person");
        open = false;
        ImGui.SetNextWindowSize(new Vector2(Labels + Theme.Px(252), 0));
        if (!Menus.Begin("##person")) return;

        var s = host.Settings;
        var color = Names.Color(s, player, Channel.Tell);
        var at = ImGui.GetCursorScreenPos();
        var draw = ImGui.GetWindowDrawList();
        var name = Names.Full(s, player);
        Theme.DrawText(draw, at, Theme.Px(16), Theme.Col(color), name);
        var full = s.StreamerMode || name.Contains(player.Key) ? "" : name.Contains(player.Name) ? player.World : player.Key;
        Theme.DrawText(draw, at + new Vector2(Theme.TextWidth(name, Theme.Px(16)) + Theme.Px(6), Theme.Px(2)), Theme.Px(13), Theme.Col(Theme.Muted), full);
        ImGui.Dummy(new Vector2(0, Theme.Px(17)));

        if (player != host.Me)
        {
            if (Theme.PrimaryButton("Message"))
            {
                message(player);
                ImGui.CloseCurrentPopup();
            }

            ImGui.SameLine();
            if (ImGui.Button("Invite")) host.Invite(player);
            ImGui.SameLine();
            ImGui.BeginDisabled(!host.Nearby.Contains(player));
            if (ImGui.Button("Target")) host.Target(player);
            ImGui.EndDisabled();
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled) && !host.Nearby.Contains(player)) Theme.Tip("Not Nearby");
        }

        ImGui.Separator();
        DrawOptions(host, player);
        ImGui.EndPopup();
    }

    /// <summary>The line in right-click menus that targets someone in the game. Grey while they are too far away.</summary>
    /// <param name="named">With their name, where it isn't clear whose menu it is.</param>
    private static void TargetItem(IChatHost host, PlayerId player, bool named = false)
    {
        if (player == host.Me) return;
        var near = host.Nearby.Contains(player);
        if (ImGui.Selectable(named ? $"Target {Names.Full(host.Settings, player)}##{player.Key}" : "Target", false, near ? ImGuiSelectableFlags.None : ImGuiSelectableFlags.Disabled)) host.Target(player);
        if (!near && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Theme.Tip("Not Nearby");
    }

    /// <summary>What the right-click menus have for a player: the game's own actions for them.</summary>
    /// <param name="tell">Opens the direct messages with them, ready to type.</param>
    /// <param name="named">With their name, where it isn't clear whose menu it is.</param>
    public static void Actions(IChatHost host, PlayerId player, Action<PlayerId> tell, bool named = false)
    {
        if (player == host.Me) return;
        ImGui.PushID(player.Key);
        TargetItem(host, player, named);
        if (ImGui.Selectable("Send Tell")) tell(player);
        Item(host, player, PlayerAction.Plate, "Adventurer Plate");
        Item(host, player, PlayerAction.AddFriend, "Add Friend");
        if (ImGui.BeginMenu("Party Options"))
        {
            Item(host, player, PlayerAction.Invite, "Add to Party");
            Item(host, player, PlayerAction.Promote, "Promote");
            Item(host, player, PlayerAction.Kick, "Kick");
            ImGui.EndMenu();
        }

        // One step more, so that a slip of the mouse doesn't do it.
        if (ImGui.BeginMenu("Blacklist"))
        {
            Item(host, player, PlayerAction.Blacklist, $"Blacklist {Names.Full(host.Settings, player)}");
            ImGui.EndMenu();
        }

        ImGui.Separator();
        ImGui.PopID();
    }

    /// <summary>Grey when it can't be done, with the reason on hover.</summary>
    private static void Item(IChatHost host, PlayerId player, PlayerAction action, string label)
    {
        var blocked = host.Blocked(action, player);
        if (ImGui.Selectable(label, false, blocked == null ? ImGuiSelectableFlags.None : ImGuiSelectableFlags.Disabled)) host.Do(action, player);
        if (blocked != null && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Theme.Tip(blocked);
    }

    /// <summary>Room for the longest name of a setting, which is wider in some fonts.</summary>
    private static float Labels => MathF.Max(Theme.Px(68), ImGui.CalcTextSize("Nickname").X + Theme.Px(6));

    /// <summary>The settings for one player, also shown on the People page.</summary>
    public static void DrawOptions(IChatHost host, PlayerId player)
    {
        var s = host.Settings;
        var person = s.Person(player) ?? new PersonSettings();
        void Edit(Action<PersonSettings> edit)
        {
            s.EditPerson(player, edit);
            host.Save();
        }

        var label = Labels;
        void Row(string text)
        {
            // From where the name starts: the People page indents these.
            var start = ImGui.GetCursorPosX();
            ImGui.AlignTextToFramePadding();
            ImGui.TextDisabled(text);
            ImGui.SameLine(start + label);
            ImGui.SetNextItemWidth(-1);
        }

        // Stays on the line, or goes to the next one where the window is too narrow.
        void Beside(float width, float gap)
        {
            ImGui.SameLine(0, gap);
            if (ImGui.GetContentRegionAvail().X >= width) return;
            ImGui.NewLine();
            ImGui.SetCursorPosX(ImGui.GetCursorPosX() + label);
        }

        ImGui.PushID(player.Key);
        Row("Color");
        var current = Theme.Vec(Names.Color(s, player, Channel.Tell));
        var rgb = new Vector3(current.X, current.Y, current.Z);
        if (ImGui.ColorEdit3("##color", ref rgb, ImGuiColorEditFlags.NoInputs | ImGuiColorEditFlags.NoLabel)) s.EditPerson(player, p => p.Color = Theme.FromVec(rgb));
        if (ImGui.IsItemDeactivatedAfterEdit()) host.Save();
        foreach (var swatch in (uint[])[0xF28B82, 0xF5B971, 0xE6D36F, 0x86D49A, 0x6CCBD9, 0x86B4F7, 0xF29BC4])
        {
            Beside(Theme.Px(17), Theme.Px(3));
            if (ImGui.ColorButton($"##{swatch:X}", Theme.Vec(swatch), ImGuiColorEditFlags.NoTooltip, new Vector2(Theme.Px(17), ImGui.GetFrameHeight()))) Edit(p => p.Color = swatch);
        }

        if (person.Color != null)
        {
            Beside(ImGui.CalcTextSize("Auto").X + ImGui.GetStyle().FramePadding.X * 2, Theme.Px(6));
            if (ImGui.SmallButton("Auto")) Edit(p => p.Color = null);
        }

        Row("Alerts");
        var names = new[] { "Usual rules", "Always alert me", "Never alert me" };
        if (ImGui.BeginCombo("##alerts", names[(int)person.Alert]))
        {
            for (var i = 0; i < names.Length; i++)
                if (ImGui.Selectable(names[i], (int)person.Alert == i))
                {
                    var rule = (AlertRule)i;
                    Edit(p => p.Alert = rule);
                }

            ImGui.EndCombo();
        }

        if (person.Alert != AlertRule.Never)
        {
            Row("Sound");
            if (SoundCombo(host, "##sound", person.Sound, true) is { } sound) Edit(p => p.Sound = sound);
        }

        Row("Sends");
        var formats = new[] { s.HasModernChat(player) ? "Formatted (automatic)" : "Plain text (automatic)", "ModernChat Enabled", "Always plain text" };
        if (ImGui.BeginCombo("##format", formats[(int)person.Format]))
        {
            for (var i = 0; i < formats.Length; i++)
                if (ImGui.Selectable(i == 0 ? "Automatic" : formats[i], (int)person.Format == i))
                {
                    var rule = (FormatRule)i;
                    Edit(p => p.Format = rule);
                }

            ImGui.EndCombo();
        }

        Row("Nickname");
        var nickname = person.Nickname;
        if (ImGui.InputTextWithHint("##nickname", "Only you see this", ref nickname, 40)) s.EditPerson(player, p => p.Nickname = nickname);
        if (ImGui.IsItemDeactivatedAfterEdit()) host.Save();
        Row("Note");
        // One box is in use at a time, so they share what remembers its wraps.
        if (noteOf != player || person.Note != noteText)
        {
            (noteOf, noteText, noteShown) = (player, person.Note, person.Note);
            NoteWrap.Reset();
        }

        var box = new Vector2(ImGui.GetContentRegionAvail().X, ImGui.GetTextLineHeight() * 8 + ImGui.GetStyle().FramePadding.Y * 2);
        noteWidth = box.X - ImGui.GetStyle().FramePadding.X * 2 - ImGui.GetStyle().ScrollbarSize;
        if (!noteActive) noteShown = WrapBox.Fit(NoteWrap, noteShown, 0, noteWidth).Text;
        var corner = ImGui.GetCursorScreenPos();
        if (ImGui.InputTextMultiline("##note", ref noteShown, 4000, box, ImGuiInputTextFlags.CallbackAlways, OnNote))
        {
            noteText = NoteWrap.Plain(noteShown);
            s.EditPerson(player, p => p.Note = noteText);
        }

        noteActive = ImGui.IsItemActive();
        if (noteShown.Length == 0) ImGui.GetWindowDrawList().AddText(corner + ImGui.GetStyle().FramePadding, Theme.Col(Theme.Muted), "Only you see this");
        if (ImGui.IsItemDeactivatedAfterEdit()) host.Save();
        ImGui.PopID();
    }

    /// <summary>Picks one of the game's 16 chat sounds and plays it. Null when nothing was picked.</summary>
    public static int? SoundCombo(IChatHost host, string id, int current, bool canUseUsual)
    {
        int? picked = null;
        if (!ImGui.BeginCombo(id, current == 0 ? "Usual sound" : $"Sound {current}")) return null;
        for (var i = canUseUsual ? 0 : 1; i <= 16; i++)
            if (ImGui.Selectable(i == 0 ? "Usual sound" : $"Sound {i}", i == current))
            {
                picked = i;
                host.PlaySound(i == 0 ? host.Settings.Sound : i);
            }

        ImGui.EndCombo();
        return picked;
    }
}
