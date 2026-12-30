namespace ModernChat.Core;

/// <summary>The kinds of chat a tab can show. Several of the game's log types share one kind.</summary>
public enum Channel
{
    Say, Yell, Shout, Tell, Party, Alliance, FreeCompany, PvpTeam, NoviceNetwork,
    Linkshell1, Linkshell2, Linkshell3, Linkshell4, Linkshell5, Linkshell6, Linkshell7, Linkshell8,
    CrossLinkshell1, CrossLinkshell2, CrossLinkshell3, CrossLinkshell4, CrossLinkshell5, CrossLinkshell6, CrossLinkshell7, CrossLinkshell8,
    Emote, GameMaster, Echo, System, Error, Announcement, Npc, Loot, Roll, Progress, Crafting, Battle,
}

public enum ChannelGroup { Chat, Linkshells, CrossLinkshells, Game }

/// <param name="Command">What to put in front of a message to send it there, or null when nobody can type in it.</param>
/// <param name="Color">What the game starts with for it. See <see cref="ChatSettings.ColorOf"/> for the one in use.</param>
public sealed record ChannelInfo(Channel Channel, string Name, string Short, ChannelGroup Group, string? Command, uint Color);

public static class Channels
{
    public static readonly IReadOnlyList<ChannelInfo> All = Build();

    private static readonly Dictionary<Channel, ChannelInfo> ByChannel = All.ToDictionary(c => c.Channel);

    public static ChannelInfo Info(this Channel channel) => ByChannel[channel];

    /// <summary>Whether people talk here, as opposed to the game reporting something.</summary>
    public static bool IsConversation(this Channel channel) => channel.Info().Group != ChannelGroup.Game && channel != Channel.Emote;

    /// <summary>
    /// Whether a line without a link to a player is an own one. The game links everyone else in the channels people talk in. The name
    /// can't tell, because plugins such as Character Select+ show another one than the character's.
    /// </summary>
    /// <param name="action">What was typed after /em.</param>
    /// <param name="name">The name in front of the line.</param>
    public static bool IsOwnWithoutLink(this Channel channel, bool action, string name) => name.Length > 0 && channel != Channel.Tell && (action || channel.IsConversation());

    /// <summary>Channels a message can be sent to from a combined tab. Tells go to a person instead.</summary>
    public static IEnumerable<ChannelInfo> Sendable => All.Where(c => c.Command != null);

    /// <summary>A linkshell's number and what it is called, or the usual name of any other channel.</summary>
    /// <param name="named">What the game calls it, or nothing.</param>
    public static string ShellName(ChannelInfo channel, Func<Channel, string> named) => channel.Group switch
    {
        ChannelGroup.Linkshells when named(channel.Channel) is { Length: > 0 } name => $"{channel.Channel - Channel.Linkshell1 + 1}  {name}",
        ChannelGroup.CrossLinkshells when named(channel.Channel) is { Length: > 0 } name => $"{channel.Channel - Channel.CrossLinkshell1 + 1}  {name}",
        _ => channel.Name,
    };

    /// <summary>The linkshells to pick from: those someone is in. All of them when none has a name, because then the names could not be read.</summary>
    /// <param name="now">The one in use, which always stays.</param>
    public static List<(Channel Channel, string Name)> Shells(IEnumerable<ChannelInfo> all, Func<Channel, string> named, Channel now)
    {
        var shells = all.ToList();
        var some = shells.Any(c => named(c.Channel).Length > 0);
        return shells.Where(c => !some || c.Channel == now || named(c.Channel).Length > 0).Select(c => (c.Channel, ShellName(c, named))).ToList();
    }

    /// <summary>The channel a bare command such as "/p" switches to, or null for any other text.</summary>
    public static Channel? FromCommand(string text)
    {
        var command = text.Trim().ToLowerInvariant();
        if (Sendable.FirstOrDefault(c => c.Command == command) is { } full) return full.Channel;
        return command switch
        {
            "/s" => Channel.Say,
            "/y" => Channel.Yell,
            "/sh" => Channel.Shout,
            "/p" => Channel.Party,
            "/a" => Channel.Alliance,
            "/fc" => Channel.FreeCompany,
            "/n" => Channel.NoviceNetwork,
            "/e" => Channel.Echo,
            ['/', 'l', >= '1' and <= '8'] => Channel.Linkshell1 + (command[2] - '1'),
            ['/', 'c', 'w', 'l', >= '1' and <= '8'] => Channel.CrossLinkshell1 + (command[4] - '1'),
            _ => null,
        };
    }

    /// <summary>Which kind a game log type belongs to. Numbers are the game's own (Dalamud's XivChatType).</summary>
    public static Channel FromGame(int type) => type switch
    {
        10 => Channel.Say,
        11 => Channel.Shout,
        12 or 13 => Channel.Tell,
        14 or 32 => Channel.Party,
        15 => Channel.Alliance,
        >= 16 and <= 23 => Channel.Linkshell1 + (type - 16),
        24 => Channel.FreeCompany,
        27 => Channel.NoviceNetwork,
        28 or 29 => Channel.Emote,
        30 => Channel.Yell,
        36 => Channel.PvpTeam,
        37 => Channel.CrossLinkshell1,
        >= 101 and <= 107 => Channel.CrossLinkshell2 + (type - 101),
        (>= 41 and <= 49) or 58 => Channel.Battle,
        56 => Channel.Echo,
        60 => Channel.Error,
        61 or 68 => Channel.Npc,
        62 => Channel.Loot,
        65 or 74 => Channel.Roll,
        64 => Channel.Progress,
        59 or 66 or 67 => Channel.Crafting,
        3 or 69 or 70 or 77 or 78 => Channel.Announcement,
        >= 80 and <= 94 => Channel.GameMaster,
        _ => Channel.System,
    };

    private static List<ChannelInfo> Build()
    {
        var list = new List<ChannelInfo>
        {
            new(Channel.Say, "Say", "Say", ChannelGroup.Chat, "/say", 0xF8F8F8),
            new(Channel.Yell, "Yell", "Yell", ChannelGroup.Chat, "/yell", 0xFFFF00),
            new(Channel.Shout, "Shout", "Shout", ChannelGroup.Chat, "/shout", 0xFFA666),
            new(Channel.Tell, "Direct messages", "DM", ChannelGroup.Chat, null, 0xFFB8E0),
            new(Channel.Party, "Party", "Party", ChannelGroup.Chat, "/party", 0x66E6FF),
            new(Channel.Alliance, "Alliance", "Alliance", ChannelGroup.Chat, "/alliance", 0xFF8000),
            new(Channel.FreeCompany, "Free Company", "FC", ChannelGroup.Chat, "/freecompany", 0xACDCE6),
            new(Channel.PvpTeam, "PvP Team", "PvP", ChannelGroup.Chat, "/pvpteam", 0xACDCE6),
            new(Channel.NoviceNetwork, "Novice Network", "Novice", ChannelGroup.Chat, "/novice", 0xD4FF7F),
            new(Channel.Emote, "Emotes", "Emote", ChannelGroup.Chat, null, 0xBCFFF0),
        };
        for (var i = 0; i < 8; i++)
            list.Add(new(Channel.Linkshell1 + i, $"Linkshell {i + 1}", $"LS{i + 1}", ChannelGroup.Linkshells, $"/linkshell{i + 1}", 0xD4FF7F));
        for (var i = 0; i < 8; i++)
            list.Add(new(Channel.CrossLinkshell1 + i, $"Cross-world Linkshell {i + 1}", $"CWLS{i + 1}", ChannelGroup.CrossLinkshells, $"/cwlinkshell{i + 1}", 0xD4FF7F));
        list.AddRange(
        [
            new(Channel.GameMaster, "Game Masters", "GM", ChannelGroup.Game, null, 0xFF7A7A),
            new(Channel.Echo, "Echo", "Echo", ChannelGroup.Game, "/echo", 0xCCCCCC),
            new(Channel.System, "System messages", "System", ChannelGroup.Game, null, 0xCCCCCC),
            new(Channel.Error, "Errors", "Error", ChannelGroup.Game, null, 0xFF4C4C),
            new(Channel.Announcement, "Announcements and logins", "Notice", ChannelGroup.Game, null, 0xACDCE6),
            new(Channel.Npc, "NPC dialogue", "NPC", ChannelGroup.Game, null, 0xACD848),
            new(Channel.Loot, "Loot", "Loot", ChannelGroup.Game, null, 0xFFFFB2),
            new(Channel.Roll, "Rolls", "Roll", ChannelGroup.Game, null, 0xC8C0A0),
            new(Channel.Progress, "Experience and progress", "Progress", ChannelGroup.Game, null, 0xFFDE73),
            new(Channel.Crafting, "Crafting and gathering", "Craft", ChannelGroup.Game, null, 0xE0C0F8),
            new(Channel.Battle, "Battle log", "Battle", ChannelGroup.Game, null, 0xFF7F7F),
        ]);
        return list;
    }
}
