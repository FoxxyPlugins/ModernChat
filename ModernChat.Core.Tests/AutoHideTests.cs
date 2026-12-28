namespace ModernChat.Core.Tests;

public class AutoHideTests
{
    private static readonly DateTime Start = new(2026, 12, 28, 12, 0, 0, DateTimeKind.Utc);
    private readonly ChatSettings settings = new();
    private readonly AutoHide hide;

    public AutoHideTests()
    {
        hide = new AutoHide(settings);
        hide.Use(Start);
    }

    private void At(double seconds, bool combat = false, bool duty = false) => hide.Update(Start.AddSeconds(seconds), combat, duty);

    [Fact]
    public void EverythingIsOffAtFirst()
    {
        At(10000, combat: true, duty: true);
        Assert.False(hide.Away);
        Assert.False(hide.Idle);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void EachOptionOnlyDoesItsOwn(bool inCombat, bool inDuties)
    {
        (settings.HideInCombat, settings.HideInDuties) = (inCombat, inDuties);
        At(100, combat: true);
        Assert.Equal(inCombat, hide.Away);
        At(200);
        Assert.False(hide.Away);
        At(300, duty: true);
        Assert.Equal(inDuties, hide.Away);
        Assert.False(hide.Idle);
    }

    [Fact]
    public void AFightRightAfterAnotherKeepsItHidden()
    {
        settings.HideInCombat = true;
        At(100, combat: true);
        At(101);
        Assert.True(hide.Away);
        At(102, combat: true);
        At(104.9);
        Assert.True(hide.Away);
        At(105.1);
        Assert.False(hide.Away);
    }

    [Fact]
    public void AFightDoesNotCountWhileTheOptionIsOff()
    {
        At(100, combat: true);
        settings.HideInCombat = true;
        At(101);
        Assert.False(hide.Away);
    }

    [Fact]
    public void UsingItInAFightShowsItForAMoment()
    {
        settings.HideInCombat = true;
        At(100, combat: true);
        hide.Use(Start.AddSeconds(101));
        Assert.False(hide.Away);
        At(105, combat: true);
        Assert.False(hide.Away);
        At(107, combat: true);
        Assert.True(hide.Away);
    }

    [Fact]
    public void AMessageBringsItBackFromIdle()
    {
        (settings.HideWhenIdle, settings.IdleSeconds) = (true, 30);
        At(29);
        Assert.False(hide.Idle);
        At(31);
        Assert.True(hide.Idle);
        hide.Hear(Start.AddSeconds(40));
        At(40);
        Assert.False(hide.Idle);
        At(71);
        Assert.True(hide.Idle);
    }

    [Fact]
    public void AMessageDoesNotBringItBackInADuty()
    {
        (settings.HideWhenIdle, settings.HideInDuties) = (true, true);
        At(100, duty: true);
        hide.Hear(Start.AddSeconds(101));
        At(101, duty: true);
        Assert.True(hide.Away);
    }

    [Fact]
    public void WhatCameInDuringAFightIsShownAfterIt()
    {
        (settings.HideWhenIdle, settings.IdleSeconds, settings.HideInCombat) = (true, 30, true);
        At(100, combat: true);
        hide.Hear(Start.AddSeconds(101));
        At(200, combat: true);
        At(204);
        Assert.False(hide.Away);
        Assert.False(hide.Idle);
        At(235);
        Assert.True(hide.Idle);
    }

    [Theory]
    [InlineData(Channel.Say, true, false, true)]
    [InlineData(Channel.Say, false, false, false)]
    [InlineData(Channel.Say, true, true, false)]
    [InlineData(Channel.Tell, false, true, true)]
    [InlineData(Channel.Battle, true, false, false)]
    public void OnlyMessagesThatAreCountedAreNews(Channel channel, bool counts, bool closed, bool news)
    {
        settings.Tabs.Add(new TabSettings { Channels = [Channel.Say, Channel.Battle], ShowUnread = counts, Closed = closed });
        Assert.Equal(news, AutoHide.IsNews(new ChatLine { Channel = channel, Runs = Links.Find("Hello").ToArray() }, settings));
    }
}
