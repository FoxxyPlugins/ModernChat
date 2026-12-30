using System.Numerics;
using Dalamud.Bindings.ImGui;
using ModernChat.Core;

namespace ModernChat.Ui;

/// <summary>The question that comes up when someone invites to a group chat.</summary>
public static class AskPanel
{
    /// <summary>True for yes, false for no, null while there is no answer.</summary>
    public static bool? Draw(IChatHost host, GroupInvite invite) => Draw("Accept", "Decline", () =>
    {
        Name(host, invite.From);
        ImGui.SameLine(0, Theme.Px(4));
        ImGui.TextUnformatted($"invites you to \"{invite.Word.Name}\"");
        if (invite.Others.Count == 0) return;
        ImGui.PushStyleColor(ImGuiCol.Text, Theme.Vec(Theme.Muted));
        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + Theme.Px(320));
        ImGui.TextUnformatted($"Also in it: {string.Join(", ", invite.Others.Select(p => Names.Full(host.Settings, p)))}");
        ImGui.PopTextWrapPos();
        ImGui.PopStyleColor();
    });

    private static void Name(IChatHost host, PlayerId player) => ImGui.TextColored(Theme.Vec(Names.Color(host.Settings, player, Channel.Tell)), Names.Full(host.Settings, player));

    private static bool? Draw(string agree, string refuse, Action question)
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
        if (ImGui.Button(refuse)) answer = false;
        ImGui.EndGroup();
        // Makes room on the right and at the bottom too.
        ImGui.SetCursorPos(ImGui.GetItemRectMax() - ImGui.GetWindowPos());
        ImGui.Dummy(new Vector2(pad, Theme.Px(10)));
        return answer;
    }
}
