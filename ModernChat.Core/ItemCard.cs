using System.Globalization;

namespace ModernChat.Core;

/// <summary>A number of an item, such as a stat.</summary>
/// <param name="Better">Higher than it is without the high quality.</param>
public sealed record ItemFigure(string Name, string Value, bool Better = false);

/// <summary>
/// What the popup of an item in the chat says: everything that is the same for each one of it. A link doesn't carry what belongs
/// to somebody's own, such as its condition or the materia in it.
/// </summary>
public sealed record ItemCard(string Name)
{
    /// <summary>The number of its picture in the game.</summary>
    public uint Icon { get; init; }
    /// <summary>The game's color for how rare it is, as 0xRRGGBB.</summary>
    public uint Color { get; init; } = 0xF3F3F3;
    public bool HighQuality { get; init; }
    public string Category { get; init; } = "";
    /// <summary>In the upper corner, such as "Unique".</summary>
    public string Marks { get; init; } = "";
    /// <summary>The big numbers: damage or defense.</summary>
    public IReadOnlyList<ItemFigure> Main { get; init; } = [];
    public string Level { get; init; } = "";
    /// <summary>Who can wear it, and from which level.</summary>
    public string Jobs { get; init; } = "";
    public string From { get; init; } = "";
    public string Description { get; init; } = "";
    /// <summary>With the game's own words above each, such as "Bonuses".</summary>
    public IReadOnlyList<ItemPart> Parts { get; init; } = [];
    public string Foot { get; init; } = "";
}

/// <param name="Slots">Places for materia.</param>
/// <param name="Wide">One in each line, with the numbers at the right edge.</param>
public sealed record ItemPart(string Title, IReadOnlyList<ItemFigure> Figures, int Slots = 0, bool Wide = false);

/// <summary>The numbers of an item, put together from the game's tables.</summary>
public static class ItemNumbers
{
    // The game's numbers for what an item has besides its bonuses. High quality adds to these the same way.
    public const uint PhysicalDamage = 12, MagicDamage = 13, Delay = 14, BlockRate = 17, BlockStrength = 18, Defense = 21, MagicDefense = 24;

    /// <summary>What high quality adds to one of the numbers.</summary>
    public static int Extra(IEnumerable<(uint Stat, int Value)> extra, uint stat) => extra.Where(e => e.Stat == stat).Sum(e => e.Value);

    /// <summary>The stats of an item, with what high quality adds.</summary>
    public static List<ItemFigure> Bonuses(IEnumerable<(uint Stat, int Value)> usual, IReadOnlyList<(uint Stat, int Value)> extra, Func<uint, string> name)
    {
        var all = new List<ItemFigure>();
        foreach (var (stat, value) in usual)
        {
            if (stat == 0 || value == 0) continue;
            var more = Extra(extra, stat);
            all.Add(new(name(stat), Signed(value + more), more != 0));
        }

        return all;
    }

    public static string Signed(int value) => value.ToString("+#,0;-#,0;0", CultureInfo.InvariantCulture);
    public static string Plain(int value) => value.ToString(CultureInfo.InvariantCulture);
    public static string Seconds(int milliseconds) => (milliseconds / 1000m).ToString("0.00", CultureInfo.InvariantCulture);

    /// <summary>The game cuts it after two digits.</summary>
    public static string AutoAttack(int damage, int delay) => (Math.Floor(damage * delay / 30m) / 100).ToString("0.00", CultureInfo.InvariantCulture);

    /// <summary>What a meal or a potion gives: a part of what someone has, up to a limit.</summary>
    public static string Boost(int value, int max, bool part) => part ? $"{Signed(value)}%" + (max > 0 ? $" (Max {max})" : "") : Signed(value);

    /// <summary>Merchants pay a tenth more for high quality.</summary>
    public static uint Price(uint price, bool highQuality) => highQuality ? (price * 11 + 9) / 10 : price;

    /// <summary>Someone can repair it from ten levels below it.</summary>
    public static int RepairLevel(int level) => Math.Max(1, level - 10);
}
