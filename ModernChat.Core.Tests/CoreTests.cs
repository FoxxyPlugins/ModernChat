namespace ModernChat.Core.Tests;

public class CoreTests
{
    private static readonly PlayerId Me = new("Rowan Hale", "Gilgamesh");
    private static readonly PlayerId Aria = new("Aria Starling", "Cactuar");
    private static readonly PlayerId Nell = new("Nell O'Dea", "Gilgamesh");

    private static ChatSettings Settings()
    {
        var s = new ChatSettings();
        s.EnsureDefaults();
        return s;
    }

    [Theory]
    [InlineData("/p", Channel.Party)]
    [InlineData(" /FC ", Channel.FreeCompany)]
    [InlineData("/party", Channel.Party)]
    [InlineData("/l3", Channel.Linkshell3)]
    [InlineData("/cwl8", Channel.CrossLinkshell8)]
    [InlineData("/cwlinkshell2", Channel.CrossLinkshell2)]
    [InlineData("/l9", null)]
    [InlineData("/p hello", null)]
    [InlineData("p", null)]
    public void A_bare_command_names_a_channel(string text, Channel? expected) => Assert.Equal(expected, Channels.FromCommand(text));

    [Fact]
    public void Deleting_tabs_leaves_one_in_the_sidebar()
    {
        var s = new ChatSettings { Tabs = [new TabSettings { Name = "a" }, new TabSettings { Name = "b", Closed = true }] };
        s.DeleteTab(s.Tabs[0]);
        Assert.False(Assert.Single(s.Tabs).Closed);
        s.DeleteTab(s.Tabs[0]);
        Assert.Equal("b", Assert.Single(s.Tabs).Name);
    }

    [Fact]
    public void The_battle_tab_is_added_once()
    {
        var old = new ChatSettings { Tabs = [new TabSettings { Name = "Mine", Channels = [Channel.Say] }] };
        old.EnsureDefaults();
        Assert.Equal(["Mine", "Battle"], old.Tabs.Select(t => t.Name));
        old.Tabs.RemoveAt(1);
        old.EnsureDefaults();
        Assert.Equal(["Mine"], old.Tabs.Select(t => t.Name));
        Assert.Equal(["General", "Party", "Battle"], Settings().Tabs.Select(t => t.Name));
    }

    [Fact]
    public void General_gets_its_game_channels_back()
    {
        var tab = Settings().Tabs[0];
        var first = tab.Channels.ToHashSet();
        Assert.True(tab.IsGeneral);
        Assert.DoesNotContain(Channel.Battle, first);
        Assert.Contains(Channel.Crafting, first);
        Assert.Contains(Channel.Echo, first);
        // Nothing from the game, then everything. What is off under Chat stays off.
        tab.Channels.RemoveWhere(c => c.Info().Group == ChannelGroup.Game);
        tab.Channels.Remove(Channel.Tell);
        first.Remove(Channel.Tell);
        tab.ResetGame();
        Assert.True(first.SetEquals(tab.Channels));
        tab.Channels.UnionWith(Channels.All.Where(c => c.Group == ChannelGroup.Game).Select(c => c.Channel));
        tab.ResetGame();
        Assert.True(first.SetEquals(tab.Channels));
        Assert.True(new TabSettings { Name = "general " }.IsGeneral);
        Assert.False(new TabSettings { Name = "General", Group = true }.IsGeneral);
        Assert.False(Settings().Tabs[1].IsGeneral);
    }

    private static ChatLine Tell(PlayerId with, string text, bool own = false, DateTimeOffset? time = null) => new()
    {
        Channel = Channel.Tell, With = with, Player = own ? Me : with, Own = own, Runs = [new(text)], Time = time ?? DateTimeOffset.Now,
    };

    private static ChatLine Say(Channel channel, PlayerId who, string text) => new() { Channel = channel, Player = who, Runs = [new(text)] };

    private static string Emojis(string text, bool faces = true) => string.Join(",", Emoji.Split(text, faces).Where(p => p.Emoji != null).Select(p => p.Emoji!.Name));

    [Theory]
    [InlineData("gg :heart: all", "heart")]
    [InlineData(":+1::tada:", "+1,tada")]
    [InlineData("starts 12:30:45 sharp", "")]
    [InlineData("that was :100:", "100")]
    [InlineData("not :a_real_name: here", "")]
    [InlineData("hi :) there", "slightly_smiling_face")]
    [InlineData("http://x.com", "")]
    [InlineData("list:Dogs", "")]
    [InlineData("nice \U0001F44D\U0001F3FD work \u2764\uFE0F", "+1,heart")]
    [InlineData("5 # * (c) \u00A9 \u2122", "")]
    public void Finds_emoji(string text, string expected) => Assert.Equal(expected, Emojis(text));

    [Fact]
    public void Split_keeps_every_character()
    {
        const string text = ":heart:a :) b\U0001F602c";
        Assert.Equal(text, string.Concat(Emoji.Split(text).Select(p => p.Text)));
        Assert.Equal("heart,joy", Emojis(text, faces: false));
    }

    [Fact]
    public void Real_emoji_become_names() => Assert.Equal("ok :joy: 5 :+1:", Emoji.ToCodes("ok \U0001F602 5 \U0001F44D"));

    [Fact]
    public void Search_puts_exact_names_first() => Assert.Equal("heart", Emoji.Search("heart").First().Name);

    [Theory]
    [InlineData(10, Channel.Say)]
    [InlineData(13, Channel.Tell)]
    [InlineData(32, Channel.Party)]
    [InlineData(23, Channel.Linkshell8)]
    [InlineData(37, Channel.CrossLinkshell1)]
    [InlineData(107, Channel.CrossLinkshell8)]
    [InlineData(57, Channel.System)]
    [InlineData(80, Channel.GameMaster)]
    [InlineData(999, Channel.System)]
    public void Sorts_game_log_types(int type, Channel expected) => Assert.Equal(expected, Channels.FromGame(type));

    [Fact]
    public void Every_channel_has_info() => Assert.All(Enum.GetValues<Channel>(), c => Assert.NotEmpty(c.Info().Name));

    [Theory]
    [InlineData("Nell O'Dea@Gilgamesh", true)]
    [InlineData("Nell@Gilgamesh", false)]
    [InlineData("Nell O'Dea", false)]
    [InlineData("Nell O'Dea@Gil gamesh", false)]
    [InlineData("Nell /say hi@Gilgamesh", false)]
    public void Parses_players(string text, bool ok) => Assert.Equal(ok, PlayerId.Parse(text) != null);

    [Fact]
    public void Sorts_lines_into_tabs_and_dms()
    {
        var settings = Settings();
        var book = new ChatBook(settings);
        book.Add(Say(Channel.Party, Nell, "pull?"));
        book.Add(Say(Channel.System, Nell, "you gain a thing"));
        book.Add(Tell(Aria, "hey"));
        Assert.Equal(3, book.Tab(settings.Tabs[0]).Lines.Count);
        Assert.Equal(2, book.Tab(settings.Tabs[0]).Unread);
        Assert.Equal("pull?", Assert.Single(book.Tab(settings.Tabs[1]).Lines).Text);
        Assert.Equal("hey", Assert.Single(book.With(Aria).Lines).Text);
        Assert.Equal(1, book.With(Aria).Unread);
    }

    [Fact]
    public void A_new_tab_shows_what_was_already_said()
    {
        var settings = Settings();
        var book = new ChatBook(settings);
        book.Add(Say(Channel.FreeCompany, Nell, "evening"));
        var tab = new TabSettings { Channels = [Channel.FreeCompany] };
        settings.Tabs.Add(tab);
        Assert.Single(book.Tab(tab).Lines);
    }

    [Fact]
    public void Reading_and_answering_clear_unread()
    {
        var book = new ChatBook(Settings());
        book.Add(Tell(Aria, "one"));
        var first = book.With(Aria).Lines[0];
        book.Add(Tell(Aria, "two"));
        Assert.Same(first, book.With(Aria).FirstUnread);
        ChatBook.Open(book.With(Aria));
        Assert.Equal(0, book.With(Aria).Unread);
        Assert.Same(first, book.With(Aria).FirstUnread);
        book.Add(Tell(Aria, "hi", own: true));
        Assert.Null(book.With(Aria).FirstUnread);
        book.IsReading = _ => true;
        book.Add(Tell(Aria, "three"));
        Assert.Equal(0, book.With(Aria).Unread);
    }

    [Fact]
    public void Old_lines_are_dropped()
    {
        var book = new ChatBook(Settings(), limit: 100);
        for (var i = 0; i < 500; i++) book.Add(Tell(Aria, $"m{i}"));
        Assert.InRange(book.With(Aria).Lines.Count, 80, 100);
        Assert.Equal("m499", book.With(Aria).Lines[^1].Text);
    }

    [Fact]
    public void Sidebar_is_pinned_then_latest_and_a_message_reopens()
    {
        var settings = Settings();
        var book = new ChatBook(settings);
        book.Add(Tell(Aria, "old", time: DateTimeOffset.Now.AddHours(-1)));
        book.Add(Tell(Nell, "new"));
        Assert.Equal([Nell, Aria], book.Sidebar().Select(c => c.With!.Value));
        settings.EditPerson(Aria, p => p.Pinned = true);
        Assert.Equal([Aria, Nell], book.Sidebar().Select(c => c.With!.Value));
        settings.EditPerson(Nell, p => p.Closed = true);
        Assert.Equal([Aria], book.Sidebar().Select(c => c.With!.Value));
        book.Add(Tell(Nell, "again"));
        Assert.Equal(2, book.Sidebar().Count());
        Assert.False(settings.People.ContainsKey(Nell.Key));
    }

    [Fact]
    public void Reaction_lands_on_the_quoted_message()
    {
        var book = new ChatBook(Settings());
        book.Add(Tell(Aria, "see you at 8"));
        book.Add(Tell(Aria, "bring \"food\" <3 and also a very long list of other things please"));
        var line = book.With(Aria).Lines[1];
        var sent = Reactions.Write("heart", line.Text, false);
        Assert.False(book.Add(Tell(Aria, sent, own: true)));
        Assert.Equal(2, book.With(Aria).Lines.Count);
        Assert.Equal([Me], line.Reactions["heart"]);
        Assert.False(book.Add(Tell(Aria, Reactions.Write("heart", line.Text, true), own: true)));
        Assert.Empty(line.Reactions);
    }

    [Fact]
    public void Reactions_only_go_to_people_with_ModernChat()
    {
        var s = Settings();
        Assert.False(s.CanReact(Tell(Aria, "hi")));
        s.SetListed(Aria, true);
        Assert.True(s.CanReact(Tell(Aria, "hi")));
        Assert.True(s.CanReact(Tell(Aria, "hi", own: true)));
        Assert.False(s.CanReact(Tell(Nell, "hi")));

        // Party chat needs everyone there, not only the writer.
        Assert.False(s.CanReact(Say(Channel.Party, Aria, "gg")));
        s.SetParty([]);
        Assert.False(s.CanReact(Say(Channel.Party, Aria, "gg")));
        s.SetParty([Aria]);
        Assert.True(s.CanReact(Say(Channel.Party, Aria, "gg")));
        s.SetParty([Aria, Nell]);
        Assert.False(s.CanReact(Say(Channel.Party, Aria, "gg")));

        // Nobody can tell who reads these, not even with formatting turned on for them.
        s.FormatInGroups = true;
        s.SetParty([Aria]);
        foreach (var channel in Enum.GetValues<Channel>().Where(c => c is not (Channel.Tell or Channel.Party))) Assert.False(s.CanReact(Say(channel, Aria, "gg")), channel.ToString());
    }

    [Fact]
    public void Turned_off_reactions_are_neither_sent_nor_seen()
    {
        var s = Settings();
        s.SetListed(Aria, true);
        var book = new ChatBook(s);
        book.Add(Tell(Aria, "hi"));
        var unread = book.With(Aria).Unread;
        s.ShowReactions = false;
        Assert.False(s.CanReact(book.With(Aria).Lines[0]));
        // To a known message, and to one from before.
        Assert.False(book.Add(Tell(Aria, Reactions.Write("heart", "hi", false))));
        Assert.False(book.Add(Tell(Aria, Reactions.Write("heart", "long ago", false))));
        Assert.Single(book.With(Aria).Lines);
        Assert.Equal(unread, book.With(Aria).Unread);
        // It opens nobody's tab.
        Assert.False(book.Add(Tell(Nell, Reactions.Write("heart", "long ago", false))));
        Assert.DoesNotContain(book.Sidebar(), c => c.With == Nell);
        Assert.False(book.Add(Say(Channel.Party, Nell, Reactions.Write("heart", "gg", false))));
        Assert.True(book.Add(Tell(Aria, "Reacted badly to \"hi\"")));
        // Turned on again, the ones that came meanwhile are there.
        s.ShowReactions = true;
        Assert.Equal([Aria], book.With(Aria).Lines[0].Reactions["heart"]);
    }

    [Fact]
    public void Reactions_in_a_group_chat_need_someone_who_joined()
    {
        var s = Settings();
        s.SignIn(Me);
        var group = s.NewGroup([Aria, Nell]);
        (group.Code, group.As) = ("K7QF2", Me.Key);
        var line = new ChatLine { Channel = Channel.Tell, Player = Me, Own = true, Group = "K7QF2", Runs = [new("hi")] };
        s.SetListed(Aria, true);
        Assert.False(s.CanReact(line));
        group.Joined.Add(Aria.Key);
        Assert.True(s.CanReact(line));
    }

    [Fact]
    public void Reaction_to_something_unknown_stays_readable()
    {
        var book = new ChatBook(Settings());
        book.Add(Say(Channel.Party, Nell, "gg"));
        Assert.True(book.Add(Tell(Aria, "Reacted :heart: to \"gg\"")));
        Assert.Single(book.With(Aria).Lines);
    }

    [Fact]
    public void Party_reactions_stay_in_their_channel()
    {
        var settings = Settings();
        var book = new ChatBook(settings);
        book.Add(Say(Channel.Party, Nell, "gg"));
        book.Add(Say(Channel.Say, Nell, "gg"));
        Assert.False(book.Add(Say(Channel.Party, Aria, "Reacted :tada: to \"gg\"")));
        Assert.Single(book.Tab(settings.Tabs[0]).Lines[0].Reactions);
        Assert.Empty(book.Tab(settings.Tabs[0]).Lines[1].Reactions);
    }

    [Fact]
    public void Plain_text_is_what_the_game_can_show()
    {
        Assert.All(Plain.Known, n => Assert.Equal(n, Emoji.Find(n)?.Name));
        Assert.Equal("Plan for tonight - first turn 3 - then maps", Plain.Text("Plan for **tonight**\n- `first` turn 3\n\n- then __maps__"));
        Assert.Equal("*waves* hi :) see you \u2665", Plain.Text("*waves* hi\U0001F642see you :heart:"));
        Assert.Equal("(pizza)? :D :D!", Plain.Text(":pizza:? \U0001F604\U0001F604!"));
        Assert.Equal("Bella of course~ \u2665 5 * 3 * 2 some_file_name (*^_^*) 12:30:45", Plain.Text("Bella of course~ \u2665 5 * 3 * 2 some_file_name (*^_^*) 12:30:45"));
        Assert.Equal("a \u2665", Emoji.ToCodes("a \u2665"));
    }

    [Fact]
    public void Every_reaction_reads_back_as_the_same_emoji() =>
        Assert.All(Emoji.All, e => Assert.Equal(e.Name, Reactions.Read(Reactions.Write(e.Name, "gg", false))?.Emoji));

    [Fact]
    public void Old_reactions_still_find_their_message()
    {
        var book = new ChatBook(Settings());
        book.Add(Tell(Aria, "**so** good :heart:"));
        Assert.False(book.Add(Tell(Aria, "Reacted :tada: to \"**so** good :heart:\"", own: true)));
        Assert.False(book.Add(Tell(Aria, Reactions.Write("+1", "**so** good :heart:", false), own: true)));
    }

    [Fact]
    public void Formatting_only_goes_to_people_who_wrote_with_the_mark()
    {
        var s = Settings();
        const string text = "**hi**\nyou two";
        Assert.Equal(["/tell Aria Starling@Cactuar hi you two"], s.Lines(Outgoing.Prefix(Aria), text));
        Assert.True(s.Learn(new ChatLine { Channel = Channel.Tell, With = Aria, Player = Aria, Marked = true }));
        Assert.False(s.Learn(new ChatLine { Channel = Channel.Tell, With = Aria, Player = Me, Own = true, Marked = false }));
        Assert.False(s.Learn(new ChatLine { Channel = Channel.Tell, With = Aria, Player = Aria }));
        Assert.Equal(["/tell Aria Starling@Cactuar **hi** // you two"], s.Lines(Outgoing.Prefix(Aria), text));
        // Also when the address was typed in another tab.
        Assert.Equal(["/t Aria Starling@Cactuar **hi** // you two"], s.Lines("/p ", "/t Aria Starling@Cactuar " + text));
        Assert.Equal(["/r hi you two"], s.Lines("/p ", "/r " + text));
        Assert.Equal(["/party hi you two"], s.Lines(Outgoing.Prefix(Channel.Party), text));
        s.FormatInGroups = true;
        Assert.Equal(["/freecompany **hi** // you two"], s.Lines(Outgoing.Prefix(Channel.FreeCompany), text));
        Assert.Equal(["/party hi you two"], s.Lines(Outgoing.Prefix(Channel.Party), text));
        Assert.Equal(["/say hi you two"], s.Lines(Outgoing.Prefix(Channel.Say), text));
        s.EditPerson(Aria, p => p.Format = FormatRule.Never);
        Assert.Equal(["/tell Aria Starling@Cactuar hi you two"], s.Lines(Outgoing.Prefix(Aria), text));
        s.EditPerson(Aria, p => p.Format = FormatRule.Automatic);
        Assert.False(s.Learn(new ChatLine { Channel = Channel.Tell, With = Aria, Player = Aria, Marked = false }));
        Assert.True(s.Formats(Outgoing.Prefix(Aria)));
        s.SetListed(Aria, false);
        Assert.True(s.Learn(new ChatLine { Channel = Channel.Tell, With = Aria, Player = Aria, Marked = false }));
        s.Unlist();
        Assert.False(s.Formats(Outgoing.Prefix(Aria)));
        // A quote is only recognized word for word, so it is not made plain a second time.
        s.FindOthers = false;
        var reaction = Reactions.Write("tada", "\"_a_\" ***", false);
        Assert.Equal([Outgoing.Prefix(Aria) + reaction], s.Lines(Outgoing.Prefix(Aria), reaction));
    }

    [Fact]
    public void Party_chat_keeps_its_formatting_only_while_everyone_there_has_ModernChat()
    {
        var s = Settings();
        bool Party(params PlayerId[]? people)
        {
            s.SetParty(people);
            return s.Formats(Outgoing.Prefix(Channel.Party)) && s.Formats("/p ");
        }

        s.SetListed(Aria, true);
        Assert.True(Party(Aria));
        Assert.False(Party(Aria, Nell));
        Assert.False(Party());
        Assert.False(Party(null));
        s.EditPerson(Nell, p => p.Format = FormatRule.Always);
        Assert.True(s.HasModernChat(Nell));
        Assert.True(Party(Aria, Nell));
        s.EditPerson(Aria, p => p.Format = FormatRule.Never);
        Assert.False(Party(Aria, Nell));
        s.EditPerson(Aria, p => p.Format = FormatRule.Automatic);
        // Without looking anyone up, only those set by hand count.
        s.FindOthers = false;
        Assert.False(Party(Aria, Nell));
        Assert.True(Party(Nell));
    }

    [Fact]
    public void The_mark_comes_off_again()
    {
        foreach (var gap in (string[])["  ", "\u3000", "\u00A0"])
            foreach (var (text, at) in ((string, int)[])[("hi there you", 2), ("wait. what now", 10), ("a // b c", 6), ("look https://a.b c", 4), (Reactions.Write("heart", "gg all", false), 7)])
            {
                var runs = Links.Find(text[..at] + gap + text[(at + 1)..]).ToList();
                Assert.True(Mark.Take(runs));
                Assert.Equal(text, string.Concat(runs.Select(r => r.Text)));
                Assert.False(Mark.Take(runs));
            }

        Assert.Null(Mark.Has("hello"));
        Assert.Null(Mark.Has("Hello.  you"));
        Assert.False(Mark.Take([new("the "), new("Odd  Shoes", LinkKind.Item, "1")]));
    }

    [Fact]
    public void Other_plugins_find_their_words_in_direct_messages()
    {
        var s = Settings();
        string Sent() => Outgoing.Body(Assert.Single(s.Lines(Outgoing.Prefix(Aria), "Good morning")));
        Assert.Equal("Good morning", Sent());
        foreach (var listed in new[] { false, true })
        {
            s.SetListed(Aria, listed);
            Assert.Equal("Good morning", Sent());
        }
    }

    [Fact]
    public void People_who_once_agreed_keep_full_formatting()
    {
        var s = Settings();
        s.Confirmed.Add(Aria.Key);
        s.Learn(new ChatLine { Channel = Channel.Tell, With = Aria, Player = Aria, Marked = false });
        Assert.True(s.Formats(Outgoing.Prefix(Aria)));
    }

    [Fact]
    public void Wrapped_text_keeps_its_own_line_breaks()
    {
        var wrap = new SoftWrap();
        (string Text, int Cursor) Fit(string text, int cursor, float width = 10) => wrap.Fit(text, cursor, width, 1, _ => 1);
        Assert.Equal(("hello big \nworld", 16), Fit("hello big world", 15));
        Assert.Equal("hello big world", wrap.Plain("hello big \nworld"));
        // Typing in front of the break, and a real one behind it.
        Assert.Equal("hello bigxy world", wrap.Plain("hello bigxy \nworld"));
        Assert.Equal(("hello \nbigxy \nworld\nyo", 12), Fit("hello bigxy \nworld\nyo", 11));
        Assert.Equal("hello bigxy world\nyo", wrap.Plain("hello \nbigxy \nworld\nyo"));
        // Backspace right after a break joins the words.
        Assert.Equal(("hello \nbigxyworld\nyo", 12), Fit("hello \nbigxy world\nyo", 13));
        Assert.Equal(("hello bigxyworld\nyo", 5), Fit("hello \nbigxyworld\nyo", 5, 100));
        Assert.Equal(("averyveryverylongword", 3), Fit("averyveryverylongword", 3));
        wrap.Reset();
        Assert.Equal("a \nb", wrap.Plain("a \nb"));
    }

    [Fact]
    public void Wrapping_never_changes_the_words()
    {
        var random = new Random(5);
        var wrap = new SoftWrap();
        var plain = "";
        var shown = "";
        for (var i = 0; i < 4000; i++)
        {
            // Types at the end, or takes the last letter off.
            var c = " \nabcdefgh"[random.Next(10)];
            if (random.Next(5) == 0 && plain.Length > 0 && shown.Length > 0 && plain[^1] == shown[^1]) (plain, shown) = (plain[..^1], shown[..^1]);
            else (plain, shown) = (plain + c, shown + c);
            (shown, var cursor) = wrap.Fit(shown, shown.Length, random.Next(5, 9), 1, _ => 1);
            Assert.Equal(shown.Length, cursor);
            Assert.Equal(plain, wrap.Plain(shown));
        }
    }

    [Fact]
    public void Colors_stay_readable_on_any_background()
    {
        var s = Settings();
        foreach (var back in (uint[])[0, 0xFFFFFF, 0x808080, 0x777777, 0xFF0000, 0x00FF00, 0x2B161B, 0xF1E7D0, 0x6A5ACD])
        {
            s.Background = back;
            Assert.True(Contrast.Between(Names.Color(s, Aria, Channel.Tell), back) >= 4.5f);
            Assert.All(Channels.All, c => Assert.True(Contrast.Between(Names.Fit(s, c.Color), back) >= 4.5f));
        }
    }

    [Fact]
    public void Channels_have_the_games_color_until_one_is_picked()
    {
        var s = Settings();
        Assert.Equal(0xD4FF7Fu, Names.Tint(s, Channel.Linkshell1));
        s.SetGameColors(new Dictionary<Channel, uint> { [Channel.Linkshell1] = 0x00FF00 });
        Assert.Equal((0x00FF00u, 0xD4FF7Fu), (Names.Tint(s, Channel.Linkshell1), Names.Tint(s, Channel.Linkshell2)));
        s.ChannelColors[Channel.Linkshell1] = 0xFF8800;
        Assert.Equal(0xFF8800u, Names.Tint(s, Channel.Linkshell1));
        // Saved by name and read back, without the game's.
        var saved = System.Text.Json.JsonSerializer.Serialize(s);
        Assert.Contains("\"Linkshell1\":16746496", saved);
        Assert.Equal(s.ChannelColors, System.Text.Json.JsonSerializer.Deserialize<ChatSettings>(saved)!.ChannelColors);
        s.ChannelColors.Remove(Channel.Linkshell1);
        Assert.Equal(0x00FF00u, Names.Tint(s, Channel.Linkshell1));
    }

    [Fact]
    public void Picked_channel_colors_stay_readable()
    {
        var s = Settings();
        foreach (var light in (bool[])[false, true])
            foreach (var color in (uint[])[0, 0x0000FF, 0x161A1F, 0xFFFFFF, 0xFFFF00])
            {
                (s.LightTheme, s.ChannelColors[Channel.Party]) = (light, color);
                Assert.True(Contrast.Between(Names.Tint(s, Channel.Party), s.Back) >= 4.5f);
            }
    }

    [Fact]
    public void Font_size_starts_from_the_old_setting()
    {
        var s = Settings();
        s.SetFont();
        Assert.Equal((11, 12), (s.FontSize, s.RpFontSize));
        // Sizes that were picked stay.
        (s.FontSize, s.RpFontSize) = (10, 16);
        s.SetFont();
        Assert.Equal((10, 16), (s.FontSize, s.RpFontSize));
        var scaled = new ChatSettings { FontScale = 1.2f };
        scaled.SetFont();
        Assert.Equal((13, 14), (scaled.FontSize, scaled.RpFontSize));

        // 0.8.3 had pixels.
        var pixels = new ChatSettings { FontSize = 12, RpFontSize = 15, FontPx = 16, RpFontPx = 24 };
        pixels.SetFont();
        Assert.Equal((12, 18), (pixels.FontSize, pixels.RpFontSize));
    }

    [Fact]
    public void Quotes_leave_out_placeholders() => Assert.Equal("look t 'here'", Reactions.Quote("look  <t> \"here\"\uE0BB"));

    [Fact]
    public void Names_keep_their_color_until_reshuffled()
    {
        var s = Settings();
        Assert.Equal(Names.Color(s, Aria, Channel.Say), Names.Color(s, Aria, Channel.Party));
        var before = Names.Color(s, Aria, Channel.Say);
        s.ColorSeed++;
        Assert.NotEqual(before, Names.Color(s, Aria, Channel.Say));
        s.EditPerson(Aria, p => p.Color = 0x123456);
        Assert.Equal(0x123456u, Names.Color(s, Aria, Channel.Say));
    }

    [Fact]
    public void Streamer_mode_wins_over_nicknames()
    {
        var s = Settings();
        s.EditPerson(Aria, p => p.Nickname = "Ari");
        Assert.Equal("Ari", Names.Display(s, Aria));
        s.StreamerMode = true;
        Assert.Equal("A. S.", Names.Display(s, Aria));
        Assert.Equal("A. S.", Names.Full(s, Aria));
    }

    [Theory]
    [InlineData(NameStyle.Full)]
    [InlineData(NameStyle.First)]
    [InlineData(NameStyle.Initials)]
    public void Menus_show_the_full_name_in_every_style(NameStyle style)
    {
        var s = Settings();
        (s.NameStyle, s.ShowWorld) = (style, false);
        Assert.Equal(Aria.Name, Names.Full(s, Aria));
        s.ShowWorld = true;
        Assert.Equal(Aria.Key, Names.Full(s, Aria));
        s.EditPerson(Aria, p => p.Nickname = "Ari");
        Assert.Equal($"Ari ({Aria.Key})", Names.Full(s, Aria));
        s.FullNamesInMenus = false;
        Assert.Equal("Ari", Names.Full(s, Aria));
        s.EditPerson(Aria, p => p.Nickname = "");
        Assert.Equal(Names.Display(s, Aria), Names.Full(s, Aria));
    }

    [Fact]
    public void Alerts_follow_the_rules()
    {
        var s = Settings();
        AlertContext free = new(false, false), fight = new(false, true), reading = new(true, false);
        Assert.NotNull(Alerts.For(Tell(Aria, "hi"), s, free));
        Assert.Null(Alerts.For(Tell(Aria, "hi", own: true), s, free));
        Assert.Null(Alerts.For(Tell(Aria, "hi"), s, fight));
        Assert.Null(Alerts.For(Tell(Aria, "hi"), s, reading));
        Assert.Null(Alerts.For(Say(Channel.Party, Aria, "hi"), s, free));
        s.EditPerson(Aria, p => { p.Alert = AlertRule.Always; p.Sound = 7; });
        Assert.Equal(7, Alerts.For(Say(Channel.Party, Aria, "hi"), s, fight)!.Sound);
        s.EditPerson(Aria, p => p.Alert = AlertRule.Never);
        Assert.Null(Alerts.For(Tell(Aria, "hi"), s, free));
        s.Keywords.Add("tank");
        Assert.NotNull(Alerts.For(Say(Channel.Shout, Nell, "need a TANK!"), s, free));
        Assert.Null(Alerts.For(Say(Channel.Shout, Nell, "tanking is fun"), s, free));
    }

    [Fact]
    public void Long_text_is_cut_at_spaces_within_the_limit()
    {
        var text = string.Join(' ', Enumerable.Repeat("wörd", 300));
        var lines = Outgoing.Lines(Outgoing.Prefix(Aria), text);
        Assert.True(lines.Count > 2);
        Assert.All(lines, l => { Assert.True(Outgoing.Bytes(l) <= 500); Assert.StartsWith("/tell Aria Starling@Cactuar wörd", l); });
        Assert.Equal(text, string.Join(' ', lines.Select((l, i) =>
        {
            Assert.EndsWith($"wörd ({i + 1}/{lines.Count})", l);
            return l["/tell Aria Starling@Cactuar ".Length..^" (1/9)".Length];
        })));
        Assert.Equal(new string('a', 900), string.Concat(Outgoing.Lines("/p ", new string('a', 900)).Select(l => l[3..^6])));
        Assert.Equal(["/p " + new string('a', 497)], Outgoing.Lines("/p ", new string('a', 497)));
        Assert.Equal(["/p " + new string('a', 489) + " (1/2)", "/p " + new string('a', 9) + " (2/2)"], Outgoing.Lines("/p ", new string('a', 498)));
    }

    [Fact]
    public void Long_text_after_a_channel_command_is_cut_too()
    {
        var text = string.Join(' ', Enumerable.Repeat("word", 150));
        Assert.All(Outgoing.Lines("/say ", "/p " + text), l => Assert.StartsWith("/p word", l));
        Assert.All(Outgoing.Lines("/say ", "/tell Aria Starling@Cactuar " + text), l => Assert.StartsWith("/tell Aria Starling@Cactuar word", l));
        Assert.Equal(2, Outgoing.Lines("/say ", "/p " + text).Count);
        Assert.Empty(Outgoing.Lines("/say ", "/unknown " + text));
        Assert.All(Outgoing.Lines("/say ", "/em " + text), l => Assert.Matches(@"^/em word .*\(./2\)$", l));
        Assert.Equal(["/em waves"], Outgoing.Lines("/say ", "/em waves"));
        Assert.Equal(["/p a // b"], Outgoing.Lines("/say ", "/p a\nb"));
    }

    [Fact]
    public void Cutting_keeps_formatting_and_drops_breaks_at_the_edge()
    {
        var lines = Outgoing.Lines("/p ", "**" + string.Join(' ', Enumerable.Repeat("word", 150)) + "**");
        Assert.All(lines, l => { Assert.StartsWith("/p **word", l); Assert.Matches(@"word\*\* \(./2\)$", l); Assert.True(Outgoing.Bytes(l) <= 500); });
        for (var n = 470; n < 490; n++)
            Assert.All(Outgoing.Lines("/p ", new string('a', n) + "\n\n" + new string('b', 100)), l => { Assert.DoesNotContain(" /", l); Assert.True(Outgoing.Bytes(l) <= 500); });
    }

    [Theory]
    [InlineData("a\nb", "a // b")]
    [InlineData("a\n\nb\r\nc", "a /// b // c")]
    [InlineData("\n a \n", "a")]
    public void Line_breaks_travel_as_slashes(string typed, string sent)
    {
        Assert.Equal(sent, Markdown.Join(typed));
        Assert.Equal(typed.Trim().ReplaceLineEndings("\n"), Markdown.Split(sent));
    }

    [Theory]
    [InlineData("**a** b", "a:Bold| b:None")]
    [InlineData("*a b* _c_", "a b:Italic| :None|c:Italic")]
    [InlineData("***a***", "a:Bold, Italic")]
    [InlineData("**a *b***", "a :Bold|b:Bold, Italic")]
    [InlineData("__a__ ~~b~~ `*c*`", "a:Underline| :None|b:Strike| :None|*c*:Code")]
    [InlineData("**a // b**", "a\nb:Bold")]
    [InlineData("(*^_^*) *_* 5 * 3 * 2 2*3*4 some_file_name :raised_hand: **open", "(*^_^*) *_* 5 * 3 * 2 2*3*4 some_file_name :raised_hand: **open:None")]
    [InlineData("https://a.b //x", "https://a.b //x:None")]
    public void Markdown_is_read(string text, string expected) =>
        Assert.Equal(expected, string.Join('|', Markdown.Parse([new(text)], true).Select(p => $"{p.Text}:{p.Style}")));

    [Fact]
    public void Links_keep_their_place_in_formatting()
    {
        Run item = new("A_b_c", LinkKind.Item, "1");
        var pieces = Markdown.Parse([new("**see "), item, new("** ok")], true);
        Assert.Equal([new("see ", TextStyle.Bold), new("A_b_c", TextStyle.Bold, item), new(" ok", TextStyle.None)], pieces);
    }

    [Fact]
    public void Typed_lines_are_cleaned()
    {
        Assert.Equal(["/party a // b :heart:"], Outgoing.Lines(Outgoing.Prefix(Channel.Party), "a\nb \u2764\uFE0F "));
        Assert.Equal(["/dance"], Outgoing.Lines("/say ", "/dance"));
        Assert.Empty(Outgoing.Lines("/say ", "  \n"));
    }

    [Theory]
    [InlineData(Channel.FreeCompany, "/dice", "/dice freecompany")]
    [InlineData(Channel.FreeCompany, " /DICE  20 ", "/dice freecompany 20")]
    [InlineData(Channel.Party, "/dice 6", "/dice party 6")]
    [InlineData(Channel.Alliance, "/dice", "/dice alliance")]
    [InlineData(Channel.PvpTeam, "/dice", "/dice pvpteam")]
    [InlineData(Channel.Linkshell3, "/dice", "/dice linkshell3")]
    [InlineData(Channel.CrossLinkshell8, "/dice 100", "/dice cwlinkshell8 100")]
    [InlineData(Channel.FreeCompany, "/dice p 20", "/dice p 20")]
    [InlineData(Channel.FreeCompany, "/random 20", "/random 20")]
    [InlineData(Channel.Echo, "/dice 20", null)]
    public void Dice_roll_where_the_tab_sends_to(Channel channel, string typed, string? sent)
    {
        var prefix = Outgoing.Prefix(channel);
        Assert.Equal(sent == null ? [] : [sent], Outgoing.Lines(prefix, typed));
        Assert.Equal(sent == null, Outgoing.NoDice(prefix, typed));
    }

    [Theory]
    [InlineData(Channel.Say, "/dice", Channel.Say)]
    [InlineData(Channel.Yell, "/dice 20", Channel.Yell)]
    [InlineData(Channel.Shout, "/dice", Channel.Shout)]
    [InlineData(Channel.NoviceNetwork, "/dice 20", Channel.NoviceNetwork)]
    [InlineData(Channel.Emote, "/dice 20", Channel.Say)]
    [InlineData(Channel.Say, "/dice p 20", null)]
    [InlineData(Channel.Say, "/random", null)]
    [InlineData(Channel.FreeCompany, "/dice 20", null)]
    public void The_game_answers_for_dice_where_it_has_none(Channel channel, string typed, Channel? from)
    {
        var line = Assert.Single(Outgoing.Lines(Outgoing.Prefix(channel), typed));
        if (from != null) Assert.Equal(typed, line);
        Assert.Equal(from, Outgoing.RollsIn(Outgoing.Prefix(channel), line));
    }

    [Fact]
    public void Dice_in_say_are_random_when_wanted()
    {
        var s = new ChatSettings();
        var say = Outgoing.Prefix(Channel.Say);
        Assert.Equal(["/random 20"], s.Lines(say, " /Dice  20"));
        Assert.Equal(["/random"], s.Lines(say, "/dice"));
        Assert.Equal(["/random 20"], s.Lines(Outgoing.Prefix(Channel.Emote), "/dice 20"));
        Assert.Equal(["/dice p 20"], s.Lines(say, "/dice p 20"));
        Assert.Equal(["/dice party 20"], s.Lines(Outgoing.Prefix(Channel.Party), "/dice 20"));
        Assert.Equal(["/dice"], s.Lines(Outgoing.Prefix(Channel.Yell), "/dice"));
        Assert.Equal(["/say hi"], s.Lines(say, "hi"));
        s.RandomInSay = false;
        Assert.Equal(["/dice 20"], s.Lines(say, "/dice 20"));
    }

    [Fact]
    public void Signs_of_the_game_are_cut_out_of_a_text()
    {
        // Two real places of the list, and one that is not used.
        byte[] Entry(params ushort[] numbers) => [.. numbers.Concat(new ushort[8 - numbers.Length]).SelectMany(BitConverter.GetBytes)];
        GameSigns.Read([.. "gftd0100"u8, 3, 0, 0, 0, 0, 0, 0, 0, .. Entry(54, 100, 0, 12, 20), .. Entry(55, 112, 0, 12, 20), .. Entry(73, 220, 20, 20, 20)]);
        try
        {
            Assert.Equal(GameSigns.Dice, GameSigns.Letter(73));
            Assert.Null(GameSigns.Letter(1));
            Assert.Null(GameSigns.Letter(0));
            var parts = GameSigns.Split("\uE040Random! \uE03E633\uE041").ToList();
            Assert.Equal(["\uE040", "Random! ", "\uE03E", "633", "\uE041"], parts.Select(p => p.Text));
            Assert.Equal([true, false, true, false, true], parts.Select(p => p.Sign != null));
            Assert.Equal((440, 381, 40, 40), parts[2].Sign is { } d ? (d.X, d.Y, d.Width, d.Height) : default);
            Assert.Equal(["a ", "\uE040", "Hello!", "\uE041", " b"], GameSigns.Split("a \uE040 Hello! \uE041 b").Select(p => p.Text));
            Assert.Equal(["plain"], GameSigns.Split("plain").Select(p => p.Text));
        }
        finally
        {
            GameSigns.Read([]);
        }
    }

    [Fact]
    public void Dice_never_leave_a_direct_message_or_group_chat_for_another_channel()
    {
        foreach (var prefix in (string[])[Outgoing.Prefix(Aria), ""])
        {
            Assert.Empty(Outgoing.Lines(prefix, "/dice 20"));
            Assert.True(Outgoing.NoDice(prefix, "/dice 20"));
            Assert.Equal(["/dice party 20"], Outgoing.Lines(prefix, "/dice party 20"));
            Assert.False(Outgoing.NoDice(prefix, "hello /dice"));
        }
    }

    private static readonly DateTimeOffset Clock = new(new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Local));

    [Fact]
    public void Lines_are_saved_as_readable_text()
    {
        void Same(ChatLine line, string expected)
        {
            Assert.Equal("[2026-01-02 03:04:05] " + expected, TextLog.Write(line));
            var read = TextLog.Read(TextLog.Write(line), line.Channel, Me)!;
            Assert.Equal((line.Time, line.Player, line.Speaker, line.Action, line.Own, line.Text), (read.Time, read.Player, read.Speaker, read.Action, read.Own, read.Text));
            Assert.Equal(line.Runs, read.Runs);
        }

        Same(new() { Time = Clock, Channel = Channel.Party, Player = Nell, Runs = [new("ready: "), new("https://a.b/c", LinkKind.Url, "https://a.b/c")] }, "Nell O'Dea@Gilgamesh: ready: https://a.b/c");
        Same(new() { Time = Clock, Channel = Channel.Emote, Player = Me, Own = true, Action = true, Runs = [new("waves")] }, "* Rowan Hale@Gilgamesh waves");
        Same(new() { Time = Clock, Channel = Channel.Npc, Speaker = "Old Merchant", Runs = [new("welcome")] }, "<Old Merchant> welcome");
        Same(new() { Time = Clock, Channel = Channel.Loot, Runs = [new("You obtain a "), new("Potion", LinkKind.Item, "4551"), new(".")] }, "-- You obtain a [Potion](item:4551).");
        Same(new() { Time = Clock, Channel = Channel.System, Runs = [new("The Active Help entry "), new("Retirement and Covering", LinkKind.Help, "212"), new(" has been added.")] }, "-- The Active Help entry [Retirement and Covering](help:212) has been added.");
        Same(new() { Time = Clock, Channel = Channel.System, Runs = [new("Quest", LinkKind.Quest, "66236"), new(" "), new("Feat", LinkKind.Achievement, "5"), new(" "), new("Weakness", LinkKind.Status, "43"), new(" "), new("Looking for one", LinkKind.Listing, "123456"), new(" "), new("Party Finder", LinkKind.PartyFinder, "")] },
            "-- [Quest](quest:66236) [Feat](achievement:5) [Weakness](status:43) [Looking for one](listing:123456) [Party Finder](partyfinder:)");
        Same(new() { Time = Clock, Channel = Channel.System, Runs = [new("Aria Starling@Cactuar: <not a name>")] }, "-- Aria Starling@Cactuar: <not a name>");
        Assert.Null(TextLog.Read("[2026-01-02 03:0", Channel.Say, Me));
    }

    [Fact]
    public void Rp_window_has_what_someone_said_and_did_in_order()
    {
        var s = Settings();
        var book = new ChatBook(s);
        ChatLine At(double minutes, Channel channel, PlayerId? who, string text, PlayerId? with = null) =>
            new() { Time = Clock.AddMinutes(minutes), Channel = channel, Player = who, With = with, Own = who == Me, Runs = [new(text)] };
        // Saved lines, from before RP mode was turned on. The game's own emotes come back without a player.
        ChatLine[] tells = [At(2, Channel.Tell, Aria, "tell", Aria), At(5, Channel.Tell, Me, "answer", Aria)];
        book.Restore(Aria, tells);
        book.RestoreTabs([At(1, Channel.Say, Aria, "say"), At(3, Channel.Emote, Aria, "waves"), At(4, Channel.Emote, null, $"{Aria.Name} smiles."), At(4.5, Channel.Say, Nell, "someone else"),
            At(6, Channel.Say, Me, "mine"), At(7, Channel.Party, Aria, "party"), At(8, Channel.FreeCompany, Aria, "company"), At(300, Channel.Say, Me, "to other people"), .. tells]);
        string[] Shown() => book.Rp(Aria).Lines.Select(l => l.Text).ToArray();
        Assert.Equal(["say", "tell", "waves", $"{Aria.Name} smiles.", "answer", "mine", "party"], Shown());

        var live = book.Rp(Aria);
        book.Add(Say(Channel.Say, Aria, "live"));
        book.Add(Say(Channel.Say, Nell, "no"));
        book.Add(new() { Channel = Channel.Tell, Player = Aria, With = Aria, Runs = [new("live tell")] });
        Assert.Same(live, book.Rp(Aria));
        Assert.Equal(["live", "live tell"], Shown()[^2..]);
        Assert.Equal(1, book.With(Aria).Unread);

        s.EditPerson(Aria, p => p.RpHidden = RpLines.Tell);
        Assert.Equal(["say", "waves", $"{Aria.Name} smiles.", "mine", "party", "live"], Shown());
        s.EditPerson(Aria, p => p.RpHidden = RpLines.Say | RpLines.Emote | RpLines.Party);
        Assert.Equal(["tell", "answer", "live tell"], Shown());
    }

    [Fact]
    public void Group_chat_has_everyone_in_it_and_nobody_else()
    {
        var s = Settings();
        var book = new ChatBook(s);
        ChatLine From(Channel channel, PlayerId who, string text, PlayerId? with = null) => new() { Channel = channel, Player = who, With = with, Own = who == Me, Runs = [new(text)] };
        book.Add(From(Channel.Say, Aria, "say"));
        book.Add(From(Channel.Tell, Nell, "tell", Nell));
        book.Add(From(Channel.Party, Me, "mine"));
        var other = new PlayerId("Some Body", "Siren");
        book.Add(From(Channel.Party, other, "other"));
        book.Add(From(Channel.Tell, other, "other tell", other));
        var group = s.NewGroup([Aria, Nell]);
        string[] Shown() => book.Tab(group).Lines.Select(l => l.Text).ToArray();
        // Only the group chat itself at first.
        Assert.Empty(Shown());
        group.Channels.UnionWith([Channel.Say, Channel.Emote, Channel.Party]);
        book.ResetTab(group);
        // Direct messages stay between two people.
        Assert.Equal(["say", "mine"], Shown());
        Assert.Equal(Channel.Party, group.SendTo);
        Assert.Equal("Group Chat 2", s.NewGroup([Aria]).Name);

        book.Add(From(Channel.Party, Nell, "party"));
        book.Add(From(Channel.Shout, Nell, "shout"));
        book.Add(From(Channel.Say, other, "no"));
        book.Add(From(Channel.Say, Me, "live"));
        book.Add(From(Channel.Tell, Me, "to other", other));
        Assert.Equal(["say", "mine", "party", "live"], Shown());

        group.Channels.Remove(Channel.Say);
        s.AddTo(group, other);
        book.ResetTab(group);
        Assert.Equal(["mine", "other", "party"], Shown());
        group.Alert = true;
        var context = new AlertContext(false, false);
        s.AlertOnDirectMessages = false;
        Assert.NotNull(Alerts.For(From(Channel.Party, Nell, "hi"), s, context));
        Assert.Null(Alerts.For(From(Channel.Party, new("No Body", "Siren"), "hi"), s, context));
    }

    [Fact]
    public void Messages_that_fail_are_noticed()
    {
        var watch = new TellWatch();
        var now = new DateTime(2026, 1, 1);
        watch.Sent("g", 1, Aria, now);
        Assert.Equal("g", watch.Shown(Aria));
        Assert.Null(watch.Shown(Aria));
        watch.Sent("g", 1, Nell, now.AddSeconds(1.5));
        Assert.Null(watch.Error("You can't do that.", now.AddSeconds(2)));
        Assert.Equal(new("g", Nell, "Message to Nell O'Dea could not be sent."), watch.Error("Message to Nell O'Dea could not be sent.", now.AddSeconds(2)));
        // The next part of the same message fails as well, which was said already.
        watch.Sent("g", 1, Nell, now.AddSeconds(4.5));
        Assert.Null(watch.Error("Message to Nell O'Dea could not be sent.", now.AddSeconds(5)));
        watch.Sent("g", 2, Aria, now.AddSeconds(6));
        Assert.Equal(Aria, watch.Error("Unable to send /tell. Recipient is in a restricted area.", now.AddSeconds(6.3))!.To);
        watch.Sent("g", 3, Aria, now.AddSeconds(20));
        Assert.Empty(watch.Check(now.AddSeconds(25)));
        Assert.Equal(Aria, Assert.Single(watch.Check(now.AddSeconds(31))).To);
        Assert.Empty(watch.Check(now.AddSeconds(60)));
    }

    [Fact]
    public void Outside_a_field_zone_only_what_the_game_says_counts_as_failed()
    {
        var watch = new TellWatch();
        var now = new DateTime(2026, 1, 1);
        watch.Sent("g", 1, Nell, now, field: false);
        Assert.Equal(new("g", Nell, "Message to Nell O'Dea could not be sent.", false), watch.Error("Message to Nell O'Dea could not be sent.", now.AddSeconds(1)));
        // Shown as sent first, and then not.
        watch.Sent("g", 2, Nell, now.AddSeconds(5), field: false);
        watch.Shown(Nell);
        Assert.NotNull(watch.Error("Message to Nell O'Dea could not be sent.", now.AddSeconds(6)));
        watch.Sent("g", 3, Nell, now.AddSeconds(20), field: false);
        Assert.Empty(watch.Check(now.AddSeconds(31)));
        Assert.Null(watch.Error("Message to Nell O'Dea could not be sent.", now.AddSeconds(32)));
    }

    [Fact]
    public void A_note_about_a_failed_message_is_in_the_direct_messages_and_their_rp_window()
    {
        var book = new ChatBook(Settings());
        book.Add(new() { Channel = Channel.Tell, Player = Me, With = Nell, Own = true, Runs = [new("hi")] });
        var story = book.Rp(Nell);
        book.Note(Nell, "Message to Nell O'Dea could not be sent.");
        Assert.Equal(Channel.Error, book.With(Nell).Lines[^1].Channel);
        Assert.Equal("Message to Nell O'Dea could not be sent.", book.With(Nell).Lines[^1].Text);
        Assert.Same(book.With(Nell).Lines[^1], story.Lines[^1]);
        Assert.Empty(book.With(Aria).Lines);
    }

    [Fact]
    public void Own_party_chatter_stays_out_of_an_old_group_chat()
    {
        var s = Settings();
        var group = s.NewGroup([Aria]);
        group.Channels.UnionWith([Channel.Say, Channel.Party]);
        var book = new ChatBook(s);
        book.Tab(group);
        book.Add(Say(Channel.Party, Nell, "raid"));
        book.Add(new() { Channel = Channel.Party, Player = Me, Own = true, Runs = [new("pulling")] });
        Assert.Empty(book.Tab(group).Lines);
        book.IsReading = c => c.Id == group.Id;
        book.Add(new() { Channel = Channel.Say, Player = Me, Own = true, Runs = [new("hello there")] });
        Assert.Equal("hello there", Assert.Single(book.Tab(group).Lines).Text);
        Assert.Equal(["/em waves"], Outgoing.Lines(Outgoing.Prefix(Channel.Emote), "waves"));
    }

    [Fact]
    public void Say_of_people_in_rp_mode_outlives_a_busy_place()
    {
        var root = Directory.CreateTempSubdirectory("modernchat").FullName;
        try
        {
            var log = new ChannelLog(root) { Always = new HashSet<PlayerId> { Aria } };
            log.Open(Me);
            log.Add(Say(Channel.Say, Nell, "stranger"));
            log.Add(Say(Channel.Say, Aria, "scene"));
            for (var i = 0; i < 3000; i++) log.Add(Say(Channel.Say, Nell, "shout" + i));
            log.Flush();
            var loaded = new ChannelLog(root) { Always = log.Always }.Open(Me);
            Assert.Equal(501, loaded.Count);
            Assert.Equal("scene", loaded[0].Text);
            Assert.Equal(500, new ChannelLog(root).Open(Me).Count);

            var book = new ChatBook(Settings()) { Always = log.Always };
            book.RestoreTabs(loaded);
            Assert.Equal("scene", Assert.Single(book.Rp(Aria).Lines).Text);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void Colors_stay_with_their_words()
    {
        Run[] runs = [new("[Doll] ", Color: 0xF2A0C8), new("**all** done", Color: 0x80C0FF), new("Potion", LinkKind.Item, "4551", 0x00FF00), new(" ok")];
        Assert.Equal(["[Doll] :F2A0C8", "all:80C0FF", " done:80C0FF", "Potion:FF00", " ok:"], Markdown.Parse(runs, true).Select(p => $"{p.Text}:{p.Color:X}"));
        var line = new ChatLine { Time = Clock, Channel = Channel.System, Runs = runs };
        Assert.Equal(runs, TextLog.Read(TextLog.Write(line), Channel.System, Me)!.Runs);
        // Dark blue on nearly black becomes readable, a color that already is stays.
        Assert.True(Contrast.Between(Names.FitTo(0x000080, 0x101418), 0x101418) >= Contrast.Readable);
        Assert.Equal(0xF2A0C8u, Names.FitTo(0xF2A0C8, 0x101418));
    }

    [Fact]
    public void Each_channel_keeps_its_last_500()
    {
        var root = Directory.CreateTempSubdirectory("modernchat").FullName;
        try
        {
            var log = new ChannelLog(root);
            Assert.Empty(log.Open(Me));
            log.Add(Say(Channel.FreeCompany, Nell, "quiet"));
            for (var i = 0; i < 1300; i++) log.Add(new() { Time = Clock.AddSeconds(i), Channel = Channel.Say, Player = Aria, Runs = [new($"n{i}")] });
            log.Flush();
            Assert.Equal(500, File.ReadAllLines(Directory.GetFiles(root, "Say.txt", SearchOption.AllDirectories).Single()).Length);
            log.Add(Say(Channel.Say, Aria, "last"));

            // Another character starts empty, and what was waiting for this one is written first.
            Assert.Empty(log.Open(Aria));
            var loaded = new ChannelLog(root).Open(Me);
            Assert.Equal(501, loaded.Count);
            Assert.Equal("n801", loaded[0].Text);

            var book = new ChatBook(Settings());
            book.Add(Say(Channel.Say, Nell, "live"));
            for (var i = 0; i < 6000; i++) book.Add(new() { Channel = Channel.Battle, Runs = [new("hit")] });
            book.RestoreTabs(loaded.Append(Tell(Nell, "dm")));
            var general = book.Tab(Settings().Tabs[0]);
            Assert.Equal("live", general.Lines[^1].Text);
            Assert.Equal(1, general.Unread);
            Assert.Contains(general.Lines, l => l.Text == "quiet");
            Assert.Contains(general.Lines, l => l.Text == "dm");
            Assert.Equal(500, general.Lines.Count(l => l.Channel == Channel.Say));

            log.Open(Me);
            log.Delete();
            Assert.Empty(new ChannelLog(root).Open(Me));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void Recent_people_are_in_order_of_the_last_message()
    {
        var book = new ChatBook(Settings());
        book.Add(Tell(Nell, "a", time: Clock.AddMinutes(5)));
        book.Remember([(Aria, Clock.AddMinutes(1)), (Nell, Clock)]);
        Assert.Equal([Nell, Aria], book.Recent().Select(r => r.Player));
        book.Add(Tell(Aria, "b", own: true, time: Clock.AddMinutes(9)));
        Assert.Equal([Aria, Nell], book.Recent().Select(r => r.Player));
        book.Forget(Aria);
        Assert.Equal([Nell], book.Recent().Select(r => r.Player));
    }

    [Fact]
    public void A_refresh_never_empties_the_friend_list()
    {
        var now = Clock.UtcDateTime;
        var list = new FriendList();
        Assert.True(list.Offer([new(Aria, false), new(Nell, false)], false, now));
        Assert.False(list.Offer([], false, now));
        Assert.False(list.Offer([new(Aria, true)], false, now));
        Assert.False(list.Offer([], true, now));
        Assert.Equal(2, list.Friends.Count);
        Assert.True(list.Offer([new(Aria, false), new(Nell, true, 3)], true, now));
        Assert.Equal([new Friend(Nell, true, 3), new Friend(Aria, false)], list.Friends);
        Assert.True(list.Offer([new(Aria, true)], true, now));
        Assert.Equal([new Friend(Aria, true)], list.Friends);
    }

    [Fact]
    public void Friends_are_asked_for_only_while_wanted()
    {
        var now = Clock.UtcDateTime;
        DateTime At(double seconds) => now.AddSeconds(seconds);
        var list = new FriendList();
        Assert.False(list.ShouldAsk(now, false));
        list.Want(now);
        Assert.True(list.ShouldAsk(now, false));
        list.Asked(now);
        Assert.False(list.ShouldAsk(At(0.5), false));
        list.Offer([new(Aria, true)], true, At(0.6));
        list.Want(At(0.9));
        list.Want(At(1.8));
        Assert.False(list.ShouldAsk(At(1.8), false));

        // Again every fifteen seconds while it stays open, and at once when it is opened again.
        for (var t = 2.0; t < 15; t += 0.5)
        {
            list.Want(At(t));
            Assert.False(list.ShouldAsk(At(t), false));
        }

        list.Want(At(15));
        Assert.True(list.ShouldAsk(At(15), false));
        list.Asked(At(15));
        list.Offer([new(Aria, true)], true, At(16));
        Assert.False(list.ShouldAsk(At(60), false));
        list.Want(At(60));
        Assert.True(list.ShouldAsk(At(60), false));
    }

    [Fact]
    public void Friends_are_asked_for_again_after_a_refusal_or_silence()
    {
        var now = Clock.UtcDateTime;
        var list = new FriendList();
        list.Want(now, during: TimeSpan.FromMinutes(1));
        list.Asked(now);
        list.Refused();
        Assert.False(list.ShouldAsk(now.AddSeconds(1), false));
        Assert.True(list.ShouldAsk(now.AddSeconds(3), false));
        list.Asked(now.AddSeconds(3));
        Assert.False(list.ShouldAsk(now.AddSeconds(14), false));
        Assert.Equal(FriendStatus.NoAnswer, list.Status);
        Assert.True(list.ShouldAsk(now.AddSeconds(18), false));
        Assert.False(list.ShouldAsk(now.AddSeconds(18), true));
        Assert.Equal(FriendStatus.Blocked, list.Status);
        Assert.True(list.ShouldAsk(now.AddSeconds(19), false));
    }

    [Fact]
    public void Group_names_come_from_the_filter()
    {
        var names = FriendGroups.Read(["All Friends", "None", "★Raid team", "● Group 2", "▲", "♣FC"]);
        Assert.Equal(new() { [1] = "Raid team", [2] = "Group 2", [7] = "FC" }, names);
    }

    [Fact]
    public void A_closed_tab_does_not_alert()
    {
        var s = Settings();
        s.Tabs[1].Alert = true;
        var line = Say(Channel.Party, Nell, "hi");
        Assert.NotNull(Alerts.For(line, s, new(false, false)));
        s.Tabs[1].Closed = true;
        Assert.Null(Alerts.For(line, s, new(false, false)));
    }

    [Fact]
    public void Old_history_files_become_text()
    {
        var root = Directory.CreateTempSubdirectory("modernchat").FullName;
        try
        {
            var folder = Directory.CreateDirectory(Path.Combine(root, Me.Key)).FullName;
            var old = Path.Combine(folder, Aria.Key + ".jsonl");
            File.WriteAllText(old, """
                {"Time":"2026-01-02T03:04:05.123+00:00","Channel":"Tell","Player":{"Name":"Aria Starling","World":"Cactuar"},"With":{"Name":"Aria Starling","World":"Cactuar"},"Runs":[{"Text":"hello"}]}
                {"broken
                """);
            var history = new History(root);
            history.Append(Me, Tell(Aria, "newer"));
            history.Convert(Me);
            Assert.False(File.Exists(old));
            Assert.Equal(["hello", "newer"], history.Load(Me, Aria).Select(l => l.Text));
            Assert.Equal([Aria], history.Recent(Me).Select(r => r.Player));
            Assert.EndsWith("Aria Starling@Cactuar.txt", Directory.GetFiles(root, "*", SearchOption.AllDirectories).Single());
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void History_round_trips_and_searches()
    {
        var root = Directory.CreateTempSubdirectory("modernchat").FullName;
        try
        {
            var history = new History(root);
            var line = new ChatLine { Time = Clock, Channel = Channel.Tell, With = Nell, Player = Nell, Runs = [new("look "), new("Potion", LinkKind.Item, "4551")] };
            history.Append(Me, line);
            history.Append(Me, Tell(Nell, Reactions.Write("heart", line.Text, false), own: true));
            history.Append(Me, Tell(Aria, "no match"));
            File.AppendAllText(Directory.GetFiles(root, "Nell*", SearchOption.AllDirectories).Single(), "{broken\n");

            var loaded = history.Load(Me, Nell);
            Assert.Equal(2, loaded.Count);
            Assert.Equal(line.Runs, loaded[0].Runs);
            Assert.Equal(line.Time, loaded[0].Time);
            var book = new ChatBook(Settings());
            book.Add(Tell(Nell, "live"));
            book.Restore(Nell, loaded);
            Assert.Equal(["look Potion", "live"], book.With(Nell).Lines.Select(l => l.Text));
            Assert.Single(book.With(Nell).Lines[0].Reactions);

            Assert.Equal(Nell, Assert.Single(history.Search(Me, new("potion", []))).With);
            Assert.Empty(history.Search(Aria, new("potion", [])));
            Assert.Equal(2, history.Recent(Me).Count);
            history.Delete(Me, Nell);
            Assert.Empty(history.Load(Me, Nell));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void Finds_links_without_closing_punctuation() =>
        Assert.Equal([new("see "), new("https://a.com/b", LinkKind.Url, "https://a.com/b"), new(").")], Links.Find("see https://a.com/b)."));

    private static Speller Spelling(ChatSettings? settings = null, params string[] names)
    {
        Speller.Prepare();
        return new Speller(settings ?? new ChatSettings(), () => names);
    }

    private static string Wrong(string text, Speller? speller = null, int cursor = -1) => string.Join(' ', (speller ?? Spelling()).Check(text, cursor).Select(m => m.Word));

    [Theory]
    [InlineData("I definately recieved teh letter", "definately recieved teh")]
    [InlineData("don't you'd we\u2019ll they've who'd it's Aria's o'clock", "")]
    [InlineData("im gonna afk brb lol tyvm glhf uwu", "")]
    [InlineData("sooooo good hahaha haha hehe bahaha hmmmm awww", "")]
    [InlineData("W-what? th-that is my colour, realise it, doin' nothin'", "")]
    [InlineData("see https://exampel.com/wrod or www.wrod.com :wavve: `cdoe` <tt>", "")]
    [InlineData("/gearsett chnage", "chnage")]
    [InlineData("*itallic* **bold** ~~strikke~~", "itallic strikke")]
    [InlineData("\u3053\u3093\u306b\u3061\u306f \u00fcber caf\u00e9 3rd 10k T_T xD o/ :D", "")]
    [InlineData("the paladin healed our Lalafell at the aetheryte in Limsa Lominsa, Ul'dah and Mor Dhona", "Mor Dhona")]
    [InlineData("a\nb wrod\nmispelled", "wrod mispelled")]
    public void Misspelled_words_are_found(string text, string wrong) => Assert.Equal(wrong, Wrong(text));

    [Fact]
    public void Names_game_words_and_own_words_are_right()
    {
        var settings = new ChatSettings();
        var speller = Spelling(settings, "Zyx Qwertan");
        Assert.Equal("Blorpt Dhona", Wrong("Zyx's Blorpt met qwertan in Dhona", speller));
        speller.Learn(["Mor Dhona"]);
        speller.Add("blorpt");
        Assert.Equal("", Wrong("Zyx's Blorpt met qwertan in Dhona", speller));
        Assert.Equal(["blorpt"], settings.Words);
        settings.SpellCheck = false;
        Assert.Equal("", Wrong("wrod", speller));
    }

    [Fact]
    public void The_word_being_typed_is_left_alone()
    {
        Assert.Equal("", Wrong("so tomm", cursor: 7));
        Assert.Equal("tomm", Wrong("so tomm ", cursor: 8));
    }

    [Theory]
    [InlineData("teh", "the")]
    [InlineData("recieve", "receive")]
    [InlineData("definately", "definitely")]
    [InlineData("tommorow", "tomorrow")]
    [InlineData("Seperate", "Separate")]
    [InlineData("alot", "a lot")]
    [InlineData("dont", "don't")]
    [InlineData("didnt", "didn't")]
    [InlineData("wierd", "weird")]
    [InlineData("becuase", "because")]
    [InlineData("untill", "until")]
    [InlineData("thier", "their")]
    [InlineData("beleive", "believe")]
    [InlineData("adn", "and")]
    [InlineData("whta", "what")]
    [InlineData("freind's", "friend's")]
    [InlineData("neccessary", "necessary")]
    [InlineData("litle", "little")]
    [InlineData("oppurtunity", "opportunity")]
    public void The_likeliest_word_comes_first(string typed, string meant) => Assert.Equal(meant, Speller.Suggest(typed)[0]);

    [Theory]
    [InlineData("/em waves", "*waves*")]
    [InlineData(" /EMOTE  smiles\nand sits ", "*smiles*\n*and sits*")]
    [InlineData("/em waves *slowly* at **you**", "*waves slowly at **you***")]
    [InlineData("/em", "")]
    [InlineData("/embrace", null)]
    [InlineData("/p hi", null)]
    [InlineData("she used /em once", null)]
    public void Emotes_can_go_out_as_italics(string typed, string? sent) => Assert.Equal(sent, Outgoing.Italics(typed));

    [Fact]
    public void Italic_emotes_stay_italic_when_they_are_cut()
    {
        var lines = Outgoing.Lines("/tell Nell Ashdown@Gilgamesh ", Outgoing.Italics("/em " + string.Join(' ', Enumerable.Repeat("walks", 150)))!, _ => false);
        Assert.True(lines.Count > 1);
        Assert.All(lines, l => Assert.Matches(@"^/tell Nell Ashdown@Gilgamesh \*walks.*walks\* \(\d/\d\)$", l));
    }

    [Theory]
    [InlineData("*waves at **you***", "0-17* 10-15**")]
    [InlineData("*waves at **you** slowly*", "0-24* 10-15**")]
    [InlineData("*a **b** c **d***", "0-16* 3-6** 11-14**")]
    [InlineData("*a **b c*", "0-8*")]
    public void Bold_can_be_inside_italics(string text, string spans) =>
        Assert.Equal(spans, string.Join(' ', Markdown.Find(text).Select(s => $"{s.Open}-{s.Close}{s.Mark}")));

    [Fact]
    public void Italic_marks_are_not_sent_alone()
    {
        Assert.Equal("*waves*", Outgoing.Italics("/em *waves*"));
    }

    [Fact]
    public void Game_windows_are_cut_out_of_the_chat()
    {
        var chat = new Box(0, 0, 10, 10);
        Box[] holes = [new(5, -5, 20, 5), new(2, 3, 7, 8), new(50, 50, 60, 60)];
        var left = Cutout.Without(chat, holes);
        for (var x = -2; x < 14; x++)
            for (var y = -2; y < 14; y++)
                Assert.Equal(chat.Contains(x, y) && !holes.Any(h => h.Contains(x, y)) ? 1 : 0, left.Count(b => b.Contains(x, y)));
        Assert.Equal([chat], Cutout.Without(chat, [holes[2]]));
        Assert.Equal(new Box(3, 4, 10, 10), new Box(3, 4, 20, 30).Within(new Box(0, 0, 10, 10)));
        Assert.Empty(Cutout.Without(chat, [new(-1, -1, 11, 11)]));
    }

    /// <summary>A round frame of 32 by 96 with 2 empty at the top and the sides and 10 at the bottom, in high resolution.</summary>
    private static WindowFrame RoundFrame(byte solid = 255, bool hollow = false)
    {
        var dots = new byte[64 * 192];
        for (var y = 0; y < 192; y++)
            for (var x = 0; x < 64; x++)
            {
                // 2 units is 4 dots; the corners have a radius of 16 dots.
                var (dx, dy) = (MathF.Max(0, MathF.Max(20 - x - 0.5f, x + 0.5f - 44)), MathF.Max(0, MathF.Max(20 - y - 0.5f, y + 0.5f - 156)));
                var far = MathF.Sqrt(dx * dx + dy * dy);
                if (far <= 16 && !(hollow && far < 12 && x is > 12 and < 52 && y is > 12 and < 160)) dots[y * 64 + x] = solid;
            }

        return WindowFrame.Cut(new(new(dots, 64, 192, 2), 0, 0, 32, 96), 15, 64, 15, 31);
    }

    [Theory]
    [InlineData(255, false)]
    [InlineData(100, false)] // See-through windows count too.
    [InlineData(255, true)]
    public void A_game_window_covers_only_what_its_frame_fills(byte solid, bool hollow)
    {
        var parts = RoundFrame(solid, hollow).Fill(new(100, 200, 500, 500), 1);
        Assert.Equal(202, parts[0].Top);
        Assert.Equal(490, parts[^1].Bottom);
        Assert.Equal((102, 498), (parts.Min(p => p.Left), parts.Max(p => p.Right)));
        // Round: narrower at the top and the bottom, the same on both sides, without gaps between the rows.
        Assert.InRange(parts[0].Left, 106, 110);
        Assert.InRange(parts[^1].Left, 106, 110);
        Assert.All(parts, p => Assert.Equal(p.Left - 100, 500 - p.Right));
        for (var i = 1; i < parts.Count; i++) Assert.Equal(parts[i - 1].Bottom, parts[i].Top);
        Assert.InRange(parts.Count, 5, 20);
    }

    [Fact]
    public void A_frame_grows_with_the_size_of_the_games_windows()
    {
        var parts = RoundFrame().Fill(new(0, 0, 800, 600), 2);
        Assert.Equal((4f, 580f), (parts[0].Top, parts[^1].Bottom));
        Assert.Equal((4f, 796f), (parts.Min(p => p.Left), parts.Max(p => p.Right)));
        // Between two pixels, as while a window opens, there are only whole ones.
        Assert.All(RoundFrame().Fill(new(10.4f, 20.6f, 400.3f, 300.7f), 0.87f), p => Assert.Equal(p, new(MathF.Round(p.Left), MathF.Round(p.Top), MathF.Round(p.Right), MathF.Round(p.Bottom))));
    }

    [Fact]
    public void A_place_too_small_for_the_frame_or_without_a_picture_is_covered_whole()
    {
        var small = new Box(0, 0, 20, 20);
        Assert.Equal([small], RoundFrame().Fill(small, 1));
        var place = new Box(0, 0, 200, 200);
        Assert.Equal([place], RoundFrame(0).Fill(place, 1));
    }

    /// <summary>A font with H (4 wide, 8 high, 2 below the top of its place), é and a space, in the game's format.</summary>
    private static GameFont SmallFont()
    {
        var list = new byte[256];
        void Int(int at, int value) => BitConverter.TryWriteBytes(list.AsSpan(at), value);
        void Entry(int n, int sign, int x, byte width, sbyte next, short texture)
        {
            var at = 32 + 32 + n * 16;
            Int(at, sign);
            BitConverter.TryWriteBytes(list.AsSpan(at + 6), texture);
            BitConverter.TryWriteBytes(list.AsSpan(at + 8), (short)x);
            (list[at + 12], list[at + 13], list[at + 14]) = (width, 12, (byte)next);
        }

        Int(8, 32);
        Int(12, 160);
        Int(32 + 4, 3);
        Int(32 + 8, 1);
        Entry(0, ' ', 100, 3, 1, 0);
        Entry(1, 'H', 0, 6, -1, 1);
        Entry(2, 0xC3A9, 20, 4, 0, 1);
        Int(160 + 4, 1);
        Int(160 + 16, 'H');
        Int(160 + 20, 0xC3A9);
        Int(160 + 28, -2);

        var texture = new byte[80 + 1024 * 1024 * 2];
        BitConverter.TryWriteBytes(texture.AsSpan(4), 0x1440);
        void Fill(int left, int right, int top, int bottom)
        {
            for (var y = top; y < bottom; y++)
                for (var x = left; x < right; x++) texture[80 + (y * 1024 + x) * 2] = 0xF0;
        }

        Fill(1, 5, 2, 10);
        Fill(20, 24, 4, 10);
        return new GameFont(list, _ => texture, _ => true);
    }

    [Fact]
    public void Letters_of_the_games_fonts_stand_on_one_line()
    {
        var font = SmallFont();
        Assert.Equal([' ', 'H', 'é'], font.Signs.Select(s => (char)s));
        var h = font.Draw('H', 1)!;
        Assert.Equal((1, -8, 4, 8, 5), (h.X, h.Y, h.Width, h.Height, h.Advance));
        Assert.All(h.Pixels, p => Assert.Equal(255, p));
        var e = font.Draw('é', 1)!;
        Assert.Equal((0, -6, 4, 6), (e.X, e.Y, e.Width, e.Height));
        Assert.Equal(4, font.Draw(' ', 1)!.Advance);
        Assert.Null(font.Draw('x', 1));
        Assert.Equal([('H', 'é', -2)], font.Pairs(1).Select(p => ((char)p.Left, (char)p.Right, p.By)));
        Assert.Empty(font.Pairs(0.2f));
    }

    [Theory]
    [InlineData(4)]
    [InlineData(16)]
    public void Letters_of_the_games_fonts_can_be_drawn_at_any_height(int height)
    {
        var font = SmallFont();
        var h = font.Draw('H', font.ScaleFor(height))!;
        Assert.Equal((-height, height), (h.Y, h.Height));
        Assert.Equal(255, h.Pixels[h.Height / 2 * h.Width + h.Width / 2]);
    }

    [Fact]
    public void A_key_press_belongs_to_one_side_until_it_is_up()
    {
        var key = new KeyPress();
        // Opens the chat line once, then sends from there: the same press must not open it again.
        Assert.Equal(KeyTurn.Act, key.Next(true, true, false, false));
        Assert.Equal(KeyTurn.Ours, key.Next(true, false, true, false));
        Assert.Equal(KeyTurn.None, key.Next(false, false, true, false));
        Assert.Equal(KeyTurn.Ours, key.Next(true, false, true, false));
        Assert.Equal(KeyTurn.Ours, key.Next(true, true, false, false));
        Assert.Equal(KeyTurn.None, key.Next(false, false, false, false));
        // Closes a prompt of the game, and is still down when that is gone.
        Assert.Equal(KeyTurn.Games, key.Next(true, true, false, true));
        Assert.Equal(KeyTurn.Games, key.Next(true, true, false, false));
        Assert.Equal(KeyTurn.None, key.Next(false, false, false, false));
        // Pressed in another program.
        Assert.Equal(KeyTurn.None, key.Next(true, false, false, false));
        Assert.Equal(KeyTurn.Act, key.Next(true, true, false, false));
    }

    [Fact]
    public void Everyone_gets_the_clean_font_until_they_pick_another()
    {
        Assert.Equal(TextFont.Inter, new ChatSettings().Font);
        // Saved by number: these must never change, or people get another font than they picked.
        Assert.Equal([0, 1, 2, 3, 4, 5], new[] { TextFont.Inter, TextFont.Axis, TextFont.Jupiter, TextFont.Miedinger, TextFont.TrumpGothic, TextFont.Dalamud }.Select(f => (int)f));
    }

    [Fact]
    public void News_is_for_those_who_updated_and_only_until_it_is_closed()
    {
        Assert.False(Settings().HasNews);
        var updated = new ChatSettings { TabsGiven = 4, Tabs = [new TabSettings { Name = "Mine" }] };
        updated.EnsureDefaults();
        Assert.True(updated.HasNews);
        updated.NewsSeen = News.Number;
        updated.EnsureDefaults();
        Assert.False(updated.HasNews);
    }

    [Fact]
    public void Whoever_skipped_the_big_update_reads_about_it_too()
    {
        Assert.Equal(["New", "Removed"], News.For(9).Select(p => p.Heading));
        Assert.Equal(["New", "Removed", "New", "Changed", "Fixed"], News.For(8).Select(p => p.Heading));
        Assert.Equal(["New", "Removed", "New", "Changed", "Fixed", "Updates", "Changes", "Fixes"], News.For(7).Select(p => p.Heading));
        Assert.Equal(["New", "Removed", "New", "Changed", "Fixed", "Updates", "Changes", "Fixes", "New", "Changed"], News.For(5).Select(p => p.Heading));
    }
}
