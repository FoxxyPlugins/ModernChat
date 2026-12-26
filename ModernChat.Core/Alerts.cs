namespace ModernChat.Core;

/// <summary>What the person is doing when a line arrives.</summary>
/// <param name="Reading">The line's conversation is open in front of them.</param>
public readonly record struct AlertContext(bool Reading, bool InCombat);

/// <param name="Sound">The game's chat sound to play, 1 to 16, or 0 for none.</param>
public sealed record Alert(int Sound, bool Popup, bool Flash);

public static class Alerts
{
    /// <summary>Decides whether a new line deserves an alert. Null when it doesn't.</summary>
    public static Alert? For(ChatLine line, ChatSettings settings, AlertContext context)
    {
        if (line.Own || context.Reading) return null;
        var person = line.Player is { } player ? settings.Person(player) : null;
        if (person?.Alert == AlertRule.Never) return null;

        // A person set to "always" and a Game Master come through even in a fight.
        var always = line.Channel == Channel.GameMaster || person?.Alert == AlertRule.Always && line.Channel.IsConversation();
        if (!always)
        {
            if (context.InCombat && settings.QuietInCombat) return null;
            var wanted = line.Channel == Channel.Tell && settings.AlertOnDirectMessages
                         || line.IsWritten && HasKeyword(line.Text, settings.Keywords)
                         || settings.Tabs.Any(t => t is { Alert: true, Closed: false } && t.Includes(line));
            if (!wanted) return null;
        }

        var sound = person is { Sound: > 0 } ? person.Sound : settings.Sound;
        return new(settings.AlertSound ? sound : 0, settings.AlertPopup, settings.AlertFlash);
    }

    /// <summary>Whether any keyword is in the text as a whole word.</summary>
    public static bool HasKeyword(string text, IEnumerable<string> keywords)
    {
        foreach (var raw in keywords)
        {
            var word = raw.Trim();
            if (word.Length == 0) continue;
            for (var at = text.IndexOf(word, StringComparison.OrdinalIgnoreCase); at >= 0; at = text.IndexOf(word, at + 1, StringComparison.OrdinalIgnoreCase))
            {
                var end = at + word.Length;
                if ((at == 0 || !char.IsLetterOrDigit(text[at - 1])) && (end == text.Length || !char.IsLetterOrDigit(text[end]))) return true;
            }
        }

        return false;
    }
}
