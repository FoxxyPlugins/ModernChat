using ModernChat.Core;

public sealed class HistoryPlaceTests : IDisposable
{
    private static readonly PlayerId Me = new("Rowan Hale", "Gilgamesh"), Aria = new("Aria Starling", "Cactuar");
    private readonly string root = Directory.CreateTempSubdirectory("modernchat").FullName;
    private string Old => Path.Combine(root, "old");
    private string New => Path.Combine(root, "new");

    public void Dispose() => Directory.Delete(root, true);

    private static ChatLine Tell(string text, int minute) => new()
    {
        Time = new DateTimeOffset(new DateTime(2026, 12, 27, 20, minute, 0)), Channel = Channel.Tell, Player = Aria, With = Aria, Runs = [new(text)],
    };

    private static ChatLine Party(string text, int minute) => new()
    {
        Time = new DateTimeOffset(new DateTime(2026, 12, 27, 20, minute, 0)), Channel = Channel.Party, Player = Aria, Runs = [new(text)],
    };

    private static string[] Files(string folder) => Directory.Exists(folder) ? Directory.GetFiles(folder, "*", SearchOption.AllDirectories) : [];

    [Fact]
    public void Everything_moves_and_goes_on_in_the_new_folder()
    {
        var history = new History(Old);
        var channels = new ChannelLog(Old);
        channels.Open(Me);
        history.Append(Me, Tell("one", 1));
        history.Append(Me, "code", Tell("in the group", 1).In("code"));
        channels.Add(Party("pull", 1));
        channels.Flush();
        var dm = Files(Old).Single(f => f.Contains("Aria"));
        var date = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(dm, date);

        var files = HistoryPlace.Copy(Old, New);
        Assert.Equal(3, files.Count);
        Assert.Equal(3, Files(Old).Length);
        history.Use(New);
        channels.Use(New);
        Assert.Equal(date, history.Recent(Me).Single().Last.UtcDateTime);
        Assert.True(HistoryPlace.Clear(Old, files));
        Assert.Empty(Directory.GetFileSystemEntries(Old));

        history.Append(Me, Tell("two", 2));
        channels.Add(Party("again", 2));
        channels.Flush();
        Assert.Equal(["one", "two"], new History(New).Load(Me, Aria).Select(l => l.Text));
        Assert.Equal(["in the group"], new History(New).Load(Me, "code").Select(l => l.Text));
        Assert.Equal(["pull", "again"], new ChannelLog(New).Open(Me).Select(l => l.Text));
        Assert.Empty(Files(Old));
    }

    [Fact]
    public void What_is_there_already_is_kept_in_order_and_nothing_is_doubled()
    {
        var (a, b) = (new History(Old), new History(New));
        foreach (var line in new[] { Tell("one", 1), Tell("ha", 3), Tell("ha", 3) }) a.Append(Me, line);
        foreach (var line in new[] { Tell("one", 1), Tell("two", 2), Tell("ha", 3), Tell("four", 4) }) b.Append(Me, line);
        var (c, d) = (new ChannelLog(Old), new ChannelLog(New));
        c.Open(Me);
        d.Open(Me);
        c.Add(Party("later", 2));
        d.Add(Party("sooner", 1));
        c.Flush();
        d.Flush();

        HistoryPlace.Copy(Old, New);
        HistoryPlace.Copy(Old, New);
        Assert.Equal(["one", "two", "ha", "ha", "four"], b.Load(Me, Aria).Select(l => l.Text));
        c.Use(New);
        c.Add(Party("last", 3));
        c.Flush();
        Assert.Equal(["sooner", "later", "last"], new ChannelLog(New).Open(Me).Select(l => l.Text));
    }

    [Fact]
    public void Notes_without_a_time_stay_below_their_line() =>
        Assert.Equal(["[2026-12-27 20:01:00] a", "note", "[2026-12-27 20:02:00] b", "[2026-12-27 20:03:00] c"],
            HistoryPlace.Merge(["[2026-12-27 20:01:00] a", "note", "[2026-12-27 20:03:00] c"], ["[2026-12-27 20:02:00] b"]));

    [Fact]
    public void A_folder_with_other_things_gets_one_of_its_own_and_those_things_stay()
    {
        Directory.CreateDirectory(New);
        Assert.Equal(New, HistoryPlace.In(New));
        File.WriteAllText(Path.Combine(New, "holiday.jpg"), "");
        Assert.Equal(Path.Combine(New, HistoryPlace.Name), HistoryPlace.In(New + Path.DirectorySeparatorChar));

        new History(New).Append(Me, Tell("one", 1));
        Assert.Equal(New, HistoryPlace.In(New));
        HistoryPlace.Clear(New, HistoryPlace.Copy(New, Old));
        Assert.Equal([Path.Combine(New, "holiday.jpg")], Files(New));
        Assert.Single(Files(Old));
    }

    [Fact]
    public void When_a_file_cant_be_copied_the_old_folder_is_whole_and_no_copies_stay()
    {
        var history = new History(Old);
        history.Append(Me, Tell("one", 1));
        history.Append(Me, "code", Tell("group", 1).In("code"));
        // A file is in the way of one of the folders.
        Directory.CreateDirectory(Path.Combine(New, Me.Key));
        File.WriteAllText(Path.Combine(New, Me.Key, "Group chats"), "");
        Assert.ThrowsAny<IOException>(() => HistoryPlace.Copy(Old, New));
        Assert.Equal(2, Files(Old).Length);
        Assert.Equal([Path.Combine(New, Me.Key, "Group chats")], Files(New));
    }

    [Fact]
    public void Folders_are_compared_whole()
    {
        Assert.True(HistoryPlace.Inside(Path.Combine(Old, "x"), Old));
        Assert.False(HistoryPlace.Inside(Old + "er", Old));
        Assert.False(HistoryPlace.Inside(Old, Old));
        Assert.True(HistoryPlace.Same(Old + Path.DirectorySeparatorChar, Old));
        File.WriteAllText(Old, "a file, not a folder");
        Assert.False(HistoryPlace.Ready(Path.Combine(Old, "x")));
        Assert.True(HistoryPlace.Ready(New));
        Assert.Empty(Files(New));
    }
}
