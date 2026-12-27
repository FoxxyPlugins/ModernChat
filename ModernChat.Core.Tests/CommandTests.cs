namespace ModernChat.Core.Tests;

public class CommandTests
{
    private sealed class Source : ICommandSource
    {
        public Dictionary<NameKind, string[]> Known { get; } = new()
        {
            [NameKind.World] = ["Gilgamesh", "Cactuar"], [NameKind.FarWorld] = ["Balmung"], [NameKind.DataCenter] = ["Aether"], [NameKind.Aetheryte] = ["Limsa Lominsa Lower Decks", "Old Gridania"],
            [NameKind.TravelAddress] = ["my club"], [NameKind.Design] = ["Red Dress", "Red Dress Winter"], [NameKind.Collection] = ["Default", "Aria"], [NameKind.Mod] = ["Long Hair"],
            [NameKind.Profile] = ["Tall"], [NameKind.Title] = ["Fox"], [NameKind.Moodle] = ["\"Sleepy\""],
        };

        public IReadOnlyList<PluginCommand> Commands { get; set; } =
        [
            new("/li", "Lifestream", "Lifestream", "Open the window\n/li home - go home"), new("/lifestream", "Lifestream", "Lifestream", "", false),
            new("/heels", "Simple Heels", "SimpleHeels", "Simple Heels"), new("/glamour", "Glamourer", "Glamourer", "Change someone's look"), new("/penumbra", "Penumbra", "Penumbra", "Mods"),
            new("/customize", "Customize+", "CustomizePlus", ""), new("/honorific", "Honorific", "Honorific", ""), new("/moodle", "Moodles", "Moodles", ""),
            new("/ays", "AutoRetainer", "AutoRetainer", "Open it\n/ays e|enable → Turn it on\n/ays set <number> → Pick one\n/ays set off → None"), new("/tidy", "Tidy", "Tidy", "Tidies up"),
        ];

        public IReadOnlyList<Choice> Names(NameKind kind) => Known.GetValueOrDefault(kind, []).Select(n => new Choice(n)).ToList();
    }

    private readonly Source source = new();
    private string[] Texts(string line) => new CommandHelp(source).Find(line)?.Items.Select(i => i.Text).ToArray() ?? [];

    [Theory]
    [InlineData("")]
    [InlineData("hello")]
    [InlineData("//")]
    [InlineData("/say hello")]
    [InlineData("/p")]
    [InlineData("/nothing like it")]
    public void Nothing_shows_for_normal_chat(string line)
    {
        source.Commands = source.Commands.Where(c => c.Name != "/penumbra").ToList();
        Assert.Null(new CommandHelp(source).Find(line));
    }

    [Fact]
    public void A_slash_lists_everything_by_plugin()
    {
        var all = new CommandHelp(source).Find("/")!.Items;
        Assert.Equal(9, all.Count);
        Assert.Equal(all.Select(a => a.Heading).Order(StringComparer.OrdinalIgnoreCase), all.Select(a => a.Heading));
        Assert.DoesNotContain(all, a => a.Label == "/lifestream");
        Assert.Equal("Open the window", all.Single(a => a.Label == "/li").Help);
    }

    [Fact]
    public void Commands_are_found_by_how_they_begin_or_by_plugin()
    {
        Assert.Equal(["/heels "], Texts("/he"));
        Assert.Equal(["/ays "], Texts("/retainer"));
        Assert.Equal(["/penumbra "], Texts("/p"));
        Assert.Empty(new CommandHelp(source).Find("/tidy ")!.Items);
        Assert.Equal("Tidies up", new CommandHelp(source).Find("/tidy ")!.Note);
    }

    [Fact]
    public void Lifestream_shows_its_places_right_away()
    {
        Assert.Equal(["/li ", "/lifestream ", "/li my club", "/li home"], Texts("/li").Take(4));
        Assert.Equal("/li my club", Texts("/li ")[0]);
        Assert.Contains("/li Gilgamesh", Texts("/li g"));
        Assert.Equal(["/li Balmung"], Texts("/li balm"));
        Assert.Equal(["/li Balmung mb"], Texts("/li Balmung m"));
        Assert.Equal(["/li Balmung, tp Old Gridania"], Texts("/li Balmung, tp old"));
        Assert.Equal(["/li tp Limsa Lominsa Lower Decks"], Texts("/li tp lower"));
    }

    [Theory]
    [InlineData("/glamour apply red dress w", "/glamour apply Red Dress Winter | ")]
    [InlineData("/glamour apply Red Dress | <m", "/glamour apply Red Dress | <me>")]
    [InlineData("/penumbra collection ind", "/penumbra collection Individual | ")]
    [InlineData("/penumbra mod enable Aria | lo", "/penumbra mod enable Aria | Long Hair")]
    [InlineData("/customize profile enable <me>,t", "/customize profile enable <me>,Tall")]
    [InlineData("/customize profile enable Aria Starling,t", "/customize profile enable Aria Starling,Tall")]
    [InlineData("/honorific title enable f", "/honorific title enable Fox")]
    [InlineData("/moodle apply self moodle sl", "/moodle apply self moodle \"Sleepy\"")]
    [InlineData("/heels temp set up 0.2 fo", "/heels temp set up 0.2 forward ")]
    public void Popular_plugins_fill_in_names(string typed, string first) => Assert.Equal(first, Texts(typed).FirstOrDefault());

    [Fact]
    public void Other_plugins_are_read_from_their_help()
    {
        Assert.Equal(["/ays e", "/ays enable", "/ays set "], Texts("/ays "));
        Assert.Equal(["/ays set off"], Texts("/ays set "));
        Assert.Equal("Turn it on", new CommandHelp(source).Find("/ays en")!.Items[0].Help);
    }

    [Fact]
    public void Missing_names_leave_the_rest()
    {
        source.Known.Clear();
        Assert.Contains("/li home", Texts("/li "));
        Assert.Empty(Texts("/glamour apply x"));
        Assert.NotEqual("", new CommandHelp(source).Find("/glamour apply x")!.Note);
        source.Commands = source.Commands.Where(c => c.Id != "Lifestream").ToList();
        Assert.Empty(Texts("/li "));
    }

    [Fact]
    public void Only_a_plugins_command_runs_one()
    {
        var help = new CommandHelp(source);
        Assert.True(help.Runs("/li home"));
        Assert.False(help.Runs("/say li"));
        Assert.False(help.Runs("li home"));
    }

    [Fact]
    public void Linkshells_have_their_names_and_empty_places_are_left_out()
    {
        var all = Channels.Sendable.Where(c => c.Group == ChannelGroup.Linkshells).ToList();
        string Named(Channel c) => c == Channel.Linkshell2 ? "Hunt Train" : "";
        Assert.Equal([(Channel.Linkshell2, "2  Hunt Train")], Channels.Shells(all, Named, Channel.Say));
        Assert.Equal([Channel.Linkshell2, Channel.Linkshell5], Channels.Shells(all, Named, Channel.Linkshell5).Select(c => c.Channel));
        // Nothing could be read: the numbers then.
        Assert.Equal(8, Channels.Shells(all, _ => "", Channel.Say).Count);
    }
}
