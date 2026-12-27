using FFXIVClientStructs.FFXIV.Client.UI.Info;
using Lumina.Excel.Sheets;
using ModernChat.Core;

namespace ModernChat.Game;

/// <summary>Who is in the party. The game keeps a cross-world party in a list of its own, except in a duty.</summary>
public static unsafe class Party
{
    /// <summary>Everyone but the own character. Null when someone's name can't be read, since then nothing can be said about everyone.</summary>
    public static IReadOnlyCollection<PlayerId>? Read(PlayerId? me)
    {
        try
        {
            var found = new HashSet<PlayerId>();
            foreach (var member in Plugin.PartyList)
                if (!Add(found, member.Name.TextValue, member.World.RowId)) return null;

            var cross = InfoProxyCrossRealm.Instance();
            if (cross != null && cross->IsInCrossRealmParty && cross->LocalPlayerGroupIndex < cross->CrossRealmGroups.Length)
            {
                ref var group = ref cross->CrossRealmGroups[cross->LocalPlayerGroupIndex];
                for (var i = 0; i < Math.Min((int)group.GroupMemberCount, group.GroupMembers.Length); i++)
                    if (!Add(found, group.GroupMembers[i].NameString, (uint)group.GroupMembers[i].HomeWorld)) return null;
            }

            if (me is { } self) found.Remove(self);
            return found;
        }
        catch (Exception e)
        {
            // A game update can move these. Party chat is then plain text.
            Plugin.Log.Verbose(e, "Could not read the party");
            return null;
        }
    }

    private static bool Add(HashSet<PlayerId> found, string name, uint world)
    {
        if (!Plugin.DataManager.GetExcelSheet<World>().TryGetRow(world, out var row) || PlayerId.Parse($"{name}@{row.Name.ExtractText()}") is not { } player) return false;
        found.Add(player);
        return true;
    }
}
