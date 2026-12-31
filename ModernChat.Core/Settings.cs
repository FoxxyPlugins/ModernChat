namespace ModernChat.Core;

public enum AlertRule { Default, Always, Never }
public enum FormatRule { Automatic, Always, Never }
public enum NameColorMode { Random, Channel }
public enum NameStyle { Full, First, Initials }

/// <summary>A tab the person made: any mix of channels.</summary>
public sealed class TabSettings
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "New tab";
    public HashSet<Channel> Channels { get; set; } = [];

    /// <summary>What of the battle log is left out here, and whose. Only what is hidden, so that everything shows at first.</summary>
    public Dictionary<BattleWhat, BattleWho> BattleHidden { get; set; } = [];
    public bool ShowsAllBattle => BattleHidden.Count == 0;

    /// <summary>Whether all of these show.</summary>
    public bool ShowsBattle(BattleWhat what, BattleWho who) => (BattleHidden.GetValueOrDefault(what) & who) == 0;

    public void ShowBattle(BattleWhat what, BattleWho who, bool show)
    {
        var hidden = BattleHidden.GetValueOrDefault(what);
        hidden = show ? hidden & ~who : hidden | who;
        if (hidden == BattleWho.None) BattleHidden.Remove(what);
        else BattleHidden[what] = hidden;
    }

    /// <summary>What General shows of what the game says, at first. The other tabs have no such default.</summary>
    public static readonly IReadOnlySet<Channel> GeneralGame = new HashSet<Channel>
    {
        Channel.GameMaster, Channel.Echo, Channel.System, Channel.Announcement, Channel.Loot, Channel.Error, Channel.Npc, Channel.Roll, Channel.Crafting,
    };

    /// <summary>Also one that was deleted and made again, which has another id.</summary>
    public bool IsGeneral => !Group && (Id == "general" || Name.Trim().Equals("General", StringComparison.OrdinalIgnoreCase));

    /// <summary>Puts back what General shows from the game. Chat and linkshells stay as they are.</summary>
    public void ResetGame()
    {
        Channels.RemoveWhere(c => c.Info().Group == ChannelGroup.Game);
        Channels.UnionWith(GeneralGame);
    }

    /// <summary>Where typing in this tab goes.</summary>
    public Channel SendTo { get; set; } = Channel.Say;

    /// <summary>Alert for every message in this tab.</summary>
    public bool Alert { get; set; }
    public bool ShowUnread { get; set; } = true;

    /// <summary>Not in the sidebar until it is opened again.</summary>
    public bool Closed { get; set; }

    /// <summary>A group chat: only what <see cref="People"/> say in these channels, and your own lines with them.</summary>
    public bool Group { get; set; }
    public List<string> People { get; set; } = [];
    /// <summary>"/em waves" is a real emote here. Otherwise it goes out as "*waves*", so that it doesn't reach everyone nearby.</summary>
    public bool RealEmotes { get; set; }
    /// <summary>A group chat's larger window is open.</summary>
    public bool RpMode { get; set; }

    /// <summary>What a group chat that is the same for several people goes by. Empty for one that only exists here.</summary>
    public string Code { get; set; } = "";
    /// <summary>The own character it is shared with, and the one who started it.</summary>
    public string As { get; set; } = "";
    public string Owner { get; set; } = "";
    /// <summary>Who has it too.</summary>
    public HashSet<string> Joined { get; set; } = [];
    /// <summary>For the owner: who got an invite, and who still has to, with what it goes by.</summary>
    public HashSet<string> Invited { get; set; } = [];
    public Dictionary<string, string> ToAsk { get; set; } = [];
    /// <summary>The name the others know.</summary>
    public string SharedName { get; set; } = "";
    /// <summary>Codes it had before it was left, to keep showing what was said then.</summary>
    public HashSet<string> OldCodes { get; set; } = [];

    /// <summary>What it is found and unlocked with.</summary>
    public string Secret { get; set; } = "";
    /// <summary>What this person comes in with.</summary>
    public string Door { get; set; } = "";
    /// <summary>Only for the owner: what the others come in with, and what the list on the server can be changed with.</summary>
    public Dictionary<string, string> Doors { get; set; } = [];
    public string WriteKey { get; set; } = "";
    /// <summary>The number of the last list, which goes up with every change. 0 before the server knows about it.</summary>
    public long Rev { get; set; }
    /// <summary>The owner changed something that the server doesn't have yet.</summary>
    public bool Unsent { get; set; }
    /// <summary>Its owner left.</summary>
    public bool Ended { get; set; }
    /// <summary>Its owner deleted it. What was said can still be read, and nothing else is left to do but to delete it here too.</summary>
    public bool Over { get; set; }
    /// <summary>Who had it before its owner.</summary>
    public List<string> Past { get; set; } = [];
    /// <summary>Own messages that are not on their way yet.</summary>
    public List<GroupMessage> Outbox { get; set; } = [];

    /// <summary>From here on it only exists here. The code stays with what was said under it, so that this is still shown.</summary>
    public void Unshare()
    {
        if (IsShared) OldCodes.Add(Code);
        (Code, As, Owner, SharedName, Secret, Door, WriteKey, Rev) = ("", "", "", "", "", "", "", 0);
        Unsent = Ended = Over = false;
        Past = [];
        Joined = [];
        Invited = [];
        ToAsk = [];
        Doors = [];
        Outbox = [];
    }

    public bool Knows(string code) => code.Length > 0 && (Code == code || OldCodes.Contains(code));
    public bool IsShared => Code.Length > 0;

    public IEnumerable<PlayerId> Members() => People.Select(PlayerId.Parse).OfType<PlayerId>();
    public bool Has(PlayerId player) => People.Contains(player.Key);

    /// <summary>Whether someone else's line belongs here.</summary>
    public bool Includes(ChatLine line) => Channels.Contains(line.Channel) && (line.Battle is not { } battle || ShowsBattle(battle.What, battle.Who)) && (!Group || (line.Group is { } code ? Knows(code)
        // A direct message is between just the two of you, and never part of a group chat.
        : line.Channel != Channel.Tell && RpStory.IsAbout(line, Members())));
}

/// <summary>The fonts to choose from. Saved by number, so new ones go last.</summary>
public enum TextFont
{
    /// <summary>Comes with ModernChat.</summary>
    Inter,
    /// <summary>The game's usual font, also in its chat.</summary>
    Axis,
    Jupiter,
    Miedinger,
    TrumpGothic,
    /// <summary>What is set in Dalamud for all plugins.</summary>
    Dalamud,
}

/// <summary>The kinds of lines in an RP window.</summary>
[Flags]
public enum RpLines
{
    None = 0,
    Say = 1,
    Emote = 2,
    Tell = 4,
    Party = 8,
}

/// <summary>What was chosen for one player.</summary>
public sealed class PersonSettings
{
    /// <summary>0xRRGGBB, or null to use the automatic color.</summary>
    public uint? Color { get; set; }
    public AlertRule Alert { get; set; }
    /// <summary>The game's chat sound for them, 1 to 16. 0 uses the general one.</summary>
    public int Sound { get; set; }
    /// <summary>Whether messages to them keep Markdown, line breaks and emoji. Automatic: once they are known to have ModernChat.</summary>
    public FormatRule Format { get; set; }
    public string Nickname { get; set; } = "";
    public string Note { get; set; } = "";
    public bool Pinned { get; set; }

    /// <summary>They have a larger window of their own, with what they say and do nearby as well as direct messages.</summary>
    public bool RpMode { get; set; }
    /// <summary>What that window leaves out.</summary>
    public RpLines RpHidden { get; set; }
    /// <summary>RP mode was used with them, so what they say is saved without a limit from then on.</summary>
    public bool RpKept { get; set; }
    /// <summary>The same as in <see cref="TabSettings.RealEmotes"/>, for RP mode with one person.</summary>
    public bool RealEmotes { get; set; }

    /// <summary>Closed in the sidebar; a new message opens it again.</summary>
    public bool Closed { get; set; }

    public bool IsDefault => Color == null && Alert == AlertRule.Default && Sound == 0 && Format == FormatRule.Automatic && Nickname.Length == 0 && Note.Length == 0 && !Pinned && !RpMode && RpHidden == RpLines.None && !RpKept && !RealEmotes && !Closed;
}

/// <summary>What was chosen for the window of one conversation.</summary>
public sealed class PopoutSettings
{
    /// <summary>It opens at login and can't be moved, resized or closed until it is unpinned.</summary>
    public bool Pinned { get; set; }
    /// <summary>Only for reading, without a box to type in.</summary>
    public bool NoBox { get; set; }

    public bool IsDefault => !Pinned && !NoBox;
}

public class ChatSettings
{
    // Lists start empty: the config loader adds to what is already there. EnsureDefaults fills them in.
    public List<TabSettings> Tabs { get; set; } = [];
    public Dictionary<string, PersonSettings> People { get; set; } = [];
    /// <summary>For windows of their own, by the id of what they show: a tab, or "dm:" and a person.</summary>
    public Dictionary<string, PopoutSettings> Popouts { get; set; } = [];
    public List<string> Keywords { get; set; } = [];
    public List<string> RecentEmoji { get; set; } = [];

    /// <summary>The names of the friend groups, by number, for each character.</summary>
    public Dictionary<string, Dictionary<int, string>> FriendGroups { get; set; } = [];

    /// <summary>People whose last direct message came with ModernChat's mark.</summary>
    public HashSet<string> HaveModernChat { get; set; } = [];
    /// <summary>The mark in use: the first one the game is known to keep.</summary>
    public MarkKind Mark { get; set; }
    /// <summary>People who agreed to it before 0.55.0, when that took a question and an answer. Unlike the mark this stays.</summary>
    public HashSet<string> Confirmed { get; set; } = [];
    /// <summary>Find out through the server who has ModernChat, and let others find out about you. See <see cref="Presence"/>.</summary>
    public bool FindOthers { get; set; } = true;
    /// <summary>This PC's own characters the server may have an entry for.</summary>
    public HashSet<string> Listed { get; set; } = [];
    /// <summary>What the entries can be taken away with. Stays on this PC.</summary>
    public string PresenceKey { get; set; } = "";
    /// <summary>For each character, the keys that invites to group chats are locked with. They stay on this PC.</summary>
    public Dictionary<string, string> FaceKeys { get; set; } = [];
    /// <summary>Let others invite this person to group chats.</summary>
    public bool GroupInvites { get; set; } = true;
    /// <summary>Invites that were answered, by their ids, so that none comes up twice.</summary>
    public Dictionary<string, DateTime> AnsweredInvites { get; set; } = [];
    /// <summary>Shared group chats that were left without the server knowing yet.</summary>
    public List<LeftGroup> LeftGroups { get; set; } = [];
    /// <summary>Direct messages to people who are offline wait for them on the server. See <see cref="WaitingTell"/>.</summary>
    public bool KeepTells { get; set; } = true;
    public List<TellKey> TellKeys { get; set; } = [];
    public List<WaitingTell> WaitingTells { get; set; } = [];
    /// <summary>Messages that waited for this person and are shown already, by their ids, so that none comes twice.</summary>
    public Dictionary<string, DateTime> HeardTells { get; set; } = [];
    /// <summary>Send formatting to Free Company, linkshells and other shared channels too, where not everyone may have ModernChat.</summary>
    public bool FormatInGroups { get; set; }

    public bool AlertOnDirectMessages { get; set; } = true;
    public bool AlertSound { get; set; } = true;
    public int Sound { get; set; } = 1;
    public bool AlertFlash { get; set; } = true;
    public bool QuietInCombat { get; set; } = true;
    public bool OpenOnDirectMessage { get; set; }
    /// <summary>Each direct message gets a window of its own, whoever starts it.</summary>
    public bool PopOutTells { get; set; }
    /// <summary>LinkPearl's own settings from before it was turned off here, to put them back.</summary>
    public Dictionary<string, bool> LinkPearlBefore { get; set; } = [];

    public NameColorMode NameColors { get; set; } = NameColorMode.Random;
    /// <summary>Text colors someone picked for channels, 0xRRGGBB. The others have the game's.</summary>
    public Dictionary<Channel, uint> ChannelColors { get; set; } = [];
    /// <summary>Changes which random color each name gets.</summary>
    public int ColorSeed { get; set; }
    public NameStyle NameStyle { get; set; } = NameStyle.Full;

    /// <summary>Settings and menus show the whole name, also when the chat shows it shorter.</summary>
    public bool FullNamesInMenus { get; set; } = true;
    public bool ShowWorld { get; set; }
    public bool StreamerMode { get; set; }

    public bool Faces { get; set; } = true;
    /// <summary>Emotes from betterttv.com, which are downloaded from there.</summary>
    public bool BetterTtv { get; set; } = true;
    /// <summary>Show **bold**, *italic* and so on formatted instead of with their marks.</summary>
    public bool Markdown { get; set; } = true;
    public bool BigEmoji { get; set; } = true;
    public bool ShowTimestamps { get; set; }
    /// <summary>Where the time isn't always there, it shows for the message under the mouse.</summary>
    public bool TimeOnHover { get; set; } = true;
    /// <summary>Off, reactions can't be sent and those of others don't show. They are still kept, for when it is turned on again.</summary>
    public bool ShowReactions { get; set; } = true;
    /// <summary>A button behind the rolls of others that rolls with their number as the highest, see <see cref="Core.Deathroll"/>.</summary>
    public bool Deathroll { get; set; } = true;
    public bool Clock24 { get; set; } = true;
    public bool LightTheme { get; set; }
    /// <summary>A background color of one's own, instead of the theme's. The other colors follow it.</summary>
    public uint? Background { get; set; }
    public const uint DarkBack = 0x161A1F, LightBack = 0xF8F9FA;
    /// <summary>Look like Dalamud's own windows. The colors above are kept for when this is turned off.</summary>
    public bool MatchDalamud { get; set; }
    private uint dalamudBack = DarkBack;
    /// <summary>Tells the background of Dalamud's windows, which is only known while drawing.</summary>
    public void SetDalamudBack(uint back) => dalamudBack = back;
    /// <summary>A background that is not one of the two themes', so other colors have to be fitted to it.</summary>
    public uint? OtherBack => MatchDalamud ? dalamudBack : Background;
    /// <summary>The background in use.</summary>
    public uint Back => OtherBack ?? (LightTheme ? LightBack : DarkBack);
    public bool IsLight => OtherBack is { } back ? Contrast.IsLight(back) : LightTheme;
    public uint Accent { get; set; } = DefaultAccent;
    public float Opacity { get; set; } = 0.96f;
    public TextFont Font { get; set; }
    /// <summary>Before 0.8, instead of <see cref="FontSize"/>.</summary>
    public float FontScale { get; set; } = 1f;
    /// <summary>Only in 0.8.3, in pixels.</summary>
    public int FontPx { get; set; }
    public int RpFontPx { get; set; }
    /// <summary>In points, as in a word processor. 0 until it is first worked out.</summary>
    public int FontSize { get; set; }
    public int RpFontSize { get; set; }

    public const int SmallestFont = 8, LargestFont = 40;

    /// <summary>What a new install starts with.</summary>
    public const int UsualFont = 11, UsualRpFont = 12;

    /// <summary>Works out sizes that were never set, and carries over the ones from older versions.</summary>
    public void SetFont()
    {
        static int Points(int px) => (int)MathF.Round(px * 3 / 4f);
        if (FontPx > 0) FontSize = Points(FontPx);
        if (RpFontPx > 0) RpFontSize = Points(RpFontPx);
        FontPx = RpFontPx = 0;
        if (FontSize == 0) FontSize = (int)MathF.Round(UsualFont * FontScale);
        if (RpFontSize == 0) RpFontSize = (int)MathF.Round(UsualRpFont * FontScale);
        FontSize = Math.Clamp(FontSize, SmallestFont, LargestFont);
        RpFontSize = Math.Clamp(RpFontSize, SmallestFont, LargestFont);
    }
    public float TabsWidth { get; set; } = 124f;
    /// <summary>The same, in the RP window.</summary>
    public float RpTabsWidth { get; set; } = 110f;
    public bool SaveHistory { get; set; } = true;
    public bool SaveChannels { get; set; } = true;
    /// <summary>The folder someone picked for saved messages. Empty: the usual one, in the plugin's own folder.</summary>
    public string HistoryFolder { get; set; } = "";

    /// <summary>Hides the game's own chat, also while ModernChat is closed, and types here instead.</summary>
    public bool ReplaceGameChat { get; set; } = true;
    /// <summary>Stay in the box after sending, instead of giving the keyboard back to the game.</summary>
    public bool KeepTyping { get; set; }
    public bool SpellCheck { get; set; } = true;
    /// <summary>Shows plugin commands to pick from after a slash.</summary>
    public bool SuggestCommands { get; set; } = true;
    /// <summary>The game has no /dice in Say. With this on, it goes out as /random there.</summary>
    public bool RandomInSay { get; set; } = true;
    /// <summary>Tab lists the game's auto-translate phrases that fit what was typed.</summary>
    public bool SuggestPhrases { get; set; } = true;
    /// <summary>Words someone added to their own dictionary.</summary>
    public List<string> Words { get; set; } = [];

    /// <summary>Stay up in cutscenes and group pose, as the game's own chat can. Loading screens never hide it.</summary>
    public bool ShowInCutscenes { get; set; } = true;
    /// <summary>When the chat hides by itself. See <see cref="AutoHide"/>.</summary>
    public bool HideInCombat { get; set; }
    public bool HideInDuties { get; set; }
    public bool HideWhenIdle { get; set; }
    public int IdleSeconds { get; set; } = 30;
    public bool LockWindow { get; set; }
    /// <summary>The game's own windows cover the chat, not the other way around.</summary>
    public bool BehindGame { get; set; } = true;

    /// <summary>Which round of starting tabs, and of settings that changed for everyone, was handed out already.</summary>
    public int TabsGiven { get; set; }

    /// <summary>The last <see cref="News"/> this person closed.</summary>
    public int NewsSeen { get; set; }
    public bool HasNews => NewsSeen < News.Number;

    public const uint DefaultAccent = 0x4FC3D9;

    public void EnsureDefaults()
    {
        var given = TabsGiven;
        TabsGiven = 5;
        // To a new install, nothing is an update.
        if (given == 0 && Tabs.Count == 0) NewsSeen = News.Number;
        // Shared before 0.14, without the server. It can be shared again.
        foreach (var tab in Tabs.Where(t => t.IsShared && t.Secret.Length == 0)) tab.Unshare();
        // Off at first in 0.70.12 to 0.70.16, and saved like that. It can still be turned off for good.
        if (given < 5) Deathroll = true;
        // Room for one more button under the tabs.
        if (given < 3 && TabsWidth == 110) TabsWidth = 124;
        if (Tabs.Count == 0) FirstTabs();
        // With the game's window gone, its battle log needs a place too. Handed out once, so it can be deleted.
        if (given < 2 && !Tabs.Any(t => t.Channels.Contains(Channel.Battle)))
            Tabs.Add(new TabSettings { Id = "battle", Name = "Battle", Channels = [Channel.Battle, Channel.Crafting, Channel.Progress], ShowUnread = false });
    }

    private void FirstTabs()
    {
        Tabs.Add(new TabSettings
        {
            Id = "general",
            Name = "General",
            Channels = Channels.All.Where(c => c.Group != ChannelGroup.Game).Select(c => c.Channel).Concat(TabSettings.GeneralGame).ToHashSet(),
        });
        Tabs.Add(new TabSettings { Id = "party", Name = "Party", Channels = [Channel.Party, Channel.Alliance], SendTo = Channel.Party });
    }

    /// <summary>Takes a tab out. One always stays, and one is always in the sidebar.</summary>
    public void DeleteTab(TabSettings tab)
    {
        if (Tabs.Count == 1 || !Tabs.Remove(tab)) return;
        Popouts.Remove(tab.Id);
        if (Tabs.All(t => t.Closed)) Tabs[0].Closed = false;
    }

    /// <summary>
    /// Starts a group chat. It sends to the party at first: Say would be heard by everyone nearby.
    /// What its people say elsewhere is left out until it is turned on at the top; Tell is what is said in the group chat itself.
    /// </summary>
    public TabSettings NewGroup(IEnumerable<PlayerId> people)
    {
        var name = "Group Chat";
        for (var i = 2; Tabs.Any(t => t.Name == name); i++) name = $"Group Chat {i}";
        var group = new TabSettings { Name = name, Group = true, Channels = [Channel.Tell], SendTo = Channel.Party };
        foreach (var player in people) AddTo(group, player);
        Tabs.Add(group);
        return group;
    }

    public void AddTo(TabSettings group, PlayerId player)
    {
        if (!group.Has(player)) group.People.Add(player.Key);
        EditPerson(player, p => p.RpKept = true);
    }

    public PersonSettings? Person(PlayerId player) => People.GetValueOrDefault(player.Key);

    public PopoutSettings? Popout(string conversation) => Popouts.GetValueOrDefault(conversation);

    public void EditPopout(string conversation, Action<PopoutSettings> edit)
    {
        var popout = Popout(conversation) ?? new PopoutSettings();
        edit(popout);
        if (popout.IsDefault) Popouts.Remove(conversation);
        else Popouts[conversation] = popout;
    }

    /// <summary>The windows to open at login. Another character's group chats stay closed, and so does what is no longer there.</summary>
    public IEnumerable<(TabSettings? Tab, PlayerId? Person)> PinnedFor(PlayerId me)
    {
        foreach (var id in Popouts.Where(p => p.Value.Pinned).Select(p => p.Key).ToList())
        {
            if (id.StartsWith(Conversation.Direct) && PlayerId.Parse(id[Conversation.Direct.Length..]) is { } person) yield return (null, person);
            else if (Tabs.FirstOrDefault(t => t.Id == id) is { } tab && (!tab.IsShared || tab.As == me.Key)) yield return (tab, null);
        }
    }

    // Read from the game each time, so they are not saved.
    private IReadOnlyDictionary<Channel, uint> gameColors = new Dictionary<Channel, uint>();

    /// <summary>The text colors set in the game's own chat settings.</summary>
    public void SetGameColors(IReadOnlyDictionary<Channel, uint> colors) => gameColors = colors;

    /// <summary>A channel's color without one of one's own: what the game has for it.</summary>
    public uint UsualColor(Channel channel) => gameColors.TryGetValue(channel, out var color) ? color : channel.Info().Color;

    public uint ColorOf(Channel channel) => ChannelColors.TryGetValue(channel, out var own) ? own : UsualColor(channel);

    public void EditPerson(PlayerId player, Action<PersonSettings> edit)
    {
        var person = Person(player) ?? new PersonSettings();
        edit(person);
        if (person.IsDefault) People.Remove(player.Key);
        else People[player.Key] = person;
    }

    /// <summary>The lines a text goes out as, with formatting only for those who can see it.</summary>
    public List<string> Lines(string prefix, string text)
    {
        var lines = Outgoing.Lines(prefix, text, Formats, SentMark());
        return RandomInSay && lines is [var line] && Outgoing.RollsIn(prefix, line) == Channel.Say ? [Outgoing.Random(line)] : lines;
    }

    /// <summary>
    /// What direct messages are marked with. Up to 0.57.0 one without it counted as written without ModernChat, whatever the server
    /// said, so it is still sent for those versions.
    /// </summary>
    public MarkKind? SentMark() => FindOthers ? Mark : null;

    private string character = "";

    /// <summary>Which character is logged in: a shared group chat belongs to one.</summary>
    public void SignIn(PlayerId? me) => character = me?.Key ?? "";

    /// <summary>The shared group chat with this code.</summary>
    public TabSettings? Shared(string code) => Tabs.FirstOrDefault(t => t.Code == code && t.As == character);

    /// <summary>Whether what is sent with this prefix keeps its formatting.</summary>
    public bool Formats(string prefix)
    {
        if (Outgoing.Recipient(prefix) is { } player) return Formats(player);
        return Channels.FromCommand(prefix.Trim()) switch
        {
            Channel.Echo => true,
            // Strangers read these.
            null or Channel.Say or Channel.Yell or Channel.Shout or Channel.NoviceNetwork => false,
            Channel.Party => party is { Count: > 0 } && party.All(Formats),
            _ => FormatInGroups,
        };
    }

    private bool Formats(PlayerId player) => Person(player)?.Format switch
    {
        FormatRule.Always => true,
        FormatRule.Never => false,
        _ => HasModernChat(player),
    };

    private IReadOnlyCollection<PlayerId>? party;

    /// <summary>Everyone else in the party, or null when that isn't known.</summary>
    public void SetParty(IReadOnlyCollection<PlayerId>? members) => party = members;

    // Only until the game closes: the server knows it better than an old settings file.
    private readonly HashSet<PlayerId> found = [], missing = [];

    /// <summary>What the server said about someone.</summary>
    public void SetListed(PlayerId player, bool has)
    {
        (has ? found : missing).Add(player);
        (has ? missing : found).Remove(player);
    }

    public void Unlist()
    {
        found.Clear();
        missing.Clear();
    }

    /// <summary>The server said that they don't have ModernChat, and nothing else says that they do.</summary>
    public bool Lacks(PlayerId player) => missing.Contains(player) && !HasModernChat(player);

    /// <summary>The server says they have ModernChat.</summary>
    public bool IsListed(PlayerId player) => FindOthers && found.Contains(player);

    /// <summary>Known by the server, by their messages, or set by hand to "ModernChat Enabled".</summary>
    public bool HasModernChat(PlayerId player) => Person(player)?.Format == FormatRule.Always || Confirmed.Contains(player.Key) || HaveModernChat.Contains(player.Key) || IsListed(player);

    /// <summary>
    /// Whether a reaction to this line would only reach people with ModernChat: to everyone else it is an odd chat message.
    /// Someone it isn't known of counts as without. In the other channels nobody can tell who reads along.
    /// </summary>
    public bool CanReact(ChatLine line)
    {
        if (!ShowReactions || line.Player == null || !line.Channel.IsConversation() || Reactions.Quote(line.Text).Length == 0) return false;
        if (line.Group is { } code) return Shared(code) is { Joined.Count: > 0, Over: false };
        if (line.With is { } with) return HasModernChat(with);
        return line.Channel == Channel.Party && party is { Count: > 0 } && party.All(HasModernChat);
    }

    /// <summary>Learns from a direct message whether its writer has ModernChat. True when that is news.</summary>
    public bool Learn(ChatLine line)
    {
        if (line is not { Channel: Channel.Tell, Own: false, With: { } player }) return false;
        return line.Marked switch
        {
            true => HaveModernChat.Add(player.Key),
            false => HaveModernChat.Remove(player.Key),
            null => false,
        };
    }

    public void UsedEmoji(string name)
    {
        RecentEmoji.Remove(name);
        RecentEmoji.Insert(0, name);
        if (RecentEmoji.Count > 18) RecentEmoji.RemoveRange(18, RecentEmoji.Count - 18);
    }
}
