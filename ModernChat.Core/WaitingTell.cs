namespace ModernChat.Core;

/// <summary>What two people agreed on inside the game, so that their direct messages can wait on the server while one of them is offline.</summary>
public sealed class TellKey
{
    /// <summary>The own character, and the other person.</summary>
    public string As { get; set; } = "";
    public string With { get; set; } = "";
    public string Secret { get; set; } = "";
    /// <summary>Both have it: it came from them, or the game showed that it reached them.</summary>
    public bool Sure { get; set; }
}

/// <summary>An own direct message that couldn't be delivered because the other person is offline.</summary>
public sealed class WaitingTell
{
    public string Id { get; set; } = "";
    public string As { get; set; } = "";
    public string To { get; set; } = "";
    public string Secret { get; set; } = "";
    public string Text { get; set; } = "";
    public DateTimeOffset At { get; set; }
    /// <summary>It was on its way to the server at least once, so it may be there.</summary>
    public bool Tried { get; set; }
    /// <summary>The server said that it keeps it.</summary>
    public bool Kept { get; set; }
    /// <summary>The person wants it back.</summary>
    public bool TakeBack { get; set; }
    /// <summary>Nobody picked it up in time. It stays in sight until it is removed.</summary>
    public bool Expired { get; set; }
    /// <summary>The other person has it.</summary>
    public bool Delivered { get; set; }

    /// <summary>
    /// Finds the line of a message that also went through the game: it said the message was sent, but the person looked offline.
    /// </summary>
    /// <param name="at">When an own one was sent. For theirs, when the server got it, which is up to a few minutes later.</param>
    public static ChatLine? Find(IEnumerable<ChatLine> lines, string text, DateTimeOffset at, bool own)
    {
        var plain = Plain.Text(text).Trim();
        return lines.LastOrDefault(l => l.Own == own && l is { Channel: Channel.Tell, Waiting: null } && l.Time - at < TimeSpan.FromMinutes(1) && at - l.Time < (own ? TimeSpan.FromSeconds(12) : TimeSpan.FromMinutes(5))
            && Plain.Text(l.Text).Trim() == plain);
    }
}
