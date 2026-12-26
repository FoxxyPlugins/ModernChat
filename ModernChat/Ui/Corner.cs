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
        ImGui.GetIO().ConfigWindowsResizeFromEdges = before;
        if (shown) (at, size) = (ImGui.GetWindowPos(), ImGui.GetWindowSize());
    }
}
