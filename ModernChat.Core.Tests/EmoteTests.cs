namespace ModernChat.Core.Tests;

/// <summary>The emotes are the same for the whole program, so nothing else may run meanwhile.</summary>
[CollectionDefinition("Emotes", DisableParallelization = true)]
public class EmoteCollection;

[Collection("Emotes")]
public sealed class EmoteTests : IDisposable
{
    public EmoteTests()
    {
        Emoji.SetGame(new[]
        {
            GameEmotes.Make("Wave", 246001, GameEmotes.Emotes), GameEmotes.Make("White Mage", 62024, GameEmotes.Jobs, "WHM"),
            GameEmotes.Make("Wind-up Y'shtola", 4500, GameEmotes.Minions), GameEmotes.Make("", 5, GameEmotes.Minions), GameEmotes.Make("Nothing", 0, GameEmotes.Emotes),
        }.OfType<EmojiInfo>());
        Emoji.SetOnline([.. BetterTtv.All(Speller().IsOrdinary), Online("Sure", false), Online("heart", true)]);
    }

    private static EmojiInfo Online(string code, bool word) => new([code], 0, 0, BetterTtv.Category) { Source = EmojiSource.BetterTtv, Id = "1", IsWord = word, Words = code };

    private static Speller Speller()
    {
        Core.Speller.Prepare();
        return new Speller(new ChatSettings(), () => []);
    }

    public void Dispose()
    {
        Emoji.SetGame([]);
        Emoji.SetOnline([]);
    }

    private static string Found(string text, bool faces = true) => string.Join(",", Emoji.Split(text, faces).Where(p => p.Emoji != null).Select(p => p.Emoji!.Name));

    [Theory]
    [InlineData("hi :xiv_wave: all", "xiv_wave")]
    [InlineData("LF :xiv_whm:", "xiv_white_mage")]
    [InlineData(":xiv_wind_up_yshtola:", "xiv_wind_up_yshtola")]
    [InlineData(":wave:", "wave")]
    [InlineData("catJAM yes catJAM", "catJAM,catJAM")]
    [InlineData("catjam catJAMs xcatJAM", "")]
    [InlineData(":catJAM: :catjam:", "catJAM,catJAM")]
    [InlineData("Sure, I am. Sure", "")]
    [InlineData(":Sure:", "Sure")]
    [InlineData("heart :heart:", "heart")]
    public void Finds_emotes(string text, string expected)
    {
        Assert.Equal(expected, Found(text));
        Assert.Equal(text, string.Concat(Emoji.Split(text).Select(p => p.Text)));
    }

    [Fact]
    public void Words_are_only_emotes_in_what_people_write() => Assert.Equal("", Found("catJAM", faces: false));

    [Fact]
    public void The_list_is_sound()
    {
        var all = BetterTtv.All(Speller().IsOrdinary);
        Assert.InRange(all.Count, 200, 220);
        Assert.Equal(all.Count, all.Select(e => e.Name).Distinct().Count());
        // Both become part of an address, a file name or a message.
        Assert.All(all, e => Assert.Matches("^[0-9a-f]{24}$", e.Id));
        Assert.All(all, e => Assert.Matches("^[A-Za-z0-9_]{2,40}$", e.Name));
        Assert.All(all, e => Assert.Equal(e.Name, Emoji.Find(e.Name)?.Name));
        Assert.Equal(EmojiSource.Standard, Emoji.Find("heart")!.Source);
        // Usual words stay words.
        Assert.False(all.Single(e => e.Name == "Dance").IsWord);
        Assert.False(all.Single(e => e.Name == "Clap").IsWord);
        Assert.False(all.Single(e => e.Name == "AAAA").IsWord);
        Assert.True(all.Single(e => e.Name == "catJAM").IsWord);
    }

    [Fact]
    public void People_without_ModernChat_read_words()
    {
        Assert.Equal("hi (Wave) (White Mage) catJAM Sure", Plain.Text("hi :xiv_wave: :xiv_whm: catJAM :Sure:"));
        Assert.Equal(["/p catJAM :xiv_wave:"], Outgoing.Lines("/p ", "catJAM :xiv_wave:"));
        Assert.All(Plain.Text(string.Join(' ', Emoji.From(EmojiSource.Game).Select(e => e.Code))), c => Assert.True(char.IsAscii(c)));
    }

    [Fact]
    public void They_can_be_reactions()
    {
        foreach (var emoji in Emoji.From(EmojiSource.Game).Concat(Emoji.From(EmojiSource.BetterTtv)))
            Assert.Equal(emoji.Name, Reactions.Read(Reactions.Write(emoji.Name, "gg catJAM", false))?.Emoji);
        Assert.Equal("gg catJAM (Wave)", Reactions.Quote("gg catJAM :xiv_wave:"));
    }

    [Fact]
    public void Search_goes_through_all_of_them()
    {
        Assert.Equal("wave", Emoji.Search("wave").First().Name);
        Assert.Contains(Emoji.Search("wave"), e => e.Name == "xiv_wave");
        Assert.Equal("catJAM", Emoji.Search("catj").First().Name);
        Assert.Equal("xiv_white_mage", Emoji.Search("whm").First().Name);
    }

    [Fact]
    public void All_are_put_in_between_colons()
    {
        foreach (var emoji in Emoji.From(EmojiSource.Game).Concat(Emoji.From(EmojiSource.BetterTtv)))
        {
            Assert.Equal($":{emoji.Name}:", emoji.Code);
            Assert.Equal(emoji.Name, Found(emoji.Code));
        }

        Assert.Equal(["/p :catJAM:"], Outgoing.Lines("/p ", ":catJAM:"));
        Assert.Equal("catJAM", Plain.Text(":catJAM:"));
    }

    [Fact]
    public void Turned_off_they_are_text_again()
    {
        var before = Emoji.Version;
        Emoji.SetOnline([]);
        Assert.Equal("", Found("catJAM :catJAM:"));
        Assert.NotEqual(before, Emoji.Version);
    }

    [Fact]
    public void The_spelling_checker_knows_them()
    {
        var speller = Speller();
        Assert.Empty(speller.Check("catJAM is here"));
        Assert.Equal("catJAN", Assert.Single(speller.Check("catJAN is here")).Word);
        Assert.True(speller.IsOrdinary("Sure"));
    }
}

public class GifTests
{
    // Two frames of 4 x 4, made with Pillow: the second only covers the middle.
    private static readonly byte[] Moving = Convert.FromBase64String("R0lGODlhBAAEAIEAAP8AAAAAAAAAAAAAACH/C05FVFNDQVBFMi4wAwEAAAAh+QQAFAAAACwAAAAABAAEAAAICQABCBxIsCCAgAAh+QQBHgACACwBAAEAAgACAIH/AAAAAP8AAAAAAAAIBgADCAwQEAA7");

    private static byte[] Pixel(GifSheet gif, int frame, int x, int y)
    {
        var at = ((frame / gif.Columns * gif.Height + y) * gif.SheetWidth + frame % gif.Columns * gif.Width + x) * 4;
        return gif.Rgba[at..(at + 4)];
    }

    [Fact]
    public void Reads_frames_onto_one_sheet()
    {
        var gif = Gif.Read(Moving)!;
        Assert.Equal((4, 4, 2, 8, 4), (gif.Width, gif.Height, gif.Columns, gif.SheetWidth, gif.SheetHeight));
        Assert.Equal([200, 500], gif.Ends);
        Assert.Equal([255, 0, 0, 255], Pixel(gif, 0, 1, 1));
        Assert.Equal([255, 0, 0, 255], Pixel(gif, 1, 0, 0));
        Assert.Equal([0, 0, 255, 255], Pixel(gif, 1, 1, 1));
        Assert.Equal([0, 0, 1, 1, 0], new long[] { 0, 199, 200, 499, 500 }.Select(gif.FrameAt));
    }

    [Fact]
    public void Broken_files_do_no_harm()
    {
        Assert.Null(Gif.Read("GIF89a"u8));
        Assert.Null(Gif.Read([1, 2, 3]));
        for (var length = 0; length < Moving.Length; length++) Gif.Read(Moving.AsSpan(0, length));
        var random = new Random(5);
        for (var i = 0; i < 20000; i++)
        {
            var bad = (byte[])Moving.Clone();
            for (var n = 0; n < 3; n++) bad[random.Next(6, bad.Length)] = (byte)random.Next(256);
            Gif.Read(bad);
        }
    }
}
