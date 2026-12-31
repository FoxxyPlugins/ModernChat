using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace ModernChat.Ui;

/// <summary>
/// ImGui also resizes a window from its lower left corner, and takes every click there before the buttons do.
/// While the mouse is in that corner, resizing from the edges is off; everywhere else it works as usual.
/// </summary>
public sealed class Corner
{
    private Vector2 at, size;
    private bool inside, before;
    private static bool? held;

    /// <summary>
    /// Call before any window is drawn. Docked, the window that holds this one is resized instead, and ImGui looks at that one
    /// before the plugins draw. So the switch stays off until here then.
    /// </summary>
    public static void Restore()
    {
        if (held is { } was) ImGui.GetIO().ConfigWindowsResizeFromEdges = was;
        held = null;
    }

    /// <summary>Call right before the window begins.</summary>
    public void Before()
    {
        var io = ImGui.GetIO();
        before = io.ConfigWindowsResizeFromEdges;
        var side = ImGui.GetFontSize() * 2;
        // Not decided anew in the middle of a drag.
        if (!ImGui.IsMouseDown(ImGuiMouseButton.Left)) inside = Theme.Hit(new Vector2(at.X, at.Y + size.Y - side), new Vector2(at.X + side, at.Y + size.Y));
        if (inside) io.ConfigWindowsResizeFromEdges = false;
    }

    /// <summary>Call right after it began.</summary>
    public void After(bool shown)
    {
        if (shown && inside && ImGui.IsWindowDocked()) held ??= before;
        else ImGui.GetIO().ConfigWindowsResizeFromEdges = before;
        if (shown) (at, size) = (ImGui.GetWindowPos(), ImGui.GetWindowSize());
    }

    /// <summary>
    /// Shows that the window can be resized: a line around its lower right corner, thicker while the mouse can grab it.
    /// Call last, inside the window. It has a layer of its own, above the contents, that takes no room and no clicks.
    /// </summary>
    public static void Outline()
    {
        var window = ImGuiP.GetCurrentWindow();
        // Docked with another window, its grip belongs to the window that holds them both. That one isn't there yet
        // for the first frames after the start, and asking ImGui for the grip then crashes the game.
        if (Homeless(window)) return;
        var grip = ImGuiP.GetWindowResizeCornerID(window, 0);
        var held = ImGuiP.GetActiveID() == grip;
        var bold = held || ImGuiP.GetHoveredID() == grip;
        var end = ImGui.GetWindowPos() + ImGui.GetWindowSize();
        var side = new Vector2(Theme.Px(14));
        var round = ImGui.GetStyle().WindowRounding;

        ImGui.SetCursorScreenPos(end - side);
        if (ImGui.BeginChild("##corner", side, false, ImGuiWindowFlags.NoInputs | ImGuiWindowFlags.NoBackground | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoSavedSettings))
        {
            var draw = ImGui.GetWindowDrawList();
            var thick = Theme.Px(bold ? 3 : 1.5f);
            var at = end - new Vector2(thick / 2);
            var bend = MathF.Max(1, round - thick / 2);
            draw.PushClipRect(end - side, end, false);
            draw.PathLineTo(new Vector2(at.X, end.Y - side.Y));
            draw.PathArcTo(at - new Vector2(bend), bend, 0, MathF.PI / 2);
            draw.PathLineTo(new Vector2(end.X - side.X, at.Y));
            draw.PathStroke(Theme.Col(Theme.Accent, bold ? 1 : 0.75f), ImDrawFlags.None, thick);
            draw.PopClipRect();
        }

        ImGui.EndChild();
    }

    private static unsafe bool Homeless(ImGuiWindowPtr window) =>
        window.Handle->DockIsActive && (window.Handle->DockNode == null || window.Handle->DockNode->HostWindow == null);
}
