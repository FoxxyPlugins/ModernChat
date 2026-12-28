using System.Text;

namespace ModernChat.Core;

/// <summary>
/// Messages for people without ModernChat, who see exactly what is sent: one line, no Markdown marks, and only
/// faces and symbols the game can show.
/// </summary>
public static class Plain
{
    // The symbols are ones Japanese keyboards have always had, so the game's font has them.
    private static readonly Dictionary<string, string> StandIns = new()
    {
        ["slightly_smiling_face"] = ":)", ["smiley"] = ":)", ["smile"] = ":D", ["grinning"] = ":D", ["grin"] = ":D", ["blush"] = "^_^", ["relaxed"] = "^_^",
        ["laughing"] = "xD", ["joy"] = "xD", ["rolling_on_the_floor_laughing"] = "xD", ["sweat_smile"] = "^_^;", ["wink"] = ";)",
        ["stuck_out_tongue"] = ":P", ["stuck_out_tongue_winking_eye"] = ";P", ["heart_eyes"] = "\u2665_\u2665", ["smiling_face_with_3_hearts"] = ":)\u2665",
        ["kissing_heart"] = ":*", ["neutral_face"] = ":|", ["expressionless"] = "-_-", ["disappointed"] = ":(", ["slightly_frowning_face"] = ":(",
        ["white_frowning_face"] = ":(", ["cry"] = ":'(", ["sob"] = "T_T", ["open_mouth"] = ":O", ["astonished"] = "O_O", ["scream"] = "D:", ["angry"] = ">:(",
        ["rage"] = ">:(", ["sunglasses"] = "B)", ["confused"] = ":/", ["smiling_imp"] = ">:)", ["sleeping"] = "zzz", ["shrug"] = "(shrug)",
        ["heart"] = "\u2665", ["hearts"] = "\u2665", ["blue_heart"] = "\u2665", ["green_heart"] = "\u2665", ["yellow_heart"] = "\u2665", ["purple_heart"] = "\u2665",
        ["orange_heart"] = "\u2665", ["black_heart"] = "\u2665", ["white_heart"] = "\u2665", ["pink_heart"] = "\u2665", ["light_blue_heart"] = "\u2665",
        ["grey_heart"] = "\u2665", ["sparkling_heart"] = "\u2665", ["broken_heart"] = "</3", ["two_hearts"] = "\u2665\u2665", ["revolving_hearts"] = "\u2665\u2665",
        ["spades"] = "\u2660", ["clubs"] = "\u2663", ["diamonds"] = "\u2666", ["star"] = "\u2605", ["star2"] = "\u2605", ["sparkles"] = "\u2606",
        ["musical_note"] = "\u266A", ["notes"] = "\u266A\u266A", ["tada"] = "\\o/", ["raised_hands"] = "\\o/", ["wave"] = "o/", ["+1"] = "+1", ["-1"] = "-1", ["100"] = "100%",
        ["arrow_right"] = "\u2192", ["arrow_left"] = "\u2190", ["arrow_up"] = "\u2191", ["arrow_down"] = "\u2193", ["male_sign"] = "\u2642", ["female_sign"] = "\u2640",
        ["question"] = "?", ["grey_question"] = "?", ["exclamation"] = "!", ["grey_exclamation"] = "!", ["bangbang"] = "!!", ["interrobang"] = "!?",
    };

    // The first emoji of each is the one it is read back as.
    private static readonly Dictionary<string, string> Names = StandIns.GroupBy(p => p.Value).ToDictionary(g => g.Key, g => g.First().Key);

    public static IEnumerable<string> Known => StandIns.Keys;

    /// <summary>Characters that are emoji elsewhere, but which the game shows as they are.</summary>
    public static bool Shows(char c) => c is '\u2660' or '\u2663' or '\u2665' or '\u2666' or '\u2640' or '\u2642';

    public static string Text(string text)
    {
        text = string.Join(' ', text.ReplaceLineEndings("\n").Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0));
        return Faces(Unmark(text));
    }

    /// <summary>What stands for an emoji: a face or symbol, or else its name, like (pizza).</summary>
    public static string For(EmojiInfo emoji) => StandIns.GetValueOrDefault(emoji.Name) ?? emoji.Words ?? $"({emoji.Name.Replace('_', ' ')})";

    /// <summary>What stands for an emoji where it has to be read back as the same one, so without spaces.</summary>
    public static string Exact(EmojiInfo emoji) =>
        StandIns.TryGetValue(emoji.Name, out var text) && Names[text] == emoji.Name ? text : $"({emoji.Name})";

    public static EmojiInfo? Read(string exact) =>
        Names.TryGetValue(exact, out var name) ? Emoji.Find(name) : exact is ['(', .., ')'] ? Emoji.Find(exact[1..^1]) : null;

    /// <summary>Takes the marks out, except single stars: *waves* is how people write what they do, with or without a plugin.</summary>
    private static string Unmark(string text)
    {
        var skip = new HashSet<int>();
        foreach (var span in Markdown.Find(text).Where(s => s.Mark != "*"))
            for (var i = 0; i < span.Mark.Length; i++)
            {
                skip.Add(span.Open + i);
                skip.Add(span.Close + i);
            }

        return skip.Count == 0 ? text : string.Concat(text.Where((_, i) => !skip.Contains(i)));
    }

    private static string Faces(string text)
    {
        var result = new StringBuilder();
        var apart = false;
        foreach (var part in Emoji.Split(text, faces: false))
        {
            var word = part.Emoji == null || part.Text.Length == 1 && Shows(part.Text[0]) ? part.Text : For(part.Emoji);
            // Faces need room around them: "hi:)" and ":D:D" are hard to read. Single symbols don't, and neither does what ends a sentence.
            var face = part.Emoji != null && word.Length > 1;
            var next = word[0];
            if (result.Length > 0 && result[^1] != ' ' && next != ' ' && (face && result[^1] is not ('(' or '"' or '*') || apart && (char.IsLetterOrDigit(next) || part.Emoji != null)))
                result.Append(' ');
            result.Append(word);
            apart = face;
        }

        return result.ToString();
    }
}
