namespace ModernChat.Core;

public enum PlayerAction { Plate, AddFriend, Invite, Promote, Kick, Blacklist }

/// <summary>What is known about a player and the party, to tell what can be done.</summary>
public sealed record PlayerSituation
{
    /// <summary>The game can be told who they are: they are nearby, or their number is known.</summary>
    public bool Known { get; init; }
    public bool Friend { get; init; }
    /// <summary>There is a party.</summary>
    public bool Grouped { get; init; }
    /// <summary>They are in it.</summary>
    public bool InParty { get; init; }
    /// <summary>This character leads it.</summary>
    public bool Leader { get; init; }
    /// <summary>In a duty where the party is fixed.</summary>
    public bool Duty { get; init; }
    /// <summary>In a zone where people can only be invited by number.</summary>
    public bool FieldZone { get; init; }
    /// <summary>Names can be put in the game's friend list and blacklist commands.</summary>
    public bool Lists { get; init; } = true;
}

public static class PlayerActions
{
    /// <summary>Why something can't be done now, in a word or two. Null when it can.</summary>
    public static string? Blocked(PlayerAction action, PlayerSituation now) => action switch
    {
        PlayerAction.Plate => now.Known ? null : "Not Nearby",
        PlayerAction.AddFriend => now.Friend ? "Already a Friend" : now.Lists ? null : "Not Available",
        PlayerAction.Blacklist => now.Lists ? null : "Not Available",
        _ when now.Duty => "Not in a Duty",
        PlayerAction.Invite when now.InParty => "Already in Your Party",
        PlayerAction.Invite => now.Grouped && !now.Leader ? "Only the Party Leader" : now.FieldZone && !now.Known ? "Not Nearby" : null,
        _ => !now.InParty ? "Not in Your Party" : now.Leader ? null : "Only the Party Leader",
    };
}
