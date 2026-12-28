namespace ModernChat.Core;

/// <summary>
/// Decides when the chat windows step out of sight by themselves. They stay open: each comes back where it was. The chat key, or
/// anything else someone does with them, always shows them for a moment.
/// </summary>
public sealed class AutoHide(ChatSettings settings)
{
    /// <summary>How long they stay after being used in a fight or a duty.</summary>
    public static readonly TimeSpan Stay = TimeSpan.FromSeconds(5);
    /// <summary>One fight often follows another right away.</summary>
    public static readonly TimeSpan AfterFight = TimeSpan.FromSeconds(3);
    public const int ShortestIdle = 5, LongestIdle = 3600;

    private DateTime used, heard, fought;
    private bool fight, away, missed;

    /// <summary>Out of sight for a fight or a duty.</summary>
    public bool Away { get; private set; }

    /// <summary>Out of sight because nobody used them and nothing came in for a while.</summary>
    public bool Idle { get; private set; }

    /// <summary>Someone types in them, moves the mouse over them or asked for them.</summary>
    public void Use(DateTime now)
    {
        used = now;
        Away = Idle = false;
    }

    /// <summary>A message came in. It brings them back from being idle, but not in the middle of a fight or a duty.</summary>
    public void Hear(DateTime now)
    {
        heard = now;
        missed |= away;
    }

    /// <summary>Call every frame.</summary>
    public void Update(DateTime now, bool combat, bool duty)
    {
        if (combat) fought = now;
        fight = settings.HideInCombat && (combat || fight && now - fought < AfterFight);
        away = fight || settings.HideInDuties && duty;
        if (!away && missed)
        {
            // Nobody saw it come in, so there is time to read it now.
            heard = now;
            missed = false;
        }

        Away = away && now - used >= Stay;
        var last = used > heard ? used : heard;
        Idle = settings.HideWhenIdle && now - last >= TimeSpan.FromSeconds(Math.Clamp(settings.IdleSeconds, ShortestIdle, LongestIdle));
    }

    /// <summary>Whether a message counts as something new: one that someone wrote, in a tab that counts its messages.</summary>
    public static bool IsNews(ChatLine line, ChatSettings settings) =>
        line.IsWritten && (line.Channel == Channel.Tell || line.Channel == Channel.GameMaster || settings.Tabs.Any(t => t is { ShowUnread: true, Closed: false } && t.Includes(line)));
}
