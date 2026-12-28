namespace ModernChat.Core;

/// <summary>Whose fight a line of the battle log is about.</summary>
[Flags]
public enum BattleWho
{
    None = 0,
    ByYou = 1,
    ToYou = 2,
    Party = 4,
    Alliance = 8,
    Others = 16,
    Enemies = 32,
    Npcs = 64,
    All = 127,
}

/// <summary>What a line of the battle log says.</summary>
public enum BattleWhat { Damage, Misses, Actions, Items, Healing, Buffs, Debuffs, Endings, Defeats }

/// <summary>What the game tells about a line of the battle log.</summary>
public readonly record struct BattleKind(BattleWho Who, BattleWhat What)
{
    /// <summary>Null when the game doesn't say, such as for other lines. Those can't be filtered.</summary>
    /// <param name="type">The game's log type (Dalamud's XivChatType).</param>
    /// <param name="source">Who did it, and <paramref name="target"/> to whom (Dalamud's XivChatRelationKind).</param>
    public static BattleKind? FromGame(int type, int source, int target)
    {
        BattleWhat? what = type switch
        {
            41 => BattleWhat.Damage,
            42 => BattleWhat.Misses,
            43 => BattleWhat.Actions,
            44 => BattleWhat.Items,
            45 => BattleWhat.Healing,
            46 => BattleWhat.Buffs,
            47 => BattleWhat.Debuffs,
            48 or 49 => BattleWhat.Endings,
            58 => BattleWhat.Defeats,
            _ => null,
        };
        var (by, to) = (Side(source), Side(target));
        // Whoever an effect came from, its end is about who had it.
        if (what == BattleWhat.Endings && to == BattleWho.ByYou) by = BattleWho.None;
        var who = by == BattleWho.ByYou ? BattleWho.ByYou
            : to == BattleWho.ByYou ? BattleWho.ToYou
            : Closest(by, to);
        return what is { } known && who != BattleWho.None ? new(who, known) : null;
    }

    /// <summary>A line with two in it counts for the one closest to the player.</summary>
    private static BattleWho Closest(BattleWho a, BattleWho b)
    {
        foreach (var who in (BattleWho[])[BattleWho.Party, BattleWho.Alliance, BattleWho.Others, BattleWho.Npcs, BattleWho.Enemies])
            if (a == who || b == who) return who;
        return BattleWho.None;
    }

    /// <summary>Pets and companions count as their owner.</summary>
    private static BattleWho Side(int relation) => relation switch
    {
        1 or 8 => BattleWho.ByYou,
        2 or 9 => BattleWho.Party,
        3 or 10 => BattleWho.Alliance,
        4 or 11 => BattleWho.Others,
        5 or 6 => BattleWho.Enemies,
        7 => BattleWho.Npcs,
        _ => BattleWho.None,
    };
}
