using System.Numerics;
using System.Reflection;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.Text.SeStringHandling.Payloads;
using Dalamud.Interface.ImGuiNotification;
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
public sealed class PluginHost : IChatHost, IDisposable
{
    private readonly Configuration config;
    private readonly Fonts fonts = new(Plugin.PluginInterface.UiBuilder, GameFile, (e, text) => Plugin.Log.Warning(e, text));
    private readonly Fonts rpFonts = new(Plugin.PluginInterface.UiBuilder, GameFile, (e, text) => Plugin.Log.Warning(e, text));
    private Fonts drawing;
    private readonly TellWatch tells = new();
    private int groupMessages;
    private readonly ChatSender sender = new(Plugin.Log);
    private readonly WindowSystem windows = new("ModernChat");
    private readonly MainWindow main;
    private readonly SettingsWindow settings;
    private readonly RpWindow rp;
    private readonly GameChat gameChat;
    private readonly LookupServer server = new();
    private readonly Presence presence;
    private readonly SharedGroups shared;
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
    private readonly string historyFolder;

    // History is read and written in order, one job after another, away from the game's thread.
    private Task disk = Task.CompletedTask;

    public PluginHost()
    {
        config = Plugin.PluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        config.EnsureDefaults();
        historyFolder = Path.Combine(Plugin.PluginInterface.GetPluginConfigDirectory(), "history");
        history = new History(historyFolder);
        channels = new ChannelLog(historyFolder);
        Book = new ChatBook(config) { IsReading = IsReading };
        Book.Started += LoadHistory;
        shared = new SharedGroups(config);
        presence = new Presence(config, server.Post, Save);
        Speller = new Speller(config, () => Book.Names(Friends, Me));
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
        });
        config.SetFont(Plugin.PluginInterface.UiBuilder.FontDefaultSizePt);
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
        gameChat = new GameChat(start => Type(start), () => Type(slash: false), Reply, player =>
        {
            ShowPerson(player);
            return true;
        });
        Plugin.ChatGui.ChatMessageUnhandled += OnMessage;
        Plugin.Framework.Update += OnUpdate;
        Plugin.PluginInterface.UiBuilder.Draw += Draw;
        Plugin.PluginInterface.UiBuilder.OpenMainUi += OpenMain;
        Plugin.PluginInterface.UiBuilder.OpenConfigUi += OpenSettings;
    }

    public ChatSettings Settings => config;
    public ChatBook Book { get; }
    public PlayerId? Me { get; private set; }
    public FriendList Friends { get; } = new();
    public bool? MarkKept { get; private set; }
    public Speller Speller { get; }

    public ImTextureID? EmojiSheet =>
        Plugin.TextureProvider.GetFromManifestResource(Assembly.GetExecutingAssembly(), "ModernChat.emoji.png").GetWrapOrDefault()?.Handle;

    public void Dispose()
    {
        Plugin.ChatGui.ChatMessageUnhandled -= OnMessage;
        Plugin.Framework.Update -= OnUpdate;
        Plugin.PluginInterface.UiBuilder.Draw -= Draw;
        Plugin.PluginInterface.UiBuilder.OpenMainUi -= OpenMain;
        Plugin.PluginInterface.UiBuilder.OpenConfigUi -= OpenSettings;
        gameChat.Dispose();
        friends.Dispose();
        server.Dispose();
        windows.RemoveAllWindows();
        fonts.Dispose();
        rpFonts.Dispose();
        Save();
        OnDisk(channels.Flush);
        disk.Wait(TimeSpan.FromSeconds(2));
    }

    public void Toggle() => main.Toggle();

    public void OpenMain()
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

    /// <summary>The chat key was pressed: it goes to the window last typed or clicked in, so that nothing lands in someone's DM by surprise.</summary>
    private void Type(string start = "", bool slash = true)
    {
        if (rp.Visible && (!main.Visible || rp.Used > main.Used)) rp.View.Composer.OpenFromKey(start, slash);
        else main.View.Type(start, slash);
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

    public void StartGroup(IReadOnlyList<PlayerId> people)
    {
        var group = config.NewGroup(people);
        foreach (var player in people) LoadHistory(player);
        KeepRp();
        SetRpMode(group, true);
        var ready = people.Where(config.HasModernChat).Select(p => Names.Display(config, p)).ToList();
        if (ready.Count > 0) Book.Note(group, $"{string.Join(" and ", ready)} {(ready.Count == 1 ? "has" : "have")} ModernChat. Click the people button at the top to share this group chat: then everyone who joins sees every message.");
    }

    public void ChangeGroup(TabSettings group, PlayerId player, bool add)
    {
        if (Me is not { } me) return;
        var owned = group.IsShared && group.Owner == me.Key && group.As == me.Key;
        if (add)
        {
            if (group.Has(player)) return;
            if (owned && !shared.HasRoom(group, player))
            {
                Book.Note(group, $"This group chat is full: {Names.Display(config, player)} was not added.");
                return;
            }

            config.AddTo(group, player);
            LoadHistory(player);
            KeepRp();
            if (owned) Say(group, [.. shared.Roster(group, me), .. config.HasModernChat(player) ? shared.Invite(group, me, [player]) : []]);
        }
        else if (owned) Say(group, shared.Remove(group, me, player));
        else group.People.Remove(player.Key);

        Book.ResetTab(group);
        Save();
    }

    /// <summary>Asks everyone in a group chat who has ModernChat to join it. Clicking again asks those who didn't answer again.</summary>
    public void ShareGroup(TabSettings group)
    {
        if (Me is not { } me) return;
        var asked = group.Members().Where(p => config.HasModernChat(p) && !group.Joined.Contains(p.Key)).ToList();
        Say(group, shared.Invite(group, me, asked));
        Book.ResetTab(group);
        if (asked.Count > 0) Book.Note(group, $"Invited {string.Join(", ", asked.Select(p => Names.Display(config, p)))}. Until they join, they get your messages as ordinary direct messages.");
        Save();
    }

    public void LeaveGroup(TabSettings group)
    {
        if (Me is not { } me || !group.IsShared || group.As != me.Key) return;
        Say(group, shared.Leave(group));
        Book.ResetTab(group);
        Save();
    }

    public void GroupRenamed(TabSettings group)
    {
        if (Me is { } me && group.IsShared && group.As == me.Key && GroupLink.Clean(group.Name) != group.SharedName) Say(group, shared.Roster(group, me));
        Save();
    }

    private void Say(TabSettings group, IReadOnlyList<GroupLine> lines)
    {
        foreach (var (to, line, told) in lines)
        {
            var message = ++groupMessages;
            sender.Send(line, () => tells.Sent(group.Id, message, to, DateTime.UtcNow, told));
        }
    }

    /// <summary>One ModernChat told another about a shared group chat.</summary>
    private void Heard(PlayerId from, string code, GroupWord word, PlayerId me)
    {
        if (shared.Hear(from, code, word, me) is not { } news) return;
        if (news.Invited is { } invite)
        {
            if (config.Person(from)?.Alert == AlertRule.Never || asks.Any(a => a.Player == from)) return;
            var ask = new AskWindow(this, from, invite);
            asks.Add(ask);
            windows.AddWindow(ask);
            if (config.AlertSound) PlaySound(config.Sound);
            return;
        }

        if (news.Group is not { } group) return;
        Say(group, news.Send ?? []);
        foreach (var player in group.Members()) LoadHistory(player);
        KeepRp();
        Book.ResetTab(group);
        foreach (var note in news.Notes ?? []) Book.Note(group, note);
        Save();
    }

    public void Join(GroupInvite invite)
    {
        if (Me is not { } me) return;
        var (group, send) = shared.Accept(invite, me);
        Say(group, send);
        foreach (var player in group.Members()) LoadHistory(player);
        KeepRp();
        Book.ResetTab(group);
        SetRpMode(group, true);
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
        if (rp.IsOpen && rp.View.Has(player))
        {
            OpenRp(player, null);
            return;
        }

        main.View.Show(player);
        OpenMain();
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

        windows.Draw();
        if (config.BehindGame) Behind.Cut(windows.Windows.OfType<ChatWindow>().Where(w => w.IsOpen && w is not AskWindow).Select(w => w.Id).ToHashSet(), GameWindows.Read(ImGui.GetMainViewport().Pos));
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
            tells.Clear();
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
            }

            rp.View.Clear();
            rp.IsOpen = false;
            if (now != null)
                foreach (var key in config.People.Where(p => p.Value.RpMode).Select(p => p.Key).ToList())
                    if (PlayerId.Parse(key) is { } partner) OpenRp(partner, null, false);
            if (now != null)
                foreach (var group in config.Tabs.Where(t => t is { Group: true, RpMode: true })) OpenRp(null, group, false);
        }

        if (Me != null)
        {
            // Nothing is sent from a loading screen; it goes out right after.
            if (!Loading) sender.Update();
            foreach (var lost in tells.Check(DateTime.UtcNow)) Failed(lost);
            friends.Update();
        }

        if (LookupServer.Address.Length > 0)
        {
            if (Me != null && config is { FindOthers: true, ToldAboutServer: false }) TellAboutServer();
            presence.Update(Me, DateTime.UtcNow);
        }

        if (unsaved && DateTime.UtcNow > nextSave)
        {
            // Every few seconds and not for each line: the battle log can bring dozens at once.
            (unsaved, nextSave) = (false, DateTime.UtcNow + TimeSpan.FromSeconds(10));
            OnDisk(channels.Flush);
        }

        StayUp();
        // While logging in there is no character yet, but the game's window is already there.
        gameChat.Update(config.ReplaceGameChat && Plugin.ClientState.IsLoggedIn && (Me == null || main.IsOpen), config.ReplaceGameChat && main.IsOpen && Me != null, ImGui.GetIO().WantTextInput);
    }

    private static bool Loading => Plugin.Condition.Any(ConditionFlag.BetweenAreas, ConditionFlag.BetweenAreas51);

    /// <summary>
    /// Dalamud hides plugins in cutscenes, in group pose and whenever the game's screen elements are off. Loading screens can
    /// count as the first and the last. Only when the person turned the elements off do they stay off here too.
    /// </summary>
    private void StayUp()
    {
        var now = DateTime.UtcNow;
        var cutscene = Plugin.Condition.Any(ConditionFlag.OccupiedInCutSceneEvent, ConditionFlag.WatchingCutscene, ConditionFlag.WatchingCutscene78);
        if (Loading || cutscene && config.ShowInCutscenes) lastBusy = now;
        if (!Plugin.GameGui.GameUiHidden) hudShown = now;
        // The game turns them off a moment before a loading screen starts, and on again a moment after.
        var busy = now - lastBusy < TimeSpan.FromSeconds(1);
        if (!busy) hudOff = now - hudShown > TimeSpan.FromSeconds(1);
        var ui = Plugin.PluginInterface.UiBuilder;
        ui.DisableCutsceneUiHide = config.ShowInCutscenes || Loading;
        ui.DisableGposeUiHide = config.ShowInCutscenes;
        ui.DisableUserUiHide = busy && !hudOff;
    }

    /// <summary>Goes to the tab of someone just written to, from wherever it was. Long messages come in parts, which go there once.</summary>
    private void Follow(PlayerId player)
    {
        var again = followed is { } last && last.Player == player && DateTime.UtcNow - last.At < TimeSpan.FromSeconds(4);
        followed = (player, DateTime.UtcNow);
        if (rp.Visible && (rp.View.Has(player) || rp.View.ShowsTells(player)))
        {
            if (!again) rp.View.Follow(player);
            return;
        }

        if (!again && !(main.Visible && main.View.ShowsGroupWith(player)) && !popouts.Any(p => p.IsReading(Book.With(player)))) main.View.Show(player, config.KeepTyping && main.View.Typing);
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
            // A copy for a group chat doesn't open that person's tab.
            var from = line is { Channel: Channel.Tell, Own: true, With: { } got } ? tells.Shown(got) : null;
            var copy = from != null;
            if (shared.Sort(ref line, from) is { } word)
            {
                if (line is { Own: false, With: { } partner, Group: { } code }) Heard(partner, code, word, me);
                return;
            }

            if (line.Group is { } own && config.Shared(own) is { } group)
            {
                InGroup(group, line, me);
                return;
            }

            var shown = Book.Add(line);
            if (line.Channel == Channel.Error && tells.Error(line.Text, DateTime.UtcNow) is { } failed) Failed(failed);
            if (line.With != null && config.SaveHistory) OnDisk(() => history.Append(me, line));
            if (line.With == null && config.SaveChannels)
            {
                OnDisk(() => channels.Add(line));
                unsaved = true;
            }

            if (!shown) return;
            if (!copy && line is { Channel: Channel.Tell, Own: true, With: { } to }) Follow(to);
            var conversation = line.With is { } with ? Book.With(with) : null;
            var reading = conversation != null ? IsReading(conversation) : config.Tabs.Any(t => t.Includes(line) && IsReading(Book.Tab(t)));
            if (line is { Channel: Channel.Tell, Own: false, With: { } other } && Handshake.Read(line.Text) is var step and not HandshakeStep.None)
            {
                if (step == HandshakeStep.Ask) Asked(other);
                else if (learned) Enabled(other);
                return;
            }

            if (Alerts.For(line, config, new AlertContext(reading && !GameInBackground(), Plugin.Condition[ConditionFlag.InCombat])) is { } alert) Notify(line, alert);
            if (line is { Channel: Channel.Tell, Own: false } && config.OpenOnDirectMessage && !main.IsOpen && line.With is { } writer) ShowPerson(writer);
        }
        catch (Exception e)
        {
            Plugin.Log.Error(e, "Could not read a chat message");
        }
    }

    private void InGroup(TabSettings group, ChatLine line, PlayerId me)
    {
        var news = Book.Add(group, line, out var shown);
        if (news && config.SaveHistory) OnDisk(() => history.Append(me, line.Group!, line));
        if (!news || !shown || line.Own) return;
        if (Alerts.For(line, config, new AlertContext(IsReading(Book.Tab(group)) && !GameInBackground(), Plugin.Condition[ConditionFlag.InCombat])) is { } alert) Notify(line, alert, group);
        if (!config.OpenOnDirectMessage || main.IsOpen) return;
        main.View.Show(group);
        OpenMain();
    }

    /// <summary>The game shows an own message the way it went out. A mark that is missing there is given up for the next kind.</summary>
    private void CheckMark(bool kept)
    {
        if (MarkKept != kept || !kept) Plugin.Log.Information("The {Mark} mark in direct messages is {State}", config.Mark, kept ? "kept" : "taken out by the game");
        MarkKept = kept;
        if (kept || config.Mark == Enum.GetValues<MarkKind>()[^1]) return;
        config.Mark++;
        Save();
    }

    public void Check(PlayerId player)
    {
        config.Asked.Add(player.Key);
        Save();
        sender.Send([Outgoing.Prefix(player) + Handshake.Ask]);
    }

    public bool FontFailed => fonts.Failed;
    public bool? ServerReached => presence.Reached;

    public void LookUp(PlayerId player)
    {
        if (LookupServer.Address.Length > 0) presence.Want(player, DateTime.UtcNow);
    }

    /// <summary>Said once, because until now nothing left the game.</summary>
    private void TellAboutServer()
    {
        config.ToldAboutServer = true;
        Save();
        Plugin.Notifications.AddNotification(new Notification
        {
            Title = "ModernChat finds other users by itself now",
            Content = "A small server knows which characters have it, under scrambled IDs. Messages stay in the game. You can turn it off in the settings, under Sending.",
            Type = NotificationType.Info,
            Minimized = false,
            InitialDuration = TimeSpan.FromSeconds(20),
        });
    }

    private void Asked(PlayerId player)
    {
        if (config.Person(player)?.Alert == AlertRule.Never || asks.Any(a => a.Player == player)) return;
        var ask = new AskWindow(this, player);
        asks.Add(ask);
        windows.AddWindow(ask);
        if (config.AlertSound) PlaySound(config.Sound);
    }

    /// <summary>Yes to someone's question: formatting is on from here, and they are told so.</summary>
    public void Enable(PlayerId player)
    {
        config.Confirmed.Add(player.Key);
        config.Asked.Remove(player.Key);
        if (config.Person(player)?.Format == FormatRule.Never) config.EditPerson(player, p => p.Format = FormatRule.Automatic);
        Save();
        sender.Send([Outgoing.Prefix(player) + Handshake.Enabled]);
    }

    private void Enabled(PlayerId player) => Plugin.Notifications.AddNotification(new Notification
    {
        Title = "ModernChat enabled",
        Content = $"Your DMs with {Names.Display(config, player)} now keep their formatting.",
        Type = NotificationType.Success,
        Minimized = false,
    });

    /// <summary>The names only show in the game's friend list window, so they are kept, for each character.</summary>
    private void KeepGroups(Dictionary<int, string> names)
    {
        if (Me is not { } me || config.FriendGroups.TryGetValue(me.Key, out var known) && known.Count == names.Count && !known.Except(names).Any()) return;
        config.FriendGroups[me.Key] = names;
        Save();
    }

    private static unsafe bool GameInBackground() => FFXIVClientStructs.FFXIV.Client.System.Framework.Framework.Instance()->WindowInactive;

    private void Notify(ChatLine line, Alert alert, TabSettings? group = null)
    {
        if (alert.Sound > 0) PlaySound(alert.Sound);
        if (alert.Flash) Util.FlashWindow();
        if (!alert.Popup) return;
        var name = line.Player is { } player ? Names.Display(config, player) : line.Speaker;
        var popup = Plugin.Notifications.AddNotification(new Notification
        {
            Title = group != null ? $"{name} ({group.Name})" : line.Channel == Channel.Tell ? name : $"{name} ({line.Channel.Info().Name})",
            Content = Markdown.Plain(line),
            Type = NotificationType.Info,
            Minimized = false,
        });
        popup.Click += _ =>
        {
            if (group != null)
            {
                if (rp.IsOpen && group.RpMode) OpenRp(null, group);
                else
                {
                    main.View.Show(group);
                    OpenMain();
                }
            }
            else if (line.With is { } with) ShowPerson(with);
            else
            {
                if (config.Tabs.FirstOrDefault(t => t is { Alert: true, Closed: false } && t.Includes(line)) is { } tab
                    || (tab = config.Tabs.FirstOrDefault(t => !t.Closed && t.Includes(line))) != null) main.View.Show(tab);
                OpenMain();
            }

            popup.DismissNow();
        };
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

    public void SearchHistory(string text, PlayerId? only, Action<List<HistoryHit>> done)
    {
        if (Me is not { } me)
        {
            done([]);
            return;
        }

        OnDisk(() =>
        {
            List<HistoryHit> hits = [];
            try
            {
                hits = history.Search(me, text, only);
            }
            finally
            {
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

    public void Save() => Plugin.PluginInterface.SavePluginConfig(config);
    public void Send(string prefix, string text) => sender.Send(config.Lines(prefix, text));

    public void SendAll(TabSettings group, string text)
    {
        var message = ++groupMessages;
        foreach (var (to, line) in config.Copies(group, text)) sender.Send(line, () => tells.Sent(group.Id, message, to, DateTime.UtcNow));
    }

    /// <summary>Says in a group chat who didn't get a message.</summary>
    private void Failed(FailedTell failed)
    {
        if (config.Tabs.FirstOrDefault(t => t.Id == failed.Group) is not { } group) return;
        var name = Names.Display(config, failed.To);
        var what = failed.Told ?? "your message";
        Book.Note(group, failed.Reason.Length > 0 ? $"{name} didn't get {what}. The game says: {failed.Reason}" : $"{name} may not have {what}: the game didn't show it as sent.");
    }
    public void Close() => main.IsOpen = false;
    public void PlaySound(int sound) => UIGlobals.PlayChatSoundEffect((uint)Math.Clamp(sound, 1, 16));

    public void PopOut(Conversation conversation)
    {
        if (popouts.FirstOrDefault(p => p.Shows(conversation)) is { } open)
        {
            open.BringToFront();
            return;
        }

        var tab = conversation.With == null ? config.Tabs.FirstOrDefault(t => t.Id == conversation.Id) : null;
        if (tab == null && conversation.With == null) return;
        var window = new PopoutWindow(this, tab, conversation.With);
        popouts.Add(window);
        windows.AddWindow(window);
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
            case LinkKind.Item when Item(link) is { } item:
                if (item.EquipSlotCategory.RowId != 0) AgentTryon.TryOn(0, item.RowId);
                else sender.Send([$"/isearch \"{item.Name.ExtractText()}\""]);
                break;
        }
    }

    public string Describe(Run link)
    {
        if (link.Link == LinkKind.Map) return MapLink(link) is { } map ? $"{map.PlaceName} {map.CoordinateString}\nClick to open the map" : "";
        if (Item(link) is not { } item) return "";
        var about = item.Description.ExtractText();
        return item.Name.ExtractText()
            + (item.EquipSlotCategory.RowId != 0 ? $"\nItem level {item.LevelItem.RowId}" : "")
            + (about.Length > 0 ? "\n" + about : "")
            + (item.EquipSlotCategory.RowId != 0 ? "\n\nClick to try it on" : "\n\nClick to search your bags for it");
    }

    private static Item? Item(Run link) =>
        uint.TryParse(link.Data, out var id) ? Plugin.DataManager.GetExcelSheet<Item>().GetRowOrDefault(ItemUtil.GetBaseId(id).ItemId) : null;

    private static MapLinkPayload? MapLink(Run link)
    {
        var parts = link.Data?.Split(',');
        return parts?.Length == 4 && uint.TryParse(parts[0], out var territory) && uint.TryParse(parts[1], out var map) && int.TryParse(parts[2], out var x) && int.TryParse(parts[3], out var y)
            ? new MapLinkPayload(territory, map, x, y)
            : null;
    }

    public unsafe void Invite(PlayerId player)
    {
        var world = Plugin.DataManager.GetExcelSheet<World>().FirstOrDefault(w => w.Name.ExtractText() == player.World);
        var proxy = InfoProxyPartyInvite.Instance();
        if (world.RowId == 0 || proxy == null) return;

        // Someone from another world can only be invited by their id, which the game knows while they are nearby.
        var near = Plugin.ObjectTable.OfType<Dalamud.Game.ClientState.Objects.SubKinds.IPlayerCharacter>()
            .FirstOrDefault(p => p.Name.TextValue == player.Name && p.HomeWorld.RowId == world.RowId);
        var id = near == null ? 0 : ((FFXIVClientStructs.FFXIV.Client.Game.Character.Character*)near.Address)->ContentId;
        if (world.RowId == Plugin.PlayerState.HomeWorld.RowId || id == 0) proxy->InviteToParty(id, player.Name, (ushort)world.RowId);
        else proxy->InviteToPartyContentId(id, (ushort)world.RowId);
    }
}
