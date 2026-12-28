namespace ModernChat.Core.Tests;

public class BattleTests
{
    private const int Nobody = 0, You = 1, Party = 2, Alliance = 3, Other = 4, Enemy = 5, FarEnemy = 6, Npc = 7, Pet = 8, PartyPet = 9, AlliancePet = 10, OtherPet = 11;

    [Theory]
    [InlineData(41, You, Enemy, BattleWho.ByYou, BattleWhat.Damage)]
    [InlineData(41, Enemy, You, BattleWho.ToYou, BattleWhat.Damage)]
    [InlineData(42, Enemy, You, BattleWho.ToYou, BattleWhat.Misses)]
    [InlineData(43, You, You, BattleWho.ByYou, BattleWhat.Actions)]
    [InlineData(44, Party, Nobody, BattleWho.Party, BattleWhat.Items)]
    [InlineData(45, Party, You, BattleWho.ToYou, BattleWhat.Healing)]
    [InlineData(45, You, Party, BattleWho.ByYou, BattleWhat.Healing)]
    [InlineData(46, Alliance, Party, BattleWho.Party, BattleWhat.Buffs)]
    [InlineData(47, Enemy, Alliance, BattleWho.Alliance, BattleWhat.Debuffs)]
    [InlineData(41, Other, FarEnemy, BattleWho.Others, BattleWhat.Damage)]
    [InlineData(41, FarEnemy, Other, BattleWho.Others, BattleWhat.Damage)]
    [InlineData(41, Enemy, Npc, BattleWho.Npcs, BattleWhat.Damage)]
    [InlineData(46, Enemy, Enemy, BattleWho.Enemies, BattleWhat.Buffs)]
    [InlineData(41, Pet, Enemy, BattleWho.ByYou, BattleWhat.Damage)]
    [InlineData(41, Enemy, PartyPet, BattleWho.Party, BattleWhat.Damage)]
    [InlineData(41, AlliancePet, Enemy, BattleWho.Alliance, BattleWhat.Damage)]
    [InlineData(41, OtherPet, Enemy, BattleWho.Others, BattleWhat.Damage)]
    [InlineData(48, You, You, BattleWho.ToYou, BattleWhat.Endings)]
    [InlineData(49, Nobody, You, BattleWho.ToYou, BattleWhat.Endings)]
    [InlineData(49, You, Enemy, BattleWho.ByYou, BattleWhat.Endings)]
    [InlineData(58, You, Enemy, BattleWho.ByYou, BattleWhat.Defeats)]
    public void The_game_says_who_and_what(int type, int source, int target, BattleWho who, BattleWhat what) =>
        Assert.Equal(new BattleKind(who, what), BattleKind.FromGame(type, source, target));

    [Theory]
    [InlineData(41, Nobody, Nobody)]
    [InlineData(10, You, Nobody)]
    [InlineData(57, You, Enemy)]
    [InlineData(41, 99, 99)]
    public void Other_lines_have_no_kind(int type, int source, int target) => Assert.Null(BattleKind.FromGame(type, source, target));

    [Fact]
    public void Defeats_are_in_the_battle_log() => Assert.Equal(Channel.Battle, Channels.FromGame(58));

    private static ChatLine Hit(BattleWho who, BattleWhat what = BattleWhat.Damage, string text = "hit") =>
        new() { Channel = Channel.Battle, Battle = new(who, what), Runs = [new(text)] };

    private static readonly BattleWho[] Everyone = [BattleWho.ByYou, BattleWho.ToYou, BattleWho.Party, BattleWho.Alliance, BattleWho.Others, BattleWho.Enemies, BattleWho.Npcs];

    [Fact]
    public void Everything_shows_at_first()
    {
        var tab = new TabSettings { Channels = [Channel.Battle] };
        Assert.True(tab.ShowsAllBattle);
        Assert.All(Enum.GetValues<BattleWhat>().SelectMany(w => Everyone.Select(e => Hit(e, w))), l => Assert.True(tab.Includes(l)));
    }

    [Fact]
    public void Each_box_hides_only_its_own_lines()
    {
        var tab = new TabSettings { Channels = [Channel.Battle, Channel.Say] };
        tab.ShowBattle(BattleWhat.Damage, BattleWho.Others, false);
        Assert.False(tab.Includes(Hit(BattleWho.Others)));
        Assert.True(tab.Includes(Hit(BattleWho.Party)));
        Assert.True(tab.Includes(Hit(BattleWho.Others, BattleWhat.Healing)));
        Assert.True(tab.Includes(new ChatLine { Channel = Channel.Battle, Runs = [new("from before")] }));
        Assert.True(tab.Includes(new ChatLine { Channel = Channel.Say, Runs = [new("hi")] }));
        tab.ShowBattle(BattleWhat.Damage, BattleWho.Others, true);
        Assert.True(tab.ShowsAllBattle);
        Assert.Empty(tab.BattleHidden);
    }

    [Fact]
    public void A_whole_row_can_be_hidden()
    {
        var tab = new TabSettings { Channels = [Channel.Battle] };
        tab.ShowBattle(BattleWhat.Buffs, BattleWho.All, false);
        Assert.All(Everyone, who => Assert.False(tab.Includes(Hit(who, BattleWhat.Buffs))));
        Assert.True(tab.Includes(Hit(BattleWho.ByYou)));
    }

    [Fact]
    public void Each_tab_has_its_own_filter_for_old_and_new_lines()
    {
        var mine = new TabSettings { Name = "Mine", Channels = [Channel.Battle] };
        var all = new TabSettings { Name = "All", Channels = [Channel.Battle] };
        var book = new ChatBook(new ChatSettings { Tabs = [mine, all] });
        book.Add(Hit(BattleWho.ByYou, text: "a"));
        book.Add(Hit(BattleWho.Others, text: "b"));
        string Texts(TabSettings tab) => string.Concat(book.Tab(tab).Lines.Select(l => l.Text));
        Assert.Equal("ab", Texts(mine));
        mine.ShowBattle(BattleWhat.Damage, BattleWho.Others, false);
        book.ResetTab(mine);
        book.Add(Hit(BattleWho.Others, text: "c"));
        book.Add(Hit(BattleWho.ToYou, text: "d"));
        Assert.Equal(("ad", "abcd"), (Texts(mine), Texts(all)));
        mine.BattleHidden.Clear();
        book.ResetTab(mine);
        Assert.Equal("abcd", Texts(mine));
    }

    [Fact]
    public void Saved_lines_keep_their_kind()
    {
        var me = new PlayerId("Rowan Hale", "Gilgamesh");
        var line = Hit(BattleWho.ToYou, BattleWhat.Healing, "You recover 411 HP.");
        var written = TextLog.Write(line);
        Assert.EndsWith("] -- {ToYou Healing} You recover 411 HP.", written);
        var read = TextLog.Read(written, Channel.Battle, me)!;
        Assert.Equal((line.Battle, line.Text), (read.Battle, read.Text));

        // From before there were any, not one of ours, and in another channel.
        foreach (var (text, channel) in new[] { ("You hit it.", Channel.Battle), ("{Someone Else} hits.", Channel.Battle), ("{ToYou Healing} hi", Channel.System), ("{3 Healing} hi", Channel.Battle) })
        {
            var other = TextLog.Read("[2026-01-02 03:04:05] -- " + text, channel, me)!;
            Assert.Equal((null, text), (other.Battle, other.Text));
        }
    }

    [Fact]
    public void The_filter_is_saved_with_the_tab()
    {
        var tab = new TabSettings { Channels = [Channel.Battle] };
        tab.ShowBattle(BattleWhat.Misses, BattleWho.Party | BattleWho.Npcs, false);
        var again = System.Text.Json.JsonSerializer.Deserialize<TabSettings>(System.Text.Json.JsonSerializer.Serialize(tab))!;
        Assert.False(again.ShowsBattle(BattleWhat.Misses, BattleWho.Npcs));
        Assert.True(again.ShowsBattle(BattleWhat.Misses, BattleWho.ByYou));
    }
}
