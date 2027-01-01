namespace ModernChat.Core.Tests;

public class PresenceTests
{
    private static readonly PlayerId Me = new("Ivo Hawthorn", "Gilgamesh"), Aria = new("Aria Starling", "Cactuar"), Nell = new("Nell Ashdown", "Gilgamesh");

    /// <summary>Stands in for the server.</summary>
    private sealed class Line
    {
        public Dictionary<string, HashSet<string>> Entries { get; } = [];
        public List<string> Requests { get; } = [];
        public bool Down { get; set; }
        public ChatSettings Settings { get; } = new();
        public Presence Presence { get; }
        public DateTime Now { get; set; } = new(2027, 1, 1, 12, 0, 0, DateTimeKind.Utc);

        public Line() => Presence = new Presence(Settings, Answer, () => { });

        private Task<string?> Answer(string request)
        {
            lock (Requests) Requests.Add(request);
            if (Down) return Task.FromResult<string?>(null);
            using var json = System.Text.Json.JsonDocument.Parse(request);
            var root = json.RootElement;
            if (root.TryGetProperty("ask", out var ask)) return Task.FromResult<string?>(string.Concat(ask.EnumerateArray().Select(i => Entries.GetValueOrDefault(i.GetString()!)?.Count > 0 ? '1' : '0')));
            var key = root.GetProperty("key").GetString()!;
            if (root.TryGetProperty("on", out var on)) (Entries.TryGetValue(on.GetString()!, out var keys) ? keys : Entries[on.GetString()!] = []).Add(key);
            else Entries.GetValueOrDefault(root.GetProperty("off").GetString()!)?.Remove(key);
            return Task.FromResult<string?>("");
        }

        /// <summary>Lets time pass until everything that waits is done.</summary>
        public void Run(double minutes = 0.1, PlayerId? me = null)
        {
            for (var end = Now.AddMinutes(minutes); Now < end; Now = Now.AddSeconds(2))
            {
                Presence.Update(me ?? Me, Now);
                // Working out an id takes real time, more on a busy machine.
                Thread.Sleep(minutes < 1 ? 200 : 1);
            }
        }
    }

    [Fact]
    public void Someone_with_ModernChat_is_found_when_their_chat_opens()
    {
        var line = new Line();
        line.Entries[Presence.Id(Aria)] = ["theirs"];
        line.Presence.Want(Aria, line.Now);
        line.Presence.Want(Nell, line.Now);
        line.Run(0.3);
        Assert.True(line.Settings.HasModernChat(Aria));
        Assert.False(line.Settings.HasModernChat(Nell));
        Assert.True(line.Entries.ContainsKey(Presence.Id(Me)));
        Assert.Equal(2, line.Requests.Count);
        line.Presence.Want(Aria, line.Now);
        line.Presence.Want(Nell, line.Now);
        line.Run();
        Assert.Equal(2, line.Requests.Count);
    }

    [Fact]
    public void Names_and_the_secret_never_leave()
    {
        var line = new Line();
        line.Presence.Want(Aria, line.Now);
        line.Run(0.3);
        Assert.All(line.Requests, r => Assert.Matches("""^\{("ask":\["[0-9a-f]{64}"\]|"on":"[0-9a-f]{64}","key":"[0-9a-f]{64}")\}$""", r));
        Assert.All(line.Requests, r => Assert.DoesNotContain(line.Settings.PresenceKey, r));
        Assert.Equal(Presence.Id(Aria), Presence.Id(new("aria starling", "cactuar")));
    }

    [Fact]
    public void Turning_it_off_takes_every_character_out_and_then_sends_nothing()
    {
        var line = new Line();
        line.Entries[Presence.Id(Aria)] = ["theirs"];
        line.Presence.Want(Aria, line.Now);
        line.Run(0.3);
        line.Run(0.2, Nell);
        Assert.Equal(2, line.Settings.Listed.Count);
        line.Settings.FindOthers = false;
        Assert.False(line.Settings.HasModernChat(Aria));
        line.Run(0.4);
        Assert.Empty(line.Settings.Listed);
        Assert.Empty(line.Entries[Presence.Id(Me)]);
        Assert.Empty(line.Entries[Presence.Id(Nell)]);
        var sent = line.Requests.Count;
        line.Presence.Want(Nell, line.Now);
        line.Run();
        Assert.Equal(sent, line.Requests.Count);
    }

    [Fact]
    public void Off_from_the_start_sends_nothing_at_all()
    {
        var line = new Line { Settings = { FindOthers = false } };
        line.Presence.Want(Aria, line.Now);
        line.Run();
        Assert.Empty(line.Requests);
    }

    [Fact]
    public void While_the_server_is_down_it_is_tried_less_and_less_and_the_mark_still_works()
    {
        var line = new Line { Down = true };
        line.Entries[Presence.Id(Aria)] = ["theirs"];
        line.Presence.Want(Aria, line.Now);
        line.Run(60);
        Assert.False(line.Presence.Reached);
        Assert.InRange(line.Requests.Count, 3, 8);
        Assert.False(line.Settings.HasModernChat(Aria));
        line.Settings.Learn(new ChatLine { Channel = Channel.Tell, Player = Nell, With = Nell, Marked = true, Runs = [new("hi there")] });
        Assert.True(line.Settings.HasModernChat(Nell));
        line.Down = false;
        line.Run(31);
        line.Run(0.3);
        Assert.True(line.Presence.Reached);
        Assert.True(line.Settings.HasModernChat(Aria));
    }

    [Fact]
    public void A_message_without_the_mark_does_not_change_what_the_server_says()
    {
        var s = new ChatSettings();
        s.SetListed(Aria, true);
        ChatLine Line(bool? marked) => new() { Channel = Channel.Tell, Player = Aria, With = Aria, Marked = marked, Runs = [new("hello there")] };
        s.Learn(Line(null));
        Assert.True(s.HasModernChat(Aria));
        s.Learn(Line(true));
        s.Learn(Line(false));
        Assert.True(s.HasModernChat(Aria));
        s.SetListed(Aria, false);
        s.Learn(Line(false));
        Assert.False(s.HasModernChat(Aria));
        s.Learn(Line(true));
        Assert.True(s.HasModernChat(Aria));
    }
}
