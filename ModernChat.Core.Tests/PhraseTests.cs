namespace ModernChat.Core.Tests;

public class PhraseTests
{
    private const string Hello = "\uE040Hello!\uE041", Nice = "\uE040Nice to meet you.\uE041";

    private static PhraseBook Book()
    {
        var book = new PhraseBook();
        book.Learn([
            new("Hello!", "Greetings", 2, 202), new("Nice to meet you.", "Greetings", 2, 205), new("No.", "Answers", 4, 402), new("Not now", "Answers", 4, 403),
            new("The Seat of Sacrifice ", "Duty", 24, 5057), new("Carpenter", "Roles", 9, 910), new("Carpenter", "Classes & Jobs", 50, 8), new("Phonograph", "Trade", 6, 610), new("", "Trade", 6, 611),
        ]);
        return book;
    }

    private static string[] Found(string typed) => Book().Search(typed).Select(p => p.Text).ToArray();

    [Fact]
    public void Search_puts_the_best_first()
    {
        Assert.Equal(["No.", "Not now"], Found("no"));
        Assert.Equal(["Not now"], Found("NOT N"));
        Assert.Equal(["Nice to meet you."], Found("meet"));
        // Inside a word only for longer texts.
        Assert.Equal(["Phonograph"], Found("nograph"));
        Assert.DoesNotContain("Phonograph", Found("on"));
        Assert.Empty(Found("xyzzy"));
        Assert.Equal(8, Found("").Length);
    }

    [Theory]
    [InlineData("nice to me", 0)]
    [InlineData("hi, nice to ", 4)]
    [InlineData("I say no", 6)]
    [InlineData("well meet", 5)]
    [InlineData("well ", 5)]
    [InlineData("", 0)]
    [InlineData("nice\nto", 5)]
    [InlineData(Hello + "ni", 8)]
    public void A_phrase_begins_as_far_back_as_it_fits(string before, int start) => Assert.Equal(start, Book().Start(before));

    [Fact]
    public void The_one_picked_last_counts_when_two_have_the_same_name()
    {
        var book = Book();
        Assert.Equal(9u, book.Find("Carpenter")!.Group);
        book.Pick(book.Search("carpenter")[1]);
        Assert.Equal((50u, 8u), (book.Find("Carpenter")!.Group, book.Find("Carpenter")!.Key));
        Assert.Equal(5057u, book.Find("The Seat of Sacrifice")!.Key);
        Assert.Null(book.Find("Hello"));
    }

    [Fact]
    public void Split_gives_the_names_also_when_wrapped_or_from_the_game() =>
        Assert.Equal([("oh ", false), ("Nice to meet you.", true), (" x ", false), ("Hello!", true)], Phrases.Split("oh \uE040Nice to \nmeet you.\uE041 x \uE040 Hello! \uE041"));

    [Theory]
    // Backspace behind it, Delete in front of it, a letter inside, Ctrl+Backspace.
    [InlineData("a " + Hello + " b", "a \uE040Hello! b", 9, "a  b", 2)]
    [InlineData("a " + Hello + " b", "a Hello!\uE041 b", 2, "a  b", 2)]
    [InlineData("a " + Hello + " b", "a \uE040Helxlo!\uE041 b", 7, "a x b", 3)]
    // Replaced from the middle of one to the middle of the next.
    [InlineData(Hello + " " + Nice, "\uE040Hexto meet you.\uE041", 4, "x", 1)]
    // Beside them nothing changes.
    [InlineData("a " + Hello + " b", "a" + Hello + " b", 1, "a" + Hello + " b", 1)]
    [InlineData("a " + Hello, "a " + Hello + "!", 11, "a " + Hello + "!", 11)]
    [InlineData("a " + Hello, "a ", 2, "a ", 2)]
    [InlineData(Hello, "x" + Hello, 1, "x" + Hello, 1)]
    public void A_phrase_goes_as_a_whole(string before, string text, int cursor, string expected, int at) => Assert.Equal((expected, at), Phrases.Tidy(before, text, cursor));

    [Theory]
    [InlineData(2, 1, 9)]
    [InlineData(8, 9, 1)]
    [InlineData(3, 20, 1)]
    [InlineData(7, 20, 9)]
    [InlineData(1, 0, 1)]
    public void The_cursor_goes_over_it(int cursor, int was, int expected) => Assert.Equal(expected, Phrases.Step("x" + Hello + " more", cursor, was));

    [Fact]
    public void Sending_leaves_phrases_alone()
    {
        var odd = "\uE040**A** :) :smile:\uE041";
        Assert.Equal([$"/p :smile: {odd} **b**"], Outgoing.Lines("/p ", $"\U0001F604 {odd} **b**"));
        Assert.Equal([$"/s {odd} b"], Outgoing.Lines("/s ", $"{odd} **b**", _ => false));
        Assert.Equal([$"/tidy {odd}"], Outgoing.Lines("/p ", $"/tidy {odd}"));
        // Breaks that only wrapped it in the box are gone.
        Assert.Equal([$"/p {Nice}"], Outgoing.Lines("/p ", "\uE040Nice to\n meet you.\uE041"));
    }

    [Fact]
    public void Long_messages_are_not_cut_inside_a_phrase()
    {
        for (var words = 60; words < 100; words++)
        {
            var lines = Outgoing.Lines("/tell Aria Starling@Cactuar ", string.Concat(Enumerable.Repeat("word ", words)) + string.Join(' ', Enumerable.Repeat(Nice, 12)), mark: MarkKind.DoubleSpace);
            Assert.True(lines.Count > 1);
            Assert.All(lines, l => Assert.True(Outgoing.Bytes(l) <= Outgoing.LineLimit));
            Assert.Equal(12, lines.Sum(l => Phrases.Split(l).Count(p => p == ("Nice to meet you.", true))));
            Assert.All(lines, l => Assert.Equal(l.Count(c => c == Phrases.Open), Phrases.Find(l).Count));
        }
    }

    [Fact]
    public void The_mark_is_never_inside_a_phrase()
    {
        var line = Mark.Put($"{Nice} see you", MarkKind.DoubleSpace);
        Assert.Equal($"{Nice}  see you", line);
        Assert.True(Mark.Has(line));
        // As the game shows it, with spaces inside the arrows.
        var runs = new List<Run> { new(line.Replace(Nice, "\uE040 Nice to meet you. \uE041")) };
        Assert.True(Mark.Take(runs));
        Assert.Equal("\uE040 Nice to meet you. \uE041 see you", runs[0].Text);
        Assert.Null(Mark.Has(Nice));
    }

    [Fact]
    public void Lookups_are_read_as_the_game_writes_them()
    {
        var weather = PhraseLookup.Read("Weather[col-1,1-20,22-23,25-25]")!;
        Assert.Equal(("Weather", 1), (weather.Sheet, Assert.Single(weather.Columns)));
        Assert.True(weather.Has(20) && weather.Has(25) && !weather.Has(21) && !weather.Has(0));
        var commands = PhraseLookup.Read("TextCommand[col-8,col-5,1-31, 729-733]")!;
        Assert.Equal([8, 5], commands.Columns);
        Assert.True(commands.Has(730));
        var minions = PhraseLookup.Read("Companion[noun,1-67]")!;
        Assert.Equal([0], minions.Columns);
        Assert.True(!minions.Has(68));
        Assert.True(PhraseLookup.Read("Pet[0,1-2]")!.Has(0));
        Assert.True(PhraseLookup.Read("Race")!.Has(99));
        Assert.Null(PhraseLookup.Read("@"));
        Assert.Null(PhraseLookup.Read("#"));
    }

    [Fact]
    public void Spelling_is_not_checked_in_phrases()
    {
        Speller.Prepare();
        var speller = new Speller(new ChatSettings(), () => []);
        Assert.Equal(["wrld"], speller.Check("\uE040Guten Morgenx\uE041 wrld").Select(w => w.Word));
    }
}
