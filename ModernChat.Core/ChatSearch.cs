namespace ModernChat.Core;

/// <summary>What to look for in everything that was said.</summary>
/// <param name="Only">The channels to look in. None means all of them.</param>
/// <param name="Person">Only what this person said, and what you said to them.</param>
public sealed record ChatSearch(string Text, IReadOnlyCollection<Channel> Only, PlayerId? Person = null)
{
    /// <summary>The most results there are.</summary>
    public const int Most = 200;

    /// <summary>The channels with a button of their own in the search box.</summary>
    public static readonly IReadOnlyList<Channel> Filters = [Channel.Say, Channel.Party, Channel.Shout, Channel.Yell, Channel.Tell];

    private readonly string words = Text.Trim();

    public bool Wants(Channel channel) => words.Length > 0 && (Only.Count == 0 || Only.Contains(channel));

    public bool Fits(ChatLine line) => Wants(line.Channel) && line.Text.Contains(words, StringComparison.OrdinalIgnoreCase)
        && (Person is not { } person || line.With == person || line.Player == person)
        && !(line.Channel.IsConversation() && Reactions.Read(line.Text) != null);

    /// <summary>Everything found, newest first. What is on screen is mostly saved too and then counts once.</summary>
    public static List<ChatLine> Join(IReadOnlyCollection<ChatLine> saved, IEnumerable<ChatLine> live, int count = Most)
    {
        var known = saved.Select(Key).ToHashSet();
        return saved.Concat(live.Where(l => !known.Contains(Key(l)))).OrderByDescending(l => l.Time).Take(count).ToList();
    }

    // The files have whole seconds.
    private static (long, Channel, string?, string) Key(ChatLine line) => (line.Time.ToUnixTimeSeconds(), line.Channel, line.Group, line.Text);

    /// <summary>The tab to open for a line that is no direct message. One that is open comes first, and null is for none.</summary>
    public static TabSettings? TabFor(IEnumerable<TabSettings> tabs, ChatLine line) =>
        tabs.Where(t => line.Group is { } code ? t.Knows(code) || !t.Group && t.Includes(line) : !t.Group && t.Includes(line))
            .OrderByDescending(t => t.Group).ThenBy(t => t.Closed).FirstOrDefault();
}
