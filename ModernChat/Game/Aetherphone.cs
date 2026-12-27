using System.Reflection;
using ModernChat.Core;

namespace ModernChat.Game;

/// <summary>
/// Finds the running Aetherphone and its settings. Nothing of it is kept here, since that would stop it from being updated or
/// turned off while the game runs.
/// </summary>
public sealed class Aetherphone(Dictionary<string, bool> before)
{
    private static readonly TimeSpan Fresh = TimeSpan.FromSeconds(1);
    private const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private (DateTime Until, LinkPearlState State) last;

    public LinkPearlState State
    {
        get
        {
            if (DateTime.UtcNow > last.Until) last = (DateTime.UtcNow + Fresh, Read());
            return last.State;
        }
    }

    public void Set(bool off)
    {
        last = default;
        try
        {
            if (Main() is not { } main || Settings(main) is not { } settings || !LinkPearl.Set(settings, off, before)) return;
            if (off) ClosePopUps(main);
        }
        catch (Exception e)
        {
            Plugin.Log.Warning(e, "Could not change LinkPearl's settings");
        }
    }

    public static void Open() => Plugin.CommandManager.ProcessCommand("/phone open linkpearl");

    private static LinkPearlState Read()
    {
        try
        {
            if (Main() is not { } main) return LinkPearlState.Missing;
            return (Settings(main) is { } settings ? LinkPearl.IsOff(settings) : null) switch
            {
                true => LinkPearlState.Off,
                false => LinkPearlState.On,
                null => LinkPearlState.Unknown,
            };
        }
        catch (Exception e)
        {
            Plugin.Log.Verbose(e, "Could not read LinkPearl's settings");
            return LinkPearlState.Unknown;
        }
    }

    /// <summary>Its main class. After an update the old one can still be in memory, so Dalamud is asked which one runs.</summary>
    private static Type? Main() => AppDomain.CurrentDomain.GetAssemblies()
        .Where(a => a.GetName().Name == "Aetherphone" && Plugin.PluginInterface.GetPlugin(a) is { IsLoaded: true })
        .Select(a => a.GetType("Aetherphone.Plugin")).FirstOrDefault(t => t != null);

    private static object? Settings(Type main) => main.GetProperty("Cfg", Any)?.GetValue(null);

    /// <summary>The pop-ups already on screen. The settings only stop new ones.</summary>
    private static void ClosePopUps(Type main)
    {
        var popUps = main.GetProperty("Instance", Any)?.GetValue(null) is { } plugin ? main.GetField("linkpearlPopouts", Any)?.GetValue(plugin) : null;
        if (popUps?.GetType().GetMethod("CloseAll", Type.EmptyTypes) is { } close) close.Invoke(popUps, null);
        else Plugin.Log.Warning("LinkPearl's open pop-ups could not be closed");
    }
}
