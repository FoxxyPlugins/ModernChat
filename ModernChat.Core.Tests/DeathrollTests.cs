using ModernChat.Core;
using Xunit;

namespace ModernChat.Core.Tests;

public class DeathrollTests
{
    private static readonly PlayerId Me = new("Mara Test", "Siren"), Other = new("Nell Test", "Siren");

    private static ChatLine Line(Channel channel, string text, PlayerId? who = null) => new() { Channel = channel, Player = who, Own = who == Me, Runs = [new(text)] };

    private static string? Next(ChatLine line) => Deathroll.After(line, Me) is { } next ? Assert.Single(Outgoing.Lines(next.Prefix, next.Command)) : null;

    [Theory]
    [InlineData("Random! Nell Test rolls a 887.", "/random 887")]
    [InlineData("Random! Nell Test rolls a 377 (out of 887).", "/random 377")]
    [InlineData("Random! Nell Test rolls a \uE03E377.", "/random 377")]
    [InlineData("Random! Nell Test rolls a 377. [Roll \uE03E]", "/random 377")]
    [InlineData("Random! Nell Test rolls a 2 (out of 3).", "/random 2")]
    [InlineData("Random! Nell Test rolls a 1 (out of 3).", null)]
    [InlineData("Random! Nell Test rolls a 0.", null)]
    [InlineData("Random! You roll a 632.", null)]
    [InlineData("Nell Test rolls Need on the ring. 87!", null)]
    [InlineData("Nell Test würfelt eine  377.", "/random 377")]
    [InlineData("Nell Test hat mit dem 887-seitigen Würfel eine 377 gewürfelt!", "/random 377")]
    [InlineData("Du hast mit dem 887-seitigen Würfel eine 377 gewürfelt!", null)]
    [InlineData("Du würfelst eine  377.", null)]
    [InlineData("Lancer d'un dé 887\u00A0! Nell Test obtient un 377\u00A0!", "/random 377")]
    [InlineData("Lancer d'un dé 887\u00A0! Vous obtenez un 377\u00A0!", null)]
    [InlineData("887面ダイス！ Nell Testは、377を出した！", "/random 377")]
    [InlineData("887面ダイス！ Mara Testは、377を出した！", null)]
    public void Random_goes_on_from_their_number(string text, string? sent) => Assert.Equal(sent, Next(Line(Channel.Roll, text)));

    [Theory]
    [InlineData(Channel.Party, "\uE040Random! \uE03E633\uE041", "/dice party 633")]
    [InlineData(Channel.FreeCompany, "\uE040Random! (1-887) \uE03E16\uE041", "/dice freecompany 16")]
    [InlineData(Channel.CrossLinkshell2, "Random! (1-20) 16 [Roll ]", "/dice cwlinkshell2 16")]
    [InlineData(Channel.Party, "Würfeln! (1-887) 16", "/dice party 16")]
    [InlineData(Channel.Party, "Lancer d'un dé 887 ! 16", "/dice party 16")]
    [InlineData(Channel.Party, "Random! (1-20) 1", null)]
    [InlineData(Channel.Party, "Random! 633 was my roll", null)]
    [InlineData(Channel.Say, "Random! 633", null)]
    [InlineData(Channel.Tell, "Random! 633", null)]
    public void Dice_stay_in_their_channel(Channel channel, string text, string? sent)
    {
        Assert.Equal(sent, Next(Line(channel, text, Other)));
        Assert.Null(Next(Line(channel, text, Me)));
    }

    [Fact]
    public void The_button_takes_the_place_of_another_plugins()
    {
        var line = new ChatLine { Channel = Channel.Roll, Runs = [new("Random! Nell Test rolls a 377. ["), new("Roll \uE03E", Color: 0xE1C500), new("]")] };
        var runs = Deathroll.WithButton(line, Me)!;
        Assert.Equal("Random! Nell Test rolls a 377. [Roll\u00A0\uE03E]", string.Concat(runs.Select(r => r.Text)));
        Assert.Equal(LinkKind.Roll, runs[^1].Link);
        Assert.Equal("/random 377", runs[^1].Data);
        Assert.Single(runs, r => r.Link != LinkKind.None);
        Assert.Null(Deathroll.WithButton(Line(Channel.Say, "hello", Other), Me));
    }

    [Fact]
    public void The_button_is_on_for_everyone_until_they_turn_it_off()
    {
        var fresh = new ChatSettings();
        fresh.EnsureDefaults();
        Assert.True(fresh.Deathroll);
        // Testers have the old default saved.
        var tester = new ChatSettings { TabsGiven = 4, Tabs = [new TabSettings { Name = "Mine" }], Deathroll = false };
        tester.EnsureDefaults();
        Assert.True(tester.Deathroll);
        tester.Deathroll = false;
        tester.EnsureDefaults();
        Assert.False(tester.Deathroll);
    }
}
