using ModernChat.Core;
using Xunit;

namespace ModernChat.Core.Tests;

public class ItemTests
{
    private static ItemAction[] Of(ItemInfo item) => item.Actions().Select(a => a.Action).ToArray();

    [Fact]
    public void The_menu_only_has_what_works_for_the_item()
    {
        Assert.Equal([ItemAction.Search, ItemAction.Link, ItemAction.CopyName], Of(new("Potion")));
        Assert.Equal([ItemAction.TryOn, ItemAction.Compare, ItemAction.Search, ItemAction.Link, ItemAction.CopyName], Of(new("Shoes", Wearable: true)));
        Assert.Equal([ItemAction.Craft, ItemAction.Recipes, ItemAction.Search, ItemAction.Link, ItemAction.CopyName], Of(new("Ingot", Craftable: true, Ingredient: true)));
        Assert.Equal([ItemAction.Link, ItemAction.CopyName], Of(new("Old Key", Key: true)));
    }

    [Theory]
    [InlineData("", "<item>", "<item>")]
    [InlineData("", "/", "/")]
    [InlineData("look at", "<item>", "look at <item>")]
    [InlineData("look at ", " <item> ", "look at <item>")]
    [InlineData("look at <item>", "<item>", "look at <item>")]
    [InlineData("hello", "/", "hello")]
    [InlineData("hello", "", "hello")]
    [InlineData("", "/tell Aria Vale@Gilgamesh ", "/tell Aria Vale@Gilgamesh ")]
    [InlineData("hello", "/tell Aria Vale@Gilgamesh ", "/tell Aria Vale@Gilgamesh ")]
    [InlineData("/tell Bram Oak@Siren hi", "/tell Aria Vale@Gilgamesh ", "/tell Aria Vale@Gilgamesh ")]
    [InlineData("hello", "/t Aria Vale@Gilgamesh", "/t Aria Vale@Gilgamesh ")]
    [InlineData("hello", "/tell ", "hello")]
    [InlineData("hello", "/trade <t>", "hello")]
    public void A_link_joins_what_was_typed(string typed, string added, string expected) => Assert.Equal(expected, ItemLink.Join(typed, added));

    [Theory]
    [InlineData("<item>", true)]
    [InlineData("<flag>", true)]
    [InlineData("<t>", true)]
    [InlineData("<>", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    [InlineData("/", false)]
    [InlineData("look <item>", false)]
    [InlineData("<item> <flag>", false)]
    [InlineData("<item><flag>", false)]
    public void Only_a_code_by_itself_is_one(string? text, bool code) => Assert.Equal(code, ItemLink.IsCode(text));

    [Theory]
    [InlineData(5u, "<item>", "<item>")]
    [InlineData(12u, " <flag> ", "<flag>")]
    [InlineData(5u, "", null)]
    [InlineData(5u, null, null)]
    [InlineData(0u, "<item>", null)]
    [InlineData(6u, "<item>", null)]
    public void The_code_of_an_earlier_link_is_not_added_again(uint kind, string? text, string? expected) => Assert.Equal(expected, ItemLink.Added(kind, text));

    [Fact]
    public void Without_a_choice_the_time_only_shows_under_the_mouse() => Assert.True(new ChatSettings() is { ShowTimestamps: false, TimeOnHover: true });

    [Fact]
    public void The_code_for_a_link_goes_out_as_it_is()
    {
        foreach (var formatted in new[] { true, false })
            Assert.Equal(["/p **look** <item>!".Replace("**", formatted ? "**" : "")], Outgoing.Lines("/p ", "**look** <item>!", _ => formatted));
        Assert.Contains("<item>", Outgoing.Lines("/tell Nell Ashdown@Siren ", "look <item>", mark: default(MarkKind)).Single());
    }

    [Fact]
    public void Without_the_game_a_link_is_its_name()
    {
        Assert.Equal("look [Potion]!", ItemLink.Named("look <item>!", "Potion"));
        Assert.Equal("look <item>!", ItemLink.Named("look <item>!", null));
    }

    [Fact]
    public void The_tooltip_stands_beside_the_chat()
    {
        // The usual corner: to the right, and not off the bottom.
        Assert.Equal((484, 680), TipPlace.Beside(new(0, 780, 480, 1050), 200, 1000, 380, 400, 1920, 1080));
        Assert.Equal((1036, 0), TipPlace.Beside(new(1420, 0, 1920, 300), 1500, 50, 380, 400, 1920, 1080));
        // As wide as the screen: above or below.
        Assert.Equal((10, 376), TipPlace.Beside(new(0, 780, 1920, 1080), 200, 1000, 380, 400, 1920, 1080));
        Assert.Equal((10, 304), TipPlace.Beside(new(0, 0, 1920, 300), 200, 100, 380, 400, 1920, 1080));
        Assert.Null(TipPlace.Beside(new(0, 0, 1920, 1080), 200, 100, 380, 400, 1920, 1080));
        Assert.Null(TipPlace.Beside(new(0, 0, 100, 100), 50, 50, 380, 1200, 1920, 1080));
    }

    [Fact]
    public void Without_room_beside_the_chat_the_popup_stays_on_the_screen()
    {
        Assert.Equal((210, 0), TipPlace.Near(200, 100, 380, 400, 1920, 1080, 10));
        Assert.Equal((1510, 680), TipPlace.Near(1900, 1000, 380, 400, 1920, 1080, 10));
        Assert.Equal((10, 310), TipPlace.Near(200, 300, 380, 400, 500, 1080, 10));
        Assert.Equal((10, 490), TipPlace.Near(200, 900, 380, 400, 500, 1080, 10));
    }

    [Fact]
    public void High_quality_adds_to_the_numbers_of_an_item()
    {
        // Archeo Kingdom Patas.
        (uint, int)[] usual = [(1, 495), (3, 513), (0, 0)];
        (uint, int)[] extra = [(ItemNumbers.PhysicalDamage, 14), (1, 55)];
        Assert.Equal([new("s1", "+550", true), new ItemFigure("s3", "+513")], ItemNumbers.Bonuses(usual, extra, s => "s" + s));
        Assert.Equal([new("s1", "+495"), new ItemFigure("s3", "+513")], ItemNumbers.Bonuses(usual, [], s => "s" + s));
        Assert.Equal(14, ItemNumbers.Extra(extra, ItemNumbers.PhysicalDamage));
        Assert.Equal("120.32", ItemNumbers.AutoAttack(141, 2560));
        Assert.Equal("2.56", ItemNumbers.Seconds(2560));
        Assert.Equal((709u, 780u), (ItemNumbers.Price(709, false), ItemNumbers.Price(709, true)));
    }

    [Fact]
    public void Effects_and_levels_are_written_as_in_the_game()
    {
        Assert.Equal("+10% (Max 121)", ItemNumbers.Boost(10, 121, true));
        Assert.Equal("+5", ItemNumbers.Boost(5, 0, false));
        Assert.Equal("-1", ItemNumbers.Signed(-1));
        Assert.Equal((90, 1), (ItemNumbers.RepairLevel(100), ItemNumbers.RepairLevel(5)));
    }
}
