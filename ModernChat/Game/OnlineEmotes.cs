using System.Net.Http;
using System.Numerics;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Textures.TextureWraps;
using Dalamud.Plugin.Services;
using ModernChat.Core;
using ModernChat.Ui;

namespace ModernChat.Game;

/// <summary>The pictures of BetterTTV's emotes: downloaded when they are first on screen, and then kept on this PC.</summary>
public sealed class OnlineEmotes(ITextureProvider textures, IPluginLog log, string folder, Func<string, bool> ordinary) : IDisposable
{
    private const int LargestPicture = 3 << 20;
    private static readonly TimeSpan Unseen = TimeSpan.FromMinutes(2), Again = TimeSpan.FromMinutes(1);

    private sealed record Loaded(IDalamudTextureWrap Texture, GifSheet? Moving);

    private sealed class Entry(Task<Loaded?> loading)
    {
        public Task<Loaded?> Loading { get; } = loading;
        public DateTime Seen { get; set; } = DateTime.UtcNow;
    }

    private readonly HttpClient client = new(new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false }) { Timeout = TimeSpan.FromSeconds(20) };
    private readonly CancellationTokenSource stop = new();
    private readonly SemaphoreSlim few = new(6);
    // Only used while drawing, so on one thread.
    private readonly Dictionary<string, Entry> pictures = [];
    private DateTime nextSweep;
    private int wanted;

    /// <summary>Turns them on or off. Off, nothing is asked for on the internet.</summary>
    public void Use(bool on)
    {
        var mine = Interlocked.Increment(ref wanted);
        if (!on) Emoji.SetOnline([]);
        // The list of usual words takes a moment.
        else Task.Run(() =>
        {
            Speller.Prepare();
            var all = BetterTtv.All(ordinary);
            if (Volatile.Read(ref wanted) == mine) Emoji.SetOnline(all);
        });
    }

    private async Task<byte[]?> Get(string address)
    {
        try
        {
            using var response = await client.GetAsync(address, HttpCompletionOption.ResponseHeadersRead, stop.Token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) return null;
            await using var stream = await response.Content.ReadAsStreamAsync(stop.Token).ConfigureAwait(false);
            using var data = new MemoryStream();
            var part = new byte[16384];
            while (await stream.ReadAsync(part, stop.Token).ConfigureAwait(false) is > 0 and var read)
            {
                if (data.Length + read > LargestPicture) return null;
                data.Write(part, 0, read);
            }

            return data.ToArray();
        }
        catch (Exception e) when (e is HttpRequestException or IOException || e is OperationCanceledException && !stop.IsCancellationRequested)
        {
            return null;
        }
    }

    private void Save(string file, byte[] data)
    {
        try
        {
            Directory.CreateDirectory(folder);
            // Whole or not at all, also when two do it at once.
            var part = $"{file}.{Guid.NewGuid():N}";
            File.WriteAllBytes(part, data);
            File.Move(part, file, true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            log.Warning(e, "Could not keep {File}", file);
        }
    }

    public EmojiPicture? Picture(EmojiInfo emoji)
    {
        var now = DateTime.UtcNow;
        Sweep(now);
        if (!pictures.TryGetValue(emoji.Id, out var entry)) pictures[emoji.Id] = entry = new(Task.Run(() => Load(emoji.Id)));
        // One that failed is left to go, and so tried again after a while.
        if (!entry.Loading.IsCompletedSuccessfully || entry.Loading.Result is not { } loaded) return null;
        entry.Seen = now;
        if (loaded.Moving is not { } moving) return new(loaded.Texture.Handle, Vector2.Zero, Vector2.One, (float)loaded.Texture.Width / loaded.Texture.Height);
        var frame = moving.FrameAt(Environment.TickCount64);
        var size = new Vector2((float)moving.Width / moving.SheetWidth, (float)moving.Height / moving.SheetHeight);
        var from = new Vector2(frame % moving.Columns, frame / moving.Columns) * size;
        return new(loaded.Texture.Handle, from, from + size, (float)moving.Width / moving.Height);
    }

    private async Task<Loaded?> Load(string id)
    {
        await few.WaitAsync(stop.Token).ConfigureAwait(false);
        try
        {
            var file = Path.Combine(folder, id);
            var saved = File.Exists(file);
            var data = saved ? await File.ReadAllBytesAsync(file, stop.Token).ConfigureAwait(false) : await Get(BetterTtv.Picture(id)).ConfigureAwait(false);
            if (data is not { Length: > 0 }) return null;
            Loaded? loaded;
            try
            {
                loaded = await Decode(id, data).ConfigureAwait(false);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                log.Warning(e, "Could not read the picture of emote {Id}", id);
                if (saved) File.Delete(file);
                return null;
            }

            if (!saved) Save(file, data);
            return loaded;
        }
        finally
        {
            few.Release();
        }
    }

    private async Task<Loaded?> Decode(string id, byte[] data)
    {
        if (Gif.Read(data) is { } moving)
            return new(await textures.CreateFromRawAsync(RawImageSpecification.Rgba32(moving.SheetWidth, moving.SheetHeight), moving.Rgba, "ModernChat " + id, stop.Token).ConfigureAwait(false), moving);
        return new(await textures.CreateFromImageAsync(data, "ModernChat " + id, stop.Token).ConfigureAwait(false), null);
    }

    /// <summary>Pictures that were not on screen for a while make room for others.</summary>
    private void Sweep(DateTime now)
    {
        if (now < nextSweep) return;
        nextSweep = now + TimeSpan.FromSeconds(10);
        foreach (var (id, entry) in pictures.ToList())
        {
            if (!entry.Loading.IsCompleted) continue;
            var loaded = entry.Loading.IsCompletedSuccessfully ? entry.Loading.Result : null;
            if (now - entry.Seen < (loaded == null ? Again : Unseen)) continue;
            loaded?.Texture.Dispose();
            pictures.Remove(id);
        }
    }

    public void Dispose()
    {
        Interlocked.Increment(ref wanted);
        stop.Cancel();
        client.Dispose();
        foreach (var entry in pictures.Values)
            entry.Loading.ContinueWith(t => t.Result?.Texture.Dispose(), CancellationToken.None, TaskContinuationOptions.OnlyOnRanToCompletion, TaskScheduler.Default);
        Emoji.SetOnline([]);
        Emoji.SetGame([]);
    }
}
