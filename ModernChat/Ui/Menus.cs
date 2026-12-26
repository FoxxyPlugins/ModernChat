using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace ModernChat.Ui;

/// <summary>
/// Menus that stay on the screen. ImGui finds a menu a place when it opens and leaves it there, so one that grows later, when
/// its list arrives or someone is added, runs off the bottom. The chat is usually down there.
/// </summary>
public static class Menus
{
    private static readonly Dictionary<uint, (Vector2 At, Vector2 Size, int Frame)> open = [];

    /// <summary>Like ImGui's own BeginPopup, but a menu that grew too long moves up, and one that grew too wide to the left.</summary>
    public static bool Begin(string id)
    {
        var key = ImGui.GetID(id);
        var frame = ImGui.GetFrameCount();
        if (open.TryGetValue(key, out var last) && last.Frame == frame - 1 && Fit(last.At, last.Size) is var at && at != last.At) ImGui.SetNextWindowPos(at);
        if (!ImGui.BeginPopup(id)) return false;
        open[key] = (ImGui.GetWindowPos(), ImGui.GetWindowSize(), frame);
        return true;
    }

    /// <summary>A menu for a word: below it, or above it when there is no room below. It grows away from the word, which stays in sight.</summary>
    /// <param name="height">How high it can get.</param>
    public static bool BeginAt(string id, Vector2 min, Vector2 max, float height)
    {
        var key = ImGui.GetID(id);
        var frame = ImGui.GetFrameCount();
        var (from, to) = Screen(min);
        var width = open.TryGetValue(key, out var last) && last.Frame == frame - 1 ? last.Size.X : 0;
        var x = MathF.Max(from.X, MathF.Min(min.X, to.X - width));
        var gap = Theme.Px(3);
        var up = max.Y + gap + height > to.Y && min.Y - from.Y > to.Y - max.Y;
        ImGui.SetNextWindowPos(new Vector2(x, up ? min.Y - gap : max.Y + gap), ImGuiCond.Always, new Vector2(0, up ? 1 : 0));
        if (!ImGui.BeginPopup(id)) return false;
        open[key] = (ImGui.GetWindowPos(), ImGui.GetWindowSize(), frame);
        return true;
    }

    private static Vector2 Fit(Vector2 at, Vector2 size)
    {
        var (from, to) = Screen(at);
        return Vector2.Max(from, Vector2.Min(at, to - size));
    }

    /// <summary>The part of the screen to stay in: the game's window, or the monitor that a chat moved out of it is on.</summary>
    private static (Vector2 From, Vector2 To) Screen(Vector2 at)
    {
        var main = ImGui.GetMainViewport();
        var game = (main.WorkPos, main.WorkPos + main.WorkSize);
        if (ImGui.GetWindowViewport().ID == main.ID) return game;
        ref var monitors = ref ImGui.GetPlatformIO().Monitors;
        for (var i = 0; i < monitors.Size; i++)
        {
            var monitor = monitors[i];
            var end = monitor.WorkPos + monitor.WorkSize;
            if (at.X >= monitor.MainPos.X && at.Y >= monitor.MainPos.Y && at.X < monitor.MainPos.X + monitor.MainSize.X && at.Y < monitor.MainPos.Y + monitor.MainSize.Y) return (monitor.WorkPos, end);
        }

        return game;
    }
}
