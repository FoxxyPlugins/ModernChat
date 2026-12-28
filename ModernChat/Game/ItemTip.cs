using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using Dalamud.Game.Config;
using FFXIVClientStructs.FFXIV.Client.Enums;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using FFXIVClientStructs.FFXIV.Component.GUI;
using ModernChat.Core;

namespace ModernChat.Game;

/// <summary>The game's own item tooltip, for an item under the mouse in ModernChat.</summary>
public sealed unsafe class ItemTip : IDisposable
{
    private const string Name = "ItemDetail";

    private uint item;
    private bool open;
    private bool fixedPlace;
    private int covered;
    /// <summary>Where the game had the tooltip, and where ModernChat put it.</summary>
    private (short X, short Y)? before, moved;
    private int frame;
    private DateTime at;
    private Box chat;
    private Vector2 mouse;

    public ItemTip() => Plugin.AddonLifecycle.RegisterListener(AddonEvent.PostUpdate, Name, Place);

    /// <summary>Call while drawing, in every frame the mouse is on the item.</summary>
    /// <param name="id">As the game has it in the link, so with the quality.</param>
    /// <returns>False when it can't be shown: then something else has to be.</returns>
    public bool Show(uint id, bool key)
    {
        var screen = ImGui.GetMainViewport();
        // Outside the game's window, the game can't draw anything.
        if (ImGui.GetWindowViewport().ID != screen.ID) return false;
        var window = ImGuiP.GetCurrentWindow().Handle->RootWindow;
        var from = window->Pos - screen.Pos;
        chat = new Box(from.X, from.Y, from.X + window->Size.X, from.Y + window->Size.Y);
        mouse = ImGui.GetMousePos() - screen.Pos;
        (frame, at) = (ImGui.GetFrameCount(), DateTime.UtcNow);
        if (id == item) return open;
        item = id;
        // The player's own choice in the game: 0 is next to the cursor, else where the HUD layout has it.
        fixedPlace = Plugin.GameConfig.TryGet(UiControlOption.DetailTrackingType, out uint tracking) && tracking != 0;
        covered = 0;
        return open = Open(id, key);
    }

    /// <summary>Call every frame. The tooltip goes away when the mouse has left the item, or ModernChat is no longer drawn.</summary>
    public void Update()
    {
        if (item == 0 || ImGui.GetFrameCount() - frame <= 1 && DateTime.UtcNow - at < TimeSpan.FromSeconds(1)) return;
        Close();
        item = 0;
    }

    public void Dispose()
    {
        Plugin.AddonLifecycle.UnregisterListener(AddonEvent.PostUpdate, Name, Place);
        Close();
    }

    private static AtkUnitBase* Find()
    {
        var module = RaptureAtkModule.Instance();
        return module == null ? null : module->RaptureAtkUnitManager.GetAddonByName(Name);
    }

    private static bool Open(uint id, bool key)
    {
        var agent = AgentItemDetail.Instance();
        var tip = Find();
        var stage = AtkStage.Instance();
        if (agent == null || tip == null || stage == null) return false;
        // What the game fills in itself for an item in its chat window.
        agent->DetailKind = key ? DetailKind.KeyItem : DetailKind.Item;
        agent->TypeOrId = agent->ItemId = id;
        agent->Index = 0;
        // Not one from a bag, so there is no slot to look in.
        agent->Flag1 &= 0xEF;
        // Without these two it stays hidden.
        agent->Flag2 = 1;
        agent->Flag3 = 0;
        agent->AddonId = tip->Id;
        stage->TooltipManager.TooltipType |= (byte)AtkTooltipType.Item;
        tip->Show(false, 15);
        return true;
    }

    private void Close()
    {
        if (!open) return;
        open = false;
        var agent = AgentItemDetail.Instance();
        var tip = Find();
        PutBack(tip);
        // The mouse can be on an item in one of the game's windows by now, and that one's tooltip stays.
        if (agent == null || agent->TypeOrId != item || agent->DetailKind is not (DetailKind.Item or DetailKind.KeyItem)) return;
        // Hidden first, or the game plays the sound of a closing window.
        if (tip != null) tip->Hide(true, false, 0);
        AtkValue answer = default, gone = default;
        gone.SetInt(-1);
        agent->ReceiveEvent(&answer, &gone, 1, 1);
    }

    /// <summary>The game doesn't do it: the tooltip of an item in a bag would come up beside the chat too.</summary>
    private void PutBack(AtkUnitBase* tip)
    {
        // Anywhere else, the game has placed it again already.
        if (tip != null && before is { } was && moved is { } here && tip->X == here.X && tip->Y == here.Y) tip->SetPosition(was.X, was.Y);
        before = moved = null;
    }

    private void Place(AddonEvent happened, AddonArgs args)
    {
        if (!open) return;
        var tip = (AtkUnitBase*)args.Addon.Address;
        var agent = AgentItemDetail.Instance();
        if (tip == null || !tip->IsVisible || agent == null || agent->TypeOrId != item) return;
        if (fixedPlace)
        {
            // It stays where it is. Under the chat nobody could read it, so ModernChat's own text comes instead. Right after
            // it opens, the size can still be the one of the item before.
            var there = new Box(tip->X, tip->Y, tip->X + tip->GetScaledWidth(true), tip->Y + tip->GetScaledHeight(true));
            covered = there.Overlaps(chat) ? covered + 1 : 0;
            if (covered > 2) Close();
            return;
        }
        var screen = ImGui.GetMainViewport().Size;
        // How large it is depends on the item, and is only known now.
        if (TipPlace.Beside(chat, mouse.X, mouse.Y, tip->GetScaledWidth(true), tip->GetScaledHeight(true), screen.X, screen.Y) is { } place)
        {
            var (x, y) = ((short)place.X, (short)place.Y);
            if (tip->X == x && tip->Y == y) return;
            before ??= (tip->X, tip->Y);
            moved = (x, y);
            tip->SetPosition(x, y);
        }
        else Close();
    }
}
