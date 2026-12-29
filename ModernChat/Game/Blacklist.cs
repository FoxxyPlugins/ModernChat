using Dalamud.Game.ClientState.Objects.SubKinds;
using FFXIVClientStructs.FFXIV.Client.UI.Info;
using Character = FFXIVClientStructs.FFXIV.Client.Game.Character.Character;
using Result = FFXIVClientStructs.FFXIV.Client.UI.Info.InfoProxyBlacklist.BlockResultType;
using ModernChat.Core;

namespace ModernChat.Game;

/// <summary>The game's own blacklist. Its messages never arrive in the game, so none may come in another way.</summary>
public static unsafe class Blacklist
{
    /// <summary>
    /// The list has names without worlds, so someone else can have the same one. The game itself goes by number: it is asked about
    /// someone who is around, and a friend is never meant. For anyone else the name has to do: better one too many than one too few.
    /// </summary>
    public static bool Has(PlayerId player, Func<PlayerId, bool> isFriend)
    {
        var info = InfoModule.Instance();
        var list = info == null ? null : (InfoProxyBlacklist*)info->GetInfoProxyById(InfoProxyId.Blacklist);
        if (list == null) return false;
        var count = Math.Clamp(list->BlockedCharactersCount, 0, list->BlockedCharacters.Length);
        foreach (ref readonly var blocked in list->BlockedCharacters[..count])
            if (blocked.Name.HasValue && blocked.Name.ToString().Split('@')[0].Trim().Equals(player.Name, StringComparison.OrdinalIgnoreCase)) return Around(list, player) ?? !isFriend(player);
        return false;
    }

    /// <summary>What the game says about someone around. Null when they aren't, or when it can't tell.</summary>
    private static bool? Around(InfoProxyBlacklist* list, PlayerId player)
    {
        if (Plugin.ClientState.IsPvP) return null;
        foreach (var near in Plugin.ObjectTable.OfType<IPlayerCharacter>())
        {
            if (near.Name.TextValue != player.Name || !near.HomeWorld.IsValid || near.HomeWorld.Value.Name.ExtractText() != player.World) continue;
            var character = (Character*)near.Address;
            if (character->AccountId == 0 || character->ContentId == 0) return null;
            try
            {
                return list->GetBlockResultType(character->AccountId, character->ContentId) != Result.NotBlocked;
            }
            catch (InvalidOperationException)
            {
                // A game update moved it.
                return null;
            }
        }

        return null;
    }
}
