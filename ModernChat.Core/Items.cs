namespace ModernChat.Core;

/// <summary>What can be done with an item in a message.</summary>
public enum ItemAction { TryOn, Compare, Craft, Recipes, Search, Link, CopyName }

/// <summary>What the menu of an item depends on.</summary>
/// <param name="Wearable">Can be worn or held.</param>
/// <param name="Craftable">There is a recipe that makes it.</param>
/// <param name="Ingredient">There are recipes that use it.</param>
/// <param name="Key">A key item, which has a list of its own in the game and is in no bag.</param>
public sealed record ItemInfo(string Name, bool Wearable = false, bool Craftable = false, bool Ingredient = false, bool Key = false)
{
    public IEnumerable<(ItemAction Action, string Label)> Actions()
    {
        if (Wearable)
        {
            yield return (ItemAction.TryOn, "Try on");
            yield return (ItemAction.Compare, "Compare with equipped");
        }

        if (Craftable) yield return (ItemAction.Craft, "Find its recipe");
        if (Ingredient) yield return (ItemAction.Recipes, "Find recipes using it");
        if (!Key) yield return (ItemAction.Search, "Search for item");
        yield return (ItemAction.Link, "Link in chat");
        yield return (ItemAction.CopyName, "Copy item name");
    }
}

/// <summary>
/// What stands for a linked item in the box to type in. The game puts the link itself in its place when the line goes out, and
/// remembers one item at a time.
/// </summary>
public static class ItemLink
{
    public const string Code = "<item>";

    /// <summary>One of the game's short codes, all by itself: what it puts in the chat box for an item, a place on the map and the like.</summary>
    public static bool IsCode(string? text) => text is ['<', _, .., '>'] && text.AsSpan(1, text.Length - 2).IndexOfAnyExceptInRange('0', 'z') < 0 && !text.AsSpan(1, text.Length - 2).ContainsAny('<', '>');

    /// <summary>
    /// What the game wants to add to the box, when it tells its chat window something. Only two kinds of message open the box. All
    /// others, such as when a price field in another window is used, still carry the code of the last link along.
    /// </summary>
    public static string? Added(uint kind, string? text) => kind is 5 or 12 && text?.Trim() is var code && IsCode(code) ? code : null;

    /// <summary>"/tell First Last@World", as "Send Tell" in the game's menus writes it.</summary>
    private static bool IsTell(string text) => text.Split(' ', 2) is [var command, { Length: > 0 }] && command.ToLowerInvariant() is "/t" or "/tell";

    /// <summary>What the box holds after the game wants to put something in it. Its short codes join what was typed. A direct message to somebody takes the place of it: "/tell" only works at the start. Any other command only goes in an empty box.</summary>
    public static string Join(string typed, string added)
    {
        if (typed.Length == 0) return added;
        added = added.Trim();
        if (IsTell(added)) return added + " ";
        if (!IsCode(added) || typed.Contains(added, StringComparison.Ordinal)) return typed;
        return typed + (char.IsWhiteSpace(typed[^1]) ? "" : " ") + added;
    }

    /// <summary>For messages that don't go through the game, where the code would stay as it is.</summary>
    public static string Named(string text, string? name) => string.IsNullOrEmpty(name) ? text : text.Replace(Code, $"[{name}]", StringComparison.Ordinal);
}

/// <summary>Finds room for the popup of an item, so that it doesn't cover the chat.</summary>
public static class TipPlace
{
    /// <returns>The top left corner, or null when it doesn't fit on any side.</returns>
    public static (float X, float Y)? Beside(Box chat, float mouseX, float mouseY, float width, float height, float screenWidth, float screenHeight, float gap = 4)
    {
        if (width > screenWidth || height > screenHeight) return null;
        var x = Math.Clamp(mouseX - width / 2, 0, screenWidth - width);
        var y = Math.Clamp(mouseY - height / 2, 0, screenHeight - height);
        if (chat.Right + gap + width <= screenWidth) return (MathF.Max(0, chat.Right + gap), y);
        if (chat.Left - gap - width >= 0) return (MathF.Min(chat.Left - gap, screenWidth) - width, y);
        if (chat.Top - gap - height >= 0) return (x, MathF.Min(chat.Top - gap, screenHeight) - height);
        if (chat.Bottom + gap + height <= screenHeight) return (x, MathF.Max(0, chat.Bottom + gap));
        return null;
    }

    /// <summary>For when there is no room beside the chat: next to the mouse, on the screen, and never under the mouse itself.</summary>
    public static (float X, float Y) Near(float mouseX, float mouseY, float width, float height, float screenWidth, float screenHeight, float gap)
    {
        var x = mouseX + gap + width <= screenWidth ? mouseX + gap : mouseX - gap - width;
        var y = Math.Clamp(mouseY - height / 2, 0, MathF.Max(0, screenHeight - height));
        if (x >= 0) return (x, y);
        // Neither side is wide enough, so it goes above or below.
        x = Math.Clamp(mouseX - width / 2, 0, MathF.Max(0, screenWidth - width));
        return (x, mouseY + gap + height <= screenHeight ? mouseY + gap : MathF.Max(0, mouseY - gap - height));
    }
}
