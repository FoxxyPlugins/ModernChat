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

    /// <summary>For when the game's own tooltip can't be shown.</summary>
    public static string Describe(uint id)
    {
        if (Read(id) is not { } info) return "";
        var item = info.Key ? null : Plugin.DataManager.GetExcelSheet<Item>().GetRowOrDefault(ItemUtil.GetBaseId(id).ItemId);
        var about = item?.Description.ExtractText() ?? "";
        return info.Name + (info.Wearable ? $"\nItem level {item?.LevelItem.RowId}" : "") + (about.Length > 0 ? "\n" + about : "") + "\n\nClick for options";
    }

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
