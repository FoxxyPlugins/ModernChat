using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace ModernChat.Ui;

/// <summary>
/// The line between the tabs and the messages, to drag. It is a small child of its own on top of both sides:
/// they are children too, and would take the mouse from anything in the window behind them.
/// </summary>
public sealed class Splitter(IChatHost host)
{
    private const float Least = 56, Most = 400;
    private float grab;

    /// <summary>How wide the tabs are on screen, with room left for the messages.</summary>
    public static float Side(float width, float window) => MathF.Min(Theme.Px(Math.Clamp(width, Least, Most)), window * 0.6f);

    /// <param name="at">The corner of the window, and <paramref name="side"/> how far from it the line is.</param>
    /// <param name="width">The remembered width, changed while the line is dragged.</param>
    public void Draw(Vector2 at, float side, float height, Action<float> width)
    {
        var wide = Theme.Px(8);
        ImGui.SetCursorScreenPos(at + new Vector2(side - wide / 2, Theme.Px(22)));
        // The buttons at the bottom of the sidebar stay free, and so does the corner that resizes the window.
        var size = new Vector2(wide, height - Theme.Px(46));
        if (size.Y < 1) return;
        ImGui.BeginChild("##splitter", size, false, ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse | ImGuiWindowFlags.NoBackground | ImGuiWindowFlags.NoMove);
        ImGui.InvisibleButton("##drag", size);
        var held = ImGui.IsItemActive();
        if (held || ImGui.IsItemHovered())
        {
            ImGui.SetMouseCursor(ImGuiMouseCursor.ResizeEw);
            var middle = at + new Vector2(side, 0);
            ImGui.GetWindowDrawList().AddLine(middle + new Vector2(0, Theme.Px(22)), middle + new Vector2(0, height - Theme.Px(24)), Theme.Col(Theme.Accent, held ? 1 : 0.6f), Theme.Px(2));
        }

        if (ImGui.IsItemActivated()) grab = ImGui.GetMousePos().X - at.X - side;
        if (held) width(Math.Clamp((ImGui.GetMousePos().X - at.X - grab) / Theme.Scale, Least, Most));
        if (ImGui.IsItemDeactivated()) host.Save();
        ImGui.EndChild();
    }
}
