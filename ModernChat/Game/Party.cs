using FFXIVClientStructs.FFXIV.Client.UI.Info;
using Lumina.Excel.Sheets;
using ModernChat.Core;

namespace ModernChat.Game;

/// <summary>Who is in the party. The game keeps a cross-world party in a list of its own, except in a duty.</summary>
public static unsafe class Party
{
    /// <summary>Everyone in it with the game's number for them, as far as they can be read. The own character too.</summary>
    public static List<(PlayerId Player, ulong Id)> Members()
    {
        var found = new List<(PlayerId, ulong)>();
        foreach (var member in Plugin.PartyList)
            if (Named(member.Name.TextValue, member.World.RowId) is { } player) found.Add((player, (ulong)member.ContentId));
        var cross = InfoProxyCrossRealm.Instance();
        if (found.Count > 0 || cross == null || !cross->IsInCrossRealmParty || cross->LocalPlayerGroupIndex >= cross->CrossRealmGroups.Length) return found;
        ref var group = ref cross->CrossRealmGroups[cross->LocalPlayerGroupIndex];
        for (var i = 0; i < Math.Min((int)group.GroupMemberCount, group.GroupMembers.Length); i++)
            if (Named(group.GroupMembers[i].NameString, (uint)group.GroupMembers[i].HomeWorld) is { } player) found.Add((player, group.GroupMembers[i].ContentId));
        return found;
    }

    /// <summary>Whether this character leads the party.</summary>
    public static bool Leading()
    {
        var party = Plugin.PartyList;
        if (party.Length > 0) return party[(int)party.PartyLeaderIndex] is { } leader && (ulong)leader.ContentId == Plugin.PlayerState.ContentId;
        var cross = InfoProxyCrossRealm.Instance();
        return cross != null && cross->IsInCrossRealmParty && InfoProxyCrossRealm.IsLocalPlayerPartyLeader();
    }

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
        if (Named(name, world) is not { } player) return false;
        found.Add(player);
        return true;
    }

    private static PlayerId? Named(string name, uint world) =>
        Plugin.DataManager.GetExcelSheet<World>().TryGetRow(world, out var row) ? PlayerId.Parse($"{name}@{row.Name.ExtractText()}") : null;
}
