using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Style;
using ModernChat.Core;
using ModernChat.Preview;
using ModernChat.Ui;

// Usage: dotnet run -- <text font.ttf> <icon font.ttf> <output folder>
// Or: dotnet run -- docked
// WIDE=1 makes room for a wide settings window; clicks in the other pictures are for the usual size.
if (args is ["docked"])
{
    Docked.Run();
    return;
}

var Width = Environment.GetEnvironmentVariable("WIDE") != null ? 1500 : 1040;
const int Height = 1040;
var output = args[2];
Directory.CreateDirectory(output);
var screen = new Screen(Width, Height, float.Parse(args.ElementAtOrDefault(5) ?? "34"), args[0], args[1], Path.Combine(AppContext.BaseDirectory, "emoji.png"),
    args.ElementAtOrDefault(3), Enum.Parse<TextFont>(args.ElementAtOrDefault(4) ?? "Inter"));
var host = new FakeHost(screen);
var view = new ChatView(host);
var settings = new SettingsPage(host, view, () => { });
var settingsOpen = false;
var settingsWidth = 880f;
var asking = false;
var news = false;
RpView? rp = null;
(ChatPane Pane, Conversation Shown, TabSettings? Tab)? popout = null;
Box[] holes = [];
Box? other = null;
var docked = false;
var inDock = false;
var neighbor = false;
WindowFrame? frame = null;
TabSettings? rpGroup = null;
var corner = new Corner();
var size = new Vector2(960, 540);
var place = new Vector2(40, 40);
host.Book.IsReading = c => rp != null ? rp.IsReading(c) : view.IsReading(c);
host.RpClosed = (player, group) => rp?.Close(player, group);
host.Settings.SignIn(Story.Me);
Story.Tell(host);

void Shot(string name, Vector2? mouse = null, Action? before = null, bool click = false, int button = 0)
{
    var io = ImGui.GetIO();
    before?.Invoke();
    for (var i = 0; i < 6; i++)
    {
        io.AddMousePosEvent(mouse?.X ?? -1, mouse?.Y ?? -1);
        if (click && i is 2 or 3) io.AddMouseButtonEvent(button, i == 2);
        screen.Frame(() =>
        {
            using var theme = Theme.Push(host.Settings);
            ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
            // A place of its own would take it out of the dock.
            if (!docked)
            {
                ImGui.SetNextWindowPos(place);
                ImGui.SetNextWindowSize(settingsOpen ? new Vector2(settingsWidth, 920) : size);
            }

            Corner.Restore();
            corner.Before();
            ImGui.Begin("ModernChat", ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoScrollWithMouse);
            corner.After(true);
            ImGui.PopStyleVar();
            if (settingsOpen) settings.Draw();
            else if (rp != null) rp.Draw();
            else if (popout is { } own) own.Pane.Draw(own.Shown, own.Tab, true);
            else view.Draw();
            Corner.Outline();
            var id = ImGuiP.GetCurrentWindow().ID;
            inDock = ImGui.IsWindowDocked();
            ImGui.End();
            if (other is { } plugin)
            {
                ImGui.SetNextWindowPos(new(plugin.Left, plugin.Top));
                ImGui.SetNextWindowSize(new(plugin.Right - plugin.Left, plugin.Bottom - plugin.Top));
                ImGui.SetNextWindowBgAlpha(1);
                ImGui.Begin("Other plugin", ImGuiWindowFlags.NoFocusOnAppearing);
                ImGui.TextUnformatted("Another plugin's window");
                ImGui.End();
            }

            if (holes.Length > 0) Behind.Cut([id], holes.Select(h => frame == null ? new Cover(h) : new Cover(h, frame.Fill(h, 1))).ToList());
            if (docked && neighbor)
            {
                // Another plugin's window in the same dock, drawn after ours was cut.
                ImGui.Begin("Neighbor");
                ImGui.TextUnformatted("Not ModernChat");
                ImGui.End();
            }

            if (news)
            {
                ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
                ImGui.SetNextWindowPos(new Vector2(Width, Height) / 2, ImGuiCond.Appearing, new Vector2(0.5f));
                ImGui.SetNextWindowBgAlpha(1);
                ImGui.Begin("News", ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.AlwaysAutoResize);
                ImGui.PopStyleVar();
                if (NewsPanel.Draw(host)) Console.WriteLine("  news closed");
                ImGui.End();
            }

            if (!asking) return;
            ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
            ImGui.SetNextWindowPos(new Vector2(300, 150));
            ImGui.Begin("Ask", ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.AlwaysAutoResize);
            ImGui.PopStyleVar();
            if (AskPanel.Draw(host, new GroupInvite(Story.Aria, new("K7QF2", "Harbor Nights", "", "")) { Others = [Story.Nell, Story.Bram] }) is { } yes) Console.WriteLine("  answered: " + yes);
            ImGui.End();
        });
    }

    // ONLY=some,shots leaves out the pictures of the others, which take most of the time.
    if (Environment.GetEnvironmentVariable("ONLY") is not { } only || only.Split(',').Any(name.StartsWith)) screen.Save(Path.Combine(output, name + ".png"));
    Console.WriteLine($"{name} {screen.Slowest:0.0} ms");
    screen.Slowest = 0;
}

// The main window is closed for a while, then a chat key opens it again: what is typed next has to land in the chat line.
void Reopen(string name, string start, bool slash)
{
    for (var i = 0; i < 5; i++) screen.Frame(() => { });
    view.Type(start, slash);
    Shot(name);
    // Past the time in which the key itself may still arrive.
    for (var i = 0; i < 20; i++) Shot(name);
    foreach (var c in "hi") ImGui.GetIO().AddInputCharacter(c);
    Shot(name);
    Console.WriteLine($"  {name}: active {view.Composer.Active}, \"{view.Composer.Text}\"");
    view.Composer.Switch("");
}

var dragged = 0;
void Drag(float x)
{
    using var theme = Theme.Push(host.Settings);
    ImGui.GetIO().AddMousePosEvent(x, 300);
    if (dragged++ == 2) ImGui.GetIO().AddMouseButtonEvent(0, true);
    ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
    ImGui.SetNextWindowPos(new Vector2(40, 40));
    ImGui.SetNextWindowSize(size);
    corner.Before();
    ImGui.Begin("ModernChat", ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoScrollWithMouse);
    corner.After(true);
    ImGui.PopStyleVar();
    view.Draw();
    ImGui.End();
}

// As in the game, where windows can be resized from every edge and both lower corners.
ImGui.GetIO().BackendFlags |= ImGuiBackendFlags.HasMouseCursors;
ImGui.GetIO().ConfigWindowsResizeFromEdges = true;
view.Show(host.Settings.Tabs[0]);
if (Environment.GetEnvironmentVariable("UNTIL") == "popouts")
{
    // A battle tab and a person in windows of their own: as they open, without the box, pinned.
    var battle = new TabSettings { Name = "Battle", Channels = [Channel.Battle], ShowUnread = false };
    host.Settings.Tabs.Add(battle);
    foreach (var said in (string[])["You use Fire IV.", "The striking dummy takes 12874 damage.", "You gain the effect of Swiftcast.", "You cast Fire IV.", "Critical! The striking dummy takes 20312 damage."])
        host.Book.Add(new ChatLine { Channel = Channel.Battle, Runs = [new(said)] });
    size = new Vector2(620, 300);
    foreach (var (name, shown, tab) in new[] { ("battle", host.Book.Tab(battle), battle), ("person", host.Book.With(Story.Nell), null) })
    {
        popout = (new ChatPane(host, _ => Console.WriteLine("  opens elsewhere")) { OnClose = () => Console.WriteLine("  closed") }, shown, tab);
        Shot($"popout-{name}");
        // From the right: close, pin, box.
        var right = place.X + size.X;
        var side = Theme.Px(20);
        Shot($"popout-{name}-nobox", new Vector2(right - side * 2.6f, place.Y + side / 2), click: true);
        Shot($"popout-{name}-pinned", new Vector2(right - side * 1.6f, place.Y + side / 2), click: true);
        Console.WriteLine($"  {name}: pinned {host.Settings.Popout(shown.Id)?.Pinned}, no box {host.Settings.Popout(shown.Id)?.NoBox}, newest in view {popout.Value.Pane.AtBottom}");
        size.X = 400;
        Shot($"popout-{name}-narrow");
        size.X = 620;
    }

    return;
}

if (Environment.GetEnvironmentVariable("UNTIL") == "rolls")
{
    // Rolls as the game writes them. PICTURES needs its fonticon_ps5.tex as fonticon.png. The places of the arrows are a guess.
    byte[] Sign(params ushort[] numbers) => [.. numbers.Concat(new ushort[8 - numbers.Length]).SelectMany(BitConverter.GetBytes)];
    GameSigns.Read([.. "gftd0100"u8, 3, 0, 0, 0, 0, 0, 0, 0, .. Sign(54, 100, 0, 12, 20), .. Sign(55, 112, 0, 12, 20), .. Sign(73, 220, 20, 20, 20)]);
    void Roll(Channel channel, PlayerId? who, string text) => host.Book.Add(new ChatLine { Channel = channel, Player = who, Runs = [new(text)] });
    Roll(Channel.Party, Story.Me, "\uE040Random! \uE03E633\uE041");
    Roll(Channel.Roll, null, "Random! You roll a \uE03E632.");
    Roll(Channel.Party, Story.Nell, "\uE040Random! (1-20) \uE03E16\uE041");
    Roll(Channel.Party, Story.Nell, "\uE040 Hello! \uE041 nice roll :smile:");
    Shot("rolls");
    host.Settings.Deathroll = true;
    Roll(Channel.Roll, null, "Random! Nell Ashdown rolls a \uE03E377 (out of 887). [Roll \uE03E]");
    Roll(Channel.Party, Story.Nell, "\uE040Random! (1-377) \uE03E1\uE041");
    Shot("deathroll");
    // Two clicks on Nell's button: only the first counts.
    if (Environment.GetEnvironmentVariable("CLICK")?.Split(',').Select(float.Parse).ToArray() is [var left, var top])
        for (var i = 0; i < 2; i++) Shot("deathroll-click", new Vector2(left, top), click: true);
    var usual = size;
    size.X = 640;
    Shot("deathroll-narrow");
    size = usual;
    settingsOpen = true;
    settings.Section = "General";
    Shot("deathroll-settings");
    return;
}

Shot("general");
Shot("reopen", new Vector2(600, 200), click: true);
Reopen("reopen-enter", "", false);
Shot("reopen", new Vector2(600, 200), click: true);
Reopen("reopen-slash", "/", true);
Shot("reopen", new Vector2(600, 200), click: true);
Shot("gear", new Vector2(62, 558), click: true);
Shot("hover", new Vector2(600, 400));
host.Settings.ShowTimestamps = false;
Shot("time-hover", new Vector2(600, 400));
host.Settings.SetParty([Story.Nell]);
Shot("react-off", new Vector2(600, 180));
host.Settings.SetListed(Story.Nell, true);
Shot("react-on", new Vector2(600, 180));
host.Settings.ShowReactions = false;
Shot("react-none", new Vector2(600, 180));
host.Settings.ShowReactions = true;
host.Settings.SetListed(Story.Nell, false);
host.Settings.SetParty(null);
Shot("time-hover-line", new Vector2(600, 190));
host.Settings.ShowTimestamps = true;
// Ready to resize: the corner line is bold.
Shot("corner", new Vector2(994, 574));
// Right click, then the first entry: closes the tab.
Shot("tab-menu", new Vector2(90, 135), click: true, button: 1);
Shot("tab-closed", new Vector2(130, 160), click: true);
Shot("recent", new Vector2(142, 558), click: true);
Shot("recent-tab", new Vector2(200, 620), click: true);
Shot("plus-tip", new Vector2(700, 300), click: true);
Shot("plus-tip", new Vector2(104, 558));
Shot("recent-tip", new Vector2(142, 558));
Shot("add", new Vector2(104, 558), click: true);
Shot("add-2", new Vector2(160, 590), click: true);
// A group chat without RP mode, from the same menu.
Shot("start-close", new Vector2(700, 300), click: true);
Shot("start-menu", new Vector2(104, 558), click: true);
Shot("start-empty", new Vector2(160, 624), click: true);
Shot("start-one", new Vector2(270, 793), click: true);
Shot("start-two", new Vector2(270, 793), click: true);
Shot("start-three", new Vector2(270, 793), click: true);
TabSettings? started = null;
host.GroupStarted = g =>
{
    started = g;
    view.Show(g);
    view.Composer.Focus();
};
Shot("start-done", new Vector2(319, 662), click: true);
foreach (var c in "hi you two") ImGui.GetIO().AddInputCharacter(c);
Shot("start-typed", new Vector2(700, 300));
Shot("start-people", new Vector2(856, 58), click: true);
view.Composer.Text = "";
Shot("start-people-closed", new Vector2(700, 1000), click: true);
Shot("rp-tip", new Vector2(937, 58));
if (started != null) host.Settings.DeleteTab(started);
host.GroupStarted = _ => { };
view.Show(host.Settings.Tabs[0]);
Shot("group-hover", new Vector2(193, 718));
Shot("friend-picked", new Vector2(270, 793), click: true);
view.Show(Story.Aria);
Shot("dm");
// The 12-hour clock: hours of one and two digits, AM and PM. What follows the time starts in one column.
host.Settings.Clock24 = false;
Shot("clock-dm");
var aria = host.Book.With(Story.Aria).Lines;
var ariaLines = aria.ToList();
aria.Clear();
foreach (var (hour, minute) in new[] { (0, 44), (1, 11), (9, 59), (10, 0), (11, 11), (16, 0), (16, 1), (20, 48) })
    aria.Add(new ChatLine { Time = new DateTimeOffset(DateTime.Today.AddHours(hour).AddMinutes(minute)), Channel = Channel.Tell, Player = hour % 2 == 0 ? Story.Aria : Story.Me, With = Story.Aria, Own = hour % 2 != 0, Runs = [new Run("in line")] });
Shot("clock-digits");
host.Settings.Clock24 = true;
Shot("clock-digits-24");
aria.Clear();
aria.AddRange(ariaLines);
Shot("has-not", new Vector2(810, 58));
Shot("has-menu", new Vector2(810, 58), click: true);
Shot("keys", new Vector2(500, 300), click: true);
host.Settings.Confirmed.Add(Story.Aria.Key);
Shot("has", new Vector2(810, 58));
host.Settings.Confirmed.Remove(Story.Aria.Key);
view.Show(host.Settings.Tabs[1]);
Shot("party");
foreach (var section in (string[])["General", "Tabs", "Look", "Sending", "Names", "Alerts", "People", "History", "About"])
{
    settingsOpen = true;
    settings.Section = section;
    Shot("settings-" + section.ToLowerInvariant());
}

// With the time for hiding when idle.
settings.Section = "General";
host.Settings.HideWhenIdle = true;
Shot("settings-general-idle");
host.Settings.HideWhenIdle = false;

// After another place for the history was picked.
settings.Section = "History";
host.PickHistoryFolder();
Shot("history-moved");
host.ResetHistoryFolder();

// What the switch for LinkPearl looks like when on, with another Aetherphone, and without one.
settings.Section = "Alerts";
foreach (var state in new[] { LinkPearlState.On, LinkPearlState.On, LinkPearlState.Off, LinkPearlState.Unknown, LinkPearlState.Missing })
{
    host.LinkPearl = state;
    Shot("linkpearl-" + state.ToString().ToLowerInvariant(), new Vector2(700, 750), () => ImGui.GetIO().AddMouseWheelEvent(0, -7));
}

// Text colors for the channels, under the tab's settings.
settings.EditTab(host.Settings.Tabs[0]);
var square = new Vector2(80, 850);
Shot("tint", new Vector2(700, 750));
Shot("tint-scrolled", new Vector2(700, 750), () => ImGui.GetIO().AddMouseWheelEvent(0, -7));
Shot("keys", new Vector2(700, 750), () => ImGui.GetIO().AddMouseWheelEvent(0, 20));
Shot("tint-tip", square);
Shot("tint-open", square, click: true);
// Green, in the bar of the picker.
Shot("tint-picked", new Vector2(557, 562), click: true);
Shot("tint-away", new Vector2(850, 120), click: true);
Console.WriteLine("  picked: " + string.Join(", ", host.Settings.ChannelColors.Select(c => $"{c.Key} {c.Value:X6}")));
Shot("tint-reset", square, click: true, button: 1);
Console.WriteLine("  after a right click: " + host.Settings.ChannelColors.Count);

// General with nothing from the game, then its Default button.
settings.EditTab(host.Settings.Tabs[0]);
host.Settings.Tabs[0].Channels.RemoveWhere(c => c.Info().Group == ChannelGroup.Game);
Shot("default-none", new Vector2(700, 750), () => ImGui.GetIO().AddMouseWheelEvent(0, -40));
Shot("default-click", new Vector2(459, 356), click: true);
Shot("default-done", new Vector2(700, 100));
Console.WriteLine("  from the game: " + string.Join(", ", host.Settings.Tabs[0].Channels.Where(c => c.Info().Group == ChannelGroup.Game)));

// The battle log's grid: too narrow for all of it, scrolled sideways, and wide enough.
var fight = host.Settings.Tabs.First(t => t.Id == "battle");
Story.Fight(host);
settingsOpen = false;
view.Show(fight);
Shot("battle-all");
settingsOpen = true;
settings.EditTab(fight);
Shot("battle-grid", new Vector2(700, 750));
Shot("battle-grid", new Vector2(700, 750), () => ImGui.GetIO().AddMouseWheelEvent(0, -40));
// The wheel stays with the page until the mouse moves.
Shot("battle-grid-moved", new Vector2(300, 200));
Shot("battle-grid-moved", new Vector2(700, 650));
Shot("battle-grid-right", new Vector2(700, 650), () => ImGui.GetIO().AddMouseWheelEvent(-40, 0));
host.Settings.LightTheme = true;
Shot("battle-grid-light", new Vector2(700, 200));
host.Settings.LightTheme = false;
host.Settings.MatchDalamud = true;
Shot("battle-grid-dalamud", new Vector2(700, 200));
host.Settings.MatchDalamud = false;
Shot("battle-grid-moved", new Vector2(300, 200));
Shot("battle-grid-moved", new Vector2(700, 650));
Shot("battle-grid-up", new Vector2(700, 650), () => ImGui.GetIO().AddMouseWheelEvent(0, 3));
Shot("battle-grid-moved", new Vector2(300, 200));
Shot("battle-grid-left", new Vector2(700, 650), () => ImGui.GetIO().AddMouseWheelEvent(0, -40));
Shot("battle-grid-left", new Vector2(700, 650), () => ImGui.GetIO().AddMouseWheelEvent(40, -40));
settingsWidth = 1420;
Shot("battle-grid-wide", new Vector2(1000, 200));
if (Width > 1040)
{
    // Off by its name at the top: other players. Then one box, then a row.
    Shot("battle-grid-column", new Vector2(1025, 400), click: true);
    Shot("battle-grid-box", new Vector2(600, 499), click: true);
    Shot("battle-grid-row", new Vector2(118, 699), click: true);
    Shot("battle-grid-away", new Vector2(1000, 200));
}

Console.WriteLine("  hidden: " + string.Join(", ", fight.BattleHidden.Select(h => $"{h.Key} {h.Value}")));
settingsWidth = 880;
settingsOpen = false;
view.Show(fight);
Shot("battle-some");
fight.BattleHidden.Clear();
host.Book.ResetTab(fight);
view.Show(host.Settings.Tabs[0]);
Shot("tint-usual");
host.Settings.ChannelColors[Channel.CrossLinkshell1] = 0x39FF14;
host.Settings.ChannelColors[Channel.Party] = 0xFF66CC;
Shot("tint-own");
host.Settings.LightTheme = true;
Shot("tint-light");
host.Settings.LightTheme = false;
host.Settings.ChannelColors.Clear();
settingsOpen = true;

// Deleting a tab, from its menu and by the button: nothing goes without Shift.
var shift = (bool held) => ImGui.GetIO().AddKeyEvent(ImGuiKey.ModShift, held);
settings.EditTab(host.Settings.Tabs[^1]);
var kept = host.Settings.Tabs.ToList();
string TabNames() => string.Join(", ", host.Settings.Tabs.Select(t => t.Name));
Shot("delete-menu", new Vector2(400, 300), click: true, button: 1);
Shot("delete-tip", new Vector2(450, 325));
Shot("delete-tip", new Vector2(450, 325), click: true);
Console.WriteLine("  without Shift: " + TabNames());
shift(true);
Shot("delete-shift", new Vector2(450, 325), click: true);
Console.WriteLine("  from the menu: " + TabNames());
shift(false);
Shot("delete-button", new Vector2(556, 608), click: true);
Console.WriteLine("  button without Shift: " + TabNames());
shift(true);
Shot("delete-gone", new Vector2(556, 608), click: true);
Console.WriteLine("  button: " + TabNames());
shift(false);
host.Settings.Tabs.Clear();
host.Settings.Tabs.AddRange(kept);
Shot("keys");

settingsOpen = false;

// The game's command key: opens the box with one slash, also when its own comes late or repeats while held.
var io = ImGui.GetIO();
view.Show(host.Settings.Tabs[0]);
Shot("keys");
io.AddKeyEvent(ImGuiKey.Slash, true);
view.Type("/");
io.AddInputCharacter('/');
Shot("slash");
io.AddInputCharacter('/');
Shot("keys");
io.AddInputCharacter('/');
Shot("slash-held");
io.AddKeyEvent(ImGuiKey.Slash, false);
for (var i = 0; i < 4; i++) Shot("keys");
io.AddInputCharacter('p');
Shot("slash-p");
void Enter()
{
    io.AddKeyEvent(ImGuiKey.Enter, true);
    Shot("enter");
    io.AddKeyEvent(ImGuiKey.Enter, false);
    Shot("enter-up");
}

Enter();
Console.WriteLine($"  tab sends to {host.Settings.Tabs[0].SendTo}, typing {io.WantTextInput}");
foreach (var c in "on my way :par") io.AddInputCharacter(c);
Shot("suggest");
io.AddInputCharacter(' ');
Enter();
Console.WriteLine($"  after sending, typing {io.WantTextInput}");
view.Type("/");
for (var i = 0; i < 4; i++) Shot("keys");
Shot("slash-only");
Enter();
Console.WriteLine($"  only a slash, typing {io.WantTextInput}");
Shot("slash-empty");
view.Type();
Shot("again");
Console.WriteLine($"  opened again, typing {io.WantTextInput}");
for (var i = 0; i < 4; i++) Shot("keys");
Enter();
Console.WriteLine($"  empty enter, typing {io.WantTextInput}");
void Keys(ImGuiKey key, bool shift = false)
{
    if (shift) io.AddKeyEvent(ImGuiKey.ModShift, true);
    io.AddKeyEvent(key, true);
    Shot("keys");
    io.AddKeyEvent(key, false);
    io.AddKeyEvent(ImGuiKey.ModShift, false);
    Shot("keys");
}

void Type(string text)
{
    foreach (var c in text) io.AddInputCharacter(c);
    Shot("keys");
}

// The list of commands.
void Clear() => view.Composer.Switch("");

void Command(string text)
{
    view.Type();
    for (var i = 0; i < 4; i++) Shot("keys");
    Clear();
    view.Type();
    for (var i = 0; i < 4; i++) Shot("keys");
    Type(text);
}

Command("/");
Shot("command-all");
Command("/li");
Shot("command-li");
Type(" ");
Shot("command-li-options");
Type("ba");
Shot("command-li-world");
Keys(ImGuiKey.Tab);
Shot("command-tab");
Enter();
Command("/gla");
Keys(ImGuiKey.DownArrow);
Shot("command-down");
Enter();
Shot("command-picked");
Clear();
Command("/tidy ");
Shot("command-help");
Command("/li ");
place = new Vector2(40, 480);
Shot("command-low");
place = new Vector2(40, 40);
size = new Vector2(960, 200);
Shot("command-high");
size = new Vector2(960, 540);
Shot("command-click", new Vector2(420, 480), click: true);
Shot("command-clicked");
Console.WriteLine($"  clicked: \"{view.Composer.Text}\", typing {io.WantTextInput}");
Command("/li ");
Shot("keys", new Vector2(420, 480));
Shot("command-wheel", new Vector2(420, 480), () => io.AddMouseWheelEvent(0, -2));
Clear();

// Auto-translate phrases: Tab opens the list.
void Say(string what)
{
    var text = view.Composer.Text.Replace(Phrases.Open, '{').Replace(Phrases.Close, '}');
    Console.WriteLine($"  {what}: \"{text}\", typing {io.WantTextInput}");
}

Command("oh good");
Keys(ImGuiKey.Tab);
Shot("phrase-good");
Keys(ImGuiKey.DownArrow);
Type(" n");
Shot("phrase-narrow");
Keys(ImGuiKey.Enter);
Say("night");
Type("welc");
Keys(ImGuiKey.Tab);
Keys(ImGuiKey.Tab);
Type("and more");
Shot("phrase-in");
Say("two");
for (var i = 0; i < 10; i++) Keys(ImGuiKey.LeftArrow);
Say("left of welcome");
Keys(ImGuiKey.LeftArrow);
Type("X");
Say("X before it");
Keys(ImGuiKey.RightArrow);
Keys(ImGuiKey.Backspace);
Say("welcome gone");
Type(" limsa");
Keys(ImGuiKey.Tab);
Keys(ImGuiKey.Escape);
Say("escape");
Keys(ImGuiKey.Tab);
Shot("phrase-click", new Vector2(420, 480), click: true);
Shot("keys");
Say("clicked");
Type("zzz");
Keys(ImGuiKey.Tab);
Shot("phrase-none");
Type("y");
Say("none");
Keys(ImGuiKey.Enter);
Say("sent");
Clear();
Command("");
Keys(ImGuiKey.Tab);
Shot("phrase-all");
Keys(ImGuiKey.Escape);
Command("Please use it wherever you are and whenever you want, it works fine in every channel and in between words, the auto");
Keys(ImGuiKey.Tab);
Keys(ImGuiKey.Enter);
Shot("phrase-wrapped");
Say("wrapped");
Keys(ImGuiKey.LeftArrow);
Keys(ImGuiKey.Backspace);
Say("wrapped gone");
Clear();
if (Environment.GetEnvironmentVariable("UNTIL") == "phrase") return;
Shot("channels", new Vector2(330, 556), click: true);
Shot("channels-shells", new Vector2(420, 917));
Shot("channels-world", new Vector2(420, 959));
Shot("keys", new Vector2(700, 100), click: true);
place = new Vector2(40, 480);
Shot("channels-low", new Vector2(330, 996), click: true);
Shot("channels-low-world", new Vector2(420, 959));
Shot("channels-low-world", new Vector2(600, 975));
Shot("channels-picked", new Vector2(880, 925), click: true);
Console.WriteLine($"  channel: {host.Settings.Tabs[0].SendTo}");
Shot("channels-low-again", new Vector2(330, 996), click: true);
host.Settings.Tabs[0].SendTo = Channel.Party;
Shot("keys", new Vector2(700, 540), click: true);
place = new Vector2(40, 40);
view.Type();
Shot("keys");
Type("**Raid** tonight");
Keys(ImGuiKey.Enter, true);
Keys(ImGuiKey.Enter, true);
Type("bring *food* :hea");
Shot("lines");
Keys(ImGuiKey.Tab);
Enter();
view.Type();
Shot("keys");
Keys(ImGuiKey.UpArrow);
Shot("older");
Keys(ImGuiKey.DownArrow);
Type(string.Join(' ', Enumerable.Repeat("word", 150)));
Shot("long");
Enter();
Story.Formatted(host);
view.Show(host.Settings.Tabs[1]);
// Going to someone's tab while writing: each tab keeps its own draft, and the box shows the right one.
view.Type();
Shot("keys");
Type("draft ~ in the ~tab~");
Shot("swap-start");
view.Show(Story.Sol);
Shot("keys");
Type("for Sol");
Shot("swap");
view.Show(host.Settings.Tabs[1]);
Shot("swap-back");
view.Show(Story.Nell, false);
Shot("swap-quiet");
view.Show(host.Settings.Tabs[1]);
Shot("keys");
view.Type("/");
io.AddInputCharacter('/');
Shot("swap-end");
Keys(ImGuiKey.Enter);

Shot("markdown");
view.Show(host.Settings.Tabs[0]);
Shot("emote");
news = true;
Shot("news");
Shot("news-link", new Vector2(316, 951), click: true);
Shot("news-close", new Vector2(724, 951), click: true);
host.Settings.LightTheme = true;
Shot("news-light");
host.Settings.LightTheme = false;
news = false;
asking = true;
Shot("ask-group");
asking = false;
Shot("tab-check", new Vector2(90, 222), click: true, button: 1);
Shot("tab-check-2", new Vector2(700, 900), click: true);
view.Show(Story.Aria);
Shot("name-check", new Vector2(330, 58), click: true, button: 1);
Shot("name-check-2", new Vector2(700, 900), click: true);
view.OpenCard(Story.Aria);
Shot("card");
Shot("closed", new Vector2(100, 500), click: true);
Shot("picker", new Vector2(286, 552), click: true);
Shot("picked", new Vector2(400, 340), click: true);
view.OpenSearch(null);
Shot("search");
Shot("keys");
Type("the");
Keys(ImGuiKey.Enter);
Shot("search-all", new Vector2(600, 600));
Shot("search-tip", new Vector2(421, 151));
Shot("search-party", new Vector2(421, 151), click: true);
Shot("search-party", new Vector2(600, 600));
Shot("search-two", new Vector2(668, 151), click: true);
Shot("search-two", new Vector2(600, 600));
host.Settings.LightTheme = true;
Shot("search-light");
host.Settings.LightTheme = false;
size = new Vector2(480, 400);
Shot("search-narrow");
size = new Vector2(960, 540);
host.Settings.TabsWidth = 60;
Shot("search-wide");
host.Settings.TabsWidth = 124;
Shot("search-open", new Vector2(600, 220), click: true);
Shot("search-open", new Vector2(700, 900));
host.Settings.SetFont();
host.Book.Add(new ChatLine { Channel = Channel.System, Runs = [new("[Harbor]", Color: 0xF29BC4), new(" "), new("Welcome back. Your house is unlocked.", Color: 0x9FD9BE), new(" "), new("Dark on dark.", Color: 0x202060)] });
view.Show(host.Settings.Tabs[0]);
Shot("colors");
holes = [new(500, 20, 1010, 260), new(20, 480, 200, 600)];
Shot("behind", new Vector2(100, 58));
Console.WriteLine("  mouse on the chat: " + ImGui.GetIO().WantCaptureMouse);
Shot("behind", new Vector2(600, 150));
Console.WriteLine("  mouse on a hole: " + ImGui.GetIO().WantCaptureMouse);
Shot("behind", new Vector2(100, 540));
Console.WriteLine("  mouse on the other hole: " + ImGui.GetIO().WantCaptureMouse);
// The same windows with an empty edge and round corners, as the game draws them. FRAME is its picture WindowA_BgSelected_Corner_hr1.
if (Environment.GetEnvironmentVariable("FRAME") is { } art)
{
    var (w, h, rgba) = Png.Read(art);
    var picture = new WindowFrame.Picture([.. Enumerable.Range(0, w * h).Select(i => rgba[i * 4 + 3])], w, h, 2);
    frame = WindowFrame.Cut(new(picture, 0, 0, 32, 96), 15, 64, 15, 31);
    Shot("behind-fitted");
    frame = null;
}

holes = [];
foreach (var x in (float[])[287, 287, 287, 400, 460, 460])
    screen.Frame(() => Drag(x));
Shot("splitter", new Vector2(462, 300));
ImGui.GetIO().AddMouseButtonEvent(0, false);
Console.WriteLine("  tabs width: " + host.Settings.TabsWidth);
host.Settings.TabsWidth = 124;
view.OpenSearch(null);
var bigger = size;
size = new Vector2(960, 700);
host.SetRpMode(Story.Aria, true);
Story.Scene(host);
rp = new RpView(host, _ => { });
rp.Open(Story.Aria, null, true);
rp.Composer.OpenFromKey();
Shot("keys");
Shot("keys");
Type("*She leans on the railing and looks out over the harbor.* Do you ever wonder where all of these ships are going? ~ I used to count them, when I was small.");
Shot("rp-wrap");
Keys(ImGuiKey.Backspace);
Shot("rp-wrap-2");
Keys(ImGuiKey.Enter);
Shot("rp-sent");
Shot("rp-options", new Vector2(840, 58));
Shot("rp-no-tell", new Vector2(552, 58), click: true);
Shot("rp-no-tell", new Vector2(500, 400));
Shot("rp-size", new Vector2(790, 58), click: true);
Shot("rp-size", new Vector2(790, 360));
Shot("rp-size-picked", new Vector2(790, 360), click: true);
Shot("rp-size-picked", new Vector2(100, 300));
Console.WriteLine("  RP size: " + host.Settings.RpFontSize);
host.Settings.EditPerson(Story.Aria, p => p.RpHidden = RpLines.None);
Shot("rp-add", new Vector2(850, 58), click: true);
Shot("rp-add", new Vector2(870, 253));
Shot("rp-add-pick", new Vector2(870, 253), click: true);
rpGroup = host.Settings.Tabs.LastOrDefault(t => t.Group) ?? host.Settings.NewGroup([Story.Aria, Story.Bram]);
rp.Open(null, rpGroup, true);
Shot("rp-tabs");
rp.Open(Story.Bram, null, false);
Story.Say(host, Story.Aria, "Are you still there?");
Shot("rp-tabs-unread", new Vector2(100, 58));
Shot("rp-tabs-aria", new Vector2(100, 58), click: true);
Shot("rp-tabs-menu", new Vector2(100, 134), click: true, button: 1);
Shot("rp-tabs-close", new Vector2(130, 155), click: true);
rp.Close(Story.Aria, null);
rp.Close(Story.Bram, null);
Shot("group");
Shot("group-people", new Vector2(850, 58), click: true);
Shot("group-people", new Vector2(700, 330));
Shot("group-close", new Vector2(100, 300), click: true);
var plainGroup = System.Text.Json.JsonSerializer.Serialize(rpGroup);
foreach (var who in (PlayerId[])[Story.Aria, Story.Bram]) host.Settings.SetListed(who, true);
Shot("share-bar", new Vector2(700, 85));
Shot("share-menu", new Vector2(850, 58), click: true);
Shot("share-menu", new Vector2(700, 600));
host.ShareGroup(rpGroup);
rpGroup.Joined.Add(Story.Aria.Key);
host.Book.ResetTab(rpGroup);
Shot("share-shared", new Vector2(700, 600));
Shot("group-close", new Vector2(100, 300), click: true);
host.Settings.SignIn(Story.Me);
foreach (var (who, text) in ((PlayerId, string)[])[(Story.Aria, "made it, where is **everyone**?"), (Story.Me, "On the pier :wave:")])
    host.Book.Add(rpGroup, new ChatLine { Channel = Channel.Tell, Player = who, With = who == Story.Me ? null : who, Own = who == Story.Me, Group = rpGroup.Code, Runs = [new(text)], Delivery = who == Story.Me ? new() : null }, out _);
// One of each: everyone has it, one is away, and not sent yet.
foreach (var (missing, sent, text) in ((PlayerId[], bool, string)[])[([], true, "All here"), ([Story.Aria], true, "See you there"), ([Story.Aria], false, "Last one")])
{
    var delivery = new Delivery();
    typeof(Delivery).GetProperty("Sent")!.SetValue(delivery, sent);
    typeof(Delivery).GetProperty("Missing")!.SetValue(delivery, missing.ToHashSet());
    host.Book.Add(rpGroup, new ChatLine { Channel = Channel.Tell, Player = Story.Me, Own = true, Group = rpGroup.Code, Runs = [new(text)], Delivery = delivery }, out _);
}

host.Book.Add(new ChatLine { Channel = Channel.Tell, Player = Story.Bram, With = Story.Bram, Runs = [new("I can come later")] });
Shot("share-chat", new Vector2(100, 300));
host.Settings.AddTo(rpGroup, Story.Nell);
rpGroup.Joined.Add(Story.Bram.Key);
rpGroup.ToAsk[Story.Nell.Key] = "x";
host.Book.ResetTab(rpGroup);
Shot("share-online");
foreach (var who in (PlayerId[])[Story.Aria, Story.Bram])
{
    rpGroup.Doors.TryAdd(who.Key, "x");
    host.Settings.TellKeys.Add(new() { As = Story.Me.Key, With = who.Key, Secret = "x", Sure = true });
}

Shot("share-online-menu", new Vector2(850, 58), click: true);
Shot("share-online-menu", new Vector2(700, 600));
Shot("group-close", new Vector2(100, 300), click: true);
rpGroup.Joined.Remove(Story.Bram.Key);
host.Settings.EditPerson(Story.Nell, _ => { });
rpGroup.People.Remove(Story.Nell.Key);
rpGroup.Owner = Story.Aria.Key;
Shot("share-member", new Vector2(850, 58), click: true);
Shot("share-member", new Vector2(700, 600));
Shot("group-close", new Vector2(100, 300), click: true);
rp = null;
view.Show(host.Settings.Tabs[0]);
Shot("share-general");
rpGroup.Owner = Story.Me.Key;
rpGroup.Joined.Add(Story.Bram.Key);
view.Show(rpGroup);
Shot("end-menu", new Vector2(90, 212), click: true, button: 1);
Shot("end-menu", new Vector2(180, 455));
Shot("end-menu", new Vector2(560, 455));
Shot("end-leave", new Vector2(560, 455));
Shot("end-delete", new Vector2(560, 490));
Shot("end-delete", new Vector2(560, 490));
rpGroup.Over = true;
Shot("end-over", new Vector2(700, 1000), click: true);
Shot("end-over", new Vector2(700, 300));
Shot("end-over-menu", new Vector2(90, 212), click: true, button: 1);
rpGroup.Over = false;
Shot("group-close", new Vector2(700, 1000), click: true);
rp = new RpView(host, _ => { });
rp.Open(null, rpGroup, true);
var again = System.Text.Json.JsonSerializer.Deserialize<TabSettings>(plainGroup)!;
(rpGroup.Code, rpGroup.As, rpGroup.Owner, rpGroup.SendTo) = ("", "", "", again.SendTo);
rpGroup.Joined.Clear();
host.Book.ResetTab(rpGroup);
Shot("group-people", new Vector2(850, 58), click: true);
Shot("group-add", new Vector2(700, 330), click: true);
Shot("group-close", new Vector2(100, 300), click: true);
rpGroup.SendTo = Channel.Say;
Shot("group-chip", new Vector2(70, 607), click: true);
Shot("group-chip", new Vector2(500, 300));
Shot("group-close", new Vector2(100, 300), click: true);
Shot("group-pick-tell", new Vector2(70, 607), click: true);
Shot("group-pick-menu", new Vector2(120, 690));
Shot("group-pick-tell", new Vector2(120, 680), click: true);
Console.WriteLine("  picked: " + rpGroup.SendTo);
rpGroup.SendTo = Channel.Tell;
Shot("group-tell-empty");
Shot("group-rename", new Vector2(320, 58), click: true);
io.AddKeyEvent(ImGuiKey.ModCtrl, false);
Type("Harbor Nights");
Shot("group-rename");
Keys(ImGuiKey.Enter);
Shot("group-renamed");
rp.Composer.OpenFromKey();
Shot("keys");
Shot("keys");
Type("Meet at the *lighthouse* after sunset :wave:");
Shot("group-tell");
Keys(ImGuiKey.Enter);
Shot("group-told");
rp.Composer.OpenFromKey();
Shot("keys");
Shot("keys");
Type("/em waves at **everyone** *slowly*");
Shot("rp-italics");
Keys(ImGuiKey.Enter);
Shot("rp-italics-sent");
rp = null;
view.Show(rpGroup);
Shot("group-main");
Speller.Prepare();
view.Composer.OpenFromKey();
Shot("keys");
Shot("keys");
Type("I definately recieved it from Nell Ashdown, teh aetheryte is alot closer than you'd think. lol see you tommorow :wave: ");
Shot("spelling");
Shot("spelling");
var bad = view.Composer.Spelling.Find("definately") ?? default;
Shot("spelling-menu", bad, click: true, button: 1);
Thread.Sleep(600);
Shot("spelling-menu", bad);
Shot("spelling-pick", bad + new Vector2(24, 52), click: true);
Shot("spelling-pick");
view.Composer.Switch("");
// The same at the bottom of the screen, where the chat usually is: every menu has to stay on it.
place = new Vector2(40, Height - size.Y - 10);
var low = place.Y + size.Y - 22;
Shot("low", new Vector2(600, low - 200));
view.Composer.OpenFromKey();
Shot("low");
Shot("low");
Type("Is this definately on the screen");
Shot("low-spelling");
bad = view.Composer.Spelling.Find("definately") ?? default;
Shot("low-spelling-first", bad, click: true, button: 1);
Thread.Sleep(600);
Shot("low-spelling", bad);
Shot("low-spelling-pick", bad - new Vector2(-24, 180), click: true);
Shot("low-spelling-pick");
Console.WriteLine($"  low-spelling-pick: \"{view.Composer.Text}\"");
view.Composer.Switch("");
Shot("low-emoji", new Vector2(383, low - 6), click: true);
Shot("low-close", new Vector2(700, 100), click: true);
Shot("low-channels", new Vector2(330, low - 6), click: true);
Shot("low-close", new Vector2(700, 100), click: true);
Shot("low-people", new Vector2(856, place.Y + 18), click: true);
Shot("low-close", new Vector2(700, 100), click: true);
Shot("low-recent", new Vector2(142, low), click: true);
Shot("low-close", new Vector2(700, 100), click: true);
place = new Vector2(40, 40);
size = new Vector2(620, 460);
Shot("group-small");
size = new Vector2(960, 700);
host.Settings.Tabs.Remove(rpGroup);
rpGroup = null;
host.SetRpMode(Story.Aria, false);
view.Show(Story.Aria);
Shot("rp-button", new Vector2(888, 58));
size = bigger;
foreach (var back in (uint[])[0xF1E7D0, 0x2B161B, 0x6A5ACD])
{
    host.Settings.Background = back;
    view.Show(host.Settings.Tabs[0]);
    Shot($"back-{back:X}");
}

host.Settings.EditPerson(Story.Aria, p => p.Note = "Static healer, Tue and Thu. Likes maps on Fridays, hates being called before noon.\nBirthday in March!");
view.OpenCard(Story.Aria);
Shot("back-card");
settingsOpen = true;
settings.Section = "Look";
Shot("back-settings");
settingsOpen = false;
host.Settings.Background = null;
host.Settings.LightTheme = true;
view.Show(host.Settings.Tabs[0]);
Shot("light");
host.Settings.LightTheme = false;
host.Settings.StreamerMode = true;
host.Settings.TabsWidth = 60;
size = new Vector2(560, 300);
Shot("small");

// Mentions: colored like the person, with a menu of their own.
host.Settings.StreamerMode = false;
host.Settings.TabsWidth = 150;
size = new Vector2(960, 540);
var talk = host.Settings.Tabs[0];
foreach (var (who, text) in ((PlayerId, string)[])[(Story.Bram, "@Sol can you bring the food?"), (Story.Nell, "@Aria Starling@Cactuar and @Bram Please be on time"), (Story.Aria, "@Kit mail me at kit@aria.example, @nobody else")])
    host.Book.Add(new ChatLine { Channel = Channel.Party, Player = who, Runs = Links.Find(text).ToArray() });
view.Show(talk);
Shot("mention");
Shot("mention-menu", new Vector2(870, 272), click: true, button: 1);
Shot("mention-target", new Vector2(900, 292), click: true);
Shot("mention-far", new Vector2(500, 388), click: true, button: 1);
Shot("mention-far-tip", new Vector2(530, 408), click: true);
Shot("mention-close", new Vector2(700, 900), click: true);
Shot("mention-sender", new Vector2(640, 350), click: true, button: 1);
Shot("mention-sender-target", new Vector2(670, 370), click: true);
Shot("mention-close", new Vector2(700, 900), click: true);
Shot("mention-card", new Vector2(870, 272), click: true);
Shot("mention-close", new Vector2(700, 900), click: true);
Shot("mention-tab", new Vector2(120, 262), click: true, button: 1);

// The game's own actions for a player. Sol is nearby and not in the party, Nell is a friend in it, Wren is far away.
Shot("actions-close", new Vector2(700, 900), click: true);
Shot("actions", new Vector2(870, 272), click: true, button: 1);
for (var i = 0; i < 6; i++) Shot("actions-party", new Vector2(850, 470));
for (var i = 0; i < 6; i++) Shot("actions-blacklist", new Vector2(850, 512));
Shot("actions-close", new Vector2(700, 900), click: true);
Shot("actions-far", new Vector2(120, 300), click: true, button: 1);
for (var i = 0; i < 6; i++) Shot("actions-far-plate", new Vector2(200, 510));
Shot("actions-close", new Vector2(700, 900), click: true);
Shot("actions", new Vector2(870, 272), click: true, button: 1);
Shot("actions-tell-hover", new Vector2(850, 345));
Shot("actions-tell", new Vector2(850, 345), click: true);
view.Show(host.Settings.Tabs[0]);

// An item: the tooltip, its menu, and a link added behind what was typed.
Shot("item-close", new Vector2(700, 900), click: true);
host.Book.Add(new ChatLine { Channel = Channel.Party, Player = Story.Nell, Runs = [new("got the "), new("Weathered Shoes", LinkKind.Item, "2"), new("!")] });
view.Composer.Switch("who needs");
Shot("item-tip", new Vector2(400, 505));
host.Book.Add(new ChatLine { Channel = Channel.Party, Player = Story.Nell, Runs = [new("made the "), new("Archeo Kingdom Patas", LinkKind.Item, "3")] });
Shot("item-weapon", new Vector2(400, 505));
// With WIDE=1 there is room beside it.
size.X = 680;
Shot("item-beside", new Vector2(400, 505));
host.Book.Add(new ChatLine { Channel = Channel.Party, Player = Story.Nell, Runs = [new("brought "), new("Grade 8 Tincture of Mind", LinkKind.Item, "1")] });
Shot("item-beside-potion", new Vector2(400, 505));
size.X = 960;
Shot("item-menu", new Vector2(400, 505), click: true);
Shot("item-copy", new Vector2(440, 700), click: true);
Shot("item-menu-right", new Vector2(400, 505), click: true, button: 1);
Shot("item-close", new Vector2(200, 900), click: true);
view.Type(ItemLink.Code, false);
Shot("item-link");
Console.WriteLine($"  box: \"{view.Composer.Text}\"");

// Emotes, with their pictures and lists from the folder in PICTURES.
if (Environment.GetEnvironmentVariable("PICTURES") is { } pictures)
{
    Speller.Prepare();
    Emoji.SetGame(File.ReadLines(Path.Combine(pictures, "game.txt")).Select(l => l.Split('\t')).Select(l => GameEmotes.Make(l[0], uint.Parse(l[1]), l[2], l[3])).OfType<EmojiInfo>());
    Emoji.SetOnline(BetterTtv.All(host.Speller.IsOrdinary));
    Console.WriteLine("  words: " + string.Join(' ', Emoji.From(EmojiSource.BetterTtv).Where(e => e.IsWord).Select(e => e.Name)));
    Console.WriteLine("  between colons: " + string.Join(' ', Emoji.From(EmojiSource.BetterTtv).Where(e => !e.IsWord).Select(e => e.Name)));
    foreach (var (who, text) in ((PlayerId, string)[])[(Story.Bram, "LF1M :xiv_whm: or :xiv_scholar: for the last clear POGGERS"), (Story.Nell, ":xiv_thumbs_up: :xiv_moogle_dance:"), (Story.Aria, "catJAM peepoHey AngelThump"),
        (Story.Sol, "stack on :xiv_waymark_a: and I pull :xiv_attack_1: then :xiv_bomb_dance: :tada:"), (Story.Aria, "Sure, that was awkward. :Sadge: Sadge")])
        host.Book.Add(new ChatLine { Channel = Channel.Party, Player = who, Runs = Links.Find(text).ToArray() });
    host.Book.Add(new ChatLine { Channel = Channel.Party, Player = Story.Nell, Runs = [new(Reactions.Write("xiv_cheer", "catJAM peepoHey AngelThump", false))] });
    view.Show(talk);
    Shot("emotes-chat");
    Shot("emotes-picker", new Vector2(456, 552), click: true);
    Shot("emotes-game", new Vector2(720, 519), click: true);
    Shot("emotes-jobs", new Vector2(550, 574), click: true);
    Shot("emotes-twitch", new Vector2(890, 519), click: true);
    Shot("emotes-box", new Vector2(700, 474), click: true);
    Shot("emotes-search", before: () => { foreach (var c in "dance") ImGui.GetIO().AddInputCharacter(c); });
    Shot("emotes-close", new Vector2(100, 700), click: true);
    settingsOpen = true;
    settings.Section = "Look";
    Shot("emotes-look-top", new Vector2(500, 850));
    Shot("emotes-look", new Vector2(500, 850), before: () => ImGui.GetIO().AddMouseWheelEvent(0, -50));
    settings.Section = "About";
    Shot("emotes-about-top", new Vector2(500, 850));
    Shot("emotes-about", new Vector2(500, 850), before: () => ImGui.GetIO().AddMouseWheelEvent(0, -50));
    settingsOpen = false;
}

// The look of Dalamud's own windows, in the styles that come with it and in two that people could have made.
host.Settings.MatchDalamud = true;
var light = StyleModelV1.DalamudStandard;
foreach (var (name, value) in ((string, Vector4)[])[("WindowBg", new(0.95f, 0.93f, 0.9f, 1)), ("PopupBg", new(1, 1, 1, 1)), ("Text", new(0.12f, 0.1f, 0.1f, 1)), ("FrameBg", new(1, 1, 1, 1)), ("FrameBgHovered", new(0.85f, 0.88f, 0.95f, 1)), ("CheckMark", new(0.2f, 0.4f, 0.9f, 1))]) light.Colors[name] = value;
var round = StyleModelV1.DalamudStandard;
(round.WindowRounding, round.FrameRounding, round.WindowBorderSize) = (12, 9, 2);
foreach (var (name, value) in ((string, Vector4)[])[("WindowBg", new(0.1f, 0.07f, 0.16f, 0.85f)), ("Border", new(0.6f, 0.4f, 0.9f, 1)), ("FrameBg", new(0.2f, 0.14f, 0.3f, 1)), ("CheckMark", new(0.75f, 0.55f, 1, 1)), ("Button", new(0.4f, 0.25f, 0.65f, 1))]) round.Colors[name] = value;
foreach (var (name, style) in ((string, StyleModelV1)[])[("standard", StyleModelV1.DalamudStandard), ("classic", StyleModelV1.DalamudClassic), ("light", light), ("round", round)])
{
    style.Apply();
    view.Show(host.Settings.Tabs[0]);
    Shot("style-" + name);
    view.Show(host.Settings.Tabs[0]);
    Shot($"style-{name}-menu", new Vector2(870, 272), click: true, button: 1);
    Shot("style-close", new Vector2(700, 900), click: true);
    settingsOpen = true;
    foreach (var section in (string[])["Look", "Tabs"])
    {
        settings.Section = section;
        Shot($"style-{name}-{section.ToLowerInvariant()}");
    }

    settingsOpen = false;
}

// Behind the game's windows, in a style that isn't see-through at all, and docked too, where another window draws the background.
var solid = StyleModelV1.DalamudStandard;
(solid.WindowRounding, solid.WindowBorderSize) = (8, 2);
(solid.Colors["WindowBg"], solid.Colors["Border"]) = (new(0.13f, 0.13f, 0.13f, 1), new(0.55f, 0.42f, 0.2f, 1));
solid.Apply();
holes = [new(130, 20, 800, 300)];
foreach (var (name, match, dock, beside) in ((string, bool, bool, bool)[])[("match", true, false, false), ("match-docked", true, true, false), ("dark-docked", false, true, false), ("match-neighbor", true, true, true)])
{
    (host.Settings.MatchDalamud, docked, neighbor) = (match, dock, beside);
    if (dock && !inDock)
    {
        // Beside a window that is closed now, and with the tab bar hidden: it looks like any other window then.
        ImGui.GetIO().ConfigFlags |= ImGuiConfigFlags.DockingEnable;
        ImGui.LoadIniSettingsFromMemory("[Window][ModernChat]\nPos=40,40\nSize=960,540\nCollapsed=0\nDockId=0x00000002\n\n[Window][Neighbor]\nPos=520,40\nSize=480,540\nCollapsed=0\nDockId=0x00000003\n\n[Docking][Data]\nDockNode ID=0x00000001 Pos=40,40 Size=960,540 Split=X\n  DockNode ID=0x00000002 Parent=0x00000001 SizeRef=480,540 HiddenTabBar=1 Selected=0x00000000\n  DockNode ID=0x00000003 Parent=0x00000001 SizeRef=480,540\n");
    }

    Shot("solid-" + name);
    Shot("solid-" + name, new Vector2(400, 150));
    var onHole = ImGui.GetIO().WantCaptureMouse;
    Shot("solid-" + name, new Vector2(400, 400));
    Console.WriteLine($"  docked: {inDock}, mouse on the hole: {onHole}, on the chat: {ImGui.GetIO().WantCaptureMouse}");
}

// Another plugin's window across the edge of a game window: that one, the game's window, the chat, also after a click on the chat.
// Clear of the game's window, or without one, a click brings the chat to the front as always.
foreach (var dock in (bool[])[true, false])
{
    (docked, neighbor) = (dock, false);
    if (!dock) ImGui.GetIO().ConfigFlags &= ~ImGuiConfigFlags.DockingEnable;
    foreach (var (name, where, covered, front) in ((string, Box, bool, bool)[])[("over", new(500, 200, 1010, 400), true, false), ("clear", new(500, 350, 1010, 500), true, true), ("alone", new(500, 200, 1010, 400), false, true)])
    {
        (other, holes) = (where, covered ? [new(130, 20, 800, 300)] : []);
        var shot = $"other-{name}{(dock ? "-docked" : "")}";
        // First the other one in front, by a click on it.
        Shot(shot, new Vector2(950, where.Bottom - 20), click: true);
        // Then the chat, below its tabs, where there is nothing else to click.
        Shot(shot, new Vector2(200, 450), click: true);
        // What is under the mouse where both are: the chat has no title bar to be mistaken for.
        ImGui.GetIO().AddMousePosEvent(900, where.Bottom - 20);
        Shot(shot, new Vector2(900, where.Bottom - 20));
        var hovered = Hovered();
        Console.WriteLine($"  {shot}: {(hovered.StartsWith("Other") == front ? "WRONG" : "right")}, on top is {hovered}");
    }
}

other = null;
(host.Settings.MatchDalamud, docked, neighbor, holes) = (true, false, false, []);
ImGui.GetIO().ConfigFlags &= ~ImGuiConfigFlags.DockingEnable;

// The settings have Dalamud's title bar, and boxes are as round as the style's.
settingsOpen = true;
settings.Section = "Look";
Shot("solid-settings");
settingsOpen = false;
solid.FrameRounding = 0;
solid.Apply();
Shot("solid-square");

settingsOpen = true;
settings.Section = "Look";
StyleModelV1.DalamudStandard.Apply();
host.Settings.MatchDalamud = false;
Shot("style-off");

// Tells to someone who is offline: on the server, not there yet, too long for the line, too late, and one that arrived.
foreach (var (text, state) in ((string, WaitingTell)[])[
    ("Did you ever find that chocobo?", new() { Delivered = true }),
    ("Are we still on for tonight?", new() { Kept = true }),
    ("Never mind, I have to work late today, but I could do Saturday or Sunday evening instead if that suits you", new() { Kept = true }),
    ("Happy new year!", new() { Expired = true }),
    ("Oops, wrong person", new() { Kept = true, TakeBack = true }),
    ("Call me when you are back", new())])
{
    state.Text = text;
    host.Book.Add(new ChatLine { Channel = Channel.Tell, Player = Story.Me, With = Story.Nell, Own = true, Runs = [new(text)], Marked = true, Waiting = state });
}

host.Settings.SetListed(Story.Nell, true);
view.Show(Story.Nell);
Shot("waiting", new Vector2(600, 100));
Shot("waiting-menu", new Vector2(500, 505), click: true, button: 1);
settingsOpen = false;

static unsafe string Hovered() => ImGui.GetCurrentContext().Handle->HoveredWindow is var window && window != null ? System.Runtime.InteropServices.Marshal.PtrToStringUTF8((nint)window->RootWindow->Name)! : "nothing";

public sealed class FakeHost(Screen screen) : IChatHost
{
    public ChatSettings Settings { get; } = new() { ShowTimestamps = true };
    public ChatBook Book => field ??= new ChatBook(Settings);
    public PlayerId? Me => Story.Me;
    public Speller Speller => field ??= new Speller(Settings, () => Book.Names(Friends, Me));
    public CommandHelp Commands => field ??= new CommandHelp(new FakeCommands());
    public PhraseBook Phrases => field ??= Story.Phrases();
    public string ShellName(Channel channel) => channel switch { Channel.Linkshell1 => "Harbor Friends", Channel.Linkshell2 => "Hunt Train", Channel.CrossLinkshell1 => "Raid Static", Channel.CrossLinkshell2 => "Glam Club", Channel.CrossLinkshell4 => "Venue Staff", _ => "" };
    public LinkPearlState LinkPearl { get; set; } = LinkPearlState.On;
    public void TurnOffLinkPearl(bool off) => LinkPearl = off ? LinkPearlState.Off : LinkPearlState.On;
    public void OpenLinkPearl() => Console.WriteLine("  opened LinkPearl");
    public ImTextureID? EmojiSheet => screen.Emoji;
    public ImTextureID? Logo => screen.Logo;
    public EmojiPicture? Picture(EmojiInfo emoji) => screen.Picture(emoji);
    public void UseBetterTtv(bool on) => Settings.BetterTtv = on;

    public IDisposable IconFont() => screen.Fonts.PushIcons();

    public void TakeBack(WaitingTell tell) => Console.WriteLine("  taken back: " + tell.Text);
    public void Send(string prefix, string text) => Console.WriteLine("  sent: " + string.Join(" | ", Settings.Lines(prefix, text)));
    public void SendAll(TabSettings group, string text)
    {
        if (group.IsShared) Book.Add(group, new ChatLine { Channel = Channel.Tell, Player = Me, Own = true, Group = group.Code, Runs = [new(text)] }, out _);
        Console.WriteLine("  sent to the group chat: " + text);
    }

    public void LookUp(PlayerId player) { }
    public void ReadParty() { }
    public bool FontFailed => screen.Fonts.Failed;
    public void OpenLink(Run link) => Console.WriteLine("  link: " + link.Data);
    public string Describe(Run link) => "Grade 8 Tincture of Mind\n\nClick for options";
    public ItemCard? Card(Run link) => link.Data switch { "2" => Story.Shoes, "3" => Story.Patas, _ => Story.Tincture };
    public ImTextureID? GameIcon(uint icon) => screen.Picture(new EmojiInfo(["item"], 0, 0, "") { Source = EmojiSource.Game, Icon = icon })?.Texture;
    public ItemInfo? Item(Run link) => link.Data == "2" ? new(link.Text, Wearable: true, Craftable: true) : new(link.Text, Craftable: true, Ingredient: true);
    public void UseItem(Run link, ItemAction action) => Console.WriteLine($"  item: {action} {link.Text}");
    public string? LinkedItem => "Weathered Shoes";
    public void Invite(PlayerId player) { }
    public string? Blocked(PlayerAction action, PlayerId player) => PlayerActions.Blocked(action, new PlayerSituation { Known = Nearby.Contains(player), Friend = player == Story.Nell, Grouped = true, InParty = player == Story.Nell, Leader = true });
    public void Do(PlayerAction action, PlayerId player) => Console.WriteLine($"  {action}: {player}");
    public IEnumerable<PlayerId> Nearby => [Story.Sol, Story.Nell, Story.Me];
    public void Target(PlayerId player) => Console.WriteLine("  target: " + player);
    public void SetRpMode(PlayerId player, bool on)
    {
        Settings.EditPerson(player, p => p.RpMode = on);
        if (!on) RpClosed(player, null);
    }

    public void SetRpMode(TabSettings group, bool on)
    {
        group.RpMode = on;
        if (!on) RpClosed(null, group);
    }

    public Action<PlayerId?, TabSettings?> RpClosed { get; set; } = (_, _) => { };
    public Action<TabSettings> GroupStarted { get; set; } = _ => { };

    public void StartGroup(IReadOnlyList<PlayerId> people, bool rp)
    {
        var group = Settings.NewGroup(people);
        group.RpMode = rp;
        new SharedGroups(Settings).Invite(group, Story.Me, people);
        GroupStarted(group);
        Console.WriteLine("  group: " + string.Join(", ", group.People));
    }

    public void ChangeGroup(TabSettings group, PlayerId player, bool add)
    {
        if (add) Settings.AddTo(group, player);
        else group.People.Remove(player.Key);
        Book.ResetTab(group);
        Console.WriteLine("  group now: " + string.Join(", ", group.People));
    }

    public void ShareGroup(TabSettings group)
    {
        new SharedGroups(Settings).Invite(group, Story.Me, group.Members().Where(Settings.HasModernChat));
        Book.ResetTab(group);
    }

    public void LeaveGroup(TabSettings group, PlayerId next) => Console.WriteLine($"  left {group.Name} to {next.Name}");
    public void DeleteGroup(TabSettings group) => Console.WriteLine("  deleted: " + group.Name);
    public void LeaveGroup(TabSettings group) => Console.WriteLine("  left: " + group.Name);
    public bool GroupOnline(TabSettings group) => true;
    public bool GroupOnline(TabSettings group, PlayerId player) => group.Joined.Contains(player.Key) && player != Story.Bram;
    public bool MissesInvites(PlayerId player) => false;
    public bool WaitsToMeet(PlayerId player) => player == Story.Nell;
    public void GroupRenamed(TabSettings group) { }
    public void PlaySound(int sound) { }
    public void Save() { }
    public void PopOut(Conversation conversation) { }
    public void ShowPerson(PlayerId player) { }
    public void Close() { }
    public void ShowMain() { }
    public void ShowSettings(TabSettings? tab = null) => Console.WriteLine("  settings opened");
    public void Search(ChatSearch search, Action<List<ChatLine>> done) => done(ChatSearch.Join([], Book.Search(search)));
    public void DeleteHistory(PlayerId player) { }
    public void DeleteChannels() { }
    public FriendList Friends { get; } = MakeFriends();

    private static FriendList MakeFriends()
    {
        var list = new FriendList();
        list.Offer([new(Story.Sol, true, 1), new(Story.Nell, true, 5), new(Story.Bram, false, 2), new(new("Ilse Marrow", "Siren"), false), new(new("Tomas Reed", "Gilgamesh"), false, 3),
            new(new("Una Vale", "Siren"), true, 4), new(new("Perrin Holt", "Siren"), true, 6), new(new("Odd Lanter", "Siren"), true, 7)], true, DateTime.UtcNow);
        return list;
    }

    public void OpenHistoryFolder() { }
    public string HistoryFolder => Settings.HistoryFolder.Length > 0 ? Settings.HistoryFolder : @"C:\Users\Rowan\AppData\Roaming\XIVLauncher\pluginConfigs\ModernChat\history";
    public string HistoryNote { get; private set; } = "";
    public bool HistoryMoving => false;
    public void PickHistoryFolder() => (Settings.HistoryFolder, HistoryNote) = (@"D:\Chats\ModernChat history", "Your messages have been moved.");
    public void ResetHistoryFolder() => (Settings.HistoryFolder, HistoryNote) = ("", "Your messages have been moved.");
}

/// <summary>Made-up people saying made-up things.</summary>
public static class Story
{
    private static string Stat(uint row) => row switch { 1 => "Strength", 3 => "Vitality", 5 => "Mind", 22 => "Direct Hit Rate", 27 => "Critical Hit", _ => "?" };

    public static ItemCard Shoes => new("Weathered Shoes")
    {
        Icon = 46176, Category = "Feet", Marks = "Unique  Untradable", Main = [new("Defense", "7"), new("Magic Defense", "13")],
        Level = "Item Level 1", Jobs = "All Classes", From = "Lv. 1", Foot = "Sells for 1 gil",
        Parts = [new("Crafting & Repairs", [new("Repair Level", "Leatherworker Lv. 1"), new("Materials", "Grade 1 Dark Matter")], Wide: true)],
    };

    public static ItemCard Patas => new("Archeo Kingdom Patas")
    {
        Icon = 30847, Color = 0xC0FFC0, HighQuality = true, Category = "Pugilist's Arm",
        Main = [new("Physical Damage", "141", true), new("Auto-attack", ItemNumbers.AutoAttack(141, 2560), true), new("Delay", ItemNumbers.Seconds(2560))],
        Level = "Item Level 710", Jobs = "PGL MNK", From = "Lv. 100", Foot = $"Sells for {ItemNumbers.Price(709, true)} gil",
        Parts =
        [
            new("Bonuses", ItemNumbers.Bonuses([(1, 495), (3, 513), (27, 333), (22, 233)], [(1, 55), (3, 57), (27, 37), (22, 26)], Stat)),
            new("Materia", [], 2),
            new("Crafting & Repairs", [new("Repair Level", "Blacksmith Lv. 90"), new("Materials", "Grade 8 Dark Matter")], Wide: true),
        ],
    };

    public static ItemCard Tincture => new("Grade 8 Tincture of Mind")
    {
        Icon = 20708, Category = "Medicine", Description = "This diluted brew temporarily increases mind for twice the duration of similar potions.\n\nEXP Bonus: +3%\nDuration: 30s",
        Parts = [new("Bonuses", [new(Stat(5), ItemNumbers.Boost(8, 209, true))])], Foot = "Sells for 95 gil",
    };

    public static PhraseBook Phrases()
    {
        var book = new PhraseBook();
        string[] greetings = ["Good morning!", "Hello!", "Good evening!", "Good night!", "Nice to meet you.", "See you again!", "Good game!", "Welcome back!", "Congratulations!", "Take care."];
        string[] questions = ["Can you help me?", "Do you need any help?", "Do you want to join a party?", "Where are you?", "Can I help you?", "What do you want me to do?"];
        string[] tactics = ["Let me know when you need help.", "Please help me.", "Please use the auto-translate function.", "Ready check", "Wait for me", "Help me out!", "Please follow the instructions of the party leader."];
        string[] places = ["Limsa Lominsa Upper Decks", "Limsa Lominsa Lower Decks", "Old Gridania", "New Gridania", "The Goblet"];
        uint key = 200;
        book.Learn(new[] { ("Greetings", 2u, greetings), ("Questions", 3u, questions), ("Tactics", 8u, tactics), ("Places", 51u, places) }.SelectMany(c => c.Item3.Select(t => new Phrase(t, c.Item1, c.Item2, key++))));
        return book;
    }

    public static readonly PlayerId Me = new("Rowan Hale", "Gilgamesh"), Aria = new("Aria Starling", "Cactuar"), Nell = new("Nell Ashdown", "Gilgamesh"),
        Bram = new("Bram Oakhollow", "Faerie"), Sol = new("Sol Merrin", "Gilgamesh"), Wren = new("Wren Tallow", "Jenova");

    public static void Formatted(FakeHost host)
    {
        foreach (var (who, text) in ((PlayerId, string)[])[(Sol, "**Raid** at *8 sharp*, __do not__ be ~~late~~ ***very late***, macro is `/p ready`"),
            (Nell, "Plan for tonight // - **first** turn 3 /// - then *maps*, if nobody is tired"), (Bram, "sounds good (*^_^*)")])
            host.Book.Add(new ChatLine { Channel = Channel.Party, Player = who, Runs = Links.Find(text).ToArray() });
        host.Book.Add(new ChatLine { Channel = Channel.Emote, Action = true, Player = Nell, Runs = [new("waves at **everyone** :wave:")] });
    }

    public static void Say(FakeHost host, PlayerId who, string text) => host.Book.Add(new ChatLine { Channel = Channel.Say, Player = who, Runs = Links.Find(text).ToArray() });

    public static void Fight(FakeHost host)
    {
        void Line(BattleWho who, BattleWhat what, string text) => host.Book.Add(new ChatLine { Channel = Channel.Battle, Battle = new(who, what), Runs = [new(text)] });
        Line(BattleWho.ByYou, BattleWhat.Actions, "You use Heavy Swing.");
        Line(BattleWho.ByYou, BattleWhat.Damage, "You hit the striking wolf for 8421 damage.");
        Line(BattleWho.ToYou, BattleWhat.Damage, "The striking wolf hits you for 3107 damage.");
        Line(BattleWho.Party, BattleWhat.Damage, "Nell Ashdown hits the striking wolf for 6310 damage.");
        Line(BattleWho.ToYou, BattleWhat.Healing, "You recover 5230 HP.");
        Line(BattleWho.Others, BattleWhat.Damage, "Bram Oakhollow hits the little ladybug for 2044 damage.");
        Line(BattleWho.Others, BattleWhat.Buffs, "Wren Tallow gains the effect of Peloton.");
        Line(BattleWho.ToYou, BattleWhat.Endings, "You lose the effect of Regen.");
        Line(BattleWho.ByYou, BattleWhat.Defeats, "You defeat the striking wolf.");
    }

    public static void Scene(FakeHost host)
    {
        void Line(Channel channel, PlayerId? who, string text, bool action = false) =>
            host.Book.Add(new ChatLine { Channel = channel, Player = who, Own = who == Me, Action = action, Runs = Links.Find(text).ToArray() });
        Line(Channel.Say, Aria, "You made it. I was starting to think the ferry had left without you.");
        Line(Channel.Emote, Aria, "pushes off the railing and brushes the salt from her sleeves.", true);
        Line(Channel.Say, Bram, "anyone selling a chair?");
        Line(Channel.Emote, Me, "laughs, still out of breath.", true);
        Line(Channel.Say, Me, "It nearly did.");
        Line(Channel.Emote, null, "Aria Starling smiles at you.");
    }

    public static void Tell(FakeHost host)
    {
        var s = host.Settings;
        s.EnsureDefaults();
        s.FriendGroups[Story.Me.Key] = new() { [5] = "Raid team" };
        s.Tabs.Add(new TabSettings { Name = "Raid night", Channels = [Channel.CrossLinkshell1, Channel.FreeCompany], SendTo = Channel.CrossLinkshell1, Alert = true });
        s.EditPerson(Aria, p => { p.Pinned = true; p.Color = 0xF2A65E; p.Note = "Static healer, Tue and Thu"; p.Alert = AlertRule.Always; });
        s.EditPerson(Wren, p => p.Alert = AlertRule.Never);
        s.Keywords.Add("Rowan");
        var at = DateTimeOffset.Now.Date.AddHours(-3);
        void Line(Channel channel, PlayerId? who, string text, PlayerId? with = null, double wait = 1.5, string speaker = "", params Run[] runs)
        {
            at = at.AddMinutes(wait);
            host.Book.Add(new ChatLine { Channel = channel, Player = who, With = with, Own = who == Me, Speaker = speaker, Time = at, Runs = runs.Length > 0 ? runs : Links.Find(text).ToArray() });
        }

        Line(Channel.Tell, Aria, "are we still doing the last turn tomorrow?", Aria);
        Line(Channel.Tell, Me, "yes! same time", Aria);
        at = DateTimeOffset.Now.Date.AddHours(20);
        Line(Channel.System, null, "Welcome back to Gilgamesh.");
        Line(Channel.Announcement, null, "Sol Merrin has logged in.");
        Line(Channel.FreeCompany, Sol, "evening everyone :wave:");
        Line(Channel.FreeCompany, Nell, "hi Sol! maps later?");
        Line(Channel.CrossLinkshell1, Bram, "strat for tonight: https://example.com/raid/turn-4-positions");
        Line(Channel.Tell, Wren, "selling the chair you wanted", Wren);
        Line(Channel.Tell, Aria, "ok I finally finished my crafted set", Aria);
        Line(Channel.Tell, Aria, "", Aria, 0.5, "", new Run("look at this: "), new Run("Grade 8 Tincture of Mind", LinkKind.Item, "1"), new Run(" x30, brought enough for the whole party so nobody has an excuse"));
        Line(Channel.Tell, Me, "you are the best \U0001F60D", Aria);
        Line(Channel.Tell, Aria, Reactions.Write("heart", "you are the best \U0001F60D", false), Aria, 0.2);
        Line(Channel.Tell, Me, Reactions.Write("tada", "ok I finally finished my crafted set", false), Aria, 0.2);
        Line(Channel.Tell, Aria, "see you at 8 :)", Aria);
        Line(Channel.Party, Nell, "ready when you are");
        Line(Channel.Party, Nell, "food is down", wait: 0.3);
        Line(Channel.Party, Me, "pulling in 10");
        Line(Channel.Loot, null, "", null, 1, "", new Run("You obtain a "), new Run("Weathered Shoes", LinkKind.Item, "2"), new Run("."));
        Line(Channel.Party, Bram, ":tada::tada::tada:");
        Line(Channel.Party, Sol, "gg all, great run");
        Line(Channel.Party, Bram, Reactions.Write("+1", "gg all, great run", false), wait: 0.2);
        Line(Channel.Party, Me, Reactions.Write("+1", "gg all, great run", false), wait: 0.2);
        Line(Channel.Emote, Nell, "Nell Ashdown cheers you on!");
        Line(Channel.FreeCompany, Sol, "Rowan, bring your gathering gear for the maps please, the last three were all in the snow and I had no feather left");
        Line(Channel.Tell, Aria, "running 5 minutes late, sorry!", Aria);
        Line(Channel.Tell, Sol, "thanks for the invite :heart:", Sol);
    }
}

/// <summary>Made-up plugins and names, for the list of commands.</summary>
public sealed class FakeCommands : ICommandSource
{
    public IReadOnlyList<PluginCommand> Commands { get; } =
    [
        new("/xlplugins", "Dalamud", "Dalamud", "Open the plugin installer"), new("/xlsettings", "Dalamud", "Dalamud", "Change various in-game settings"),
        new("/li", "Lifestream", "Lifestream", "Return to your home world"), new("/lifestream", "Lifestream", "Lifestream", "Alias", false),
        new("/heels", "Simple Heels", "SimpleHeels", "Open the Simple Heels settings"), new("/glamourer", "Glamourer", "Glamourer", "Open or close the Glamourer window"),
        new("/glamour", "Glamourer", "Glamourer", "Use Glamourer functions. Use with 'help' for extended help."), new("/penumbra", "Penumbra", "Penumbra", "Open the mod manager, or change mods without it. Use with 'help' for more."),
        new("/customize", "Customize+", "CustomizePlus", "Toggles the main Customize+ window"), new("/honorific", "Honorific", "Honorific", "Open the title window"),
        new("/moodle", "Moodles", "Moodles", "Put a moodle on someone"), new("/ays", "AutoRetainer", "AutoRetainer", "Open AutoRetainer\n/ays e|enable → Turn it on\n/ays d|disable → Turn it off"),
        new("/wardrobe", "Wardrobe", "Wardrobe", "Open the wardrobe"), new("/tidy", "Tidy Bags", "Tidy", "Sorts everything in your bags the way you last did it, then says in chat what it moved."),
    ];

    public IReadOnlyList<Choice> Names(NameKind kind) => kind switch
    {
        NameKind.World => [new("Adamantoise", "World"), new("Cactuar", "World"), new("Faerie", "World"), new("Gilgamesh", "World, you are here"), new("Jenova", "World")],
        NameKind.FarWorld => [new("Balmung", "World, Crystal"), new("Mateus", "World, Crystal"), new("Leviathan", "World, Primal")],
        NameKind.DataCenter => [new("Crystal", "Any world there"), new("Primal", "Any world there")],
        NameKind.Aetheryte => [new("Limsa Lominsa Lower Decks", "Limsa Lominsa"), new("New Gridania", "New Gridania"), new("Old Sharlayan", "Old Sharlayan")],
        NameKind.TravelAddress => [new("club", "The Velvet Lantern")],
        NameKind.Design => [new("Autumn Coat"), new("Raid Night"), new("Summer Dress")],
        _ => [],
    };
}
