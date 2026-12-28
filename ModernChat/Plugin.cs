using Dalamud.Game.Command;
using Dalamud.Game.Gui.ContextMenu;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using ModernChat.Core;

namespace ModernChat;

public sealed class Plugin : IDalamudPlugin
{
    private static readonly string[] Commands = ["/modernchat", "/mchat"];

    [PluginService] internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] internal static ICommandManager CommandManager { get; private set; } = null!;
    [PluginService] internal static IClientState ClientState { get; private set; } = null!;
    [PluginService] internal static IPlayerState PlayerState { get; private set; } = null!;
    [PluginService] internal static IFramework Framework { get; private set; } = null!;
    [PluginService] internal static IChatGui ChatGui { get; private set; } = null!;
    [PluginService] internal static IDataManager DataManager { get; private set; } = null!;
    [PluginService] internal static IObjectTable ObjectTable { get; private set; } = null!;
    [PluginService] internal static IPartyList PartyList { get; private set; } = null!;
    [PluginService] internal static ITargetManager TargetManager { get; private set; } = null!;
    [PluginService] internal static ITextureProvider TextureProvider { get; private set; } = null!;
    [PluginService] internal static ICondition Condition { get; private set; } = null!;
    [PluginService] internal static IContextMenu ContextMenu { get; private set; } = null!;
    [PluginService] internal static IGameConfig GameConfig { get; private set; } = null!;
    [PluginService] internal static IGameGui GameGui { get; private set; } = null!;
    [PluginService] internal static IKeyState KeyState { get; private set; } = null!;
    [PluginService] internal static IAddonLifecycle AddonLifecycle { get; private set; } = null!;
    [PluginService] internal static IGameInteropProvider Hooks { get; private set; } = null!;
    [PluginService] internal static IAetheryteList AetheryteList { get; private set; } = null!;
    [PluginService] internal static ISeStringEvaluator Words { get; private set; } = null!;
    [PluginService] internal static IPluginLog Log { get; private set; } = null!;

    private readonly PluginHost host;

    public Plugin()
    {
        host = new PluginHost();
        foreach (var command in Commands)
            CommandManager.AddHandler(command, new CommandInfo(OnCommand)
            {
                HelpMessage = "Open or close ModernChat. Add \"settings\", or a First Last@World to message them.",
                ShowInHelp = command == Commands[0],
            });
        ContextMenu.OnMenuOpened += OnMenu;
    }

    public void Dispose()
    {
        ContextMenu.OnMenuOpened -= OnMenu;
        foreach (var command in Commands) CommandManager.RemoveHandler(command);
        host.Dispose();
    }

    private void OnCommand(string command, string arguments)
    {
        if (arguments.Trim() is "settings" or "config") host.OpenSettings();
        else if (PlayerId.Parse(arguments) is { } player) host.ShowPerson(player);
        else host.Toggle();
    }

    /// <summary>Adds "Message in ModernChat" when a player is right-clicked in the game.</summary>
    private void OnMenu(IMenuOpenedArgs args)
    {
        if (args.Target is not MenuTargetDefault target || target.TargetHomeWorld.ValueNullable is not { } world) return;
        if (PlayerId.Parse($"{target.TargetName}@{world.Name.ExtractText()}") is not { } player || player == host.Me) return;
        host.Met(player, target.TargetContentId);
        args.AddMenuItem(new MenuItem { Name = "Message in ModernChat", PrefixChar = 'M', OnClicked = _ => host.ShowPerson(player) });
    }
}
