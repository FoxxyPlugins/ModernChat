using System.Numerics;
using Dalamud.Bindings.ImGui;
using ModernChat.Core;

namespace ModernChat.Ui;

/// <summary>The box to type in: where it goes, the text, an emoji button and :name suggestions.</summary>
public sealed class Composer
{
    private readonly IChatHost host;
    private readonly EmojiPicker picker;
    private readonly ImGui.ImGuiInputTextCallbackDelegate onEdit;
    private readonly List<string> sent = [];
    private int sentAt;
    private readonly SoftWrap wrap = new();
    private readonly SpellMarks spelling;
    private float room;
    private string text = "";
    private string? replace;
    private int replaceAt;
    private bool focus;
    private bool opening;
    private bool dropSlash;
    private double openedAt;
    private bool active;
    private int cursor;
    private List<EmojiInfo> suggestions = [];
    private readonly CommandPopup commands;
    private readonly PhrasePopup phrases;
    private bool stay, tabbed;
    private int refocused;
    // What was in the box after the last edit, to tell what the next one changes.
    private string last = "";

    public Composer(IChatHost host, EmojiPicker picker)
    {
        this.host = host;
        this.picker = picker;
        onEdit = OnEdit;
        spelling = new SpellMarks(host);
        commands = new CommandPopup(host);
        phrases = new PhrasePopup(host);
    }

    public string Text
    {
        get => wrap.Plain(text);
        set
        {
            wrap.Reset();
            (text, cursor) = (value, Outgoing.Bytes(value));
        }
    }

    /// <summary>How many lines it has room for when there is little in it.</summary>
    public int Lines { get; set; } = 1;

    public bool Active => active;
    public SpellMarks Spelling => spelling;
    public void Focus() => focus = true;

    /// <summary>Changes to what was being written in another tab.</summary>
    public void Switch(string draft)
    {
        Text = draft;
        phrases.Close();
        // The box has its own copy while it is in use, which would come back over this one.
        (replace, replaceAt) = (active ? draft : null, Outgoing.Bytes(draft));
    }

    /// <summary>Takes the keyboard after the game's own chat key was pressed.</summary>
    /// <param name="start">Text to begin with, when the box is empty.</param>
    /// <param name="slash">Opened by the slash key, so its own slash may still come. It is not typed, because <paramref name="start"/> has it.</param>
    public void OpenFromKey(string start = "", bool slash = true)
    {
        // What the game wants to add, such as an item, goes behind what is already there.
        if (Text is var typed && ItemLink.Join(typed, start) is var joined && joined != typed) Text = joined;
        (opening, dropSlash) = (true, slash);
        openedAt = ImGui.GetTime();
        FocusAtEnd();
    }

    private void FocusAtEnd()
    {
        focus = true;
        replaceAt = Outgoing.Bytes(text);
        replace = text;
    }

    /// <summary>Grows with the lines typed, up to six more.</summary>
    public float Height => Theme.Px(5) + Rows * ImGui.GetFontSize() + Theme.Px(3);

    private int Rows => Math.Clamp(text.Count(c => c == '\n') + 1, Lines, Lines + 5);

    /// <param name="tab">The combined tab it belongs to, or null in a direct message.</param>
    public void Draw(Conversation conversation, TabSettings? tab)
    {
        var draw = ImGui.GetWindowDrawList();
        var pad = Theme.Px(3);
        var min = ImGui.GetCursorScreenPos() + new Vector2(pad, 0);
        var size = new Vector2(ImGui.GetContentRegionAvail().X - pad * 2, Height - Theme.Px(3));
        var max = min + size;
        draw.AddRectFilled(min, max, Theme.Col(Theme.Surface), Theme.Px(4));
        draw.AddRect(min, max, active ? Theme.Col(Theme.Accent, 0.7f) : Theme.Col(Theme.Line), Theme.Px(4));

        var x = min.X + 1;
        var italics = tab != null ? tab is { Group: true, RealEmotes: false } : host.Settings.Person(conversation.With!.Value) is var partner && (conversation.Rp || partner?.RpMode == true) && partner?.RealEmotes != true;
        // Emote is not on the list then. Tell is the one that nobody else can see.
        if (italics && tab is { SendTo: Channel.Emote }) tab.SendTo = Channel.Tell;
        // First, because it can change where the tab sends to.
        if (tab != null) x += ChannelChip(tab, italics, new Vector2(x, min.Y + 1));
        if (tab is { Group: true, SendTo: Channel.Tell } && !tab.Members().Any()) tab.SendTo = Channel.Party;
        var members = tab is { Group: true, SendTo: Channel.Tell } ? tab.Members().ToList() : null;
        var prefix = conversation.With is { } with ? Outgoing.Prefix(with) : members != null ? Outgoing.Prefix(members[0]) : Outgoing.Prefix(tab!.SendTo);

        // On this side, because the other corner is where the window is resized.
        ImGui.SetCursorScreenPos(new Vector2(x, min.Y + 1));
        if (Theme.IconButton(host, "##emoji", Icons.Smile, "Emoji")) picker.Open(Insert);
        x += Theme.Px(20);
        ImGui.SetCursorScreenPos(new Vector2(x, min.Y));
        if (focus) ImGui.SetKeyboardFocusHere();
        focus = false;
        ImGui.PushStyleColor(ImGuiCol.FrameBg, 0);
        ImGui.PushStyleColor(ImGuiCol.FrameBgHovered, 0);
        ImGui.PushStyleColor(ImGuiCol.FrameBgActive, 0);
        var hint = conversation.With is { } to ? $"Message {Names.Display(host.Settings, to)}" : tab is not { Group: true } ? "" : tab.SendTo switch
        {
            Channel.Say => "Say, to everyone nearby",
            Channel.Emote => "Emote, to everyone nearby",
            Channel.Party => "Message your party",
            Channel.Tell when tab.IsShared => $"Message {tab.Name}",
            Channel.Tell => $"Tell all {members!.Count}, one by one",
            _ => "Message " + tab.SendTo.Info().Name,
        };
        // Enter sends. With Shift held the flag is left out, which turns it around: Enter is a new line.
        var flags = ImGuiInputTextFlags.EnterReturnsTrue | ImGuiInputTextFlags.CallbackAlways | ImGuiInputTextFlags.CallbackCharFilter | ImGuiInputTextFlags.CallbackCompletion;
        if (!ImGui.GetIO().KeyShift) flags |= ImGuiInputTextFlags.CtrlEnterForNewLine;
        // While a command or a phrase is typed, up and down go through the list of them.
        stay = active && (phrases.Open ? phrases.Keys() : commands.Keys());
        if (active && !stay) Older();
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(Theme.Px(5), Theme.Px(2)));
        room = max.X - x - Theme.Px(10) - (text.Count(c => c == '\n') >= Lines + 5 ? ImGui.GetStyle().ScrollbarSize : 0);
        if (!active) last = text = WrapBox.Fit(wrap, text, 0, room).Text;
        // Escape makes ImGui's box forget what was typed. With the list open it is only meant for that.
        var kept = active && phrases.Open && ImGui.IsKeyPressed(ImGuiKey.Escape) ? text : null;
        var enter = ImGui.InputTextMultiline("##compose", ref text, 4000, new Vector2(max.X - x, size.Y), flags, onEdit);
        ImGui.PopStyleVar();
        if (kept != null)
        {
            text = kept;
            phrases.Close();
            FocusAtCursor();
        }

        if (text.Length == 0) Theme.DrawText(draw, new Vector2(x + Theme.Px(6), min.Y + Theme.Px(2)), ImGui.GetFontSize(), Theme.Col(Theme.Muted), Theme.Fit(hint, max.X - x - Theme.Px(10), ImGui.GetFontSize()));
        ImGui.PopStyleColor(3);
        var was = active;
        active = ImGui.IsItemActive();
        if (tabbed && active && !commands.Open)
        {
            var (line, at) = Line();
            if (phrases.HasItems) FillPhrase();
            else phrases.Start(line, at);
        }

        tabbed = false;
        // A click on the list of commands or phrases takes the keyboard away, but the line goes on.
        var pressed = commands.Pressed || phrases.Pressed;
        if (!pressed)
        {
            if (active)
            {
                commands.Update(wrap.Plain(text), cursor >= Outgoing.Bytes(text));
                if (commands.Open) phrases.Close();
                var (line, at) = Line();
                phrases.Update(line, at);
            }
            else if (!enter)
            {
                commands.Close();
                // It takes a moment until the box has the keyboard again after a click on the list.
                if (ImGui.GetFrameCount() > refocused + 3) phrases.Close();
            }
        }

        // Started a command and thought better of it.
        if (was && !active && !focus && !enter && !pressed && text == "/") text = "";
        if (!active) suggestions = [];
        if (spelling.Draw(draw, text, active, new Vector2(x, min.Y), max, new Vector2(x + Theme.Px(5), min.Y + Theme.Px(2))) is { } better)
        {
            (text, cursor) = better;
            (replace, replaceAt) = better;
            focus = true;
        }

        // The key that opened the box may still be down, or on its way here. Until it is up, it must not send what was left or type another slash.
        if (opening && ImGui.GetTime() - openedAt > 0.15 && !AnyKeyDown()) opening = false;
        if (opening && enter)
        {
            enter = false;
            FocusAtEnd();
        }

        if (phrases.Draw(min, max) is { } phrase) FillPhrase(phrase);
        else if (enter && phrases.HasItems)
        {
            enter = false;
            FillPhrase();
        }
        else if (commands.Draw(min, max) is { } picked) Fill(picked);
        else if (enter && commands is { Picking: true, Chosen: { } marked })
        {
            enter = false;
            Fill(marked);
        }
        else if (pressed) FocusAtCursor();

        var typed = wrap.Plain(text);
        var emote = italics ? Outgoing.Italics(typed) : null;
        var written = emote ?? typed;
        var ready = written.Trim().Length > 0;

        // A command goes out once, wherever it is typed.
        var copies = members != null && ready && written.TrimStart()[0] != '/' ? host.Settings.Copies(tab!, written) : null;
        // Shared: one message through the server, and copies only for those who didn't join.
        var relayed = copies != null && tab!.IsShared;
        if (relayed) members = members!.Where(m => !tab!.Joined.Contains(m.Key)).ToList();
        var lines = relayed ? Outgoing.Bytes(SharedGroups.Text(written)) <= GroupLock.Longest ? [""] : [] : copies != null ? copies.Where(c => c.To == members![0]).Select(c => c.Line).ToList() : ready ? host.Settings.Lines(prefix, written) : [];
        var notes = new List<string>();
        if (written.Contains(ItemLink.Code) && host.LinkedItem is { } item) notes.Add($"{ItemLink.Code} is {item}");
        if (emote != null) notes.Add("sends as *italics*");
        if (relayed && members!.Count > 0) notes.Add($"{members.Count} without this group chat {(members.Count == 1 ? "gets a tell" : "get tells")}");
        else if (copies != null && !relayed)
        {
            var formatted = host.Settings.Copies(tab!, written, true);
            var plain = formatted.Zip(copies).Where(c => c.First.Line != c.Second.Line).Select(c => c.First.To).Distinct().Count();
            if (plain > 0) notes.Add(plain == members!.Count ? "sends as plain text" : $"plain text for {plain} of {members.Count}");
        }
        else if (ready && !lines.SequenceEqual(Outgoing.Lines(prefix, written, mark: host.Settings.SentMark()))) notes.Add("sends as plain text");
        if (lines.Count > 1) notes.Add(copies != null ? $"sends {members!.Count} people {lines.Count} messages each" : $"sends as {lines.Count} messages");
        else if (ready && lines.Count == 0) notes.Add(relayed ? "too long" : "too long for a command");
        else if (ready && Outgoing.Bytes(lines[0]) is > 400 and var bytes) notes.Add($"{Outgoing.LineLimit - bytes} left");
        if (notes.Count > 0)
        {
            var note = string.Join(", ", notes);
            var small = Theme.Px(12);
            var corner = new Vector2(max.X - Theme.TextWidth(note, small) - Theme.Px(6), min.Y - Theme.Px(16));
            draw.AddRectFilled(corner - new Vector2(Theme.Px(4), 0), new Vector2(max.X, min.Y - 1), Theme.Col(Theme.Raised), Theme.Px(3));
            Theme.DrawText(draw, corner, small, Theme.Col(Theme.Muted), note);
        }

        if (enter && tab != null && Channels.FromCommand(written) is { } channel)
        {
            // "/p" on its own changes where this tab sends to, as it does in the game.
            tab.SendTo = channel;
            host.Save();
            Text = "";
            focus = true;
        }
        else if (enter && written.Trim() == "/") Text = "";
        else if (enter && lines.Count > 0)
        {
            if (copies != null) host.SendAll(tab!, written);
            else host.Send(prefix, written);
            sent.Remove(typed);
            sent.Add(typed);
            sentAt = sent.Count;
            Text = "";
            phrases.Close();
            focus = host.Settings.KeepTyping;
        }

        if (!commands.Open && !phrases.Open) Suggest(min);
    }

    /// <summary>Puts a picked command in the line. It is not sent.</summary>
    private void Fill(string command)
    {
        Text = command;
        FocusAtEnd();
        commands.Close();
    }

    private void FocusAtCursor() => (focus, replace, replaceAt, refocused) = (true, text, cursor, ImGui.GetFrameCount());

    /// <summary>The text without the breaks that only make it fit, and the cursor in it.</summary>
    private (string Text, int Cursor) Line()
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes(text);
        var at = System.Text.Encoding.UTF8.GetString(bytes, 0, Math.Clamp(cursor, 0, bytes.Length)).Length;
        return (wrap.Plain(text), wrap.PlainAt(text, at));
    }

    /// <summary>Puts a phrase in the line, the marked one unless another was clicked.</summary>
    private void FillPhrase(int? item = null)
    {
        if (phrases.Fill(Line().Text, item) is not var (line, at)) return;
        Text = line;
        cursor = Outgoing.Bytes(line[..at]);
        FocusAtCursor();
    }

    private float ChannelChip(TabSettings tab, bool italics, Vector2 at)
    {
        var info = tab.SendTo.Info();
        if (tab.SendTo == Channel.Tell) info = info with { Short = tab.IsShared ? "Group" : "Tell" };
        var size = Theme.Px(14);
        var width = Theme.TextWidth(info.Short, size) + Theme.Px(10);
        var box = new Vector2(width, Theme.Px(20));
        ImGui.SetCursorScreenPos(at);
        if (ImGui.InvisibleButton("##channel", box)) ImGui.OpenPopup("##channels");
        var draw = ImGui.GetWindowDrawList();
        draw.AddRectFilled(at, at + box, Theme.Col(ImGui.IsItemHovered() ? Theme.Raised : host.Settings.ColorOf(info.Channel), ImGui.IsItemHovered() ? 1 : 0.16f), Theme.Px(3));
        if (ImGui.IsItemHovered())
        {
            Theme.Hand();
            Theme.Tip("Where this tab sends to");
        }

        var color = host.Settings.IsLight ? Theme.Text : Names.Tint(host.Settings, info.Channel);
        Theme.DrawText(draw, at + new Vector2(Theme.Px(5), (box.Y - size) / 2 - Theme.Px(1.5f)), size, Theme.Col(color), info.Short);

        if (Menus.Begin("##channels"))
        {
            // The tab's own channels first; the rest stay in reach.
            Channel[] near = [Channel.Party, Channel.Tell, Channel.Say, Channel.Emote];
            foreach (var own in tab.Group ? (bool[])[true] : [true, false])
            {
                var here = (tab.Group ? near.Where(c => !italics || c != Channel.Emote).Select(c => c.Info()) : Channels.Sendable.Where(c => tab.Channels.Contains(c.Channel) == own)).ToList();
                foreach (var kind in here.GroupBy(c => c.Group is ChannelGroup.Linkshells or ChannelGroup.CrossLinkshells ? c.Group.ToString() : c.Name))
                {
                    if (kind.Count() == 1)
                    {
                        var channel = kind.First();
                        Pick(channel.Channel, channel.Channel == Channel.Tell ? tab.IsShared ? "This group chat" : "Tell, to each of them" : Channels.ShellName(channel, host.ShellName));
                        continue;
                    }

                    // Eight lines each would make the list very long.
                    var on = kind.Any(c => c.Channel == tab.SendTo);
                    if (on) ImGui.PushStyleColor(ImGuiCol.Text, Theme.Vec(Theme.Accent));
                    var open = ImGui.BeginMenu(kind.First().Group == ChannelGroup.Linkshells ? "Linkshells" : "Cross-world Linkshells");
                    if (on) ImGui.PopStyleColor();
                    if (!open) continue;
                    foreach (var (channel, name) in Channels.Shells(kind, host.ShellName, tab.SendTo)) Pick(channel, name);
                    ImGui.EndMenu();
                }

                if (own && !tab.Group) ImGui.Separator();
            }

            ImGui.EndPopup();
        }

        return width;

        void Pick(Channel channel, string name)
        {
            if (!ImGui.Selectable($"{name}###{channel}", channel == tab.SendTo)) return;
            tab.SendTo = channel;
            host.Save();
            focus = true;
        }
    }

    /// <summary>Puts an emoji at the cursor.</summary>
    private void Insert(EmojiInfo emoji)
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes(text);
        var at = Math.Clamp(cursor, 0, bytes.Length);
        var before = System.Text.Encoding.UTF8.GetString(bytes, 0, at);
        var after = System.Text.Encoding.UTF8.GetString(bytes, at, bytes.Length - at);
        var code = (before.Length > 0 && before[^1] is not (' ' or '\n') ? " " : "") + emoji.Code + " ";
        text = before + code + after;
        replaceAt = cursor = at + Outgoing.Bytes(code);
        replace = text;
        focus = true;
    }

    /// <summary>Up and down go through what was sent before, from the first and the last line.</summary>
    private void Older()
    {
        var by = ImGui.IsKeyPressed(ImGuiKey.UpArrow) ? -1 : ImGui.IsKeyPressed(ImGuiKey.DownArrow) ? 1 : 0;
        if (by == 0 || sent.Count == 0) return;
        var bytes = System.Text.Encoding.UTF8.GetBytes(text);
        var at = Math.Clamp(cursor, 0, bytes.Length);
        if ((by < 0 ? bytes.AsSpan(0, at) : bytes.AsSpan(at)).Contains((byte)'\n')) return;
        var next = Math.Clamp(sentAt + by, 0, sent.Count);
        if (next == sentAt) return;
        sentAt = next;
        replace = sentAt == sent.Count ? "" : sent[sentAt];
        wrap.Reset();
        replaceAt = Outgoing.Bytes(replace);
        commands.Hush(replace);
    }

    private static bool AnyKeyDown()
    {
        for (var key = ImGuiKey.NamedKeyBegin; key < ImGuiKey.NamedKeyEnd; key++)
            if (ImGui.IsKeyDown(key)) return true;
        return false;
    }

    private int OnEdit(scoped ref ImGuiInputTextCallbackData data)
    {
        if (data.EventFlag == ImGuiInputTextFlags.CallbackCharFilter)
        {
            if (opening && dropSlash && data.EventChar == '/') return 1;
            opening = false;
            return 0;
        }

        if (data.EventFlag == ImGuiInputTextFlags.CallbackCompletion && (phrases.Open || suggestions.Count == 0)) tabbed = true;
        if (data.EventFlag == ImGuiInputTextFlags.CallbackCompletion && commands.Chosen is { } command)
        {
            wrap.Reset();
            (replace, replaceAt) = (command, Outgoing.Bytes(command));
        }

        // The arrow keys moved the mark in the list, not the cursor.
        if (stay) data.CursorPos = data.SelectionStart = data.SelectionEnd = phrases.Open ? Math.Min(cursor, data.BufTextLen) : data.BufTextLen;
        if (replace != null)
        {
            // The box keeps its own copy of the text while it has the keyboard, so changes go in through here.
            Set(ref data, replace, Math.Min(replaceAt, Outgoing.Bytes(replace)));
            replace = null;
            WrapBox.Fit(wrap, ref data, room);
            cursor = data.CursorPos;
            last = System.Text.Encoding.UTF8.GetString(data.BufTextSpan);
            return 0;
        }

        if (data.EventFlag == ImGuiInputTextFlags.CallbackCompletion && suggestions.Count > 0 && !commands.Open && !phrases.Open) Complete(ref data, suggestions[0]);
        KeepWhole(ref data);

        WrapBox.Fit(wrap, ref data, room);
        cursor = data.CursorPos;
        last = System.Text.Encoding.UTF8.GetString(data.BufTextSpan);
        spelling.Follow(ref data);
        var word = Word(ref data);
        suggestions = word.Length < 3 ? [] : Emoji.Search(word[1..]).Take(6).ToList();
        return 0;
    }

    /// <summary>An auto-translate phrase is deleted as a whole, and the cursor goes over it in one step.</summary>
    private void KeepWhole(ref ImGuiInputTextCallbackData data)
    {
        if (!last.Contains(Phrases.Open)) return;
        var now = System.Text.Encoding.UTF8.GetString(data.BufTextSpan);
        var at = System.Text.Encoding.UTF8.GetString(data.BufTextSpan[..data.CursorPos]).Length;
        var (tidy, place) = Phrases.Tidy(last, now, at);
        if (tidy != now) Set(ref data, tidy, Outgoing.Bytes(tidy[..place]));
        else if (now == last && data.SelectionStart == data.SelectionEnd)
        {
            var bytes = System.Text.Encoding.UTF8.GetBytes(last);
            var step = Phrases.Step(now, at, System.Text.Encoding.UTF8.GetString(bytes, 0, Math.Clamp(cursor, 0, bytes.Length)).Length);
            if (step != at) data.CursorPos = data.SelectionStart = data.SelectionEnd = Outgoing.Bytes(now[..step]);
        }
    }

    private static void Set(ref ImGuiInputTextCallbackData data, string value, int cursor)
    {
        data.DeleteChars(0, data.BufTextLen);
        data.InsertChars(0, value);
        data.CursorPos = data.SelectionStart = data.SelectionEnd = cursor;
    }

    private static void Complete(ref ImGuiInputTextCallbackData data, EmojiInfo emoji)
    {
        var word = Word(ref data);
        var start = data.CursorPos - Outgoing.Bytes(word);
        data.DeleteChars(start, Outgoing.Bytes(word));
        data.InsertChars(start, emoji.Code + " ");
    }

    /// <summary>The ":nam" being typed just before the cursor, or nothing.</summary>
    private static string Word(ref ImGuiInputTextCallbackData data)
    {
        var before = System.Text.Encoding.UTF8.GetString(data.BufTextSpan[..data.CursorPos]);
        var colon = before.LastIndexOf(':');
        if (colon < 0 || colon > 0 && before[colon - 1] is not (' ' or ':' or '\n')) return "";
        var word = before[colon..];
        return word.Skip(1).All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '+' or '-') ? word : "";
    }

    private void Suggest(Vector2 above)
    {
        if (suggestions.Count == 0) return;
        var row = Theme.Px(20);
        var size = new Vector2(Theme.Px(220), suggestions.Count * row + Theme.Px(6));
        var min = above - new Vector2(0, size.Y + Theme.Px(3));
        var draw = ImGui.GetForegroundDrawList();
        draw.AddRectFilled(min, min + size, Theme.Col(Theme.Surface), Theme.Px(4));
        draw.AddRect(min, min + size, Theme.Col(Theme.Line), Theme.Px(4));
        for (var i = 0; i < suggestions.Count; i++)
        {
            var at = min + new Vector2(Theme.Px(3), Theme.Px(3) + i * row);
            if (i == 0) draw.AddRectFilled(at, at + new Vector2(size.X - Theme.Px(6), row), Theme.Col(Theme.Raised), Theme.Px(3));
            Theme.DrawEmoji(host, draw, suggestions[i], at + new Vector2(Theme.Px(3), Theme.Px(2)), Theme.Px(16));
            Theme.DrawText(draw, at + new Vector2(Theme.Px(24), Theme.Px(1)), Theme.Px(15), Theme.Col(Theme.Text), suggestions[i].Code);
            if (i == 0) Theme.DrawText(draw, at + new Vector2(size.X - Theme.Px(32), Theme.Px(3)), Theme.Px(12), Theme.Col(Theme.Muted), "Tab");
        }
    }
}
