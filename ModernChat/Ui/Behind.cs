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
    /// <summary>What Dalamud puts in place of a function to have the blur drawn there.</summary>
    private static readonly void* Blur = (void*)-1;

    /// <summary>Call after the windows are drawn and before the frame ends.</summary>
    /// <param name="windows">The windows, by id. Menus they opened stay in front.</param>
    public static void Cut(IReadOnlyCollection<uint> windows, IReadOnlyList<Cover> covers)
    {
        if (covers.Count == 0 || windows.Count == 0) return;
        ref var all = ref ImGui.GetCurrentContext().Handle->Windows;
        var holders = new Dictionary<nint, List<Cover>>();
        for (var i = 0; i < all.Size; i++)
        {
            var window = all[i].Handle;
            if (window->Active == 0 || window->RootWindow == null || !windows.Contains(window->RootWindow->ID)) continue;
            var area = new Box(window->Pos.X, window->Pos.Y, window->Pos.X + window->Size.X, window->Pos.Y + window->Size.Y);
            Cut(window, area, covers.Where(c => c.Around.Overlaps(area)).ToList());

            // Docked, its background and frame are drawn by the window that holds it. That one can hold other plugins' windows too,
            // so only this one's place in it is cut.
            if (!window->DockIsActive || window->DockNode == null || window->DockNode->HostWindow == null) continue;
            var node = window->DockNode;
            // With the line to the next window in it, which is 2 pixels wide and belongs to neither.
            const float line = 2;
            var place = new Box(node->Pos.X - line, node->Pos.Y - line, node->Pos.X + node->Size.X + line, node->Pos.Y + node->Size.Y + line);
            if (!holders.TryGetValue((nint)node->HostWindow, out var held)) holders[(nint)node->HostWindow] = held = [];
            held.AddRange(covers.Where(c => c.Around.Overlaps(place)).Select(c => new Cover(c.Around.Within(place), c.Parts.Where(p => p.Overlaps(place)).Select(p => p.Within(place)).ToList())));
        }

        foreach (var (holder, over) in holders)
        {
            var window = (ImGuiWindow*)holder;
            Cut(window, new Box(window->Pos.X, window->Pos.Y, window->Pos.X + window->Size.X, window->Pos.Y + window->Size.Y), over);
        }
    }

    private static void Cut(ImGuiWindow* window, Box area, List<Cover> over)
    {
        if (over.Count == 0) return;
        Cut(window->DrawList, over.SelectMany(c => c.Parts).ToList());
        // ImGui knows one hole for the mouse in each window. It is looked at in the next frame, so the nearest is the one that counts.
        var mouse = ImGui.GetMousePos();
        var near = over.Select(c => c.Around).MinBy(h => h.Distance(mouse.X, mouse.Y));
        window->HitTestHoleOffset = new ImVec2Ih((short)(near.Left - area.Left), (short)(near.Top - area.Top));
        window->HitTestHoleSize = new ImVec2Ih((short)(near.Right - near.Left), (short)(near.Bottom - near.Top));
    }

    /// <summary>
    /// A window that holds others draws in layers, which ImGui puts together at the end of the frame. The layer in use is in the
    /// list itself, and other plugins may still draw in both.
    /// </summary>
    private static void Cut(ImDrawList* list, List<Box> holes)
    {
        Cut(ref list->CmdBuffer, ref list->IdxBuffer, holes);
        list->IdxWritePtr = list->IdxBuffer.Data + list->IdxBuffer.Size;
        ref var layers = ref list->Splitter;
        for (var i = 0; i < layers.Count; i++)
            if (i != layers.Current) Cut(ref layers.Channels.Data[i].CmdBuffer, ref layers.Channels.Data[i].IdxBuffer, holes);
    }

    /// <summary>
    /// Draws each piece once for every part of its place that is not covered. ImGui counts the corners of all pieces in a row when it
    /// puts layers together, so every part has its own.
    /// </summary>
    private static void Cut(ref ImVector<ImDrawCmd> pieces, ref ImVector<ushort> corners, List<Box> holes)
    {
        if (pieces.Size == 0) return;
        var commands = new List<ImDrawCmd>();
        var indices = new List<ushort>();
        var cut = false;

        void Add(ImDrawCmd command, ReadOnlySpan<ushort> own)
        {
            commands.Add(command with { IdxOffset = (uint)indices.Count });
            indices.AddRange(own);
        }

        var all = corners.AsSpan();
        foreach (var command in pieces.AsSpan())
        {
            var own = all.Slice((int)command.IdxOffset, (int)command.ElemCount);
            var clip = command.ClipRect;
            var place = new Box(clip.X, clip.Y, clip.Z, clip.W);
            // The blur of Dalamud's style fills the whole window. It can't be cut in parts, because Dalamud takes its settings back
            // after drawing it once, so it is left out while something covers the window.
            if (command.UserCallback == Blur && holes.Exists(h => h.Overlaps(place)))
            {
                cut = true;
                Add(command with { ClipRect = default }, own);
                continue;
            }

            if (command.ElemCount == 0 || command.UserCallback != null || !holes.Exists(h => h.Overlaps(place)))
            {
                Add(command, own);
                continue;
            }

            cut = true;
            foreach (var part in Cutout.Without(place, holes)) Add(command with { ClipRect = new Vector4(part.Left, part.Top, part.Right, part.Bottom) }, own);
        }

        if (!cut) return;
        // What is drawn after this goes on in the last piece, which must not be one that was cut.
        Add(pieces[pieces.Size - 1] with { ElemCount = 0, UserCallback = null, UserCallbackData = null }, []);
        pieces.Resize(commands.Count);
        for (var i = 0; i < commands.Count; i++) pieces[i] = commands[i];
        corners.Resize(indices.Count);
        for (var i = 0; i < indices.Count; i++) corners[i] = indices[i];
    }
}
