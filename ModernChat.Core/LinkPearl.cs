using System.Reflection;

namespace ModernChat.Core;

/// <summary>Missing: Aetherphone isn't running. Unknown: it is, but its settings are not the ones known here.</summary>
public enum LinkPearlState { Missing, Unknown, On, Off }

/// <summary>
/// Turns off what LinkPearl, the chat app in the Aetherphone plugin, does by itself, and puts it back. Aetherphone has nothing to ask
/// for this, so its settings are changed by name; when a needed one is gone, nothing is changed at all.
/// </summary>
public static class LinkPearl
{
    private const string Paused = "LinkpearlNotificationsPaused";

    /// <summary>The app's id in the phone, which its unread badge goes by.</summary>
    private const string App = "messages", Badge = "badge";

    /// <summary>What each setting is while LinkPearl is off.</summary>
    private static readonly (string Name, bool Off)[] Quiet =
    [
        // Banners, sounds and new pop-ups.
        (Paused, true),
        ("LinkpearlPopoutTells", false),
        // Takes channels out of the game's chat, and with that out of ModernChat.
        ("LinkpearlHideHandledFromGameChat", false),
        ("LinkpearlHotkeyEnabled", false),
        // Its entry in the game's right-click menus.
        ("LinkpearlContextMenu", false),
    ];

    /// <summary>Whether it is off. Null when these settings aren't there.</summary>
    public static bool? IsOff(object settings) => Known(settings) ? Values(settings).All(v => v.Now == v.Off) : null;

    /// <summary>Turns it off and remembers in <paramref name="before"/> what was changed, or puts that back.</summary>
    /// <returns>Whether that worked.</returns>
    public static bool Set(object settings, bool off, Dictionary<string, bool> before)
    {
        if (!Known(settings)) return false;
        if (off)
        {
            foreach (var (name, now, quiet) in Values(settings).Where(v => v.Now != v.Off).ToList())
            {
                before[name] = now;
                Write(settings, name, quiet);
            }
        }
        else
        {
            foreach (var (name, _, _) in Values(settings).ToList())
                if (before.TryGetValue(name, out var was)) Write(settings, name, was);
            before.Clear();
            // It was silent before too, by the person's own hand: then this is what they want back.
            if (IsOff(settings) == true) Write(settings, Paused, false);
        }

        settings.GetType().GetMethod("Save", Type.EmptyTypes)!.Invoke(settings, null);
        return true;
    }

    private static bool Known(object settings) => settings.GetType().GetMethod("Save", Type.EmptyTypes) != null && Quiet.All(q => Property(settings, q.Name) != null);

    private static PropertyInfo? Property(object settings, string name) =>
        settings.GetType().GetProperty(name) is { CanRead: true, CanWrite: true } p && p.PropertyType == typeof(bool) ? p : null;

    private static IEnumerable<(string Name, bool Now, bool Off)> Values(object settings)
    {
        foreach (var (name, off) in Quiet) yield return (name, (bool)Property(settings, name)!.GetValue(settings)!, off);
        // Only a number on an icon, so it is fine without.
        if (BadgeMethods(settings) is var (get, _)) yield return (Badge, (bool)get.Invoke(settings, [App])!, false);
    }

    private static void Write(object settings, string name, bool value)
    {
        if (name != Badge) Property(settings, name)!.SetValue(settings, value);
        else if (BadgeMethods(settings) is var (_, set)) set.Invoke(settings, [App, value]);
    }

    private static (MethodInfo Get, MethodInfo Set)? BadgeMethods(object settings) =>
        settings.GetType().GetMethod("IsAppBadgeEnabled", [typeof(string)]) is { } get && get.ReturnType == typeof(bool)
        && settings.GetType().GetMethod("SetAppBadgeEnabled", [typeof(string), typeof(bool)]) is { } set ? (get, set) : null;
}
