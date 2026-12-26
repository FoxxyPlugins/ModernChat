using System.Security.Cryptography;
using System.Text;

namespace ModernChat.Core;

/// <summary>
/// Finds out who has ModernChat, through a small server that knows only that. It gets scrambled ids instead of names, and
/// no messages. While it can't be reached nothing changes: people are still recognized by the <see cref="Mark"/>.
/// </summary>
/// <param name="post">Sends a request away from the game's thread and gives back the answer, or null when there was none.</param>
/// <param name="save">Runs when the settings changed.</param>
public sealed class Presence(ChatSettings settings, Func<string, Task<string?>> post, Action save)
{
    /// <summary>The server forgets people it hasn't heard from in 30 days.</summary>
    private static readonly TimeSpan Renew = TimeSpan.FromHours(20);
    private static readonly TimeSpan AskAgain = TimeSpan.FromHours(6);
    private static readonly TimeSpan FirstRetry = TimeSpan.FromMinutes(2), LastRetry = TimeSpan.FromHours(1);
    private static readonly TimeSpan FirstPause = TimeSpan.FromSeconds(30), LastPause = TimeSpan.FromMinutes(30);
    private const int Most = 50;

    private readonly HashSet<PlayerId> wanted = [];
    private readonly Dictionary<PlayerId, (DateTime Next, TimeSpan Wait)> asked = [];
    private readonly Dictionary<PlayerId, DateTime> renewed = [];
    private Task<string?>? running;
    private Action<string, DateTime> finish = (_, _) => { };
    private DateTime next;
    private TimeSpan pause = FirstPause;

    /// <summary>The last request got an answer. Null before the first one.</summary>
    public bool? Reached { get; private set; }

    /// <summary>
    /// The id the server knows a character by. Slow to work out on purpose, so that trying out long lists of names is slow too.
    /// </summary>
    public static string Id(PlayerId player) => Convert.ToHexStringLower(Rfc2898DeriveBytes.Pbkdf2(
        Encoding.UTF8.GetBytes(player.Key.ToLowerInvariant()), "ModernChat presence 1"u8, 200_000, HashAlgorithmName.SHA256, 32));

    /// <summary>Only someone with this key can take a character's entry away again. Different for each, so that they can't be told to be one person's.</summary>
    public static string Key(string secret, string id) => Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(id)));

    /// <summary>Someone is on screen: find out about them, unless that was just done. Cheap enough for every frame.</summary>
    public void Want(PlayerId player, DateTime now)
    {
        if (settings.FindOthers && (!asked.TryGetValue(player, out var last) || now >= last.Next)) wanted.Add(player);
    }

    /// <summary>Call it every frame. One request at a time.</summary>
    /// <param name="me">The character logged in, if any.</param>
    public void Update(PlayerId? me, DateTime now)
    {
        if (running != null)
        {
            if (!running.IsCompleted) return;
            var answer = running.IsCompletedSuccessfully ? running.Result : null;
            running = null;
            Reached = answer != null;
            if (answer == null)
            {
                next = now + pause;
                pause = pause * 2 < LastPause ? pause * 2 : LastPause;
                return;
            }

            pause = FirstPause;
            next = now + TimeSpan.FromSeconds(1);
            finish(answer, now);
        }

        if (now < next) return;
        if (!settings.FindOthers) Leave();
        else if (me is { } player && (!renewed.TryGetValue(player, out var last) || now - last > Renew)) Join(player);
        else if (wanted.Count > 0) Ask(me);
    }

    private void Join(PlayerId me)
    {
        var secret = Secret();
        // Remembered first: should the answer get lost, it can still be taken back later.
        if (settings.Listed.Add(me.Key)) save();
        Start(() => Change("on", me, secret), (_, now) => renewed[me] = now);
    }

    /// <summary>Turned off: every character of this PC is taken out, and after that nothing is sent any more.</summary>
    private void Leave()
    {
        wanted.Clear();
        asked.Clear();
        renewed.Clear();
        settings.Unlist();
        if (settings.Listed.Count == 0) return;
        var key = settings.Listed.First();
        if (PlayerId.Parse(key) is not { } player)
        {
            settings.Listed.Remove(key);
            save();
            return;
        }

        var secret = Secret();
        Start(() => Change("off", player, secret), (_, _) =>
        {
            settings.Listed.Remove(key);
            save();
        });
    }

    private void Ask(PlayerId? me)
    {
        if (me is { } self) wanted.Remove(self);
        var people = wanted.Take(Most).ToList();
        if (people.Count == 0) return;
        Start(() => $$"""{"ask":[{{string.Join(',', people.Select(p => $"\"{Id(p)}\""))}}]}""", (answer, now) =>
        {
            for (var i = 0; i < people.Count; i++)
            {
                var player = people[i];
                wanted.Remove(player);
                // Turned off while the answer was on its way.
                if (!settings.FindOthers || answer.Length != people.Count) continue;
                var has = answer[i] == '1';
                settings.SetListed(player, has);
                // Someone may get it any moment, but most never will.
                var wait = has || !asked.TryGetValue(player, out var last) || last.Wait == AskAgain ? FirstRetry : last.Wait * 2 < LastRetry ? last.Wait * 2 : LastRetry;
                if (has) wait = AskAgain;
                asked[player] = (now + wait, wait);
            }
        });
    }

    private static string Change(string what, PlayerId player, string secret)
    {
        var id = Id(player);
        return $$"""{"{{what}}":"{{id}}","key":"{{Key(secret, id)}}"}""";
    }

    private void Start(Func<string> request, Action<string, DateTime> done)
    {
        finish = done;
        running = Task.Run(() => post(request()));
    }

    private string Secret()
    {
        if (settings.PresenceKey.Length > 0) return settings.PresenceKey;
        settings.PresenceKey = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        save();
        return settings.PresenceKey;
    }
}
