namespace ModernChat.Core.Tests;

public sealed class WaitingLineTests
{
    private static readonly PlayerId Rowan = new("Rowan Hale", "Gilgamesh"), Nell = new("Nell O'Dea", "Gilgamesh");
    private static readonly DateTimeOffset At = new(2026, 12, 28, 6, 38, 38, TimeSpan.Zero);

    private static ChatLine Line(string text, double seconds, bool own = true) =>
        new() { Time = At.AddSeconds(seconds), Channel = Channel.Tell, Player = own ? Rowan : Nell, With = Nell, Own = own, Runs = [new(text)] };

    [Fact]
    public void Finds_the_line_the_game_showed_for_a_message()
    {
        var lines = new[] { Line("hi", -900), Line("hi", -1), Line("hi", 0, false), Line("other", 0) };
        Assert.Same(lines[1], WaitingTell.Find(lines, "hi ", At, true));
        Assert.Same(lines[2], WaitingTell.Find(lines, "hi", At, false));
        Assert.Null(WaitingTell.Find(lines, "hi", At.AddSeconds(20), true));
        Assert.Same(lines[2], WaitingTell.Find(lines, "hi", At.AddMinutes(4), false));
        Assert.Null(WaitingTell.Find(lines, "hello", At, true));
    }

    [Fact]
    public void Takes_one_line_out_of_the_saved_messages()
    {
        var folder = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var history = new History(folder);
            foreach (var text in new[] { "one", "two", "one" }) history.Append(Rowan, Line(text, 0));
            history.Remove(Rowan, Line("one", 0));
            history.Remove(Rowan, Line("three", 0));
            Assert.Equal(["one", "two"], history.Load(Rowan, Nell).Select(l => l.Text));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }
}
