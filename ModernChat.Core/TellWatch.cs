namespace ModernChat.Core;

/// <param name="Group">The group chat the message was written in.</param>
/// <param name="Told">What it was, when it wasn't a message someone wrote.</param>
/// <param name="Reason">What the game said about it, if anything.</param>
public sealed record FailedTell(string Group, PlayerId To, string Reason, string? Told = null);

/// <summary>
/// Follows the copies of a message to a group chat. The game shows an own direct message once it went out, or says
/// "Message to Nell Ashdown could not be sent." It has other lines too that don't name anyone; they are about the last copy sent.
/// </summary>
public sealed class TellWatch
{
    /// <summary>How long the game may take to show a message.</summary>
    public static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);
    /// <summary>How long after a message something the game says can still be about it.</summary>
    private static readonly TimeSpan Late = TimeSpan.FromSeconds(3);

    private sealed record Copy(string Group, int Message, PlayerId To, DateTime At, string? Told)
    {
        public bool Shown { get; set; }
    }

    private readonly List<Copy> copies = [];
    private readonly HashSet<(int, PlayerId)> told = [];

    /// <param name="message">A number for the whole message, so that each person is only named once for it.</param>
    public void Sent(string group, int message, PlayerId to, DateTime now, string? told = null) => copies.Add(new(group, message, to, now, told));

    /// <summary>The game showed an own direct message. Gives back the group chat it was a copy for, if any.</summary>
    public string? Shown(PlayerId to)
    {
        if (copies.Find(c => c.To == to && !c.Shown) is not { } copy) return null;
        copy.Shown = true;
        return copy.Group;
    }

    /// <summary>The game reported an error.</summary>
    public FailedTell? Error(string text, DateTime now)
    {
        var copy = copies.FindLast(c => now - c.At < Patience && text.Contains(c.To.Name, StringComparison.Ordinal))
            ?? (text.Contains("/tell", StringComparison.OrdinalIgnoreCase) ? copies.FindLast(c => now - c.At < Late) : null);
        if (copy == null) return null;
        copies.Remove(copy);
        return Tell(copy, text);
    }

    /// <summary>Copies the game never showed. Call it now and then.</summary>
    public List<FailedTell> Check(DateTime now)
    {
        if (copies.Count == 0) return [];
        copies.RemoveAll(c => c.Shown && now - c.At > Late);
        var lost = copies.Where(c => !c.Shown && now - c.At > Patience).ToList();
        foreach (var copy in lost) copies.Remove(copy);
        return lost.Select(c => Tell(c, "")).OfType<FailedTell>().ToList();
    }

    public void Clear() => copies.Clear();

    private FailedTell? Tell(Copy copy, string reason) => told.Add((copy.Message, copy.To)) ? new(copy.Group, copy.To, reason, copy.Told) : null;
}
