namespace ModernChat.Core.Tests;

public class LastUsedTests
{
    private static readonly DateTime Start = new(2026, 12, 28, 12, 0, 0, DateTimeKind.Utc);
    private static DateTime At(int seconds) => Start.AddSeconds(seconds);

    [Fact]
    public void TheKeysGoBackToThePopOutJustTypedIn() =>
        Assert.Equal("pop-out", LastUsed.Pick(At(1), [("pop-out", true, At(2))]));

    [Fact]
    public void TheMainWindowHasThemWhenItWasUsedLast() =>
        Assert.Null(LastUsed.Pick(At(3), [("pop-out", true, At(2)), ("rp", true, At(1))]));

    [Fact]
    public void OfSeveralTheLastOneCounts() =>
        Assert.Equal("second", LastUsed.Pick(At(1), [("first", true, At(2)), ("second", true, At(4)), ("rp", true, At(3))]));

    [Fact]
    public void AClosedWindowIsPassedOver()
    {
        Assert.Null(LastUsed.Pick(At(1), [("closed", false, At(5))]));
        Assert.Equal("rp", LastUsed.Pick(At(1), [("closed", false, At(5)), ("rp", true, At(2))]));
    }

    [Fact]
    public void AWindowThatOpenedByItselfWasNeverUsed() =>
        Assert.Null(LastUsed.Pick(default, [("new", true, default(DateTime))]));
}
