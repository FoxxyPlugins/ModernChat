namespace ModernChat.Core;

/// <summary>One list of messages on screen: a tab or a direct message.</summary>
public sealed class Conversation(string id, PlayerId? with)
{
    public string Id { get; } = id;

    /// <summary>The other person, for a direct message.</summary>
    public PlayerId? With { get; } = with;

    /// <summary>For the RP window: Say and emotes stand between the direct messages.</summary>
    public bool Rp { get; init; }
    public List<ChatLine> Lines { get; } = [];

    /// <summary>For a group chat, who is in it.</summary>
    public IReadOnlyList<PlayerId> Members { get; init; } = [];
    /// <summary>A group chat that others have too.</summary>
    public bool Shared { get; init; }

    /// <summary>Own messages that went to several people, which stand here once, with everyone who got a copy.</summary>
    public Dictionary<ChatLine, List<PlayerId>> Copies { get; } = [];

    /// <summary>Copies of one message come one after the other.</summary>
    private static readonly TimeSpan Together = TimeSpan.FromMinutes(3);

    /// <summary>Whether it was one more copy of a message that is here already.</summary>
    private bool IsCopy(ChatLine line)
    {
        if (Members.Count == 0 || line is not { Own: true, Channel: Channel.Tell, With: { } to }) return false;
        var text = Plain.Text(line.Text);
        for (var i = Lines.Count - 1; i >= 0 && line.Time - Lines[i].Time < Together; i--)
        {
            var other = Lines[i];
            if (other is not { Own: true, Channel: Channel.Tell, With: { } first } || Plain.Text(other.Text) != text) continue;
            if (!Copies.TryGetValue(other, out var people)) Copies[other] = people = [first];
            // Sent to the same person again: that is a new message.
            if (people.Contains(to)) return false;
            people.Add(to);
            other.Revision++;
            return true;
        }

        return false;
    }
    public int Unread { get; internal set; }

    /// <summary>The first line that had not been read when the conversation was last opened.</summary>
    public ChatLine? FirstUnread { get; internal set; }
    public DateTimeOffset LastActivity { get; internal set; }

    /// <summary>False when it was one more copy of a line that is here.</summary>
    internal bool Add(ChatLine line, int limit)
    {
        if (IsCopy(line)) return false;
        Lines.Add(line);
        if (line.Time > LastActivity) LastActivity = line.Time;
        // In steps, because removing from the front moves the whole list.
        if (Lines.Count > limit) Lines.RemoveRange(0, Lines.Count - limit + limit / 10);
        return true;
    }
}

/// <summary>Everything said so far, sorted into tabs and direct messages. Game thread only.</summary>
public sealed class ChatBook(ChatSettings settings, int limit = 2000)
{
    private List<ChatLine> recent = [];
    private int full = 5000;
    private readonly Dictionary<PlayerId, DateTimeOffset> lastTalk = [];
    private readonly Dictionary<string, Conversation> tabs = [];
    private readonly Dictionary<PlayerId, Conversation> direct = [];
    private readonly Dictionary<PlayerId, (Conversation Conversation, RpLines Hidden)> stories = [];

    /// <summary>People whose Say and emotes are kept beyond the last ones of the channel.</summary>
    public IReadOnlySet<PlayerId> Always { get; set; } = new HashSet<PlayerId>();

    public IReadOnlyCollection<Conversation> Direct => direct.Values;

    /// <summary>The conversations on screen, so that lines in them count as read.</summary>
    public Func<Conversation, bool> IsReading { get; set; } = _ => false;

    /// <summary>Runs when a direct message conversation is first opened, before any line is in it. Not for restored ones.</summary>
    public event Action<PlayerId>? Started;

    /// <summary>Everyone who said something since the start.</summary>
    public HashSet<PlayerId> Speakers { get; } = [];

    /// <summary>The names of everyone who comes up in chat, and the nicknames given to them.</summary>
    public IEnumerable<string> Names(FriendList friends, PlayerId? me) =>
        Speakers.Concat(lastTalk.Keys).Concat(direct.Keys).Concat(friends.Friends.Select(f => f.Player)).Concat(settings.Tabs.SelectMany(t => t.Members())).Append(me ?? default)
            .SelectMany(p => (string?[])[p.Name, p.World]).OfType<string>().Concat(settings.People.Values.Select(p => p.Nickname)).ToList();

    public Conversation Tab(TabSettings tab)
    {
        if (tabs.TryGetValue(tab.Id, out var found)) return found;
        var conversation = tabs[tab.Id] = new Conversation(tab.Id, null) { Rp = tab.Group, Shared = tab.IsShared, Members = tab.Group ? tab.Members().ToList() : [] };
        IEnumerable<ChatLine> lines = recent.Where(tab.Includes);
        if (tab.Group)
        {
            var people = conversation.Members;
            var tells = people.SelectMany(p => direct.GetValueOrDefault(p)?.Lines ?? []);
            // What was said in a shared one is kept apart from what each of them says to you alone.
            var shared = tab.OldCodes.Append(tab.Code).SelectMany(c => groups.GetValueOrDefault(c) ?? []).ToList();
            lines = RpStory.Tell(people, recent, tells.Where(tab.Includes).Concat(shared), tab.Channels.Contains, DateTimeOffset.Now).Concat(notes.GetValueOrDefault(tab.Id) ?? []).OrderBy(l => l.Time);
        }

        foreach (var line in lines) conversation.Add(line, limit);
        return conversation;
    }

    /// <summary>Everything between you and someone, for their RP window.</summary>
    public Conversation Rp(PlayerId player)
    {
        var hidden = settings.Person(player)?.RpHidden ?? RpLines.None;
        // First, because it may start the conversation and load what was saved.
        var tells = With(player);
        if (stories.TryGetValue(player, out var found) && found.Hidden == hidden) return found.Conversation;
        var conversation = new Conversation("rp:" + player.Key, player) { Rp = true };
        foreach (var line in RpStory.Tell([player], recent, tells.Lines, c => RpStory.Kind(c) is not RpLines.None and var kind && !hidden.HasFlag(kind), DateTimeOffset.Now)) conversation.Add(line, limit);
        stories[player] = (conversation, hidden);
        return conversation;
    }

    private readonly Dictionary<string, List<ChatLine>> notes = [];
    private readonly Dictionary<string, List<ChatLine>> groups = [];

    /// <summary>Puts a line of ModernChat's own in a group chat. It isn't saved.</summary>
    public void Note(TabSettings tab, string text)
    {
        var line = new ChatLine { Channel = Channel.Error, Runs = [new(text)] };
        Tab(tab).Add(line, limit);
        if (!notes.TryGetValue(tab.Id, out var known)) notes[tab.Id] = known = [];
        known.Add(line);
    }

    /// <summary>The same in someone's direct messages.</summary>
    public void Note(PlayerId player, string text) => With(player).Add(new ChatLine { Channel = Channel.Error, Runs = [new(text)] }, limit);

    /// <summary>After a tab's channels changed or it was deleted: it is sorted again when next shown.</summary>
    public void ResetTab(TabSettings tab) => tabs.Remove(tab.Id);

    public Conversation With(PlayerId player)
    {
        if (direct.TryGetValue(player, out var found)) return found;
        var conversation = Start(player);
        Started?.Invoke(player);
        return conversation;
    }

    private Conversation Start(PlayerId player) => direct[player] = new Conversation("dm:" + player.Key, player);

    /// <summary>Direct messages in sidebar order: pinned first, then the latest.</summary>
    public IEnumerable<Conversation> Sidebar() => direct.Values
        .Where(c => settings.Person(c.With!.Value)?.Closed != true)
        .OrderByDescending(c => settings.Person(c.With!.Value)?.Pinned == true)
        .ThenByDescending(c => c.LastActivity);

    /// <summary>Everyone there are messages with, the last one talked to first, whether or not their tab is open.</summary>
    public IEnumerable<(PlayerId Player, DateTimeOffset Last)> Recent() => lastTalk.OrderByDescending(p => p.Value).Select(p => (p.Key, p.Value));

    /// <summary>Adds the people from saved messages to <see cref="Recent"/>.</summary>
    public void Remember(IEnumerable<(PlayerId Player, DateTimeOffset Last)> people)
    {
        foreach (var (player, last) in people)
            if (!lastTalk.TryGetValue(player, out var known) || known < last) lastTalk[player] = last;
    }

    /// <summary>
    /// Adds a line of a shared group chat, which goes to its tab and to those with all direct messages, but not to anyone's
    /// own. False when it is nothing new: one more copy of an own message.
    /// </summary>
    /// <param name="shown">False when it was a reaction.</param>
    public bool Add(TabSettings tab, ChatLine line, out bool shown)
    {
        shown = false;
        var conversation = Tab(tab);
        if (!groups.TryGetValue(line.Group!, out var said)) groups[line.Group!] = said = [];
        // For an own reaction that went to several, only the first copy finds something to change.
        if (Reactions.Read(line.Text) is { } reaction) return Reactions.Apply(said, line, reaction);
        var others = settings.Tabs.Where(t => !t.Group && t.Includes(line)).Select(t => (Settings: t, Conversation: Tab(t))).ToList();
        if (!Put(conversation, line, tab.ShowUnread)) return false;
        said.Add(line);
        recent.Add(line);
        if (recent.Count > full) Trim();
        foreach (var (other, all) in others) Put(all, line, other.ShowUnread);
        tab.Closed = false;
        return shown = true;
    }

    /// <summary>Puts what was saved of a shared group chat in front of its new lines.</summary>
    public void Restore(TabSettings tab, string code, IEnumerable<ChatLine> saved)
    {
        var live = groups.GetValueOrDefault(code) ?? [];
        var said = groups[code] = [];
        foreach (var line in saved)
            if (Reactions.Read(line.Text) is not { } reaction) said.Add(line);
            else Reactions.Apply(said, line, reaction);
        said.AddRange(live);
        Refill(tab);
    }

    /// <summary>Adds a new line. False when it was a reaction, which changed an older line instead.</summary>
    public bool Add(ChatLine line)
    {
        if (line.Player is { } speaker) Speakers.Add(speaker);
        if (!settings.ShowReactions && line.IsReaction)
        {
            // Nobody sees it, so it doesn't open anyone's tab either.
            Reactions.Apply(line.With is { } whose ? direct.GetValueOrDefault(whose)?.Lines ?? [] : recent, line, Reactions.Read(line.Text)!);
            return false;
        }

        // Every tab is filled as lines come in, so unread counts are right before a tab is first opened.
        var shown = settings.Tabs.Select(t => (Settings: t, Conversation: Tab(t))).ToList();
        var dm = line.With is { } with ? With(with) : null;
        if (line.With is { } person) lastTalk[person] = line.Time;
        if (line.Channel.IsConversation() && Reactions.Read(line.Text) is { } reaction && Reactions.Apply(dm?.Lines ?? recent, line, reaction))
            return false;

        recent.Add(line);
        if (recent.Count > full) Trim();
        foreach (var (tab, conversation) in shown)
            if (tab.Includes(line) || tab.Group && tab.Channels.Contains(line.Channel) && Answers(conversation, line)) Put(conversation, line, tab.ShowUnread && line.Channel.IsConversation());

        foreach (var (player, (story, hidden)) in stories)
            if (RpStory.Kind(line.Channel) is var kind and not RpLines.None && !hidden.HasFlag(kind)
                && (kind == RpLines.Tell ? line.With == player : RpStory.IsBy(line, player) || Answers(story, line)))
                Put(story, line, true);

        if (dm == null) return true;
        Put(dm, line, true);
        if (settings.Person(dm.With!.Value)?.Closed == true) settings.EditPerson(dm.With.Value, p => p.Closed = false);
        return true;
    }

    /// <summary>An own line in a scene that is going on, or that is on screen to be started.</summary>
    private bool Answers(Conversation story, ChatLine line) => line.Channel != Channel.Tell && RpStory.IsOwn(line) && (RpStory.Continues(story.Lines, line) || IsReading(story));

    /// <summary>Puts saved lines in front of a direct message's new ones.</summary>
    public void Restore(PlayerId player, IEnumerable<ChatLine> saved)
    {
        var conversation = direct.GetValueOrDefault(player) ?? Start(player);
        var live = conversation.Lines.ToList();
        conversation.Lines.Clear();
        foreach (var line in saved)
            if (Reactions.Read(line.Text) is not { } reaction || !Reactions.Apply(conversation.Lines, line, reaction))
                conversation.Add(line, limit);
        foreach (var line in live) conversation.Add(line, limit);
        stories.Remove(player);
        foreach (var tab in settings.Tabs.Where(t => t.ShowsTells(player))) Refill(tab);
    }

    /// <summary>Sorts a tab again, without a change to what is unread.</summary>
    private void Refill(TabSettings tab)
    {
        if (!tabs.Remove(tab.Id, out var old)) return;
        var filled = Tab(tab);
        (filled.Unread, filled.FirstUnread) = (old.Unread, old.FirstUnread);
    }

    /// <summary>Puts saved lines of all channels in front of the new ones, in the tabs they belong to.</summary>
    public void RestoreTabs(IEnumerable<ChatLine> saved)
    {
        var live = recent;
        recent = [];
        foreach (var line in saved.OrderBy(l => l.Time))
            if (!line.Channel.IsConversation() || Reactions.Read(line.Text) is not { } reaction) recent.Add(line);
            // In direct messages they were already put in place there, on the same lines.
            else if (line.With == null && !Reactions.Apply(recent, line, reaction)) recent.Add(line);
        recent.AddRange(live);
        Trim();
        stories.Clear();
        foreach (var id in tabs.Keys.ToList())
        {
            if (settings.Tabs.FirstOrDefault(t => t.Id == id) is { } tab) Refill(tab);
            else tabs.Remove(id);
        }
    }

    /// <summary>Keeps the last lines of each channel, so that a busy one doesn't push out a quiet one.</summary>
    private void Trim()
    {
        recent = ChannelLog.Keep(recent, Always);
        full = recent.Count + 1000;
    }

    /// <summary>Drops one person's messages from the screen.</summary>
    public void Forget(PlayerId player)
    {
        direct.Remove(player);
        stories.Remove(player);
        foreach (var tab in settings.Tabs.Where(t => t.ShowsTells(player))) Refill(tab);
        lastTalk.Remove(player);
    }

    /// <summary>Takes one line off the screen.</summary>
    public void Remove(ChatLine line)
    {
        recent.Remove(line);
        foreach (var conversation in tabs.Values.Concat(direct.Values).Concat(stories.Values.Select(s => s.Conversation)))
        {
            conversation.Lines.Remove(line);
            conversation.Copies.Remove(line);
            if (conversation.FirstUnread == line) conversation.FirstUnread = null;
        }
    }

    /// <summary>What fits of everything on screen, also when it isn't saved.</summary>
    public List<ChatLine> Search(ChatSearch search) =>
        recent.Where(l => l.Channel != Channel.Tell || l.Group != null).Concat(direct.Values.SelectMany(c => c.Lines)).Where(search.Fits).ToList();

    /// <summary>Forgets everything on screen, such as when another character logs in.</summary>
    public void Clear()
    {
        recent.Clear();
        tabs.Clear();
        direct.Clear();
        stories.Clear();
        notes.Clear();
        groups.Clear();
        lastTalk.Clear();
    }

    public static void Read(Conversation conversation) => conversation.Unread = 0;

    /// <summary>Starts a visit: remembers where the new messages begin.</summary>
    public static void Open(Conversation conversation)
    {
        if (conversation.Unread == 0) conversation.FirstUnread = null;
        conversation.Unread = 0;
    }

    private bool Put(Conversation conversation, ChatLine line, bool counts)
    {
        if (!conversation.Add(line, limit)) return false;
        if (line.Own)
        {
            conversation.Unread = 0;
            conversation.FirstUnread = null;
        }
        else if (counts && !IsReading(conversation))
        {
            if (conversation.Unread++ == 0) conversation.FirstUnread = line;
        }

        return true;
    }
}
