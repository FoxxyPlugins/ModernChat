using ModernChat.Core;

public sealed class SearchTests : IDisposable
{
    private static readonly PlayerId Me = new("Rowan Hale", "Gilgamesh"), Aria = new("Aria Starling", "Cactuar"), Nell = new("Nell Ashdown", "Gilgamesh");
    private static readonly DateTimeOffset Clock = new(new DateTime(2026, 12, 27, 20, 0, 0));
    private readonly string root = Directory.CreateTempSubdirectory("modernchat").FullName;

    public void Dispose() => Directory.Delete(root, true);

    private static ChatLine Line(Channel channel, string text, int minute = 0, PlayerId? with = null) =>
        new() { Time = Clock.AddMinutes(minute), Channel = channel, Player = with ?? Aria, With = with, Runs = [new(text)] };

    private static ChatSearch For(string text, params Channel[] only) => new(text, only);

    private static string[] Texts(IEnumerable<ChatLine> lines) => lines.Select(l => l.Text).ToArray();

    [Theory]
    [InlineData(Channel.Say)]
    [InlineData(Channel.Tell)]
    [InlineData(Channel.CrossLinkshell3)]
    [InlineData(Channel.Emote)]
    [InlineData(Channel.System)]
    public void Without_a_filter_every_channel_is_searched(Channel channel) => Assert.True(For("MAPS").Fits(Line(channel, "more maps later")));

    [Fact]
    public void Filters_leave_only_their_channels()
    {
        var search = For("maps", Channel.Say, Channel.Party);
        Assert.True(search.Fits(Line(Channel.Say, "maps")));
        Assert.True(search.Fits(Line(Channel.Party, "maps")));
        Assert.False(search.Fits(Line(Channel.Shout, "maps")));
        Assert.False(search.Fits(Line(Channel.Tell, "maps", with: Nell)));
    }

    [Fact]
    public void Nothing_is_found_for_no_words() => Assert.False(For("  ", Channel.Say).Fits(Line(Channel.Say, "a  b")));

    [Fact]
    public void Spaces_around_the_words_do_not_count() => Assert.True(For(" maps ").Fits(Line(Channel.Say, "maps")));

    [Fact]
    public void A_reaction_is_not_a_message() => Assert.False(For("maps").Fits(Line(Channel.Party, Reactions.Write("heart", "maps", false))));

    [Fact]
    public void Searching_one_person_finds_what_was_said_to_or_by_them()
    {
        var search = new ChatSearch("maps", [], Nell);
        Assert.True(search.Fits(new() { Channel = Channel.Tell, Player = Me, With = Nell, Own = true, Runs = [new("maps?")] }));
        Assert.True(search.Fits(new() { Channel = Channel.Say, Player = Nell, Runs = [new("maps!")] }));
        Assert.False(search.Fits(Line(Channel.Say, "maps")));
    }

    [Fact]
    public void Saved_direct_messages_and_group_chats_are_found()
    {
        var history = new History(root);
        history.Append(Me, Line(Channel.Tell, "maps with Nell", with: Nell));
        history.Append(Me, Line(Channel.Tell, "no match", with: Nell));
        history.Append(Me, "K7QF2", Line(Channel.Tell, "maps with all", 1));
        var hits = history.Search(Me, For("maps")).OrderBy(l => l.Time).ToList();
        Assert.Equal(["maps with Nell", "maps with all"], Texts(hits));
        Assert.Equal(Nell, hits[0].With);
        Assert.Equal("K7QF2", hits[1].Group);
        Assert.Equal(2, history.Search(Me, For("maps", Channel.Tell)).Count);
        Assert.Empty(history.Search(Me, For("maps", Channel.Say)));
        Assert.Empty(history.Search(Aria, For("maps")));
    }

    [Fact]
    public void Saved_channels_are_found_for_their_character_only()
    {
        var log = new ChannelLog(root);
        log.Open(Me);
        log.Add(Line(Channel.Say, "maps in say"));
        log.Add(Line(Channel.Shout, "maps in shout"));
        Assert.Equal(["maps in say", "maps in shout"], Texts(log.Search(Me, For("maps"))));
        Assert.Equal(["maps in shout"], Texts(log.Search(Me, For("maps", Channel.Shout))));
        Assert.Empty(log.Search(Aria, For("maps")));
    }

    [Fact]
    public void What_is_on_screen_is_found_when_nothing_is_saved()
    {
        var settings = new ChatSettings();
        settings.EnsureDefaults();
        var book = new ChatBook(settings);
        book.Add(Line(Channel.Say, "maps in say"));
        book.Add(Line(Channel.Tell, "maps from Nell", 1, Nell));
        Assert.Equal(["maps in say", "maps from Nell"], Texts(book.Search(For("maps")).OrderBy(l => l.Time)));

        // Someone's messages were deleted: a search doesn't bring them back.
        book.Forget(Nell);
        Assert.Equal(["maps in say"], Texts(book.Search(For("maps"))));
    }

    [Fact]
    public void Results_are_newest_first_and_each_message_is_there_once()
    {
        // A text file has whole seconds, the screen has more.
        var live = new ChatLine { Time = Clock.AddMinutes(1).AddMilliseconds(400), Channel = Channel.Say, Player = Aria, Runs = [new("saved")] };
        List<ChatLine> saved = [Line(Channel.Say, "oldest"), Line(Channel.Say, "saved", 1), Line(Channel.Loot, "You obtain a coin.", 2), Line(Channel.Loot, "You obtain a coin.", 2)];
        Assert.Equal(["only on screen", "You obtain a coin.", "You obtain a coin.", "saved", "oldest"], Texts(ChatSearch.Join(saved, [live, Line(Channel.Say, "only on screen", 3)])));
        Assert.Equal(["only on screen", "You obtain a coin."], Texts(ChatSearch.Join(saved, [Line(Channel.Say, "only on screen", 3)], 2)));
    }

    [Fact]
    public void The_same_words_in_two_places_are_two_results() =>
        Assert.Equal(2, ChatSearch.Join([Line(Channel.Say, "hi")], [Line(Channel.Party, "hi")]).Count);

    [Fact]
    public void A_result_opens_an_open_tab_that_shows_it()
    {
        TabSettings closed = new() { Channels = [Channel.Say], Closed = true }, say = new() { Channels = [Channel.Say, Channel.Party] },
            group = new() { Group = true, Code = "K7QF2", Channels = [Channel.Tell, Channel.Shout] };
        Assert.Same(say, ChatSearch.TabFor([closed, group, say], Line(Channel.Say, "hi")));
        Assert.Same(closed, ChatSearch.TabFor([closed, group], Line(Channel.Say, "hi")));
        Assert.Null(ChatSearch.TabFor([closed, group, say], Line(Channel.Yell, "hi")));
        Assert.Same(group, ChatSearch.TabFor([new() { Channels = [Channel.Tell] }, group], Line(Channel.Tell, "hi").In("K7QF2")));
    }
}
