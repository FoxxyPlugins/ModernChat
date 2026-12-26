namespace ModernChat.Core;

/// <summary>What belongs in someone's RP window: what they say and do nearby, your own lines with them, and the direct messages.</summary>
public static class RpStory
{
    /// <summary>Your own Say, emotes and party messages belong to a scene with someone while they were heard this recently.</summary>
    public static readonly TimeSpan Near = TimeSpan.FromMinutes(30);

    public static RpLines Kind(Channel channel) => channel switch
    {
        Channel.Say => RpLines.Say,
        Channel.Emote => RpLines.Emote,
        Channel.Tell => RpLines.Tell,
        Channel.Party => RpLines.Party,
        _ => RpLines.None,
    };

    /// <summary>Said or done by them. The game writes its own emotes as sentences, "Aria Starling waves.", which may not say whose they are.</summary>
    public static bool IsBy(ChatLine line, PlayerId player) => line.Player is { } who ? who == player
        : line.Speaker.StartsWith(player.Name, StringComparison.Ordinal) || line.Channel == Channel.Emote && line.Text.StartsWith(player.Name, StringComparison.Ordinal);

    public static bool IsOwn(ChatLine line) => line.Own || line.Channel == Channel.Emote && line.Player == null && line.Text.StartsWith("You ", StringComparison.Ordinal);

    /// <summary>Something one of them said or did, or a direct message with one of them.</summary>
    public static bool IsAbout(ChatLine line, IEnumerable<PlayerId> people) =>
        line.Channel == Channel.Tell ? line.With is { } with && people.Contains(with) : people.Any(p => IsBy(line, p));

    /// <summary>One list in the order it happened.</summary>
    /// <param name="nearby">Lines of all channels, oldest first.</param>
    /// <param name="direct">The direct messages with them.</param>
    public static List<ChatLine> Tell(IReadOnlyList<PlayerId> people, IEnumerable<ChatLine> nearby, IEnumerable<ChatLine> direct, Func<Channel, bool> shown, DateTimeOffset now)
    {
        var open = nearby.Where(l => l.Channel != Channel.Tell && (Kind(l.Channel) != RpLines.None || shown(l.Channel))).Select(l => (Line: l, Theirs: IsAbout(l, people))).Where(l => l.Theirs || IsOwn(l.Line)).ToList();
        var tells = direct.ToList();
        var heard = open.Where(l => l.Theirs).Select(l => l.Line).Concat(tells).Select(l => l.Time).Append(now).Order().ToList();
        return open.Where(l => l.Theirs || IsNear(heard, l.Line.Time)).Select(l => l.Line).Concat(tells).Where(l => shown(l.Channel)).OrderBy(l => l.Time).ToList();
    }

    /// <summary>Whether an own line that just came belongs in a story: someone in it was heard a short while ago.</summary>
    public static bool Continues(List<ChatLine> story, ChatLine own) => story.FindLast(l => !IsOwn(l)) is { } last && own.Time - last.Time <= Near;

    private static bool IsNear(List<DateTimeOffset> heard, DateTimeOffset time)
    {
        var at = heard.BinarySearch(time);
        if (at >= 0) return true;
        at = ~at;
        return at < heard.Count && heard[at] - time <= Near || at > 0 && time - heard[at - 1] <= Near;
    }
}
