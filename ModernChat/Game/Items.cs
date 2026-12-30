using Dalamud.Utility;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using Lumina.Excel.Sheets;
using ModernChat.Core;

namespace ModernChat.Game;

/// <summary>What the game knows about an item in a message, and its own windows for it.</summary>
public static unsafe class Items
{
    // The window that asks. The comparison is known to open with this number, whatever is on screen.
    private const ushort FromChat = 0x4D;

    // Read once: which items are made by a recipe, and which go into one.
    private static readonly Lazy<(HashSet<uint> Made, HashSet<uint> Used)> Recipes = new(() =>
    {
        var (made, used) = (new HashSet<uint>(), new HashSet<uint>());
        foreach (var recipe in Plugin.DataManager.GetExcelSheet<Recipe>())
        {
            if (recipe.ItemResult.RowId == 0) continue;
            made.Add(recipe.ItemResult.RowId);
            foreach (var part in recipe.Ingredient)
                if (part.RowId is > 0 and < 1_000_000) used.Add(part.RowId);
        }

        return (made, used);
    });

    /// <param name="id">As it is in a link: with a million on top for high quality.</param>
    public static ItemInfo? Read(uint id)
    {
        var (row, kind) = ItemUtil.GetBaseId(id);
        if (kind == ItemKind.EventItem) return Plugin.DataManager.GetExcelSheet<EventItem>().GetRowOrDefault(row) is { } key ? new(key.Name.ExtractText(), Key: true) : null;
        return Plugin.DataManager.GetExcelSheet<Item>().GetRowOrDefault(row) is { } item && item.Name.ExtractText() is { Length: > 0 } name
            ? new(name, item.EquipSlotCategory.RowId != 0, Recipes.Value.Made.Contains(row), Recipes.Value.Used.Contains(row))
            : null;
    }

    private static (uint Id, ItemCard? Card) last;

    /// <summary>Everything the popup of an item shows, from the game's tables. The game's own item window is never touched.</summary>
    public static ItemCard? Card(uint id)
    {
        if (last.Id != id || last.Card == null) last = (id, ItemUtil.GetBaseId(id) is var (row, kind) && kind == ItemKind.EventItem ? Key(row) : Usual(row, kind));
        return last.Card;
    }

    private static ItemCard? Key(uint row)
    {
        if (Plugin.DataManager.GetExcelSheet<EventItem>().GetRowOrDefault(row) is not { } key || key.Name.ExtractText() is not { Length: > 0 } name) return null;
        return new ItemCard(name)
        {
            Icon = key.Icon,
            Category = Word(536),
            Description = Plugin.DataManager.GetExcelSheet<EventItemHelp>().GetRowOrDefault(row) is { } help ? Text(help.Description) : "",
        };
    }

    private static ItemCard? Usual(uint row, ItemKind kind)
    {
        if (Plugin.DataManager.GetExcelSheet<Item>().GetRowOrDefault(row) is not { } item || item.Name.ExtractText() is not { Length: > 0 } name) return null;
        var high = kind == ItemKind.Hq;
        var wearable = item.EquipSlotCategory.RowId != 0;
        var special = Pairs(item.BaseParamSpecial, item.BaseParamValueSpecial);
        // 1 is what high quality adds. The others are for a whole set, or for some places.
        IReadOnlyList<(uint Stat, int Value)> extra = high && item.ItemSpecialBonus.RowId == 1 ? special : [];
        ItemFigure Number(uint stat, int value)
        {
            var more = ItemNumbers.Extra(extra, stat);
            return new(Stat(stat), ItemNumbers.Plain(value + more), more != 0);
        }

        var main = new List<ItemFigure>();
        if (item.DamagePhys > 0 || item.DamageMag > 0)
        {
            var damage = item.DamagePhys + ItemNumbers.Extra(extra, ItemNumbers.PhysicalDamage);
            main.Add(item.DamageMag > item.DamagePhys ? Number(ItemNumbers.MagicDamage, item.DamageMag) : Number(ItemNumbers.PhysicalDamage, item.DamagePhys));
            main.Add(new(Word(286), ItemNumbers.AutoAttack(damage, item.Delayms), damage != item.DamagePhys));
            main.Add(new(Stat(ItemNumbers.Delay), ItemNumbers.Seconds(item.Delayms)));
        }
        else if (item.Block > 0 || item.BlockRate > 0) main.AddRange([Number(ItemNumbers.BlockStrength, item.Block), Number(ItemNumbers.BlockRate, item.BlockRate)]);
        else if (item.DefensePhys > 0 || item.DefenseMag > 0) main.AddRange([Number(ItemNumbers.Defense, item.DefensePhys), Number(ItemNumbers.MagicDefense, item.DefenseMag)]);

        var parts = new List<ItemPart>();
        void Part(string title, List<ItemFigure> figures, int slots = 0, bool wide = false)
        {
            if (figures.Count > 0 || slots > 0) parts.Add(new(title, figures, slots, wide));
        }

        Part(Word(492), [.. ItemNumbers.Bonuses(Pairs(item.BaseParam, item.BaseParamValue), extra, Stat), .. Effects(item, high), .. Melded(row)]);
        if (item.ItemSpecialBonus.ValueNullable?.Name.ExtractText().Trim().TrimEnd(':') is { Length: > 0 } when) Part(when, ItemNumbers.Bonuses(special, [], Stat));
        Part(Word(491), [], item.MateriaSlotCount);
        if (wearable && item.ItemRepair.RowId != 0 && item.ClassJobRepair.RowId != 0)
        {
            var repairs = new List<ItemFigure> { new(Word(500), $"{Capital(item.ClassJobRepair.Value.Name.ExtractText())} Lv. {ItemNumbers.RepairLevel(item.LevelEquip)}") };
            if (item.ItemRepair.ValueNullable?.Item.ValueNullable?.Name.ExtractText() is { Length: > 0 } with) repairs.Add(new(Word(518), with));
            Part(Word(497), repairs, wide: true);
        }

        var color = Plugin.DataManager.GetExcelSheet<UIColor>().GetRowOrDefault(ItemUtil.GetItemRarityColorType(row)) is { } shade ? shade.Dark >> 8 : 0xF3F3F3;
        return new ItemCard(name)
        {
            Icon = item.Icon,
            Color = color,
            HighQuality = high,
            Category = item.ItemUICategory.ValueNullable?.Name.ExtractText() ?? "",
            Marks = string.Join("  ", new[] { item.IsUnique ? Word(494) : "", item.IsUntradable ? Word(495) : "" }.Where(m => m.Length > 0)),
            Main = main,
            Level = wearable ? $"Item Level {item.LevelItem.RowId}" : "",
            Jobs = wearable ? item.ClassJobCategory.ValueNullable?.Name.ExtractText() ?? "" : "",
            From = wearable ? $"Lv. {item.LevelEquip}" : "",
            Description = Text(item.Description),
            Parts = parts,
            Foot = item.PriceLow == 0 ? Word(503) : $"Sells for {ItemNumbers.Price(item.PriceLow, high):N0} gil",
        };
    }

    private static List<(uint Stat, int Value)> Pairs(Lumina.Excel.Collection<Lumina.Excel.RowRef<BaseParam>> stats, Lumina.Excel.Collection<short> values) =>
        stats.Zip(values, (s, v) => (s.RowId, (int)v)).ToList();

    /// <summary>What a meal or a potion does.</summary>
    private static IEnumerable<ItemFigure> Effects(Item item, bool high)
    {
        // These three are meals, drinks and potions.
        if (item.ItemAction.ValueNullable is not { } use || use.Action.RowId is not (844 or 845 or 846)) yield break;
        if (Plugin.DataManager.GetExcelSheet<ItemFood>().GetRowOrDefault((high ? use.DataHQ : use.Data)[1]) is not { } food) yield break;
        foreach (var part in food.Params)
            if (part.BaseParam.RowId != 0) yield return new(Stat(part.BaseParam.RowId), ItemNumbers.Boost(high ? part.ValueHQ : part.Value, high ? part.MaxHQ : part.Max, part.IsRelative), high && part.ValueHQ != part.Value);
    }

    // Read once: what each materia gives.
    private static readonly Lazy<Dictionary<uint, (uint Stat, int Value)>> Materia = new(() =>
    {
        var all = new Dictionary<uint, (uint, int)>();
        foreach (var kind in Plugin.DataManager.GetExcelSheet<Materia>())
            foreach (var (grade, value) in kind.Item.Zip(kind.Value))
                if (grade.RowId != 0) all.TryAdd(grade.RowId, (kind.BaseParam.RowId, value));
        return all;
    });

    private static IEnumerable<ItemFigure> Melded(uint row) => Materia.Value.TryGetValue(row, out var gives) ? [new(Stat(gives.Stat), ItemNumbers.Signed(gives.Value))] : [];

    private static string Stat(uint row) => Plugin.DataManager.GetExcelSheet<BaseParam>().GetRowOrDefault(row)?.Name.ExtractText() ?? "";

    /// <summary>One of the words on the game's own screens, in its language.</summary>
    private static string Word(uint row) => Plugin.DataManager.GetExcelSheet<Addon>().GetRowOrDefault(row)?.Text.ExtractText().Trim() ?? "";

    private static string Capital(string text) => text.Length > 0 ? char.ToUpper(text[0]) + text[1..] : text;

    /// <summary>Some descriptions hold parts that the game fills in.</summary>
    private static string Text(Lumina.Text.ReadOnly.ReadOnlySeString text) => Plugin.Words.Evaluate(text).ExtractText().Trim();

    /// <summary>The item the game will put in place of <see cref="ItemLink.Code"/>.</summary>
    public static string? Linked()
    {
        var chat = AgentChatLog.Instance();
        return chat == null || chat->LinkedItem.ItemId == 0 ? null : Read(chat->LinkedItem.ItemId)?.Name;
    }

    public static void TryOn(uint id) => AgentTryon.TryOn(0, ItemUtil.GetBaseId(id).ItemId);

    public static void Compare(uint id)
    {
        if (AgentItemComp.Instance() is var agent && agent != null) agent->CompareItem(FromChat, id, 0, 0);
    }

    public static void Craft(uint id)
    {
        if (AgentRecipeNote.Instance() is var agent && agent != null) agent->SearchRecipeByItemId(ItemUtil.GetBaseId(id).ItemId);
    }

    public static void FindRecipes(uint id)
    {
        if (AgentRecipeProductList.Instance() is var agent && agent != null) agent->SearchForRecipesUsingItem(ItemUtil.GetBaseId(id).ItemId);
    }

    public static void Search(uint id)
    {
        if (ItemFinderModule.Instance() is var finder && finder != null) finder->SearchForItem(ItemUtil.GetBaseId(id).ItemId);
    }
}
