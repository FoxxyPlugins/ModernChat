namespace ModernChat.Core;

/// <summary>Someone on the game's friend list.</summary>
/// <param name="Group">The friend group they are in: 1 to 7, or 0 for none.</param>
public sealed record Friend(PlayerId Player, bool Online, int Group = 0);

public enum FriendStatus { Ready, Loading, Refused, Blocked, NoAnswer }

/// <summary>
/// The last whole friend list, and when to ask the game for a new one. The game empties its own list and
/// fills it page by page on each refresh, so what it has is only taken over once it is whole.
/// </summary>
public sealed class FriendList
{
    public static readonly TimeSpan Every = TimeSpan.FromSeconds(15), Least = TimeSpan.FromSeconds(3), Patience = TimeSpan.FromSeconds(10);

    private DateTime wantedUntil, asked, next;

    /// <summary>Online first, then by name.</summary>
    public IReadOnlyList<Friend> Friends { get; private set; } = [];
    public DateTime? Updated { get; private set; }
    public FriendStatus Status { get; private set; }

    /// <summary>Someone is looking at the list. Call it each frame; the first call refreshes at once.</summary>
    public void Want(DateTime now, bool atOnce = false, TimeSpan? during = null)
    {
        if (atOnce || now > wantedUntil) next = asked + Least < next ? asked + Least : next;
        var until = now + (during ?? TimeSpan.FromSeconds(1));
        if (until > wantedUntil) wantedUntil = until;
    }

    /// <summary>Whether to ask the game for the list now.</summary>
    /// <param name="blocked">The game can't refresh it at the moment, such as in a duty.</param>
    public bool ShouldAsk(DateTime now, bool blocked)
    {
        if (Status == FriendStatus.Loading && now - asked > Patience) Status = FriendStatus.NoAnswer;
        if (now > wantedUntil) return false;
        if (blocked)
        {
            Status = FriendStatus.Blocked;
            return false;
        }

        if (Status == FriendStatus.Blocked) (Status, next) = (FriendStatus.Ready, now);
        return Status != FriendStatus.Loading && now >= next;
    }

    /// <summary>Call right before asking: the answer can come at once.</summary>
    public void Asked(DateTime now) => (Status, asked, next) = (FriendStatus.Loading, now, now + Every);

    public void Refused() => (Status, next) = (FriendStatus.Refused, asked + Least);

    /// <summary>What the game has now. False when it is not a whole list, and the old one stays.</summary>
    /// <param name="whole">The game said that the list is complete.</param>
    public bool Offer(IReadOnlyCollection<Friend> read, bool whole, DateTime now)
    {
        if (whole) (Status, Updated) = (FriendStatus.Ready, now);
        // Empty happens in duties and between zones, so it never replaces a list with people in it.
        if (Friends.Count > 0 && (read.Count == 0 || !whole && read.Count != Friends.Count)) return false;
        Friends = read.OrderByDescending(f => f.Online).ThenBy(f => f.Player.Name, StringComparer.OrdinalIgnoreCase).ToList();
        return true;
    }

    /// <summary>For another character.</summary>
    public void Clear()
    {
        (Friends, Updated, Status) = ([], null, FriendStatus.Ready);
        wantedUntil = asked = next = default;
    }
}

/// <summary>The game's seven friend groups. Each has a symbol, and a name that can be changed in the game.</summary>
public static class FriendGroups
{
    private const string Symbols = "★●▲♦♥♠♣";

    /// <summary>Reads the names from the choices in the friend list's group filter, such as "★Raid team".</summary>
    public static Dictionary<int, string> Read(IEnumerable<string> choices)
    {
        var names = new Dictionary<int, string>();
        foreach (var choice in choices)
        {
            var text = choice.Trim();
            if (text.Length < 2 || Symbols.IndexOf(text[0]) is not (>= 0 and var group)) continue;
            if (text[1..].Trim() is { Length: > 0 } name) names[group + 1] = name;
        }

        return names;
    }
}
