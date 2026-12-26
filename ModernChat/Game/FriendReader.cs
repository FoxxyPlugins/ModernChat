using Dalamud.Game.ClientState.Conditions;
using Dalamud.Hooking;
using Dalamud.Utility;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Info;
using Lumina.Excel.Sheets;
using ModernChat.Core;
using State = FFXIVClientStructs.FFXIV.Client.UI.Info.InfoProxyCommonList.CharacterData.OnlineStatus;

namespace ModernChat.Game;

/// <summary>Keeps a <see cref="FriendList"/> up to date, asking the game for it the way its own friend list window does.</summary>
public sealed unsafe class FriendReader(FriendList list, Action<Dictionary<int, string>> groups) : IDisposable
{
    // States that do not mean the friend is online. The online bit alone is not set for everyone who is.
    private const State NotOnline = State.Disconnected | State.WaitingForFriendListApproval | State.WaitingForLinkshellApproval
        | State.WaitingForFreeCompanyApproval | State.NotFound | State.OfflineExd;

    private Hook<InfoProxyFriendList.Delegates.EndRequest>? end;
    private bool noHook;
    private DateTime nextLook;

    /// <summary>Call every frame on the game's thread, while a character is logged in.</summary>
    public void Update()
    {
        var proxy = InfoProxyFriendList.Instance();
        if (proxy == null || proxy->VirtualTable == null) return;
        Watch(proxy);
        var now = DateTime.UtcNow;
        var window = (AddonFriendList*)Plugin.GameGui.GetAddonByName("FriendList").Address;
        var open = window != null && window->AtkUnitBase.IsVisible;
        var was = list.Status;

        // With the game's own window open it refreshes by itself, and asking as well would empty it under the mouse.
        if (list.ShouldAsk(now, Blocked()) && !open)
        {
            list.Asked(now);
            if (!proxy->RequestData()) list.Refused();
        }

        if (list.Status != was) Plugin.Log.Debug($"Friend list: {was} to {list.Status}, the game has {proxy->EntryCount}");
        if (now < nextLook) return;
        nextLook = now + TimeSpan.FromSeconds(1);
        // Between refreshes: picks up a changed group, and the list the game already had before the first answer.
        if (list.Status != FriendStatus.Loading) list.Offer(Read(proxy), noHook && proxy->EntryCount > 0, now);
        if (open) ReadGroups(window);
    }

    public void Dispose() => end?.Dispose();

    /// <summary>In these the game turns a refresh down, or answers with nothing.</summary>
    private static bool Blocked() => Plugin.ClientState.IsGPosing || Plugin.Condition.Any(ConditionFlag.BoundByDuty, ConditionFlag.BoundByDuty56,
        ConditionFlag.BoundByDuty95, ConditionFlag.BetweenAreas, ConditionFlag.BetweenAreas51, ConditionFlag.WatchingCutscene, ConditionFlag.OccupiedInCutSceneEvent);

    private void Watch(InfoProxyFriendList* proxy)
    {
        if (end != null || noHook) return;
        try
        {
            end = Plugin.Hooks.HookFromAddress<InfoProxyFriendList.Delegates.EndRequest>((nint)proxy->VirtualTable->EndRequest, OnEnd);
            end.Enable();
        }
        catch (Exception e)
        {
            noHook = true;
            Plugin.Log.Warning(e, "Can't tell when the friend list is complete");
        }
    }

    /// <summary>The last page is in, for a refresh from here or from the game itself. Other lists can share this function.</summary>
    private void OnEnd(InfoProxyFriendList* proxy)
    {
        end!.Original(proxy);
        try
        {
            if (proxy != InfoProxyFriendList.Instance()) return;
            var read = Read(proxy);
            list.Offer(read, true, DateTime.UtcNow);
            Plugin.Log.Debug($"Friend list complete: {read.Count} friends, {read.Count(f => f.Online)} online");
        }
        catch (Exception e)
        {
            Plugin.Log.Warning(e, "Could not read the friend list");
        }
    }

    private static List<Friend> Read(InfoProxyFriendList* proxy)
    {
        var read = new List<Friend>();
        if (proxy->CharData == null) return read;
        var worlds = Plugin.DataManager.GetExcelSheet<World>();
        foreach (var entry in proxy->CharDataSpan)
        {
            if (entry.WaitingForFriendListApproval || worlds.GetRowOrDefault(entry.HomeWorld) is not { } world) continue;
            if (PlayerId.Parse($"{entry.NameString}@{world.Name.ExtractText()}") is { } player)
                read.Add(new(player, (entry.State & ~NotOnline) != 0, Math.Max(0, (int)entry.Group)));
        }

        return read;
    }

    private void ReadGroups(AddonFriendList* window)
    {
        var filter = window->FilterDropDownList;
        if (filter == null || filter->List == null) return;
        var choices = new List<string>();
        for (var i = 0; i < Math.Min(filter->List->GetItemCount(), 20); i++)
            if (filter->List->GetItemLabel(i) is { HasValue: true } label)
                choices.Add(label.ExtractText());
        if (FriendGroups.Read(choices) is { Count: > 0 } names) groups(names);
    }
}
