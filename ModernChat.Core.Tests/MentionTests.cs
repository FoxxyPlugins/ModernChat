namespace ModernChat.Core.Tests;

public class MentionTests
{
    private static readonly PlayerId Aria = new("Aria Starling", "Cactuar"), Nell = new("Nell O'Dea", "Gilgamesh"), Other = new("Aria Vale", "Siren"), Twin = new("Aria Starling", "Siren");

    private static (string Who, bool Whole) Find(string text, params PlayerId[][] circles)
    {
        var (people, whole) = Mentions.Who(Assert.Single(Mentions.Split(text), p => p.Mention != null).Mention!, circles);
        return (string.Join(", ", people), whole);
    }

    [Theory]
    [InlineData("@Aria look", "Aria Starling@Cactuar", false)]
    [InlineData("hey @aria!", "Aria Starling@Cactuar", false)]
    [InlineData("@Aria Starling, look", "Aria Starling@Cactuar", true)]
    [InlineData("@Aria Starling@Cactuar look", "Aria Starling@Cactuar", true)]
    [InlineData("@Aria Please look", "Aria Starling@Cactuar", false)]
    [InlineData("@Aria's chair", "Aria Starling@Cactuar", false)]
    [InlineData("(@Nell O'Dea's)", "Nell O'Dea@Gilgamesh", true)]
    [InlineData("@Aria@Siren", "", false)]
    [InlineData("@Starling", "", false)]
    [InlineData("@everyone", "", false)]
    public void A_mention_finds_the_person(string text, string who, bool whole) => Assert.Equal((who, whole), Find(text, [Aria, Nell]));

    [Theory]
    [InlineData("mail me at kit@aria.example")]
    [InlineData("see you @ 8, @8pm, (@_@)")]
    [InlineData("Aria Starling@Cactuar")]
    public void Other_uses_of_the_sign_are_left_alone(string text) => Assert.DoesNotContain(Mentions.Split(text), p => p.Mention != null);

    [Fact]
    public void Splitting_keeps_every_letter()
    {
        const string text = "ok @Aria Starling@Cactuar and @nell, come";
        Assert.Equal(text, string.Concat(Mentions.Split(text).Select(p => p.Text)));
    }

    [Fact]
    public void The_nearest_circle_counts_and_a_full_name_beats_a_first_name()
    {
        Assert.Equal((Other.Key, false), Find("@Aria", [Other], [Aria]));
        Assert.Equal((Aria.Key, true), Find("@Aria Starling", [Other], [Aria]));
        Assert.Equal(($"{Aria}, {Twin}", true), Find("@Aria Starling", [Aria, Twin, Aria]));
        Assert.Equal((Twin.Key, true), Find("@Aria Starling@siren", [Aria, Twin]));
    }
}
