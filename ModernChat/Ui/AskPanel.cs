using System.Numerics;
using Dalamud.Bindings.ImGui;
using ModernChat.Core;

namespace ModernChat.Ui;

/// <summary>The question that comes up when someone asks to turn on ModernChat formatting.</summary>
public static class AskPanel
{
    /// <summary>True for yes, false for no, null while there is no answer.</summary>
    public static bool? Draw(IChatHost host, PlayerId player)
    {
        bool? answer = null;
        var pad = Theme.Px(12);
        var start = ImGui.GetCursorPos();
        ImGui.SetCursorPos(start + new Vector2(pad, Theme.Px(10)));
        ImGui.BeginGroup();
        ImGui.TextUnformatted("Enable ModernChat for");
        ImGui.SameLine(0, Theme.Px(4));
        ImGui.TextColored(Theme.Vec(Names.Color(host.Settings, player, Channel.Tell)), Names.Display(host.Settings, player));
        ImGui.SameLine(0, 0);
        ImGui.TextUnformatted("?");
        ImGui.TextDisabled("Your DMs with them keep bold, line breaks and emoji.");
        ImGui.Dummy(new Vector2(0, Theme.Px(2)));
        if (Theme.PrimaryButton("Enable")) answer = true;
        ImGui.SameLine();
        if (ImGui.Button("Not now")) answer = false;
        ImGui.EndGroup();
        // Makes room on the right and at the bottom too.
        ImGui.SetCursorPos(ImGui.GetItemRectMax() - ImGui.GetWindowPos());
        ImGui.Dummy(new Vector2(pad, Theme.Px(10)));
        return answer;
    }
}
