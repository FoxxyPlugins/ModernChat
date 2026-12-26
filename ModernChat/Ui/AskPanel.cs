using System.Numerics;
using Dalamud.Bindings.ImGui;
using ModernChat.Core;

namespace ModernChat.Ui;

/// <summary>The question that comes up when someone asks to turn on ModernChat formatting, or to join a group chat.</summary>
public static class AskPanel
{
    /// <summary>True for yes, false for no, null while there is no answer.</summary>
    public static bool? Draw(IChatHost host, PlayerId player) => Draw("Enable", () =>
    {
        ImGui.TextUnformatted("Enable ModernChat for");
        ImGui.SameLine(0, Theme.Px(4));
        Name(host, player);
        ImGui.SameLine(0, 0);
        ImGui.TextUnformatted("?");
        ImGui.TextDisabled("Your DMs with them keep bold, line breaks and emoji.");
    });

    /// <summary>The same for an invite to a shared group chat.</summary>
    public static bool? Draw(IChatHost host, GroupInvite invite) => Draw("Join", () =>
    {
        Name(host, invite.From);
        ImGui.SameLine(0, Theme.Px(4));
        ImGui.TextUnformatted($"invites you to \"{invite.Word.Name}\"");
        ImGui.PushStyleColor(ImGuiCol.Text, Theme.Vec(Theme.Muted));
        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + Theme.Px(320));
        if (invite.Others is { Count: > 0 }) ImGui.TextUnformatted($"Also in it: {string.Join(", ", invite.Others.Select(p => Names.Display(host.Settings, p)))}");
        ImGui.TextUnformatted("What is written there goes through the ModernChat server, encrypted so that only the people in it can read it.");
        ImGui.PopTextWrapPos();
        ImGui.PopStyleColor();
    });

    private static void Name(IChatHost host, PlayerId player) => ImGui.TextColored(Theme.Vec(Names.Color(host.Settings, player, Channel.Tell)), Names.Display(host.Settings, player));

    private static bool? Draw(string agree, Action question)
    {
        bool? answer = null;
        var pad = Theme.Px(12);
        var start = ImGui.GetCursorPos();
        ImGui.SetCursorPos(start + new Vector2(pad, Theme.Px(10)));
        ImGui.BeginGroup();
        question();
        ImGui.Dummy(new Vector2(0, Theme.Px(2)));
        if (Theme.PrimaryButton(agree)) answer = true;
        ImGui.SameLine();
        if (ImGui.Button("Not now")) answer = false;
        ImGui.EndGroup();
        // Makes room on the right and at the bottom too.
        ImGui.SetCursorPos(ImGui.GetItemRectMax() - ImGui.GetWindowPos());
        ImGui.Dummy(new Vector2(pad, Theme.Px(10)));
        return answer;
    }
}
