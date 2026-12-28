using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.Text;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Game.Text.SeStringHandling.Payloads;
using FFXIVClientStructs.FFXIV.Client.UI.Info;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using Lumina.Excel.Sheets;
using ModernChat.Core;

namespace ModernChat.Game;

/// <summary>Finds the numbers for <see cref="CharacterIds"/> in what the game already has: its chat log, the people around, the party and the lists.</summary>
public sealed unsafe class IdReader(CharacterIds ids)
{
    // Reading a line takes a moment, and right after a start there can be thousands.
    private const int AtOnce = 100;

    private uint zone;
    private bool inField;
    private int read = -1;
    private DateTime next;
    private bool failed;

    /// <summary>In a zone where direct messages go by number.</summary>
    public bool InFieldZone => inField;

    /// <summary>Call every frame on the game's thread, while a character is logged in.</summary>
    public void Update(PlayerId me)
    {
        if (Plugin.ClientState.TerritoryType != zone)
        {
            zone = Plugin.ClientState.TerritoryType;
            inField = Plugin.DataManager.GetExcelSheet<TerritoryType>().TryGetRow(zone, out var row) && FieldZones.Is(row.TerritoryIntendedUse.RowId);
            // Chat lines only have whole seconds.
            ids.Enter(DateTime.UtcNow - TimeSpan.FromSeconds(1));
        }

        if (failed || DateTime.UtcNow < next) return;
        next = DateTime.UtcNow + TimeSpan.FromSeconds(0.5);
        try
        {
            ReadLog(me);
            if (inField) ReadZone();
        }
        catch (Exception e)
        {
            // A game update can move these. Messages then go out by name everywhere, as before.
            failed = true;
            Plugin.Log.Warning(e, "Could not read who is who");
        }
    }

    public void Clear() => (read, zone) = (-1, 0);

    /// <summary>Someone's number, or 0. Also looks where it is only worth looking when asked.</summary>
    public ulong Find(PlayerId player)
    {
        if (ids.Of(player) is > 0 and var known) return known;
        if (failed) return 0;
        if (!Plugin.ClientState.IsPvP)
            foreach (var character in Plugin.ObjectTable.OfType<IPlayerCharacter>())
                if (Named(character.Name.TextValue, character.HomeWorld.RowId) == player) return Id(character);
        foreach (var member in Party.Members())
            if (member.Player == player) return member.Id;
        var friends = InfoProxyFriendList.Instance();
        if (friends != null) ReadList(&friends->InfoProxyCommonList);
        return ids.Of(player);
    }

    public static ulong Id(IPlayerCharacter character) => ((FFXIVClientStructs.FFXIV.Client.Game.Character.Character*)character.Address)->ContentId;

    /// <summary>The lines since the last time. The game keeps the writer's number next to each.</summary>
    private void ReadLog(PlayerId me)
    {
        var log = RaptureLogModule.Instance();
        if (log == null || log->MsgSourceArray == null || log->MsgSourceArrayLength <= 0) return;
        var sources = new ReadOnlySpan<LogMessageSource>(log->MsgSourceArray, log->MsgSourceArrayLength);
        var last = -1;
        var fresh = new List<LogMessageSource>();
        foreach (ref readonly var source in sources)
        {
            last = Math.Max(last, source.LogMessageIndex);
            if (source.LogMessageIndex > read && source.ContentId != 0) fresh.Add(source);
        }

        // The log starts over with another character.
        if (last < read)
        {
            read = -1;
            return;
        }

        fresh.Sort((a, b) => a.LogMessageIndex.CompareTo(b.LogMessageIndex));
        foreach (var source in fresh.Take(AtOnce))
        {
            // An own direct message names the other person, so the number next to it could be either one's.
            if (!log->GetLogMessageDetail(source.LogMessageIndex, out var sender, out _, out var kind, out _, out _, out var time) || kind == (ushort)XivChatType.TellOutgoing) continue;
            if (SeString.Parse(sender).Payloads.OfType<PlayerPayload>().FirstOrDefault() is { } link && Named(link.PlayerName, link.World.RowId) is { } player && player != me)
                ids.Learn(player, source.ContentId, DateTimeOffset.FromUnixTimeSeconds(time).UtcDateTime);
        }

        read = fresh.Count > AtOnce ? fresh[AtOnce - 1].LogMessageIndex : last;
    }

    private void ReadZone()
    {
        var now = DateTime.UtcNow;
        foreach (var character in Plugin.ObjectTable.OfType<IPlayerCharacter>())
            if (Named(character.Name.TextValue, character.HomeWorld.RowId) is { } player) ids.Learn(player, Id(character), now);
        foreach (var (player, id) in Party.Members()) ids.Learn(player, id, now);
        // The list of everyone in the zone is only up to date while its window is open.
        var window = Plugin.GameGui.GetAddonByName("ContentMemberList");
        var info = InfoModule.Instance();
        if (window.IsNull || !window.IsReady || info == null) return;
        var members = info->GetInfoProxyById(InfoProxyId.ContentMember);
        if (members != null) ReadList((InfoProxyCommonList*)members, now);
    }

    private void ReadList(InfoProxyCommonList* list, DateTime? at = null)
    {
        if (list->CharData == null) return;
        foreach (ref readonly var entry in list->CharDataSpan)
            if (entry.ContentId != 0 && Named(entry.NameString, entry.HomeWorld) is { } player) ids.Learn(player, entry.ContentId, at);
    }

    private static PlayerId? Named(string name, uint world) =>
        Plugin.DataManager.GetExcelSheet<World>().TryGetRow(world, out var row) ? PlayerId.Parse($"{name}@{row.Name.ExtractText()}") : null;
}
