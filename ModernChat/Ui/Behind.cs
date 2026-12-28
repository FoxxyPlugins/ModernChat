using System.Numerics;
using Dalamud.Bindings.ImGui;
using ModernChat.Core;

namespace ModernChat.Ui;

/// <summary>
/// Plugins are drawn after the game, so always on top of it. To look as if it is behind the game's windows, a window is
/// left out where those are, and the mouse goes through it there.
/// </summary>
public static unsafe class Behind
{
    /// <summary>Call after the windows are drawn and before the frame ends.</summary>
    /// <param name="windows">The windows, by id. Menus they opened stay in front.</param>
    public static void Cut(IReadOnlyCollection<uint> windows, IReadOnlyList<Cover> covers)
    {
        if (covers.Count == 0 || windows.Count == 0) return;
        var mouse = ImGui.GetMousePos();
        ref var all = ref ImGui.GetCurrentContext().Handle->Windows;
        for (var i = 0; i < all.Size; i++)
        {
            var window = all[i].Handle;
            if (window->Active == 0 || window->RootWindow == null || !windows.Contains(window->RootWindow->ID)) continue;
            var area = new Box(window->Pos.X, window->Pos.Y, window->Pos.X + window->Size.X, window->Pos.Y + window->Size.Y);
            var over = covers.Where(c => c.Around.Overlaps(area)).ToList();
            if (over.Count == 0) continue;
            Cut(window->DrawList, over.SelectMany(c => c.Parts).ToList());
            // ImGui knows one hole for the mouse in each window. It is looked at in the next frame, so the nearest is the one that counts.
            var near = over.Select(c => c.Around).MinBy(h => h.Distance(mouse.X, mouse.Y));
            window->HitTestHoleOffset = new ImVec2Ih((short)(near.Left - area.Left), (short)(near.Top - area.Top));
            window->HitTestHoleSize = new ImVec2Ih((short)(near.Right - near.Left), (short)(near.Bottom - near.Top));
        }
    }

    /// <summary>Draws each piece once for every part of its place that is not covered.</summary>
    private static void Cut(ImDrawList* list, List<Box> holes)
    {
        var commands = new List<ImDrawCmd>();
        foreach (var command in list->CmdBuffer.AsSpan())
        {
            var clip = command.ClipRect;
            var place = new Box(clip.X, clip.Y, clip.Z, clip.W);
            if (command.ElemCount == 0 || command.UserCallback != null || !holes.Exists(h => h.Overlaps(place)))
            {
                commands.Add(command);
                continue;
            }

            foreach (var part in Cutout.Without(place, holes))
                commands.Add(command with { ClipRect = new Vector4(part.Left, part.Top, part.Right, part.Bottom) });
        }

        list->CmdBuffer.Resize(commands.Count);
        for (var i = 0; i < commands.Count; i++) list->CmdBuffer[i] = commands[i];
    }
}
