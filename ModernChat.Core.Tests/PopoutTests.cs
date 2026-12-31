namespace ModernChat.Core.Tests;

public class PopoutTests
{
    private static readonly PlayerId Me = new("Rowan Hale", "Siren"), Other = new("Nell Ashdown", "Siren");

    private static ChatSettings Fresh()
    {
        var settings = new ChatSettings();
        settings.EnsureDefaults();
        return settings;
    }

    [Fact]
    public void PinnedTabsAndPeopleOpenAtLogin()
    {
        var settings = Fresh();
        var book = new ChatBook(settings);
        var battle = settings.Tabs.First(t => t.Id == "battle");
        settings.EditPopout(book.Tab(battle).Id, p => p.Pinned = true);
        settings.EditPopout(book.With(Other).Id, p => p.Pinned = true);
        settings.EditPopout("party", p => p.NoBox = true);
        Assert.Equal([(battle, null), (null, Other)], settings.PinnedFor(Me));
    }

    [Fact]
    public void AnotherCharactersGroupChatStaysClosed()
    {
        var settings = Fresh();
        var group = settings.NewGroup([Other]);
        (group.Code, group.As) = ("K7QF2", Other.Key);
        settings.EditPopout(group.Id, p => p.Pinned = true);
        Assert.Empty(settings.PinnedFor(Me));
        Assert.Single(settings.PinnedFor(Other));
    }

    [Fact]
    public void ADeletedTabIsForgotten()
    {
        var settings = Fresh();
        settings.EditPopout("battle", p => p.Pinned = true);
        settings.DeleteTab(settings.Tabs.First(t => t.Id == "battle"));
        Assert.Empty(settings.Popouts);
    }

    [Fact]
    public void WithNothingChosenNothingIsKept()
    {
        var settings = Fresh();
        settings.EditPopout("battle", p => (p.Pinned, p.NoBox) = (true, true));
        settings.EditPopout("battle", p => p.Pinned = false);
        Assert.True(settings.Popout("battle")!.NoBox);
        settings.EditPopout("battle", p => p.NoBox = false);
        Assert.Null(settings.Popout("battle"));
    }
}
