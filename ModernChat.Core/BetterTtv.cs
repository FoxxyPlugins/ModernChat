using System.Reflection;

namespace ModernChat.Core;

/// <summary>
/// Emotes from BetterTTV: its own and some that many Twitch channels use, picked by hand. The list comes with ModernChat, so only
/// pictures are asked for on the internet, and nobody can put something else behind a name.
/// </summary>
public static class BetterTtv
{
    public const string Category = "BetterTTV";

    /// <summary>In twice the smallest size, which is sharp up to about 56 pixels.</summary>
    public static string Picture(string id) => $"https://cdn.betterttv.net/emote/{id}/2x";

    /// <param name="ordinary">Whether something is a usual word. Then it is only an emote between colons, or people's sentences would fill with pictures.</param>
    public static List<EmojiInfo> All(Func<string, bool> ordinary)
    {
        using var reader = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("ModernChat.betterttv.txt")!);
        var all = new List<EmojiInfo>();
        while (reader.ReadLine() is { } line)
            if (line.Split(' ') is [var code, var id])
                all.Add(new EmojiInfo([code], 0, 0, Category) { Source = EmojiSource.BetterTtv, Id = id, IsWord = !ordinary(code), Words = code });
        return all;
    }
}
