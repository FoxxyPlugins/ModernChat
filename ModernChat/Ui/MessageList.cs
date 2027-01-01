using System.Numerics;
using Dalamud.Bindings.ImGui;
using ModernChat.Core;

namespace ModernChat.Ui;

/// <summary>The scrolling messages of one conversation. Only what is in view is drawn.</summary>
public sealed class MessageList(IChatHost host, EmojiPicker picker, PersonCard card)
{
    private sealed record Placed(MessageLayout Layout, int Revision, bool Day, bool PillsBelow, bool Waits, bool WaitsBelow, float TextTop, float Height);

    private readonly Dictionary<ChatLine, Placed> placed = [];
    private Conversation? shown;
    private string look = "";
    private Channel plain;
    private bool stick = true;
    private bool jump;
    private ChatLine? menuLine;
    private IReadOnlyList<PlayerId> menuPeople = [];
    private readonly Dictionary<Mention, (IReadOnlyList<PlayerId> People, bool Whole)> mentioned = [];
    private DateTime mentionedAt;
    private bool openMenu;
    private ChatLine? pinnedHover;
    private bool rp;
    private static DateTime rolled;
    private readonly ItemMenu itemMenu = new(host);

    /// <summary>Goes to the newest message.</summary>
    public void ToBottom() => jump = true;

    public void Draw(Conversation conversation, TabSettings? tab, Vector2 size)
    {
        var combined = tab != null || conversation.Rp;
        rp = conversation is { Rp: true, With: not null };
        plain = tab is { Channels.Count: <= 2 } ? tab.SendTo : Channel.Say;
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        ImGui.BeginChild("##messages", size, false, ImGuiWindowFlags.AlwaysUseWindowPadding | ImGuiWindowFlags.NoMove);
        ImGui.PopStyleVar();
        var s = host.Settings;
        var width = ImGui.GetWindowWidth() - Theme.Px(7);
        var font = MathF.Round(ImGui.GetFontSize() * 0.94f);

        times = s.ShowTimestamps ? TimeColumn.For(font, s.Clock24) : default;

        // Anything that changes how a message is laid out empties the cache.
        var now = $"{times}|{plain}|{width}|{font}|{s.Faces}|{s.Markdown}|{s.BigEmoji}|{s.NameStyle}|{s.StreamerMode}|{s.ShowWorld}|{s.ShowTimestamps}|{s.Clock24}|{s.ShowReactions}|{s.Deathroll}|{Emoji.Version}";
        if (shown != conversation || look != now)
        {
            placed.Clear();
            if (shown != conversation) stick = jump = true;
            (shown, look) = (conversation, now);
        }
        else if (placed.Count > conversation.Lines.Count + 500) placed.Clear();

        // Who is meant by a mention changes as people come and go, but not from one picture to the next.
        if (DateTime.UtcNow - mentionedAt > TimeSpan.FromSeconds(2)) mentioned.Clear();

        var lines = s.ShowReactions ? conversation.Lines : conversation.Lines.Where(l => !l.IsReaction).ToList();
        var heights = new float[lines.Count];
        var total = Theme.Px(2);
        for (var i = 0; i < lines.Count; i++) total += heights[i] = Place(lines, i, combined, conversation, width, font).Height;

        // Few messages sit at the bottom, next to where the answer is typed.
        var view = ImGui.GetWindowHeight();
        var origin = ImGui.GetCursorScreenPos();
        var y = origin.Y + MathF.Max(Theme.Px(2), view - total);
        ImGui.Dummy(new Vector2(1, MathF.Max(total + Theme.Px(2), view - 1)));
        var top = ImGui.GetWindowPos().Y;
        var hovering = ImGui.IsWindowHovered();
        if (!hovering) pinnedHover = null;

        ChatLine? toolbarLine = null;
        float toolbarY = 0;
        for (var i = 0; i < lines.Count; y += heights[i], i++)
        {
            if (y + heights[i] < top || y > top + view) continue;
            var over = hovering && (pinnedHover == lines[i] || pinnedHover == null && Theme.Hit(new Vector2(origin.X, y), new Vector2(origin.X + width, y + heights[i])));
            DrawLine(conversation, lines, i, combined, new Vector2(origin.X, y), width, font, over);
            if (over) (toolbarLine, toolbarY) = (lines[i], y + (placed[lines[i]].Day ? Theme.Px(18) : 0));
        }

        pinnedHover = null;
        if (toolbarLine != null && !ImGui.IsPopupOpen("", ImGuiPopupFlags.AnyPopup)) Toolbar(toolbarLine, new Vector2(origin.X + width, MathF.Max(toolbarY, top + Theme.Px(12))));

        if (lines.Count == 0) Empty(conversation, top, view);
        // Moving up lets go of the newest message; coming back to the end holds on to it again. Checked before
        // following, or the first turn of the wheel would be undone.
        var io = ImGui.GetIO();
        var bar = ImGui.IsMouseDown(ImGuiMouseButton.Left) && io.MouseClickedPos[0].X >= origin.X + width && io.MouseClickedPos[0].X <= ImGui.GetWindowPos().X + ImGui.GetWindowWidth()
            && io.MouseClickedPos[0].Y >= top && io.MouseClickedPos[0].Y <= top + view;
        var fromBottom = ImGui.GetScrollMaxY() - ImGui.GetScrollY();
        if (jump) stick = true;
        else if (ImGui.GetScrollMaxY() > 0 && (hovering && io.MouseWheel > 0 || bar && fromBottom > 2)) stick = false;
        else if (fromBottom < 2 && !(hovering && io.MouseWheel > 0)) stick = true;
        if (stick) ImGui.SetScrollY(ImGui.GetScrollMaxY() + total);
        jump = false;
        AtBottom = stick;
        ImGui.EndChild();
        Menu();
        itemMenu.Draw();
    }

    public bool AtBottom { get; private set; } = true;

    private static float Gutter => Theme.Px(6);

    private Placed Place(List<ChatLine> lines, int i, bool combined, Conversation conversation, float width, float font)
    {
        var line = lines[i];
        if (placed.TryGetValue(line, out var found) && found.Revision == line.Revision && found.Waits == Waits(line)) return found;
        var before = i > 0 ? lines[i - 1] : null;
        var date = line.Time.LocalDateTime.Date;
        var day = before == null ? date != DateTime.Today : before.Time.LocalDateTime.Date != date;
        var said = IsSaid(line) ? Theme.TextWidth(Tag(line, combined) + Name(line, combined) + Colon(line), font) + Theme.Px(5) : 0;
        var room = width - Gutter * 2;
        var layout = new MessageLayout(line, room, times.Width + said, font, host.Settings.Faces, host.Settings.BigEmoji, host.Settings.Markdown,
            host.Settings.Deathroll ? Deathroll.WithButton(line, host.Me) : null);
        var textTop = day ? Theme.Px(18) : 0;
        // Reactions stand behind the text; they only take a line of their own when there is no room left.
        var below = HasPills(line) && layout.End + Theme.Px(6) + PillsWidth(line) > room;
        var waits = Waits(line);
        var waitsBelow = waits && layout.End + Theme.Px(6) + Theme.TextWidth(WaitText(line.Waiting!, line) + WaitAction(line.Waiting!), font * 0.85f) + Theme.Px(6) > room;
        return placed[line] = new(layout, line.Revision, day, below, waits, waitsBelow, textTop, textTop + layout.Height + (below ? Theme.Px(19) : 0) + (waitsBelow ? MathF.Ceiling(font * 1.1f) : 0) + Theme.Px(1));
    }

    /// <summary>Someone's words, as opposed to a line the game wrote.</summary>
    private static bool IsSaid(ChatLine line) => (line.Player != null || line.Speaker.Length > 0) && (line.IsWritten || line.Channel is Channel.Npc or Channel.GameMaster);

    /// <summary>"Nell waves", but "Nell: hello".</summary>
    private static string Colon(ChatLine line) => line.Action ? "" : ":";

    private TimeColumn times;

    /// <summary>
    /// The room for the time in front of every line. In most fonts a 1 is narrower than a 4, and A narrower than P, so each
    /// gets the room of the widest. That way whatever follows the time starts at the same place on every line.
    /// </summary>
    private readonly record struct TimeColumn(float Digit, float Colon, float Half, float Gap)
    {
        public float Width => Digit * 4 + Colon + Half + Gap;

        public static TimeColumn For(float font, bool clock24)
        {
            var space = MathF.Round(font * 0.28f);
            return new(
                MathF.Round(Enumerable.Range(0, 10).Max(d => Each((char)('0' + d), font))),
                MathF.Round(Each(':', font)),
                clock24 ? 0 : space + MathF.Ceiling(MathF.Max(Theme.TextWidth("AM", font), Theme.TextWidth("PM", font))),
                space);
        }

        /// <summary>The width of one letter. Measured ten at a time, because ImGui rounds each text up to a whole pixel.</summary>
        public static float Each(char letter, float font) => Theme.TextWidth(new string(letter, 10), font) / 10;

        public void Draw(ImDrawListPtr draw, Vector2 at, float font, uint color, DateTime time, bool clock24)
        {
            var clock = time.ToString(clock24 ? "HH:mm" : "h:mm", System.Globalization.CultureInfo.InvariantCulture);
            // An hour of one digit stands on the right, next to the colon.
            if (clock.Length < 5) at.X += Digit;
            foreach (var letter in clock)
            {
                var cell = letter == ':' ? Colon : Digit;
                Theme.DrawText(draw, at + new Vector2((cell - Each(letter, font)) / 2, 0), font, color, letter.ToString());
                at.X += cell;
            }

            if (!clock24) Theme.DrawText(draw, at + new Vector2(MathF.Round(font * 0.28f), 0), font, color, time.Hour < 12 ? "AM" : "PM");
        }
    }

    /// <summary>The channel, where several are mixed. The usual one goes without: Say, or what a small tab is for.</summary>
    private string Tag(ChatLine line, bool combined) => combined && !line.Action && line.Channel != plain ? $"[{(line.Group != null && line.Channel == Channel.Tell ? "Group" : line.Channel.Info().Short)}] " : "";

    private string Name(ChatLine line, bool combined)
    {
        var name = line.Player is { } player ? Names.Display(host.Settings, player) : line.Speaker;
        if (line.Group is { } code) return host.Settings.Tabs.FirstOrDefault(t => t.Knows(code)) is { } group && group.Id != shown?.Id ? $"{name} to {group.Name}" : name;
        return combined && !rp && line is { Channel: Channel.Tell, Own: true, With: { } to } ? $"{name} to {Names.Display(host.Settings, to)}" : name;
    }

    /// <summary>Who a mention is about: first the people in this conversation, then those nearby, then everyone known. Never this character, who can't be messaged or usefully targeted.</summary>
    private (IReadOnlyList<PlayerId> People, bool Whole) Who(Mention mention)
    {
        if (mentioned.TryGetValue(mention, out var found)) return found;
        if (mentioned.Count == 0) mentionedAt = DateTime.UtcNow;
        var here = shown == null ? [] : shown.Lines.Select(l => l.Player).OfType<PlayerId>().Concat(shown.With is { } with ? [with] : []);
        var known = host.Friends.Friends.Select(f => f.Player).Concat(host.Book.Recent().Select(r => r.Player));
        var (people, whole) = Mentions.Who(mention, here, host.Nearby, known);
        return mentioned[mention] = host.Me is { } me && people.Contains(me) ? ([], false) : (people, whole);
    }

    private uint NameColor(ChatLine line) => line.Player is { } player ? Names.Color(host.Settings, player, line.Channel) : Tint(line.Channel);

    private uint Tint(Channel channel) => Names.Tint(host.Settings, channel);

    private void DrawLine(Conversation conversation, List<ChatLine> lines, int i, bool combined, Vector2 at, float width, float font, bool over)
    {
        var line = lines[i];
        var p = placed[line];
        var draw = ImGui.GetWindowDrawList();
        var small = font * 0.85f;
        if (p.Day)
        {
            var date = line.Time.LocalDateTime.Date;
            var label = date == DateTime.Today ? "Today" : date == DateTime.Today.AddDays(-1) ? "Yesterday" : date.ToString("d MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture);
            Divider(draw, at.X, at.Y + Theme.Px(9), width, label, small, Theme.Line, Theme.Muted);
        }

        var body = new Vector2(at.X + Gutter, at.Y + p.TextTop);
        if (line == conversation.FirstUnread && i > 0) draw.AddLine(new Vector2(at.X, body.Y), new Vector2(at.X + width, body.Y), Theme.Col(Theme.Accent));
        if (over) draw.AddRectFilled(new Vector2(at.X, body.Y), new Vector2(at.X + width, at.Y + p.Height), Theme.Col(Theme.Text, 0.05f));
        if (line.IsWritten && !line.Own && Alerts.HasKeyword(line.Text, host.Settings.Keywords))
        {
            draw.AddRectFilled(new Vector2(at.X, body.Y), new Vector2(at.X + width, body.Y + p.Layout.Height), Theme.Col(Theme.Accent, 0.1f));
            draw.AddRectFilled(new Vector2(at.X, body.Y), new Vector2(at.X + Theme.Px(2), body.Y + p.Layout.Height), Theme.Col(Theme.Accent));
        }

        var baseline = MathF.Round((p.Layout.LineHeight - font * 1.2f) / 2);
        var x = body + new Vector2(0, baseline);
        void Lead(string text, uint color)
        {
            if (text.Length > 0) Theme.DrawText(draw, x, font, color, text);
            x.X += Theme.TextWidth(text, font);
        }

        if (host.Settings.ShowTimestamps) times.Draw(draw, x, font, Theme.Col(Theme.Faint), line.Time.LocalDateTime, host.Settings.Clock24);
        x.X += times.Width;
        if (IsSaid(line))
        {
            var color = NameColor(line);
            Lead(Tag(line, combined), Theme.Col(Tint(line.Channel)));
            var from = x;
            var name = Name(line, combined);
            Lead(name + Colon(line), Theme.Col(color));
            NameClick(line, over, from, x + new Vector2(0, font * 1.2f), from, font, color, name);
        }

        // Mixed tabs color the words by channel, as the game does. Where everything is one channel, plain text reads best,
        // unless someone picked a color for it.
        var textColor = Theme.Col(combined || !IsSaid(line) || host.Settings.ChannelColors.ContainsKey(line.Channel) ? Tint(line.Channel) : Theme.Text);
        Run? link = null;
        Mention? mention = null;
        if (over)
            foreach (var atom in p.Layout.Atoms)
                if ((atom.Link != null || Named(atom) != null) && Theme.Hit(body + atom.At, body + atom.At + new Vector2(atom.Width, p.Layout.LineHeight))) (link, mention) = (atom.Link, atom.Mention);
        foreach (var atom in p.Layout.Atoms)
        {
            var spot = body + atom.At;
            if (atom.Emoji != null)
            {
                Theme.DrawEmoji(host, draw, atom.Emoji, spot + new Vector2(0, (p.Layout.LineHeight - p.Layout.EmojiSize) / 2), p.Layout.EmojiSize);
                if (over && atom.Emoji.Source != EmojiSource.Sign && Theme.Hit(spot, spot + new Vector2(p.Layout.EmojiSize))) Theme.Tip(atom.Emoji.Code);
                continue;
            }

            spot.Y += baseline;
            Theme.DrawStyled(draw, spot, font, Named(atom) is { } named ? Theme.Col(Names.Color(host.Settings, named, line.Channel)) : atom.Color is { } own ? Theme.Col(Names.FitTo(own, Theme.Back)) : atom.Link != null ? Theme.Col(Theme.Accent) : textColor, atom.Text, atom.Width, atom.Style);
            if (link != null && atom.Link == link) draw.AddLine(spot + new Vector2(0, font * 1.16f), spot + new Vector2(atom.Width, font * 1.16f), Theme.Col(Theme.Accent));
            else if (mention != null && ReferenceEquals(atom.Mention, mention) && Named(atom) is { } person) draw.AddLine(spot + new Vector2(0, font * 1.16f), spot + new Vector2(atom.Width, font * 1.16f), Theme.Col(Names.Color(host.Settings, person, line.Channel)));
        }

        if (link != null)
        {
            Theme.Hand();
            if (link.Link == LinkKind.Item && host.Card(link) is { } itemCard) ItemPopup.Draw(host, itemCard);
            else Theme.Tip(link.Link switch { LinkKind.Url or LinkKind.Roll => link.Data ?? "", _ => host.Describe(link) });
            if (link.Link == LinkKind.Item)
            {
                if (ImGui.IsMouseClicked(ImGuiMouseButton.Left) || ImGui.IsMouseClicked(ImGuiMouseButton.Right)) itemMenu.Open(link);
            }
            else if (ImGui.IsMouseClicked(ImGuiMouseButton.Left))
            {
                if (link.Link == LinkKind.Roll) Roll(line);
                else host.OpenLink(link);
            }
        }

        if (HasPills(line)) Pills(line, body + (p.PillsBelow ? new Vector2(0, p.Layout.Height + Theme.Px(1)) : new Vector2(p.Layout.End + Theme.Px(6), p.Layout.Height - (p.Layout.LineHeight + Theme.Px(17)) / 2)), over);
        if (line.Delivery is { } delivery) Arrived(draw, delivery, body, p, width, small, over, line);
        if (line.Waiting is { } waiting) Waiting(draw, waiting, body, p, small, over, line);
        var people = mention != null ? Who(mention).People : [];
        if (people.Count > 0)
        {
            Theme.Hand();
            // Where several share the name, the menu asks which one.
            if (ImGui.IsMouseClicked(ImGuiMouseButton.Left))
            {
                if (people.Count == 1) card.Open(people[0]);
                else (menuLine, menuPeople, openMenu) = (line, people, true);
            }
        }

        if (over && link?.Link != LinkKind.Item && ImGui.IsMouseClicked(ImGuiMouseButton.Right)) (menuLine, menuPeople, openMenu) = (line, people, true);
    }

    /// <summary>Makes the next roll in Deathroll. A second click right after the first is a slip, and would roll again.</summary>
    private void Roll(ChatLine line)
    {
        if (DateTime.UtcNow - rolled < TimeSpan.FromSeconds(2) || Deathroll.After(line, host.Me) is not { } next) return;
        rolled = DateTime.UtcNow;
        host.Send(next.Prefix, next.Command);
    }

    /// <summary>The person a word names with an @, if there is one. The word behind a first name only counts when it is their last name.</summary>
    private PlayerId? Named(Atom atom) => atom.Mention is { } mention && Who(mention) is { People.Count: > 0 } who && (who.Whole || atom.Text.StartsWith('@')) ? who.People[0] : null;

    /// <summary>Behind an own message in a shared group chat: who doesn't have it yet, or a check mark.</summary>
    private void Arrived(ImDrawListPtr draw, Delivery delivery, Vector2 body, Placed p, float width, float size, bool over, ChatLine line)
    {
        var missing = string.Join(", ", delivery.Missing.Select(m => Names.Display(host.Settings, m)));
        var text = !delivery.Sent ? "sending" : delivery.Done ? "" : $"waiting for {missing}";
        var x = p.Layout.End + Theme.Px(6) + (HasPills(line) && !p.PillsBelow ? PillsWidth(line) + Theme.Px(4) : 0);
        var y = p.Layout.Height - p.Layout.LineHeight / 2;
        var room = width - Gutter * 2 - x;
        var spot = body + new Vector2(x, y - size * 0.62f);
        var length = Theme.Px(9);
        if (delivery.Done)
        {
            if (room < length) return;
            var at = body + new Vector2(x, y);
            draw.AddLine(at + new Vector2(0, 0), at + new Vector2(length * 0.35f, length * 0.35f), Theme.Col(Theme.Faint), Theme.Px(1.2f));
            draw.AddLine(at + new Vector2(length * 0.35f, length * 0.35f), at + new Vector2(length, -length * 0.35f), Theme.Col(Theme.Faint), Theme.Px(1.2f));
        }
        else if (room > Theme.Px(40))
        {
            text = Theme.Fit(text, room, size);
            length = Theme.TextWidth(text, size);
            Theme.DrawText(draw, spot, size, Theme.Col(Theme.Faint), text);
        }
        else return;

        if (over && Theme.Hit(spot, spot + new Vector2(length, size * 1.3f)))
            Theme.Tip(!delivery.Sent ? "Not on the server yet. It goes out as soon as there is a connection." : delivery.Done ? "Everyone has it, and the server deleted it."
                : $"{missing} will get it when they are back, within 7 days. Until then the server keeps it, encrypted.");
    }

    private static bool Waits(ChatLine line) => line.Waiting is { Delivered: false };

    private string WaitText(WaitingTell tell, ChatLine line) => tell.Expired ? "not delivered" : $"waiting for {Names.Display(host.Settings, line.With!.Value)}";

    private static string WaitAction(WaitingTell tell) => tell.Expired ? "Remove" : "Take back";

    /// <summary>Behind an own direct message to someone who was offline: that it waits, with a way to take it back, or a check mark.</summary>
    private void Waiting(ImDrawListPtr draw, WaitingTell tell, Vector2 body, Placed p, float size, bool over, ChatLine line)
    {
        if (tell.Delivered)
        {
            if (Check(draw, body, p, line) is { } at && over && Theme.Hit(at.Min, at.Max)) Theme.Tip("Delivered, and deleted from the server.");
            return;
        }

        var name = Names.Display(host.Settings, line.With!.Value);
        var spot = body + (p.WaitsBelow ? new Vector2(times.Width, p.Layout.Height) : new Vector2(p.Layout.End + Theme.Px(6), p.Layout.Height - p.Layout.LineHeight / 2 - size * 0.62f));
        var text = tell.TakeBack ? "taking it back" : WaitText(tell, line);
        Theme.DrawText(draw, spot, size, Theme.Col(Theme.Faint), text);
        var length = new Vector2(Theme.TextWidth(text, size), size * 1.3f);
        if (over && Theme.Hit(spot, spot + length))
            Theme.Tip(tell.Expired ? $"{name} didn't come online within 14 days, so the server deleted it." : !tell.Kept ? $"{name} is offline. It goes to the server as soon as there is a connection."
                : $"{name} is offline and gets it when they are back, within 14 days. Until then the server keeps it, encrypted.");
        if (tell.TakeBack) return;
        spot.X += length.X + Theme.Px(6);
        var action = WaitAction(tell);
        length.X = Theme.TextWidth(action, size);
        var on = over && Theme.Hit(spot, spot + length);
        Theme.DrawText(draw, spot, size, Theme.Col(Theme.Accent), action);
        if (!on) return;
        Theme.Hand();
        draw.AddLine(spot + new Vector2(0, size * 1.2f), spot + new Vector2(length.X, size * 1.2f), Theme.Col(Theme.Accent));
        if (ImGui.IsMouseClicked(ImGuiMouseButton.Left)) host.TakeBack(tell);
    }

    /// <summary>The check mark behind a message that arrived, and where it is. Null when there is no room for it.</summary>
    private (Vector2 Min, Vector2 Max)? Check(ImDrawListPtr draw, Vector2 body, Placed p, ChatLine line)
    {
        var x = p.Layout.End + Theme.Px(6) + (HasPills(line) && !p.PillsBelow ? PillsWidth(line) + Theme.Px(4) : 0);
        var length = Theme.Px(9);
        if (body.X + x + length > ImGui.GetWindowPos().X + ImGui.GetWindowWidth() - Theme.Px(7)) return null;
        var at = body + new Vector2(x, p.Layout.Height - p.Layout.LineHeight / 2);
        draw.AddLine(at, at + new Vector2(length * 0.35f, length * 0.35f), Theme.Col(Theme.Faint), Theme.Px(1.2f));
        draw.AddLine(at + new Vector2(length * 0.35f, length * 0.35f), at + new Vector2(length, -length * 0.35f), Theme.Col(Theme.Faint), Theme.Px(1.2f));
        return (at - new Vector2(0, length * 0.6f), at + new Vector2(length, length * 0.6f));
    }

    private void NameClick(ChatLine line, bool over, Vector2 min, Vector2 max, Vector2 textAt, float font, uint color, string name)
    {
        if (!over || line.Player is not { } player || !Theme.Hit(min, max)) return;
        Theme.Hand();
        ImGui.GetWindowDrawList().AddLine(textAt + new Vector2(0, font * 1.2f), textAt + new Vector2(Theme.TextWidth(name, font), font * 1.2f), Theme.Col(color));
        if (ImGui.IsMouseClicked(ImGuiMouseButton.Left)) card.Open(line is { Own: true, With: { } with } ? with : player);
    }

    private static void Divider(ImDrawListPtr draw, float x, float y, float width, string label, float size, uint line, uint text)
    {
        var textWidth = Theme.TextWidth(label, size);
        var middle = x + (width - textWidth) / 2;
        draw.AddLine(new Vector2(x + Theme.Px(6), y), new Vector2(middle - Theme.Px(8), y), Theme.Col(line));
        draw.AddLine(new Vector2(middle + textWidth + Theme.Px(8), y), new Vector2(x + width - Theme.Px(6), y), Theme.Col(line));
        Theme.DrawText(draw, new Vector2(middle, y - size * 0.62f), size, Theme.Col(text), label);
    }

    private static float PillWidth(string count) => Theme.Px(26) + Theme.TextWidth(count, Theme.Px(12));
    private bool HasPills(ChatLine line) => host.Settings.ShowReactions && line.Reactions.Count > 0;

    private static float PillsWidth(ChatLine line) => line.Reactions.Sum(r => PillWidth(r.Value.Count.ToString()) + Theme.Px(3));

    private void Pills(ChatLine line, Vector2 at, bool over)
    {
        var draw = ImGui.GetWindowDrawList();
        foreach (var (name, people) in line.Reactions.ToList())
        {
            if (Emoji.Find(name) is not { } emoji) continue;
            var mine = host.Me is { } me && people.Contains(me);
            var count = people.Count.ToString();
            var box = new Vector2(PillWidth(count), Theme.Px(17));
            var hovered = over && Theme.Hit(at, at + box);
            draw.AddRectFilled(at, at + box, mine ? Theme.Col(Theme.Accent, 0.18f) : Theme.Col(hovered ? Theme.Raised : Theme.Surface), Theme.Px(8));
            draw.AddRect(at, at + box, mine ? Theme.Col(Theme.Accent, 0.7f) : Theme.Col(Theme.Line), Theme.Px(8));
            Theme.DrawEmoji(host, draw, emoji, at + new Vector2(Theme.Px(5), Theme.Px(2)), Theme.Px(13));
            Theme.DrawText(draw, at + new Vector2(Theme.Px(21), Theme.Px(1)), Theme.Px(12), Theme.Col(mine ? Theme.Accent : Theme.Muted), count);
            if (hovered)
            {
                if (CanReact(line)) Theme.Hand();
                Theme.Tip($"{string.Join(", ", people.Select(p => Names.Display(host.Settings, p)))} reacted with {emoji.Code}");
                if (ImGui.IsMouseClicked(ImGuiMouseButton.Left)) React(line, emoji);
            }

            at.X += box.X + Theme.Px(3);
        }
    }

    /// <summary>Whether a reaction can be sent back to where the line came from.</summary>
    private bool CanReact(ChatLine line)
    {
        // In a tab with several channels, nobody has asked about this person yet.
        if (line is { With: { } with, Group: null }) host.LookUp(with);
        return !Waits(line) && host.Settings.CanReact(line);
    }

    private void React(ChatLine line, EmojiInfo emoji)
    {
        // Someone without ModernChat may have joined the party a moment ago.
        host.ReadParty();
        if (!CanReact(line)) return;
        var mine = host.Me is { } me && line.Reactions.GetValueOrDefault(emoji.Name)?.Contains(me) == true;
        var text = Reactions.Write(emoji.Name, line.Text, mine);
        if (line.Group is { } code)
        {
            if (host.Settings.Shared(code) is { } group) host.SendAll(group, text);
        }
        else host.Send(line.With is { } with ? Outgoing.Prefix(with) : Outgoing.Prefix(line.Channel), text);
    }

    private void Toolbar(ChatLine line, Vector2 corner)
    {
        var react = CanReact(line);
        var side = Theme.Px(20);
        var quick = react ? host.Settings.RecentEmoji.Concat(EmojiPicker.Quick).Distinct().Select(Emoji.Find).OfType<EmojiInfo>().Take(3).ToList() : [];
        var count = quick.Count + (react ? 2 : 1);
        var s = host.Settings;
        var time = !s.ShowTimestamps && s.TimeOnHover ? line.Time.LocalDateTime.ToString(s.Clock24 ? "HH:mm" : "h:mm tt", System.Globalization.CultureInfo.InvariantCulture) : "";
        var size = Theme.Px(13);
        var room = time.Length > 0 ? Theme.TextWidth(time, size) + Theme.Px(8) : 0;
        var min = corner - new Vector2(room + count * side + Theme.Px(8), Theme.Px(12));
        var max = min + new Vector2(room + count * side + Theme.Px(4), side + Theme.Px(2));
        var draw = ImGui.GetWindowDrawList();
        draw.AddRectFilled(min, max, Theme.Col(Theme.Surface), Theme.Bend(4));
        draw.AddRect(min, max, Theme.Col(Theme.Line), Theme.Bend(4));
        // The bar reaches over the line above; while the mouse is on it, it keeps belonging to this line.
        if (Theme.Hit(min, max)) pinnedHover = line;

        if (time.Length > 0) Theme.DrawText(draw, new Vector2(min.X + Theme.Px(5), (min.Y + max.Y) / 2 - size * 0.62f), size, Theme.Col(Theme.Muted), time);
        var at = min + new Vector2(Theme.Px(2) + room, Theme.Px(1));
        bool Button(string tip)
        {
            var on = Theme.Hit(at, at + new Vector2(side));
            if (!on) return false;
            draw.AddRectFilled(at, at + new Vector2(side), Theme.Col(Theme.Raised), Theme.Bend(4));
            Theme.Hand();
            Theme.Tip(tip);
            return ImGui.IsMouseClicked(ImGuiMouseButton.Left);
        }

        foreach (var emoji in quick)
        {
            if (Button($"React with {emoji.Code}")) React(line, emoji);
            Theme.DrawEmoji(host, draw, emoji, at + new Vector2(Theme.Px(2)), Theme.Px(16));
            at.X += side;
        }

        if (react)
        {
            if (Button("More reactions")) picker.Open(e => React(line, e));
            Theme.DrawIcon(host, draw, Icons.Smile, at + new Vector2(side / 2), Theme.Px(14), Theme.Col(Theme.Muted));
            at.X += side;
        }

        if (Button("More")) (menuLine, menuPeople, openMenu) = (line, [], true);
        Theme.DrawIcon(host, draw, Icons.More, at + new Vector2(side / 2), Theme.Px(14), Theme.Col(Theme.Muted));
    }

    private void Menu()
    {
        if (openMenu) ImGui.OpenPopup("##message");
        openMenu = false;
        if (!Menus.Begin("##message")) return;
        if (menuPeople.Count > 0)
        {
            // Several people can have the first name that was mentioned: then each has a menu of their own.
            foreach (var person in menuPeople)
            {
                var own = menuPeople.Count > 1;
                if (own && !ImGui.BeginMenu(person.Key)) continue;
                PersonCard.Actions(host, person, card.Message, !own);
                if (ImGui.Selectable("Player options...")) card.Open(person);
                if (own) ImGui.EndMenu();
            }
        }
        else if (menuLine is { } line)
        {
            if ((line.With ?? line.Player) is { } sender) PersonCard.Actions(host, sender, card.Message, true);
            if (line.Waiting is { Delivered: false, TakeBack: false } waits && ImGui.Selectable(WaitAction(waits))) host.TakeBack(waits);
            if (ImGui.Selectable("Copy message")) ImGui.SetClipboardText(line.IsWritten ? (line.Action ? Name(line, false) + " " : "") + Markdown.Split(line.Text) : line.Text);
            if ((line.With ?? line.Player) is { } player)
            {
                if (ImGui.Selectable($"Copy {Names.Full(host.Settings, player)}'s full name")) ImGui.SetClipboardText(player.Key);
                if (ImGui.Selectable("Player options...")) card.Open(player);
            }

            if (CanReact(line))
            {
                ImGui.Separator();
                foreach (var name in EmojiPicker.Quick)
                {
                    var at = ImGui.GetCursorScreenPos();
                    if (ImGui.InvisibleButton(name, new Vector2(Theme.Px(24))))
                    {
                        React(line, Emoji.Find(name)!);
                        ImGui.CloseCurrentPopup();
                    }

                    if (ImGui.IsItemHovered()) ImGui.GetWindowDrawList().AddRectFilled(at, at + new Vector2(Theme.Px(24)), Theme.Col(Theme.Raised), Theme.Bend(4));
                    Theme.DrawEmoji(host, ImGui.GetWindowDrawList(), Emoji.Find(name)!, at + new Vector2(Theme.Px(3)), Theme.Px(18));
                    ImGui.SameLine(0, 1);
                }
            }
        }

        ImGui.EndPopup();
    }

    private void Empty(Conversation conversation, float top, float view)
    {
        var text = conversation.Rp ? "Nothing here yet from what is turned on at the top." : conversation.With is { } with ? $"No messages with {Names.Display(host.Settings, with)} yet." : "Nothing here yet.";
        var size = ImGui.CalcTextSize(text);
        ImGui.GetWindowDrawList().AddText(new Vector2(ImGui.GetWindowPos().X + (ImGui.GetWindowWidth() - size.X) / 2, top + view / 2), Theme.Col(Theme.Muted), text);
    }
}
