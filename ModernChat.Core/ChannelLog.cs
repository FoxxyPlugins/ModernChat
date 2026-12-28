namespace ModernChat.Core;

/// <summary>The last messages of each channel, one text file each. Direct messages have <see cref="History"/>. Not for use from several threads at once.</summary>
public sealed class ChannelLog(string root)
{
    public const int Kept = 500;
    internal const string Folder = "Channels";

    /// <summary>The most lines of a channel that stay because of who wrote them.</summary>
    private const int KeptAlways = 10000;

    /// <summary>People whose Say, emotes and party messages stay when the others are cut off, and yours with them. Replace the set, don't change it: another thread reads it.</summary>
    public IReadOnlySet<PlayerId> Always { get; set; } = new HashSet<PlayerId>();

    /// <summary>The last lines of each channel, so that a busy one doesn't push out a quiet one.</summary>
    public static List<ChatLine> Keep(IReadOnlyList<ChatLine> lines, IReadOnlySet<PlayerId> always)
    {
        var counts = new Dictionary<Channel, (int All, int Extra)>();
        var kept = new List<ChatLine>();
        for (var i = lines.Count - 1; i >= 0; i--)
        {
            var line = lines[i];
            var (all, extra) = counts.GetValueOrDefault(line.Channel);
            if (all < Kept) all++;
            else if (extra < KeptAlways && always.Count > 0 && RpStory.Kind(line.Channel) != RpLines.None && (RpStory.IsOwn(line) || always.Any(p => RpStory.IsBy(line, p)))) extra++;
            else continue;
            counts[line.Channel] = (all, extra);
            kept.Add(line);
        }

        kept.Reverse();
        return kept;
    }

    private readonly Dictionary<Channel, List<ChatLine>> lines = [];
    private readonly Dictionary<Channel, int> full = [];
    private readonly HashSet<Channel> changed = [];
    private PlayerId? me;

    /// <summary>Changes to a character and gives back what was saved for them, oldest first.</summary>
    public List<ChatLine> Open(PlayerId who)
    {
        Flush();
        me = who;
        lines.Clear();
        full.Clear();
        foreach (var channel in Channels.All.Select(c => c.Channel).Where(c => c != Channel.Tell))
        {
            var file = PathFor(who, channel);
            if (File.Exists(file)) lines[channel] = Keep(File.ReadLines(file).Select(l => TextLog.Read(l, channel, who)).OfType<ChatLine>().ToList(), Always);
        }

        return lines.Values.SelectMany(l => l).OrderBy(l => l.Time).ToList();
    }

    public void Add(ChatLine line)
    {
        if (me == null || line.Channel == Channel.Tell) return;
        if (!lines.TryGetValue(line.Channel, out var list)) lines[line.Channel] = list = [];
        list.Add(line);
        if (list.Count > full.GetValueOrDefault(line.Channel, Kept * 2))
        {
            list = lines[line.Channel] = Keep(list, Always);
            full[line.Channel] = list.Count + Kept;
        }

        changed.Add(line.Channel);
    }

    /// <summary>Uses another folder from now on, with what is saved there. The files are moved by <see cref="HistoryPlace"/>, after a <see cref="Flush"/>.</summary>
    public void Use(string folder)
    {
        root = folder;
        if (me is { } who) Open(who);
    }

    /// <summary>The lines that fit, if this character is the one it is open for.</summary>
    public List<ChatLine> Search(PlayerId who, ChatSearch search) => me == who ? lines.Values.SelectMany(l => l).Where(search.Fits).ToList() : [];

    /// <summary>Writes the channels with something new in them.</summary>
    public void Flush()
    {
        if (me is not { } who) return;
        foreach (var channel in changed.ToList())
        {
            TextLog.Save(PathFor(who, channel), Keep(lines[channel], Always).Select(TextLog.Write));
            changed.Remove(channel);
        }
    }

    public void Delete()
    {
        if (me is not { } who) return;
        lines.Clear();
        changed.Clear();
        foreach (var channel in Channels.All)
            if (File.Exists(PathFor(who, channel.Channel))) File.Delete(PathFor(who, channel.Channel));
    }

    private string PathFor(PlayerId who, Channel channel) => Path.Combine(History.Folder(root, who), Folder, History.Safe(channel.Info().Name) + ".txt");
}
