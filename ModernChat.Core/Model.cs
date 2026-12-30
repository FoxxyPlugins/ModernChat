using System.Text.Json.Serialization;

namespace ModernChat.Core;

/// <summary>A player, told apart by name and home world.</summary>
public readonly record struct PlayerId(string Name, string World)
{
    [JsonIgnore] public string Key => World.Length == 0 ? Name : $"{Name}@{World}";
    [JsonIgnore] public string FirstName => Name.Split(' ')[0];

    /// <summary>Reads "First Last@World". Null when it isn't a full player name with a world.</summary>
    public static PlayerId? Parse(string text)
    {
        var at = text.IndexOf('@');
        if (at < 0) return null;
        var name = text[..at].Trim();
        var world = text[(at + 1)..].Trim();
        var parts = name.Split(' ');
        if (parts.Length != 2 || parts.Any(p => p.Length == 0 || !p.All(c => char.IsLetter(c) || c is '\'' or '-'))) return null;
        return world.Length == 0 || !world.All(char.IsLetter) ? null : new PlayerId(name, world);
    }

    public override string ToString() => Key;
}

public enum LinkKind { None, Item, Map, Url, Help, Quest, Achievement, Status, Listing, PartyFinder, Roll }

/// <summary>A stretch of message text, with what a click on it opens.</summary>
/// <param name="Data">Item: the raw item id. Map: "territory,map,x,y". Url: the address. PartyFinder: nothing, it is the window itself. Roll: the command that rolls. All others: their number in the game.</param>
/// <param name="Color">0xRRGGBB, when the game or a plugin gave it one of its own.</param>
public sealed record Run(string Text, LinkKind Link = LinkKind.None, string? Data = null, uint? Color = null);

/// <summary>One line of chat.</summary>
public sealed class ChatLine
{
    public DateTimeOffset Time { get; init; } = DateTimeOffset.Now;
    public Channel Channel { get; init; }

    /// <summary>Who wrote it. Null for the game's own lines and NPCs.</summary>
    public PlayerId? Player { get; init; }

    /// <summary>For direct messages, the other person, whoever wrote the line.</summary>
    public PlayerId? With { get; init; }

    /// <summary>The name to show when there is no <see cref="Player"/>, such as an NPC's.</summary>
    public string Speaker { get; init; } = "";

    /// <summary>Written by this character.</summary>
    public bool Own { get; init; }

    /// <summary>What was typed after /em. The game sends the name apart from it, unlike for its own emotes, which are whole sentences.</summary>
    public bool Action { get; init; }

    /// <summary>In a person's own words, so formatting and emoji in it count.</summary>
    [JsonIgnore] public bool IsWritten => Action || Channel.IsConversation();

    public IReadOnlyList<Run> Runs { get; init; } = [];

    /// <summary>For the battle log, whose fight it is about and what happened. Null when the game didn't say.</summary>
    [JsonIgnore] public BattleKind? Battle { get; init; }

    /// <summary>The code of the shared group chat it was written in.</summary>
    public string? Group { get; init; }

    /// <summary>For an own message in a shared group chat, who has it.</summary>
    [JsonIgnore] public Delivery? Delivery { get; init; }

    /// <summary>For an own direct message that waits for someone who is offline.</summary>
    [JsonIgnore] public WaitingTell? Waiting { get; init; }

    /// <summary>It came with ModernChat's <see cref="Mark"/>.</summary>
    /// <remarks>Null when it had no place for one.</remarks>
    [JsonIgnore] public bool? Marked { get; init; }

    private bool? isReaction;

    /// <summary>It is a reaction and no message of its own. Kept, because it is asked for every line on screen.</summary>
    [JsonIgnore] public bool IsReaction => isReaction ??= Channel.IsConversation() && Core.Reactions.Read(Text) != null;

    /// <summary>Emoji name, then who reacted with it.</summary>
    [JsonIgnore] public Dictionary<string, List<PlayerId>> Reactions { get; } = [];

    /// <summary>Goes up when a reaction changes, so a drawn copy knows it is stale.</summary>
    [JsonIgnore] public int Revision { get; internal set; }

    /// <summary>The same line in a group chat.</summary>
    public ChatLine In(string? group) => new() { Time = Time, Channel = Channel, Player = Player, With = With, Speaker = Speaker, Own = Own, Action = Action, Runs = Runs, Marked = Marked, Group = group };

    [JsonIgnore] public string Text => field ??= string.Concat(Runs.Select(r => r.Text));
}
