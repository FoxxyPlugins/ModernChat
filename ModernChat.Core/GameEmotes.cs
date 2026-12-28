using System.Text;

namespace ModernChat.Core;

/// <summary>Emoji made from what the game has pictures of. They start with xiv_, so :wave: stays the standard one.</summary>
public static class GameEmotes
{
    public const string Prefix = "xiv_";

    /// <summary>In the order they are shown in.</summary>
    public const string Emotes = "Emotes", Jobs = "Jobs and roles", Marks = "Markers", Minions = "Minions";

    public static readonly IReadOnlyList<(string Name, uint Icon)> Roles = [("Tank", 62581), ("Healer", 62582), ("DPS", 62583), ("Melee DPS", 62584), ("Ranged DPS", 62586), ("Caster DPS", 62587)];

    /// <param name="title">What the game calls it, in English: everyone has to get the same names.</param>
    /// <param name="icon">The number of its picture.</param>
    /// <param name="shorter">Another name to find it by, such as WHM.</param>
    /// <returns>Null for the empty places in the game's lists.</returns>
    public static EmojiInfo? Make(string title, uint icon, string category, string? shorter = null)
    {
        var name = Slug(title);
        if (name.Length == 0 || icon == 0) return null;
        string[] names = shorter is { Length: > 0 } && Slug(shorter) is { Length: > 0 } other && other != name ? [Prefix + name, Prefix + other] : [Prefix + name];
        return new EmojiInfo(names, 0, 0, category) { Source = EmojiSource.Game, Icon = icon, Words = $"({Letters(title).Trim()})" };
    }

    /// <summary>Without the marks on letters, as in köttr.</summary>
    private static string Letters(string title) => string.Concat(title.Normalize(NormalizationForm.FormD).Where(char.IsAscii));

    /// <summary>"Wind-up Y'shtola" as wind_up_yshtola.</summary>
    private static string Slug(string title)
    {
        var slug = new StringBuilder();
        foreach (var c in Letters(title))
        {
            if (char.IsAsciiLetterOrDigit(c)) slug.Append(char.ToLowerInvariant(c));
            else if (c is ' ' or '-' or '/' && slug.Length > 0 && slug[^1] != '_') slug.Append('_');
        }

        return slug.ToString().TrimEnd('_');
    }
}
