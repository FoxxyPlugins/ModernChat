using FFXIVClientStructs.FFXIV.Client.UI.Info;
using ModernChat.Core;

namespace ModernChat.Game;

/// <summary>The game's own blacklist. Its messages never arrive in the game, so none may come in another way.</summary>
public static unsafe class Blacklist
{
    /// <summary>By name only, because the list has no worlds: better one too many than one too few.</summary>
    public static bool Has(PlayerId player)
    {
        var info = InfoModule.Instance();
        var list = info == null ? null : (InfoProxyBlacklist*)info->GetInfoProxyById(InfoProxyId.Blacklist);
        if (list == null) return false;
        var count = Math.Clamp(list->BlockedCharactersCount, 0, list->BlockedCharacters.Length);
        foreach (ref readonly var blocked in list->BlockedCharacters[..count])
            if (blocked.Name.HasValue && blocked.Name.ToString().Split('@')[0].Trim().Equals(player.Name, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }
}
