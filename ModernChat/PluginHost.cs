using Dalamud.Game.ClientState.Objects.SubKinds;
using System.Numerics;
using System.Reflection;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.Text.SeStringHandling.Payloads;
using Dalamud.Interface.ImGuiFileDialog;
using Dalamud.Interface.Windowing;
using Dalamud.Utility;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using FFXIVClientStructs.FFXIV.Client.UI.Info;
using Lumina.Excel.Sheets;
using ModernChat.Core;
using ModernChat.Game;
using ModernChat.Ui;
using Action = System.Action;

namespace ModernChat;

/// <summary>Joins the chat logic and the screens to the game.</summary>
public sealed class PluginHost : IChatHost, IGroupEars, IMailEars, ITellEars, IDisposable
{
    private readonly Configuration config;
    private readonly Fonts fonts = new(Plugin.PluginInterface.UiBuilder, GameFile, (e, text) => Plugin.Log.Warning(e, text));
    private readonly Fonts rpFonts = new(Plugin.PluginInterface.UiBuilder, GameFile, (e, text) => Plugin.Log.Warning(e, text));
    private Fonts drawing;
    /// <summary>For direct messages that fail, and those in field zones, where they reach fewer people.</summary>
    private readonly TellWatch tells = new();
    private int messages;
    private readonly ChatSender sender;
    private readonly CharacterIds ids = new();
    private readonly IdReader idReader;
    private readonly NamedPlayer named = new();
    private readonly WindowSystem windows = new("ModernChat");
    private readonly MainWindow main;
    private readonly SettingsWindow settings;
    private readonly RpWindow rp;
    private readonly GameChat gameChat;
    private readonly LookupServer server = new();
    private readonly Presence presence;
    private readonly SharedGroups shared;
    private readonly GroupRelay relay;
    private readonly GroupMail mail;
    /// <summary>People to add to a group chat, once it is known whether they have ModernChat.</summary>
    private readonly List<(TabSettings Group, PlayerId Player, DateTime Until)> adding = [];
    private readonly WaitingTells waiting;
    /// <summary>When the game last said that someone couldn't be reached because they are offline.</summary>
    private DateTime offline;
    private DateTime nextTend, nextColors;
    private readonly History history;
    private readonly ChannelLog channels;
    private DateTime nextSave;
    private bool unsaved;
    private DateTime lastBusy, hudShown;
    private bool hudOff;
    private (PlayerId Player, DateTime At)? followed;
    private readonly FriendReader friends;
    private readonly HashSet<PlayerId> restored = [];
    private readonly List<PopoutWindow> popouts = [];
    private readonly List<AskWindow> asks = [];
    private NewsWindow? news;
    private readonly OnlineEmotes emotes;
    private readonly string usualFolder;
    private volatile string historyFolder;
    private readonly FileDialogManager folders = new();
    private volatile MovedHistory? moved;

    /// <summary>What came of moving the history: the folder now in use and the old files to delete, or what went wrong.</summary>
    private sealed record MovedHistory(string From, string To, List<string> Old, string? Error);

    // History is read and written in order, one job after another, away from the game's thread.
    private Task disk = Task.CompletedTask;

    public PluginHost()
    {
        config = Plugin.PluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        config.EnsureDefaults();
        Hide = new AutoHide(config);
        InUse();
        idReader = new IdReader(ids);
        usualFolder = Path.Combine(Plugin.PluginInterface.GetPluginConfigDirectory(), "history");
        historyFolder = config.HistoryFolder.Length > 0 ? config.HistoryFolder : usualFolder;
        history = new History(historyFolder);
        channels = new ChannelLog(historyFolder);
        if (config.HistoryFolder.Length > 0) OnDisk(OpenPicked);
        Book = new ChatBook(config) { IsReading = IsReading };
        Book.Started += LoadHistory;
        shared = new SharedGroups(config);
        relay = new GroupRelay(config, shared, LookupServer.Enter, server.PostGroup, this);
        mail = new GroupMail(config, shared, LookupServer.Enter, server.PostGroup, this);
        waiting = new WaitingTells(config, server.Post, this);
        sender = new ChatSender(Plugin.Log, Phrases, p => idReader.InFieldZone ? ids.Here(p) : 0);
        Task.Run(() =>
        {
            try
            {
                Phrases.Learn(GamePhrases.Read(Plugin.DataManager));
            }
            catch (Exception e)
            {
                Plugin.Log.Warning(e, "Could not read the game's auto-translate phrases");
            }
        });
        presence = new Presence(config, server.Post, Save);
        Speller = new Speller(config, () => Book.Names(Friends, Me));
        emotes = new OnlineEmotes(Plugin.TextureProvider, Plugin.Log, Path.Combine(Plugin.PluginInterface.GetPluginConfigDirectory(), "emotes"), Speller.IsOrdinary);
        Task.Run(() =>
        {
            try
            {
                Speller.Prepare();
                Speller.Learn(GameWords.Read(Plugin.DataManager));
            }
            catch (Exception e)
            {
                Plugin.Log.Warning(e, "Could not read the game's words for the spelling checker");
            }

            try
            {
                Emoji.SetGame(GameEmotePictures.Read(Plugin.DataManager));
            }
            catch (Exception e)
            {
                Plugin.Log.Warning(e, "Could not read the game's emotes");
            }

            // After the words, to know which emotes are also usual words.
            emotes.Use(config.BetterTtv);
        });
        try
        {
            GameSigns.Read(GameFile(GameSigns.List));
        }
        catch (Exception e)
        {
            Plugin.Log.Warning(e, "Could not read the game's signs");
        }

        config.SetFont();
        drawing = fonts;
        fonts.Use(config.FontSize, config.Font);
        rpFonts.Use(config.RpFontSize, config.Font);
        main = new MainWindow(this);
        settings = new SettingsWindow(this, main.View);
        rp = new RpWindow(this);
        windows.AddWindow(main);
        windows.AddWindow(rp);
        windows.AddWindow(settings);
        friends = new FriendReader(Friends, KeepGroups);
        gameChat = new GameChat(start => Type(start), () => Type(slash: false), Reply, Insert, (player, id) =>
        {
            ids.Learn(player, id, DateTime.UtcNow);
            ShowPerson(player);
            return true;
        });
        Plugin.ChatGui.ChatMessageUnhandled += OnMessage;
        Plugin.ChatGui.LogMessage += OnLogMessage;
        Plugin.Framework.Update += OnUpdate;
        Plugin.PluginInterface.UiBuilder.Draw += Draw;
        Plugin.PluginInterface.UiBuilder.OpenMainUi += OpenMain;
        Plugin.PluginInterface.UiBuilder.OpenConfigUi += OpenSettings;
    }

    public ChatSettings Settings => config;

    /// <summary>Whether the chat windows are out of sight by themselves.</summary>
    public AutoHide Hide { get; }

    /// <summary>Someone uses the chat or asks for it, so it shows for a while.</summary>
    public void InUse() => Hide.Use(DateTime.UtcNow);

    public ChatBook Book { get; }
    public PlayerId? Me { get; private set; }
    public FriendList Friends { get; } = new();
    public Speller Speller { get; }
    public CommandHelp Commands => field ??= new CommandHelp(new PluginCommands(() => Friends.Friends, () => Me));
    public PhraseBook Phrases { get; } = new();
    public string ShellName(Channel channel) => Linkshells.Name(channel);
    private Aetherphone Phone => field ??= new Aetherphone(config.LinkPearlBefore);
    public LinkPearlState LinkPearl => Phone.State;
    public void TurnOffLinkPearl(bool off)
    {
        Phone.Set(off);
        Save();
    }

    public void OpenLinkPearl() => Aetherphone.Open();

    public ImTextureID? EmojiSheet => Picture("ModernChat.emoji.png");
    public ImTextureID? Logo => Picture("ModernChat.logo.png");

    public EmojiPicture? Picture(EmojiInfo emoji) => emoji.Source switch
    {
        EmojiSource.BetterTtv => emotes.Picture(emoji),
        EmojiSource.Game when GameEmotePictures.Picture(Plugin.TextureProvider, emoji.Icon) is { } icon => new(icon, Vector2.Zero, Vector2.One, 1),
        EmojiSource.Sign when Plugin.TextureProvider.GetFromGame(GameSigns.Texture).GetWrapOrDefault() is { } signs => new(signs.Handle,
            new Vector2(emoji.X / GameSigns.Width, emoji.Y / GameSigns.Height), new Vector2((emoji.X + emoji.Width) / GameSigns.Width, (emoji.Y + emoji.Height) / GameSigns.Height), emoji.Shape),
        _ => null,
    };

    public void UseBetterTtv(bool on)
    {
        config.BetterTtv = on;
        Save();
        emotes.Use(on);
    }

    private static ImTextureID? Picture(string name) =>
        Plugin.TextureProvider.GetFromManifestResource(Assembly.GetExecutingAssembly(), name).GetWrapOrDefault()?.Handle;

    public void Dispose()
    {
        Plugin.ChatGui.ChatMessageUnhandled -= OnMessage;
        Plugin.ChatGui.LogMessage -= OnLogMessage;
        Plugin.Framework.Update -= OnUpdate;
        Plugin.PluginInterface.UiBuilder.Draw -= Draw;
        Plugin.PluginInterface.UiBuilder.OpenMainUi -= OpenMain;
        Plugin.PluginInterface.UiBuilder.OpenConfigUi -= OpenSettings;
        gameChat.Dispose();
        friends.Dispose();
        named.Dispose();
        relay.Dispose();
        mail.Dispose();
        server.Dispose();
        windows.RemoveAllWindows();
        emotes.Dispose();
        fonts.Dispose();
        rpFonts.Dispose();
        Save();
        OnDisk(channels.Flush);
        disk.Wait(TimeSpan.FromSeconds(HistoryMoving ? 30 : 2));
        FinishMove();
        disk.Wait(TimeSpan.FromSeconds(2));
    }

    public void Toggle()
    {
        // Open but hidden by itself: show it, and don't close it.
        if (main.IsOpen && !Hide.Away && !Hide.Idle) main.IsOpen = false;
        else OpenMain();
    }

    public void OpenMain()
    {
        InUse();
        BringMain();
    }

    private void BringMain()
    {
        main.IsOpen = true;
        main.BringToFront();
    }

    public void OpenSettings() => ShowSettings();
    public void ShowMain() => OpenMain();

    public void ShowSettings(TabSettings? tab = null)
    {
        if (tab != null) settings.Page.EditTab(tab);
        settings.IsOpen = true;
        settings.BringToFront();
    }

    /// <summary>The game's reply key: opens whoever wrote last.</summary>
    private void Reply()
    {
        var last = Book.Direct.Select(c => (c.With, Line: c.Lines.LastOrDefault(l => !l.Own))).Where(c => c.Line != null).MaxBy(c => c.Line!.Time);
        if (last.With is { } player) ShowPerson(player);
        else Type();
    }

    /// <summary>Puts a link behind what is being written, in the window last typed or clicked in.</summary>
    private void Insert(string code) => Type(code, false);

    /// <summary>The chat key was pressed: it goes to the window last typed or clicked in, pop-outs too. Without one, a closed main window opens again.</summary>
    private void Type(string start = "", bool slash = true)
    {
        // Those that hid by themselves come back with the key.
        var away = Hide.Away || Hide.Idle;
        var others = popouts.Select(p => (Box: p.Composer, Open: p.HasBox && (p.Visible || p.IsOpen && away), p.Used)).Append((rp.View.Composer, rp.Visible || rp.IsOpen && Hide.Away, rp.Used));
        var box = LastUsed.Pick(main.Used, others);
        InUse();
        if (box != null)
        {
            box.OpenFromKey(start, slash);
            return;
        }

        if (!main.IsOpen) OpenMain();
        main.View.Type(start, slash);
    }

    public void SetRpMode(PlayerId player, bool on)
    {
        config.EditPerson(player, p => (p.RpMode, p.RpKept) = (on, p.RpKept || on));
        Save();
        KeepRp();
        if (on) OpenRp(player, null);
        else rp.View.Close(player, null);
    }

    /// <summary>What people in RP mode say is saved for good, however busy the place is.</summary>
    private void KeepRp()
    {
        var people = config.People.Where(p => p.Value.RpMode || p.Value.RpKept).Select(p => PlayerId.Parse(p.Key)).OfType<PlayerId>().ToHashSet();
        Book.Always = channels.Always = people;
    }

    private void OpenRp(PlayerId? player, TabSettings? group, bool show = true)
    {
        rp.View.Open(player, group, show);
        rp.IsOpen = true;
        if (!show) return;
        rp.BringToFront();
        rp.View.Composer.Focus();
    }

    public void SetRpMode(TabSettings group, bool on)
    {
        group.RpMode = on;
        Save();
        if (on) OpenRp(null, group);
        else rp.View.Close(null, group);
    }

    public void StartGroup(IReadOnlyList<PlayerId> people, bool rp)
    {
        var group = config.NewGroup(people);
        if (Me is { } me) shared.Invite(group, me, people.Where(config.HasModernChat));
        foreach (var player in people) LoadHistory(player);
        KeepRp();
        OpenGroup(group, rp);
        if (!rp) main.View.Composer.Focus();
    }

    private void OpenGroup(TabSettings group, bool rp)
    {
        if (rp)
        {
            SetRpMode(group, true);
            return;
        }

        Save();
        main.View.Show(group);
        OpenMain();
    }

    public void ChangeGroup(TabSettings group, PlayerId player, bool add)
    {
        if (Me is not { } me) return;
        if (!add) SharedGroups.Remove(group, me, player);
        else if (group.Has(player)) return;
        else if (!SharedGroups.HasRoom(group))
        {
            Book.Note(group, $"This group chat is full: {Names.Display(config, player)} was not added.");
            return;
        }
        else if (!config.HasModernChat(player))
        {
            if (config.Lacks(player)) Book.Note(group, $"{Names.Display(config, player)} doesn't have ModernChat, so they can't be in a group chat.");
            else if (adding.All(a => a.Group != group || a.Player != player)) adding.Add((group, player, DateTime.UtcNow.AddSeconds(20)));
            return;
        }
        else
        {
            config.AddTo(group, player);
            shared.Invite(group, me, [player]);
            LoadHistory(player);
            KeepRp();
        }

        Book.ResetTab(group);
        Save();
    }

    /// <summary>Asks everyone in a group chat who has ModernChat to join it. Clicking again asks those who didn't answer again.</summary>
    public void ShareGroup(TabSettings group)
    {
        if (Me is not { } me) return;
        shared.Invite(group, me, group.Members().Where(config.HasModernChat));
        Book.ResetTab(group);
        Save();
    }

    /// <summary>Group chats are for people with ModernChat: adds those who turn out to have it, and takes out those who don't.</summary>
    private void TendGroups(PlayerId me, DateTime now)
    {
        if (now < nextTend) return;
        nextTend = now + TimeSpan.FromSeconds(1);
        foreach (var next in adding.ToList())
        {
            LookUp(next.Player);
            if (config.HasModernChat(next.Player) || config.Lacks(next.Player))
            {
                adding.Remove(next);
                ChangeGroup(next.Group, next.Player, true);
            }
            else if (now > next.Until)
            {
                adding.Remove(next);
                Book.Note(next.Group, $"{Names.Display(config, next.Player)} was not added: the server didn't say whether they have ModernChat.");
            }
        }

        foreach (var group in config.Tabs.Where(t => t is { Group: true, IsShared: true } && t.As == me.Key && SharedGroups.Mine(t, me)).ToList())
        {
            foreach (var player in group.Members().Where(p => !group.Joined.Contains(p.Key))) LookUp(player);
            if (shared.Tidy(group, me) is { Count: > 0 } notes) ((IGroupEars)this).Changed(group, notes);
        }
    }

    public void LeaveGroup(TabSettings group)
    {
        if (!group.IsShared) return;
        shared.Leave(group);
        PutAway(group);
    }

    public void LeaveGroup(TabSettings group, PlayerId next)
    {
        if (Me is not { } me || !shared.HandOver(group, me, next)) return;
        PutAway(group);
    }

    public void DeleteGroup(TabSettings group)
    {
        if (Me is { } me && group.IsShared && group.As == me.Key && SharedGroups.Mine(group, me)) shared.End(group, me);
        else shared.Leave(group);
        config.DeleteTab(group);
        PutAway(group);
    }

    private void PutAway(TabSettings group)
    {
        // One always stays, so that there is something to show.
        if (config.Tabs.Any(t => t != group && !t.Closed)) group.Closed = true;
        foreach (var window in popouts.Where(p => p.Shows(Book.Tab(group)))) window.IsOpen = false;
        config.Popouts.Remove(group.Id);
        if (group.RpMode) SetRpMode(group, false);
        Book.ResetTab(group);
        Save();
    }

    public void GroupRenamed(TabSettings group)
    {
        if (Me is { } me && group.IsShared && SharedGroups.Mine(group, me) && GroupLink.Clean(group.Name) != group.SharedName) SharedGroups.Changed(group);
        Save();
    }

    public bool GroupOnline(TabSettings group) => relay.Online(group);

    public bool GroupOnline(TabSettings group, PlayerId player) => relay.Online(group, player);
    public bool MissesInvites(PlayerId player) => mail.Misses(player);
    public bool WaitsToMeet(PlayerId player) => Me is { } me && TellLink.Key(config, me, player) == null;

    void IMailEars.Agree(PlayerId with)
    {
        if (Me is { } me && waiting.Give(me, with, DateTime.UtcNow) is { } line) sender.Send([line]);
    }

    bool IMailEars.Blocks(PlayerId player) => IsBlacklisted(player);

    private bool IsBlacklisted(PlayerId player) => Blacklist.Has(player, p => Friends.Friends.Any(f => f.Player == p));

    void IMailEars.Step(string what) => Plugin.Log.Information($"Group chat invites: {what}");

    void IMailEars.Invited(GroupInvite invite)
    {
        // Asked again: the last one counts.
        foreach (var old in asks.Where(a => a.IsOpen && a.Invite.From == invite.From && a.Invite.Word.Code == invite.Word.Code))
        {
            old.IsOpen = false;
            mail.Answer(old.Invite, DateTime.UtcNow);
        }

        var ask = new AskWindow(this, invite);
        asks.Add(ask);
        windows.AddWindow(ask);
        // Muted people can still ask, only without a sound.
        if (config.AlertSound && config.Person(invite.From)?.Alert != AlertRule.Never) PlaySound(config.Sound);
    }

    /// <summary>One invite shows at a time, so that they don't lie on top of each other.</summary>
    public bool IsNext(AskWindow ask) => asks.Find(a => a.IsOpen) == ask;

    public void Answer(GroupInvite invite, bool join)
    {
        if (Me is not { } me) return;
        mail.Answer(invite, DateTime.UtcNow);
        if (!join) return;
        var group = shared.Accept(invite, me);
        foreach (var player in group.Members()) LoadHistory(player);
        KeepRp();
        Book.ResetTab(group);
        OpenGroup(group, invite.Rp);
    }

    void IGroupEars.Heard(TabSettings group, PlayerId from, string text, DateTimeOffset at)
    {
        if (Me is { } me) InGroup(group, new ChatLine { Time = at.ToLocalTime(), Channel = Channel.Tell, Player = from, With = from, Runs = Links.Find(text).ToList(), Marked = true, Group = group.Code }, me);
    }

    void IGroupEars.Changed(TabSettings group, IReadOnlyList<string> notes)
    {
        foreach (var player in group.Members()) LoadHistory(player);
        KeepRp();
        Book.ResetTab(group);
        foreach (var note in notes) Book.Note(group, note);
        Save();
    }

    private void LoadGroup(PlayerId me, TabSettings group, string code) => OnDisk(() =>
    {
        var lines = history.Load(me, code);
        if (lines.Count > 0) Plugin.Framework.RunOnFrameworkThread(() =>
        {
            if (Me == me) Book.Restore(group, code, lines);
        });
    });

    public void ShowPerson(PlayerId player)
    {
        InUse();
        BringPerson(player);
    }

    /// <summary>Opens someone's messages. In a fight or a duty that keeps the chat hidden, they wait there without taking the keyboard.</summary>
    private void BringPerson(PlayerId player)
    {
        if (rp.IsOpen && rp.View.Has(player))
        {
            OpenRp(player, null, !Hide.Away);
            return;
        }

        if (config.PopOutTells)
        {
            PopOutTell(player, !Hide.Away);
            return;
        }

        main.View.Show(player, !Hide.Away);
        BringMain();
    }

    /// <summary>Opens someone's messages in a window of their own, for the setting that wants every direct message there.</summary>
    /// <param name="type">Take the keyboard to write to them.</param>
    private void PopOutTell(PlayerId player, bool type)
    {
        var window = PopOut(Book.With(player), !type);
        if (!type) return;
        if (window is { HasBox: false })
        {
            // That one is only for reading.
            main.View.Show(player, true);
            BringMain();
        }
        else window?.Composer.Focus();
    }

    /// <summary>
    /// Whether someone writes in the main window, where another window would only be in the way.
    /// Sending gives the keyboard back to the game, so direct messages count for a while after: an answer takes a moment.
    /// </summary>
    private bool IsWriting =>
        main.Visible && (main.View.Typing || main.View.IsDirect && DateTime.UtcNow - main.Typed < TimeSpan.FromMinutes(2));

    /// <summary>Someone wrote. Their window opens without taking the keyboard, unless they are set to never alert, have their messages in the RP window, or this person is writing in the main window: then their tab shows it.</summary>
    private void PopOutFrom(PlayerId player)
    {
        if (config.Person(player)?.Alert == AlertRule.Never || rp.IsOpen && rp.View.Has(player) || IsWriting) return;
        PopOutTell(player, false);
    }

    private static byte[] GameFile(string path) => Plugin.DataManager.GetFile(path)?.Data ?? throw new FileNotFoundException(path);

    private void Draw()
    {
        // While the slider is still moving the size stays, so the window doesn't change under the mouse.
        if (!ImGui.IsMouseDown(ImGuiMouseButton.Left))
        {
            fonts.Use(config.FontSize, config.Font);
            rpFonts.Use(config.RpFontSize, config.Font);
        }

        Corner.Restore();
        windows.Draw();
        folders.Draw();
        // The settings and the pop-ups are like the windows of any other plugin: in front of the game's.
        if (config.BehindGame) Behind.Cut(windows.Windows.OfType<ChatWindow>().Where(w => w.IsOpen && w is not (SettingsWindow or AskWindow or NewsWindow)).Select(w => w.Id).ToHashSet(), GameWindows.Read(ImGui.GetMainViewport().Pos));
        foreach (var closed in popouts.Where(p => !p.IsOpen).ToList())
        {
            popouts.Remove(closed);
            windows.RemoveWindow(closed);
        }

        foreach (var answered in asks.Where(a => !a.IsOpen).ToList())
        {
            asks.Remove(answered);
            windows.RemoveWindow(answered);
        }

        if (news is { IsOpen: false })
        {
            windows.RemoveWindow(news);
            news = null;
            config.NewsSeen = News.Number;
            Save();
        }
    }

    /// <summary>Tells once what an update brought, when there is time to read it.</summary>
    private void ShowNews()
    {
        if (!config.HasNews || news != null || Me == null || Loading || InCutscene || Plugin.Condition[ConditionFlag.InCombat]) return;
        news = new NewsWindow(this);
        windows.AddWindow(news);
    }

    public IDisposable? PushFont(bool rpMode)
    {
        drawing = rpMode ? rpFonts : fonts;
        return drawing.PushText();
    }

    public IDisposable IconFont() => drawing.PushIcons();

    private bool IsReading(Conversation conversation) =>
        main.Visible && main.View.IsReading(conversation) || popouts.Any(p => p.IsReading(conversation)) || rp.Visible && rp.View.IsReading(conversation);

    private void OnUpdate(Dalamud.Plugin.Services.IFramework framework)
    {
        FinishMove();
        var player = Plugin.PlayerState;
        PlayerId? now = Plugin.ClientState.IsLoggedIn && player.IsLoaded && player.HomeWorld.ValueNullable is { } world
            ? new PlayerId(player.CharacterName, world.Name.ExtractText())
            : null;

        // Between zones nobody is loaded for a moment; only a real logout or another character starts over.
        if (now != Me && (now != null || !Plugin.ClientState.IsLoggedIn))
        {
            Me = now;
            config.SignIn(now);
            sender.Clear();
            adding.Clear();
            tells.Clear();
            ids.Clear();
            idReader.Clear();
            waitingLines.Clear();
            Book.Clear();
            restored.Clear();
            foreach (var ask in asks) ask.IsOpen = false;
            Friends.Clear();
            if (now is { } me)
            {
                KeepRp();
                LoadRecent(me);
                // Once at login, so that the list is there before it is first opened.
                Friends.Want(DateTime.UtcNow, during: TimeSpan.FromSeconds(14));
                foreach (var group in config.Tabs.Where(t => t.Group && (!t.IsShared || t.As == me.Key)))
                    foreach (var code in group.OldCodes.Append(group.Code).Where(c => c.Length > 0)) LoadGroup(me, group, code);
                if (config.ReplaceGameChat) main.IsOpen = true;
                InUse();
            }
            else settings.IsOpen = false;

            rp.View.Clear();
            rp.IsOpen = false;
            if (now is { } mine)
                foreach (var (tab, person) in config.PinnedFor(mine)) PopOut(person is { } with ? Book.With(with) : Book.Tab(tab!), true);
            if (now != null)
                foreach (var key in config.People.Where(p => p.Value.RpMode).Select(p => p.Key).ToList())
                    if (PlayerId.Parse(key) is { } partner) OpenRp(partner, null, false);
            if (now != null)
                foreach (var group in config.Tabs.Where(t => t is { Group: true, RpMode: true })) OpenRp(null, group, false);
        }

        if (Me is { } self)
        {
            idReader.Update(self);
            // Nothing is sent from a loading screen; it goes out right after.
            if (!Loading) sender.Update();
            foreach (var lost in tells.Check(DateTime.UtcNow)) FailedHere(lost);
            friends.Update();
            if (DateTime.UtcNow > nextParty) ReadParty();
            if (DateTime.UtcNow > nextColors)
            {
                // Now and then, so that a change in the game's own settings shows up here too.
                nextColors = DateTime.UtcNow + TimeSpan.FromSeconds(5);
                config.SetGameColors(ChannelColors.Read(Plugin.GameConfig));
            }
        }

        if (LookupServer.Address.Length > 0)
        {
            presence.Update(Me, DateTime.UtcNow);
            relay.Update(Me, DateTime.UtcNow);
            waiting.Update(Me, DateTime.UtcNow);
            // After Presence, which makes the key for it.
            mail.Update(Me, DateTime.UtcNow);
            if (Me is { } tending) TendGroups(tending, DateTime.UtcNow);
        }

        if (unsaved && DateTime.UtcNow > nextSave)
        {
            // Every few seconds and not for each line: the battle log can bring dozens at once.
            (unsaved, nextSave) = (false, DateTime.UtcNow + TimeSpan.FromSeconds(10));
            OnDisk(channels.Flush);
        }

        StayUp();
        Hide.Update(DateTime.UtcNow, Plugin.Condition[ConditionFlag.InCombat], InDuty);
        ShowNews();
        // Also while ModernChat is closed: the chat keys open it again. While logging in there is no character yet, but the
        // game's window is already there.
        var replace = config.ReplaceGameChat && Plugin.ClientState.IsLoggedIn;
        gameChat.Update(replace, replace && Me != null, ImGui.GetIO().WantTextInput);
    }

    private static bool Loading => Plugin.Condition.Any(ConditionFlag.BetweenAreas, ConditionFlag.BetweenAreas51);
    private static bool InDuty => Plugin.Condition.Any(ConditionFlag.BoundByDuty, ConditionFlag.BoundByDuty56, ConditionFlag.BoundByDuty95);
    private static bool InCutscene => Plugin.Condition.Any(ConditionFlag.OccupiedInCutSceneEvent, ConditionFlag.WatchingCutscene, ConditionFlag.WatchingCutscene78);

    /// <summary>
    /// Dalamud hides plugins in cutscenes, in group pose and whenever the game's screen elements are off. Loading screens can
    /// count as the first and the last. Only when the person turned the elements off do they stay off here too.
    /// </summary>
    private void StayUp()
    {
        var now = DateTime.UtcNow;
        if (Loading || InCutscene && config.ShowInCutscenes) lastBusy = now;
        if (!Plugin.GameGui.GameUiHidden) hudShown = now;
        // The game turns them off a moment before a loading screen starts, and on again a moment after.
        var busy = now - lastBusy < TimeSpan.FromSeconds(1);
        if (!busy) hudOff = now - hudShown > TimeSpan.FromSeconds(1);
        var ui = Plugin.PluginInterface.UiBuilder;
        ui.DisableCutsceneUiHide = config.ShowInCutscenes || Loading;
        ui.DisableGposeUiHide = config.ShowInCutscenes;
        ui.DisableUserUiHide = busy && !hudOff;
    }

    /// <summary>Goes to the tab of someone just written to, from wherever it was. Long messages come in parts, which go there once. Not when they have a window of their own, wherever it is scrolled to.</summary>
    private void Follow(PlayerId player)
    {
        var again = followed is { } last && last.Player == player && DateTime.UtcNow - last.At < TimeSpan.FromSeconds(4);
        followed = (player, DateTime.UtcNow);
        if (rp.Visible && (rp.View.Has(player) || rp.View.ShowsTells(player)))
        {
            if (!again) rp.View.Follow(player);
            return;
        }

        var conversation = Book.With(player);
        if (again || popouts.Any(p => p.IsOpen && p.Shows(conversation))) return;
        var typing = config.KeepTyping && main.View.Typing;
        if (!config.PopOutTells) main.View.Show(player, typing);
        else if (!(IsWriting && main.View.IsShown(conversation)))
        {
            PopOutTell(player, typing);
            // The chat key goes on with them there, as it would in their tab.
            popouts.FirstOrDefault(p => p.Shows(conversation))?.Use();
        }
    }

    private void OnMessage(Dalamud.Game.Chat.IChatMessage message)
    {
        if (Me is not { } me) return;
        try
        {
            var line = ChatReader.Read(message, me);
            var learned = config.Learn(line);
            if (learned) Save();
            if (line is { Channel: Channel.Tell, Own: true } && DateTime.UtcNow - sender.Marked < TimeSpan.FromSeconds(3)) CheckMark(line.Marked == true);

            if (line.Runs.Count == 0) return;
            if (line is { Channel: Channel.Tell, Own: true, With: { } reached }) tells.Shown(reached);
            // From a version before 0.70.0. Now invites come through the server.
            if (line.Channel == Channel.Tell && GroupLink.Read(line.Text) is { } word)
            {
                if (line is { Own: false, With: { } partner }) mail.Heard(partner, word, DateTime.UtcNow);
                return;
            }

            if (line is { Channel: Channel.Tell, With: { } talker } && Agreed(me, talker, line)) return;

            var shown = Book.Add(line);
            var waits = false;
            if (line.Channel == Channel.Error && DateTime.UtcNow - offline < TimeSpan.FromSeconds(2))
            {
                offline = default;
                waits = waiting.Bounced(me, line.Text, DateTime.UtcNow);
            }

            // One that waits didn't fail, and is only taken off the list there.
            if (waits) tells.Error(line.Text, DateTime.UtcNow);
            else if (line.Channel == Channel.Error && tells.Error(line.Text, DateTime.UtcNow) is { } unheard) FailedHere(unheard);
            if (line.With != null && config.SaveHistory) OnDisk(() => history.Append(me, line));
            if (line.With == null && config.SaveChannels)
            {
                OnDisk(() => channels.Add(line));
                unsaved = true;
            }

            if (!shown) return;
            if (AutoHide.IsNews(line, config)) Hide.Hear(DateTime.UtcNow);
            if (line is { Channel: Channel.Tell, Own: true, With: { } to }) Follow(to);
            var conversation = line.With is { } with ? Book.With(with) : null;
            var reading = conversation != null ? IsReading(conversation) : config.Tabs.Any(t => t.Includes(line) && IsReading(Book.Tab(t)));
            if (Alerts.For(line, config, new AlertContext(reading && !GameInBackground(), Plugin.Condition[ConditionFlag.InCombat])) is { } alert) Notify(alert);
            if (line is not { Channel: Channel.Tell, Own: false, With: { } writer }) return;
            if (config.PopOutTells) PopOutFrom(writer);
            else if (config.OpenOnDirectMessage && !main.IsOpen) BringPerson(writer);
        }
        catch (Exception e)
        {
            Plugin.Log.Error(e, "Could not read a chat message");
        }
    }

    /// <summary>"Message to ... could not be sent." The game's number for it is the same in every language.</summary>
    private const uint NotThere = 50;
    private DateTime lastTell;

    private void OnLogMessage(Dalamud.Game.Chat.ILogMessage message)
    {
        if (message.LogMessageId == NotThere) offline = DateTime.UtcNow;
        if (DateTime.UtcNow - lastTell < TimeSpan.FromSeconds(3)) Plugin.Log.Information($"After a direct message the game says number {message.LogMessageId}");
    }

    /// <summary>
    /// Keeps the secret up to date that <see cref="WaitingTells"/> needs with someone. True when the line was only about that, and
    /// is not to be shown.
    /// </summary>
    private bool Agreed(PlayerId me, PlayerId with, ChatLine line)
    {
        var now = DateTime.UtcNow;
        if (TellLink.Read(line.Text) is { } secret)
        {
            waiting.Learn(me, with, secret, line.Own);
            mail.Agreed(me, with, now);
            return true;
        }

        if (line.Own) waiting.Shown(me, with, now);
        else
        {
            waiting.Answered(me, with, now);
            // Only someone whose own message shows that they have ModernChat: anyone else would see the line.
            if (line.Marked == true && waiting.Offer(me, with, now) is { } offer) sender.Send([offer]);
        }

        return false;
    }

    /// <summary>A direct message that went through the server, as if the game had shown it.</summary>
    private static ChatLine Tell(PlayerId from, PlayerId with, string text, DateTimeOffset at, bool own, WaitingTell? tell = null)
    {
        var runs = Links.Find(text).ToList();
        Mark.Take(runs);
        return new() { Time = at.ToLocalTime(), Channel = Channel.Tell, Player = from, With = with, Own = own, Runs = runs, Marked = true, Waiting = tell };
    }

    private readonly Dictionary<WaitingTell, ChatLine> waitingLines = [];

    void ITellEars.Heard(PlayerId from, string text, DateTimeOffset at)
    {
        if (Me is not { } me) return;
        var line = Tell(from, from, text, at, false);
        // The game may have brought it too, just before this person left.
        OnDisk(() =>
        {
            List<ChatLine> saved = [];
            try
            {
                saved = history.Load(me, from, 50);
            }
            finally
            {
                Plugin.Framework.RunOnFrameworkThread(() =>
                {
                    if (Me != me) return;
                    if (WaitingTell.Find(saved.Concat(Book.With(from).Lines), line.Text, at, false) == null) Heard(me, from, line);
                    else Plugin.Log.Information("A direct message from the server was here already");
                });
            }
        });
    }

    private void Heard(PlayerId me, PlayerId from, ChatLine line)
    {
        var shown = Book.Add(line);
        if (config.SaveHistory) OnDisk(() => history.Append(me, line));
        if (!shown) return;
        Hide.Hear(DateTime.UtcNow);
        if (Alerts.For(line, config, new AlertContext(IsReading(Book.With(from)) && !GameInBackground(), Plugin.Condition[ConditionFlag.InCombat])) is { } alert) Notify(alert);
        if (config.PopOutTells) PopOutFrom(from);
        else if (config.OpenOnDirectMessage && !main.IsOpen) BringPerson(from);
    }

    void ITellEars.Waits(WaitingTell tell, PlayerId to)
    {
        if (Me is not { } me) return;
        var line = waitingLines[tell] = Tell(me, to, tell.Text, tell.At, true, tell);
        // Shown as sent by the game: from now on it is the one that waits. It is saved again once they have it.
        if (WaitingTell.Find(Book.With(to).Lines, line.Text, tell.At, true) is { } sent)
        {
            Book.Remove(sent);
            if (config.SaveHistory) OnDisk(() => history.Remove(me, sent));
        }

        Book.Add(line);
        // One from before was shown when it was written.
        if (DateTimeOffset.UtcNow - tell.At < TimeSpan.FromSeconds(5)) Follow(to);
    }

    /// <summary>Saved only now, because it could still be taken back.</summary>
    void ITellEars.Arrived(WaitingTell tell, PlayerId to)
    {
        if (waitingLines.Remove(tell, out var line) && Me is { } me && config.SaveHistory) OnDisk(() => history.Append(me, line));
    }

    void ITellEars.Gone(WaitingTell tell, PlayerId to, string? reason)
    {
        if (waitingLines.Remove(tell, out var line)) Book.Remove(line);
        if (reason != null) Book.Note(to, $"{Names.Display(config, to)} won't get your message \"{line?.Text ?? tell.Text}\". {reason}");
    }

    bool ITellEars.Blocked(PlayerId player) => IsBlacklisted(player);

    bool? ITellEars.Offline(PlayerId player, DateTime since)
    {
        Friends.Want(DateTime.UtcNow);
        if (Friends.Updated is not { } updated || updated < since) return null;
        var friend = Friends.Friends.FirstOrDefault(f => f.Player == player);
        Plugin.Log.Information($"After a direct message the friend list says {(friend == null ? "nothing about them" : friend.Online ? "online" : "offline")}");
        return friend is { Online: false };
    }

    public void TakeBack(WaitingTell tell) => waiting.TakeBack(tell);

    private void InGroup(TabSettings group, ChatLine line, PlayerId me)
    {
        var news = Book.Add(group, line, out var shown);
        if (news && config.SaveHistory) OnDisk(() => history.Append(me, line.Group!, line));
        if (news && shown) Hide.Hear(DateTime.UtcNow);
        if (!news || !shown || line.Own) return;
        if (Alerts.For(line, config, new AlertContext(IsReading(Book.Tab(group)) && !GameInBackground(), Plugin.Condition[ConditionFlag.InCombat])) is { } alert) Notify(alert);
        if (!config.OpenOnDirectMessage || main.IsOpen) return;
        main.View.Show(group);
        BringMain();
    }

    /// <summary>The game shows an own message the way it went out. A mark that is missing there is given up for the next kind.</summary>
    private bool? markKept;

    private void CheckMark(bool kept)
    {
        if (markKept != kept || !kept) Plugin.Log.Information("The {Mark} mark in direct messages is {State}", config.Mark, kept ? "kept" : "taken out by the game");
        markKept = kept;
        if (kept || config.Mark == Enum.GetValues<MarkKind>()[^1]) return;
        config.Mark++;
        Save();
    }

    private DateTime nextParty;

    /// <summary>Party chat keeps its formatting while everyone in the party has ModernChat, so they are looked up.</summary>
    public void ReadParty()
    {
        nextParty = DateTime.UtcNow + TimeSpan.FromSeconds(0.5);
        var party = Party.Read(Me);
        config.SetParty(party);
        foreach (var player in party ?? []) LookUp(player);
    }

    public bool FontFailed => fonts.Failed;

    public void LookUp(PlayerId player)
    {
        if (LookupServer.Address.Length > 0) presence.Want(player, DateTime.UtcNow);
    }

    /// <summary>The names only show in the game's friend list window, so they are kept, for each character.</summary>
    private void KeepGroups(Dictionary<int, string> names)
    {
        if (Me is not { } me || config.FriendGroups.TryGetValue(me.Key, out var known) && known.Count == names.Count && !known.Except(names).Any()) return;
        config.FriendGroups[me.Key] = names;
        Save();
    }

    private static unsafe bool GameInBackground() => FFXIVClientStructs.FFXIV.Client.System.Framework.Framework.Instance()->WindowInactive;

    private void Notify(Alert alert)
    {
        if (alert.Sound > 0) PlaySound(alert.Sound);
        if (alert.Flash) Util.FlashWindow();
    }

    private void OnDisk(Action work) => disk = disk.ContinueWith(_ =>
    {
        try
        {
            work();
        }
        catch (Exception e)
        {
            Plugin.Log.Error(e, "Message history");
        }
    }, TaskScheduler.Default);

    private void LoadRecent(PlayerId me)
    {
        // Their direct messages are part of group chats, however long ago they were.
        var grouped = config.Tabs.Where(t => t.Group).SelectMany(t => t.Members()).ToHashSet();
        OnDisk(() => LoadRecent(me, grouped));
    }

    private void LoadRecent(PlayerId me, HashSet<PlayerId> grouped)
    {
        history.Convert(me);
        var direct = new List<ChatLine>();
        var people = history.Recent(me);
        foreach (var player in people.Take(20).Select(p => p.Player).Union(people.Select(p => p.Player).Where(grouped.Contains))) direct.AddRange(Restore(me, player));
        var saved = channels.Open(me);
        Plugin.Framework.RunOnFrameworkThread(() =>
        {
            if (Me != me) return;
            Book.Remember(people);
            Book.RestoreTabs(saved.Concat(direct));
        });
    }

    private void LoadHistory(PlayerId player)
    {
        if (Me is { } me) OnDisk(() => Restore(me, player));
    }

    private List<ChatLine> Restore(PlayerId me, PlayerId player)
    {
        var lines = history.Load(me, player);
        if (lines.Count == 0) return lines;
        // Loaded once each: lines that came in since are already in the conversation.
        Plugin.Framework.RunOnFrameworkThread(() =>
        {
            if (Me == me && restored.Add(player)) Book.Restore(player, lines);
        });
        return lines;
    }

    public void Search(ChatSearch search, Action<List<ChatLine>> done)
    {
        if (Me is not { } me)
        {
            done([]);
            return;
        }

        // Saving can be off, and then the screen has more than the files.
        var live = Book.Search(search);
        OnDisk(() =>
        {
            List<ChatLine> saved = [];
            try
            {
                saved = channels.Search(me, search);
                saved.AddRange(history.Search(me, search));
            }
            finally
            {
                var hits = ChatSearch.Join(saved, live);
                Plugin.Framework.RunOnFrameworkThread(() => done(hits));
            }
        });
    }

    public void DeleteHistory(PlayerId player)
    {
        if (Me is not { } me) return;
        OnDisk(() => history.Delete(me, player));
        Book.Forget(player);
    }

    public void DeleteChannels() => OnDisk(channels.Delete);

    public void OpenHistoryFolder()
    {
        Directory.CreateDirectory(historyFolder);
        Util.OpenLink(historyFolder);
    }

    public string HistoryFolder => historyFolder;
    public string HistoryNote { get; private set; } = "";
    public bool HistoryMoving { get; private set; }

    public void PickHistoryFolder() => folders.OpenFolderDialog("Where to save your messages", (picked, folder) =>
    {
        if (picked && folder.Length > 0) MoveHistory(folder);
    }, Directory.Exists(historyFolder) ? historyFolder : null);

    public void ResetHistoryFolder() => MoveHistory(null);

    private void MoveHistory(string? picked)
    {
        if (HistoryMoving) return;
        (HistoryMoving, HistoryNote) = (true, "");
        OnDisk(() =>
        {
            var from = historyFolder;
            var to = from;
            try
            {
                to = picked == null ? usualFolder : HistoryPlace.In(picked);
                if (HistoryPlace.Same(from, to)) moved = new(from, from, [], null);
                else if (HistoryPlace.Inside(to, from)) moved = new(from, from, [], "That folder is inside the one your messages are in now. Pick another one.");
                else if (!Directory.Exists(from) && !HistoryPlace.Same(from, usualFolder)) moved = new(from, from, [], $"Nothing was moved: {from} can't be reached now.");
                else if (!HistoryPlace.Ready(to)) moved = new(from, from, [], $"Nothing was moved: ModernChat can't write to {to}");
                else
                {
                    channels.Flush();
                    var old = HistoryPlace.Copy(from, to);
                    UseFolder(to);
                    moved = new(from, to, old, null);
                }
            }
            catch (Exception e)
            {
                Plugin.Log.Error(e, "Could not move the message history");
                moved = new(from, from, [], $"Nothing was moved, your messages are still where they were. {e.Message}");
                if (!HistoryPlace.Same(historyFolder, from)) UseFolder(from);
            }
        });
    }

    /// <summary>The new folder is remembered before the old files are deleted, so that there is always one that is whole.</summary>
    private void FinishMove()
    {
        if (moved is not { } done) return;
        (moved, HistoryMoving) = (null, false);
        if (done.Error != null)
        {
            HistoryNote = done.Error;
            return;
        }

        // Also without a move: the picked folder can't be reached now, and the usual one is chosen for good.
        config.HistoryFolder = HistoryPlace.Same(done.To, usualFolder) ? "" : done.To;
        Save();
        if (HistoryPlace.Same(done.From, done.To))
        {
            HistoryNote = "Your messages are saved here already.";
            return;
        }

        HistoryNote = "Your messages have been moved.";
        OnDisk(() =>
        {
            if (HistoryPlace.Clear(done.From, done.Old)) return;
            Plugin.Log.Warning("Some old history files could not be deleted");
            Plugin.Framework.RunOnFrameworkThread(() => HistoryNote = $"Your messages have been moved, but some old copies could not be deleted from {done.From}");
        });
    }

    private void UseFolder(string folder)
    {
        historyFolder = folder;
        history.Use(folder);
        channels.Use(folder);
    }

    /// <summary>While the picked folder can't be reached, such as on a drive that isn't plugged in, messages go to the usual one. They join the others at the next start.</summary>
    private void OpenPicked()
    {
        var picked = historyFolder;
        if (!HistoryPlace.Ready(picked))
        {
            UseFolder(usualFolder);
            Plugin.Log.Warning("The history folder can't be reached, using the usual one");
            Plugin.Framework.RunOnFrameworkThread(() => HistoryNote = $"{picked} can't be reached. New messages are saved here until ModernChat starts with it again, and are then moved there.");
            return;
        }

        HistoryPlace.Clear(usualFolder, HistoryPlace.Copy(usualFolder, picked));
    }

    public void Save() => Plugin.PluginInterface.SavePluginConfig(config);
    public void Send(string prefix, string text)
    {
        // Someone may have joined a moment ago.
        ReadParty();
        var message = ++messages;
        foreach (var line in config.Lines(prefix, text))
        {
            if (Outgoing.RollsIn(prefix, line) is { } channel)
            {
                sender.Send(line, channel);
                continue;
            }

            var body = Outgoing.Body(line);
            if (Outgoing.Recipient(line[..^body.Length]) is not { } player)
            {
                sender.Send([line]);
                continue;
            }

            var field = idReader.InFieldZone;
            sender.Send(line, () =>
            {
                tells.Sent(player.Key, message, player, DateTime.UtcNow, field);
                lastTell = DateTime.UtcNow;
                if (Me is { } me) waiting.Sent(me, player, ItemLink.Named(body, LinkedItem), DateTime.UtcNow);
            });
        }
    }

    /// <summary>Says in someone's direct messages that one didn't reach them. The game only says so among the errors.</summary>
    private void FailedHere(FailedTell failed)
    {
        if (!failed.Field)
        {
            Book.Note(failed.To, failed.Reason);
            return;
        }

        var name = Names.Display(config, failed.To);
        Book.Note(failed.To, failed.Reason.Length > 0 ? $"{name} didn't get your message. The game says: {failed.Reason}"
            : $"{name} may not have your message: the game didn't show it as sent." + (ids.Here(failed.To) == 0 ? " In this zone it only reaches people who are here too." : ""));
    }

    public void SendAll(TabSettings group, string text)
    {
        if (!group.IsShared || group.Over || Me is not { } me) return;
        if (group.As != me.Key)
        {
            Book.Note(group, $"This group chat belongs to {group.As.Split('@')[0]}. Log in with them to write here.");
            return;
        }

        var said = SharedGroups.Text(ItemLink.Named(text, LinkedItem));
        InGroup(group, new ChatLine { Channel = Channel.Tell, Player = me, Own = true, Runs = Links.Find(said).ToList(), Group = group.Code, Delivery = group.Joined.Count > 0 ? relay.Say(group, said) : null }, me);
    }

    public void Close() => main.IsOpen = false;
    public void PlaySound(int sound) => UIGlobals.PlayChatSoundEffect((uint)Math.Clamp(sound, 1, 16));

    public void PopOut(Conversation conversation) => PopOut(conversation, false);

    /// <param name="quiet">Leave the keyboard and the order of the windows as they are.</param>
    private PopoutWindow? PopOut(Conversation conversation, bool quiet)
    {
        if (popouts.FirstOrDefault(p => p.Shows(conversation)) is { } open)
        {
            open.IsOpen = true;
            if (!quiet) open.BringToFront();
            return open;
        }

        var tab = conversation.With == null ? config.Tabs.FirstOrDefault(t => t.Id == conversation.Id) : null;
        if (tab == null && conversation.With == null) return null;
        // The first place that no other one started in.
        var place = Enumerable.Range(0, popouts.Count + 1).First(n => popouts.All(p => p.Place != n));
        var window = new PopoutWindow(this, tab, conversation.With, place, quiet);
        popouts.Add(window);
        windows.AddWindow(window);
        return window;
    }

    public void OpenLink(Run link)
    {
        switch (link.Link)
        {
            case LinkKind.Url when link.Data != null:
                Util.OpenLink(link.Data);
                break;
            case LinkKind.Map when MapLink(link) is { } map:
                Plugin.GameGui.OpenMapWithMapLink(map);
                break;
            default:
                GameLinks.Open(link);
                break;
        }
    }

    public string Describe(Run link)
    {
        if (link.Link == LinkKind.Map) return MapLink(link) is { } map ? $"{map.PlaceName} {map.CoordinateString}\nClick to open the map" : "";
        return link.Link == LinkKind.Item ? link.Text : GameLinks.Describe(link);
    }

    private static uint? ItemId(Run link) => link.Link == LinkKind.Item && uint.TryParse(link.Data, out var id) ? id : null;

    public ItemInfo? Item(Run link) => ItemId(link) is { } id ? Items.Read(id) : null;
    public ItemCard? Card(Run link) => ItemId(link) is { } id ? Items.Card(id) : null;
    public ImTextureID? GameIcon(uint icon) => icon == 0 ? null : GameEmotePictures.Picture(Plugin.TextureProvider, icon);
    public string? LinkedItem => Items.Linked();

    public void UseItem(Run link, Core.ItemAction action)
    {
        if (ItemId(link) is not { } id) return;
        switch (action)
        {
            case Core.ItemAction.TryOn:
                Items.TryOn(id);
                break;
            case Core.ItemAction.Compare:
                Items.Compare(id);
                break;
            case Core.ItemAction.Craft:
                Items.Craft(id);
                break;
            case Core.ItemAction.Recipes:
                Items.FindRecipes(id);
                break;
            case Core.ItemAction.Search:
                Items.Search(id);
                break;
            case Core.ItemAction.Link:
                gameChat.Link(id);
                Insert(ItemLink.Code);
                break;
            case Core.ItemAction.CopyName when Item(link) is { } item:
                ImGui.SetClipboardText(item.Name);
                break;
        }
    }

    private static MapLinkPayload? MapLink(Run link)
    {
        var parts = link.Data?.Split(',');
        return parts?.Length == 4 && uint.TryParse(parts[0], out var territory) && uint.TryParse(parts[1], out var map) && int.TryParse(parts[2], out var x) && int.TryParse(parts[3], out var y)
            ? new MapLinkPayload(territory, map, x, y)
            : null;
    }

    // Not in PvP, where picking out one player from a list would be an advantage.
    private static IEnumerable<(PlayerId Id, IPlayerCharacter Character)> Around => Plugin.ClientState.IsPvP ? [] : Plugin.ObjectTable.OfType<IPlayerCharacter>()
        .Where(p => p.IsTargetable && p.HomeWorld.IsValid)
        .Select(p => (new PlayerId(p.Name.TextValue, p.HomeWorld.Value.Name.ExtractText()), p));

    public IEnumerable<PlayerId> Nearby => Around.Select(p => p.Id);

    public void Target(PlayerId player)
    {
        if (Around.FirstOrDefault(p => p.Id == player).Character is { } found) Plugin.TargetManager.Target = found;
    }

    public unsafe void Invite(PlayerId player)
    {
        var world = Plugin.DataManager.GetExcelSheet<World>().FirstOrDefault(w => w.Name.ExtractText() == player.World);
        var proxy = InfoProxyPartyInvite.Instance();
        if (world.RowId == 0 || proxy == null) return;

        // Someone from another world can only be invited by their id, which the game knows while they are nearby.
        var near = Plugin.ObjectTable.OfType<IPlayerCharacter>()
            .FirstOrDefault(p => p.Name.TextValue == player.Name && p.HomeWorld.RowId == world.RowId);
        var id = near == null ? 0 : IdReader.Id(near);
        if (idReader.InFieldZone)
        {
            if (id == 0) id = idReader.Find(player);
            if (id != 0) proxy->InviteToPartyInInstanceByContentId(id);
            return;
        }

        if (world.RowId == Plugin.PlayerState.HomeWorld.RowId || id == 0) proxy->InviteToParty(id, player.Name, (ushort)world.RowId);
        else proxy->InviteToPartyContentId(id, (ushort)world.RowId);
    }

    private (PlayerId Player, DateTime Until, PlayerSituation Now)? situation;

    public string? Blocked(PlayerAction action, PlayerId player) => PlayerActions.Blocked(action, Situation(player));

    /// <summary>Kept for a moment: an open menu asks several times each frame.</summary>
    private PlayerSituation Situation(PlayerId player)
    {
        if (situation is { } last && last.Player == player && DateTime.UtcNow < last.Until) return last.Now;
        var party = Party.Members();
        var now = new PlayerSituation
        {
            Known = idReader.Find(player) != 0,
            Friend = Friends.Friends.Any(f => f.Player == player),
            Grouped = party.Count > 0,
            InParty = party.Any(m => m.Player == player),
            Leader = Party.Leading(),
            Duty = Plugin.Condition.Any(ConditionFlag.BoundByDuty, ConditionFlag.BoundByDuty56, ConditionFlag.BoundByDuty95) && !idReader.InFieldZone,
            FieldZone = idReader.InFieldZone,
            Lists = named.Works,
        };
        situation = (player, DateTime.UtcNow + TimeSpan.FromSeconds(0.25), now);
        return now;
    }

    /// <summary>The game's own menu was opened on someone and knows their number.</summary>
    public void Met(PlayerId player, ulong id) => ids.Learn(player, id);

    public unsafe void Do(PlayerAction action, PlayerId player)
    {
        situation = null;
        if (player == Me || Blocked(action, player) != null) return;
        switch (action)
        {
            case PlayerAction.Plate:
                AgentCharaCard.Instance()->OpenCharaCard(idReader.Find(player));
                break;
            case PlayerAction.Invite:
                Invite(player);
                break;
            case PlayerAction.AddFriend:
                sender.Send($"/friendlist add {NamedPlayer.Placeholder}", () => named.Next(player));
                break;
            case PlayerAction.Blacklist:
                sender.Send($"/blacklist add {NamedPlayer.Placeholder}", () => named.Next(player));
                break;
            case PlayerAction.Promote:
                if (Party.Members().Find(m => m.Player == player).Id is > 0 and var promote) AgentPartyMember.Instance()->Promote(player.Name, 0, promote);
                break;
            case PlayerAction.Kick:
                if (Party.Members().Find(m => m.Player == player).Id is > 0 and var kick) AgentPartyMember.Instance()->Kick(player.Name, 0, kick);
                break;
        }
    }
}
