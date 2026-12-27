using System.Text.Json;
using Dalamud.Game.Command;
using Lumina.Excel.Sheets;
using ModernChat.Core;

namespace ModernChat.Game;

/// <summary>
/// The commands plugins have registered with Dalamud, and the names some of them take. Names come from the game's own data or
/// from what the plugins offer to others. Only read, and only while someone is typing a command.
/// </summary>
public sealed class PluginCommands(Func<IReadOnlyList<Friend>> friends, Func<PlayerId?> me) : ICommandSource
{
    private static readonly TimeSpan Fresh = TimeSpan.FromSeconds(10);
    private readonly Dictionary<NameKind, (DateTime Until, IReadOnlyList<Choice> Names)> names = [];
    private (DateTime Until, IReadOnlyList<PluginCommand> List) commands = (default, []);

    public IReadOnlyList<PluginCommand> Commands
    {
        get
        {
            if (DateTime.UtcNow > commands.Until) commands = (DateTime.UtcNow + Fresh, Plugin.CommandManager.Commands.Select(c => Read(c.Key, c.Value)).ToList());
            return commands.List;
        }
    }

    public IReadOnlyList<Choice> Names(NameKind kind)
    {
        if (names.TryGetValue(kind, out var known) && DateTime.UtcNow < known.Until) return known.Names;
        IReadOnlyList<Choice> read = [];
        try
        {
            read = Ask(kind).Where(c => !string.IsNullOrWhiteSpace(c.Text) && !c.Text.Contains('\n')).DistinctBy(c => c.Text).OrderBy(c => c.Text, StringComparer.OrdinalIgnoreCase).ToList();
        }
        catch (Exception e)
        {
            // The plugin is missing, still loading, or works differently now. The rest of the list is fine without its names.
            Plugin.Log.Verbose(e, $"No names for {kind}");
        }

        names[kind] = (DateTime.UtcNow + Fresh, read);
        return read;
    }

    private static PluginCommand Read(string name, IReadOnlyCommandInfo info)
    {
        var (plugin, id) = ("Dalamud", "Dalamud");
        try
        {
            Delegate handler = info.Handler;
            // One delegate made from another only names the outer one.
            while (handler.Target is Delegate inner) handler = inner;
            if (Plugin.PluginInterface.GetPlugin(handler.Method.Module.Assembly) is { } owner) (plugin, id) = (owner.Name, owner.InternalName);
        }
        catch (Exception e)
        {
            Plugin.Log.Verbose(e, $"Could not tell which plugin {name} belongs to");
        }

        return new(name, plugin, id, info.HelpMessage ?? "", info.ShowInHelp);
    }

    private IEnumerable<Choice> Ask(NameKind kind) => kind switch
    {
        NameKind.World => Worlds(true),
        NameKind.FarWorld => Worlds(false),
        NameKind.DataCenter => AllWorlds().Where(w => Reachable(w)).Select(w => new Choice(w.DataCenter.Value.Name.ExtractText(), "Any world there")),
        // Only where someone has been: those are the ones that work.
        NameKind.Aetheryte => Plugin.AetheryteList.Where(a => a is { IsSharedHouse: false, IsApartment: false, Plot: 0 } && a.AetheryteData.IsValid).Select(a => a.AetheryteData.Value)
            .Select(a => new Choice(a.PlaceName.Value.Name.ExtractText(), a.Territory.Value.PlaceName.Value.Name.ExtractText())),
        NameKind.Aethernet => Plugin.DataManager.GetExcelSheet<Aetheryte>().Where(a => a is { IsAetheryte: false, Invisible: false, AethernetGroup: > 0 })
            .Select(a => new Choice(a.AethernetName.Value.Name.ExtractText(), a.Territory.Value.PlaceName.Value.Name.ExtractText())),
        NameKind.TravelAddress => Plugin.PluginInterface.GetIpcSubscriber<List<(string Name, int World, int City, int Ward, int PropertyType, int Plot, int Apartment, bool Subdivision, bool AliasEnabled, string Alias)>>("Lifestream.GetAddressBookEntries")
            .InvokeFunc().Where(a => a.AliasEnabled).Select(a => new Choice(a.Alias, a.Name.Length > 0 ? a.Name : "Address book")),
        NameKind.TravelAlias => Aliases(),
        NameKind.Friend => friends().Select(f => new Choice(f.Player.Name, f.Player.World)),
        NameKind.Design => Plugin.PluginInterface.GetIpcSubscriber<Dictionary<Guid, string>>("Glamourer.GetDesignList.V2").InvokeFunc().Values.Where(Apart).Select(n => new Choice(n)),
        NameKind.Collection => Plugin.PluginInterface.GetIpcSubscriber<Dictionary<Guid, string>>("Penumbra.GetCollections.V5").InvokeFunc().Values.Where(Apart).Select(n => new Choice(n)),
        NameKind.Mod => Plugin.PluginInterface.GetIpcSubscriber<Dictionary<string, string>>("Penumbra.GetModList").InvokeFunc().Values.Where(Apart).Select(n => new Choice(n)),
        NameKind.Profile => Plugin.PluginInterface.GetIpcSubscriber<IList<(Guid, string Name, string, List<(string, ushort, byte, ushort)>, int, bool On)>>("CustomizePlus.Profile.GetList")
            .InvokeFunc().Select(p => new Choice(p.Name, p.On ? "On" : "")),
        NameKind.Title when me() is { } player => Plugin.PluginInterface.GetIpcSubscriber<string, uint, TitleName[]>("Honorific.GetCharacterTitleList")
            .InvokeFunc(player.Name, Plugin.PlayerState.HomeWorld.RowId).Select(t => new Choice(t.Title ?? "")),
        NameKind.Moodle => Plugin.PluginInterface.GetIpcSubscriber<List<(Guid, uint, string Path, string)>>("Moodles.GetRegisteredMoodlesV2").InvokeFunc().Select(m => new Choice($"\"{m.Path}\"")),
        NameKind.MoodlePreset => Plugin.PluginInterface.GetIpcSubscriber<List<(Guid, string Path)>>("Moodles.GetRegisteredProfilesV2").InvokeFunc().Select(m => new Choice($"\"{m.Path}\"")),
        _ => [],
    };

    /// <summary>What Honorific says about a title; Dalamud fills in what has the same name.</summary>
    public sealed class TitleName
    {
        public string? Title { get; set; }
    }

    // In these commands it stands between two names.
    private static bool Apart(string name) => !name.Contains('|');

    private static IEnumerable<World> AllWorlds() => Plugin.DataManager.GetExcelSheet<World>().Where(w => w.IsPublic && w.DataCenter.RowId != 0 && w.DataCenter.IsValid);

    /// <summary>Data center travel goes within a region, and from everywhere to Oceania.</summary>
    private static bool Reachable(World world) => Plugin.PlayerState.HomeWorld.ValueNullable is { } home
        && (world.DataCenter.Value.Region.RowId == home.DataCenter.Value.Region.RowId || world.DataCenter.Value.Region.RowId == 4);

    private static IEnumerable<Choice> Worlds(bool near)
    {
        if (Plugin.PlayerState.CurrentWorld.ValueNullable is not { } here) return [];
        return AllWorlds().Where(w => w.DataCenter.RowId == here.DataCenter.RowId == near && (near || Reachable(w)))
            .Select(w => new Choice(w.Name.ExtractText(), w.RowId == here.RowId ? "World, you are here" : $"World, {w.DataCenter.Value.Name.ExtractText()}"));
    }

    /// <summary>Lifestream tells others about its address book, but its own custom commands are only in its settings file.</summary>
    private static IEnumerable<Choice> Aliases()
    {
        var file = Path.Combine(Plugin.PluginInterface.ConfigDirectory.Parent!.FullName, "Lifestream", "DefaultConfig.json");
        if (!File.Exists(file)) return [];
        using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var settings = JsonDocument.Parse(stream, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
        if (!settings.RootElement.TryGetProperty("CustomAliases", out var list) || list.ValueKind != JsonValueKind.Array) return [];
        return list.EnumerateArray().Where(a => !(a.TryGetProperty("Enabled", out var on) && on.ValueKind == JsonValueKind.False))
            .Select(a => a.TryGetProperty("Alias", out var alias) ? alias.GetString() ?? "" : "").Where(a => a.Length > 0).Select(a => new Choice(a, "Your own command")).ToList();
    }
}
