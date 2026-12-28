using System.Numerics;
using Bounds = FFXIVClientStructs.FFXIV.Common.Math.Bounds;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Component.GUI;
using ModernChat.Core;

namespace ModernChat.Game;

/// <summary>Where the game's own windows and menus are on screen. The hotbars, the map and the rest of the HUD don't count.</summary>
public static unsafe class GameWindows
{
    // Menus and tooltips that come without the usual frame.
    private static readonly HashSet<string> Frameless =
        ["ContextMenu", "AddonContextSub", "AddonContextMenuTitle", "ContextIconMenu", "Tooltip", "ItemDetail", "ActionDetail", "SystemMenu", "SelectString", "SelectIconString", "Talk"];

    private static readonly HashSet<string> Seen = [];

    /// <param name="corner">Where the game's picture starts on screen.</param>
    public static List<Cover> Read(Vector2 corner)
    {
        var found = new List<Cover>();
        var manager = RaptureAtkUnitManager.Instance();
        if (manager == null) return found;
        ref var units = ref manager->AtkUnitManager.AllLoadedUnitsList;
        foreach (var entry in units.Entries[..Math.Min((int)units.Count, units.Entries.Length)])
        {
            var unit = entry.Value;
            if (unit == null || !unit->IsVisible || unit->RootNode == null || !unit->RootNode->IsVisible()) continue;
            var frame = unit->WindowNode;
            var name = unit->NameString;
            if (name.StartsWith('_') || name.StartsWith("ChatLog", StringComparison.Ordinal) || frame == null && !Frameless.Contains(name)) continue;
            Bounds bounds;
            (frame != null ? &frame->AtkResNode : unit->RootNode)->GetBounds(&bounds);
            if (bounds.Width <= 0 || bounds.Height <= 0) continue;
            var around = Place(bounds, corner);
            var drawn = GameFrames.Find(frame != null && frame->Component != null ? &frame->Component->UldManager : &unit->UldManager, bounds);
            found.Add(drawn is var (art, place, scale) ? new(around, art.Fill(Place(place, corner), scale)) : new(around));
            if (Seen.Add(name)) Plugin.Log.Information($"Behind {name}: {bounds.Pos1.X},{bounds.Pos1.Y} {bounds.Width}x{bounds.Height}, frame {frame != null}, fitted {drawn != null}");
        }

        return found;
    }

    private static Box Place(Bounds bounds, Vector2 corner) =>
        new(corner.X + bounds.Pos1.X, corner.Y + bounds.Pos1.Y, corner.X + bounds.Pos2.X, corner.Y + bounds.Pos2.Y);
}
