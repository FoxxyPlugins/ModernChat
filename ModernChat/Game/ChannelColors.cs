using Dalamud.Game.Config;
using Dalamud.Plugin.Services;
using ModernChat.Core;

namespace ModernChat.Game;

/// <summary>The text colors from the game's own chat settings (Log Text Colors).</summary>
public static class ChannelColors
{
    // Where one channel here is several in the game, the color of the most usual one. Game Masters have no setting.
    private static readonly Dictionary<Channel, UiConfigOption> Options = new()
    {
        [Channel.Say] = UiConfigOption.ColorSay,
        [Channel.Yell] = UiConfigOption.ColorYell,
        [Channel.Shout] = UiConfigOption.ColorShout,
        [Channel.Tell] = UiConfigOption.ColorTell,
        [Channel.Party] = UiConfigOption.ColorParty,
        [Channel.Alliance] = UiConfigOption.ColorAlliance,
        [Channel.FreeCompany] = UiConfigOption.ColorFCompany,
        [Channel.PvpTeam] = UiConfigOption.ColorPvPGroup,
        [Channel.NoviceNetwork] = UiConfigOption.ColorBeginner,
        [Channel.Emote] = UiConfigOption.ColorEmote,
        [Channel.Linkshell1] = UiConfigOption.ColorLS1,
        [Channel.Linkshell2] = UiConfigOption.ColorLS2,
        [Channel.Linkshell3] = UiConfigOption.ColorLS3,
        [Channel.Linkshell4] = UiConfigOption.ColorLS4,
        [Channel.Linkshell5] = UiConfigOption.ColorLS5,
        [Channel.Linkshell6] = UiConfigOption.ColorLS6,
        [Channel.Linkshell7] = UiConfigOption.ColorLS7,
        [Channel.Linkshell8] = UiConfigOption.ColorLS8,
        [Channel.CrossLinkshell1] = UiConfigOption.ColorCWLS,
        [Channel.CrossLinkshell2] = UiConfigOption.ColorCWLS2,
        [Channel.CrossLinkshell3] = UiConfigOption.ColorCWLS3,
        [Channel.CrossLinkshell4] = UiConfigOption.ColorCWLS4,
        [Channel.CrossLinkshell5] = UiConfigOption.ColorCWLS5,
        [Channel.CrossLinkshell6] = UiConfigOption.ColorCWLS6,
        [Channel.CrossLinkshell7] = UiConfigOption.ColorCWLS7,
        [Channel.CrossLinkshell8] = UiConfigOption.ColorCWLS8,
        [Channel.Echo] = UiConfigOption.ColorEcho,
        [Channel.System] = UiConfigOption.ColorSysMsg,
        [Channel.Error] = UiConfigOption.ColorSysErr,
        [Channel.Announcement] = UiConfigOption.ColorFCAnnounce,
        [Channel.Npc] = UiConfigOption.ColorNpcSay,
        [Channel.Loot] = UiConfigOption.ColorItemNotice,
        [Channel.Roll] = UiConfigOption.ColorLoot,
        [Channel.Progress] = UiConfigOption.ColorGrowup,
        [Channel.Crafting] = UiConfigOption.ColorCraft,
        [Channel.Battle] = UiConfigOption.ColorAttackSuccess,
    };

    /// <summary>0xRRGGBB for each channel the game has a color for. Those it doesn't answer for are left out.</summary>
    public static Dictionary<Channel, uint> Read(IGameConfig game)
    {
        var colors = new Dictionary<Channel, uint>();
        foreach (var (channel, option) in Options)
            // Saved as AARRGGBB. 0 is one that was never set.
            if (game.TryGet(option, out uint color) && color != 0) colors[channel] = color & 0xFFFFFF;
        return colors;
    }
}
