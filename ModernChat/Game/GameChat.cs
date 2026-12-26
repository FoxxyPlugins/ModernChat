using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using Dalamud.Game.ClientState.Keys;
using Dalamud.Hooking;
using FFXIVClientStructs.FFXIV.Client.System.Input;
using FFXIVClientStructs.FFXIV.Client.System.String;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Shell;
using FFXIVClientStructs.FFXIV.Component.GUI;
using ModernChat.Core;

namespace ModernChat.Game;

/// <summary>
/// Stands in for the game's own chat window: hides it, and turns what would have opened it into calls here.
/// Everything is undone the moment <c>replacing</c> is false, so there is always one chat window to use.
/// </summary>
public sealed unsafe class GameChat : IDisposable
{
    private static readonly string[] Parts = ["ChatLog", "ChatLogPanel_0", "ChatLogPanel_1", "ChatLogPanel_2", "ChatLogPanel_3"];

    private readonly Action<string> type;
    private readonly Action reply;
    private readonly Func<PlayerId, bool> message;
    private readonly HashSet<string> hidden = [];
    private readonly HashSet<int> held = [];
    private readonly Hook<RaptureShellModule.Delegates.SetContextTellTarget>? tell;
    private readonly List<(string Name, Action Do)> actions;
    private List<(int Key, KeyModifierFlag With, Action Do)> keys = [];
    private DateTime readKeys;
    private bool replacing;
    private bool hiding;
    private bool boxActive;
    private DateTime opened;

    /// <param name="type">Take the keyboard, starting with this text.</param>
    /// <param name="reply">Answer whoever wrote last.</param>
    /// <param name="message">Open the messages with a player. False leaves it to the game.</param>
    public GameChat(Action<string> type, Action reply, Func<PlayerId, bool> message)
    {
        (this.type, this.reply, this.message) = (type, reply, message);
        // The command key only moves to the box, without a slash in it. The chat key, Enter for most, is pressed for too many
        // other things to do that. It is still taken from the game, which would open its hidden box. Last, so that a key set
        // for two of these does the other one.
        actions = [("CMD_COMMAND", () => type("")), ("CMD_REPLY", reply), ("CMD_CHAT", () => { })];
        // Loading screens and cutscenes show the chat window again between two updates, so it is also caught right there.
        Plugin.AddonLifecycle.RegisterListener(AddonEvent.PostShow, Parts, OnShown);
        Plugin.AddonLifecycle.RegisterListener(AddonEvent.PreDraw, Parts, OnShown);
        try
        {
            tell = Plugin.Hooks.HookFromAddress<RaptureShellModule.Delegates.SetContextTellTarget>((nint)RaptureShellModule.MemberFunctionPointers.SetContextTellTarget, OnTell);
            tell.Enable();
        }
        catch (Exception e)
        {
            // Only "Send Tell" in the game's menus needs this; the rest works without it.
            Plugin.Log.Warning(e, "\"Send Tell\" will not open ModernChat");
        }
    }

    /// <summary>Call every frame, on the game's thread.</summary>
    /// <param name="hide">Keep the game's window out of sight.</param>
    /// <param name="replace">Take over its keys as well.</param>
    public void Update(bool hide, bool replace, bool typing)
    {
        (hiding, replacing) = (hide, replace);
        if (!hide)
        {
            Restore();
            return;
        }

        foreach (var name in Parts)
            Hide(Find(name), name);
        if (!replace) return;
        TakeOver();
        Keys(typing);
    }

    private void OnShown(AddonEvent happened, AddonArgs args)
    {
        if (hiding) Hide((AtkUnitBase*)args.Addon.Address, args.AddonName);
    }

    private void Hide(AtkUnitBase* part, string name)
    {
        if (part == null || !part->IsVisible) return;
        part->IsVisible = false;
        hidden.Add(name);
    }

    public void Dispose()
    {
        Plugin.AddonLifecycle.UnregisterListener(OnShown);
        hiding = false;
        tell?.Dispose();
        Restore();
    }

    /// <summary>Shows again only what was hidden here: not every panel is in use.</summary>
    private void Restore()
    {
        foreach (var name in hidden)
            if (Find(name) is var part && part != null)
                part->IsVisible = true;
        hidden.Clear();
        held.Clear();
    }

    private static AtkUnitBase* Find(string name)
    {
        var module = RaptureAtkModule.Instance();
        if (module == null) return null;
        var part = module->RaptureAtkUnitManager.GetAddonByName(name);
        return part != null && part->IsReady ? part : null;
    }

    /// <summary>
    /// Some things put the keyboard in the game's own chat box: linking an item, a controller, typing without Enter.
    /// The box is out of sight, so whatever is in it moves here.
    /// </summary>
    private void TakeOver()
    {
        var log = (AddonChatLog*)Find("ChatLog");
        // Once each time it happens, never every frame: the keyboard must not be taken away for good.
        var was = boxActive;
        boxActive = log != null && log->TextInput != null && log->TextInput->IsActive;
        if (!boxActive || was) return;
        var text = log->TextInput->RawString.ToString();
        log->TextInput->SetText("");
        AtkStage.Instance()->ClearFocus();
        // Opened by one of the keys below after all, which already did what it should.
        if (text is "" or "/" && DateTime.UtcNow - opened < TimeSpan.FromMilliseconds(500)) return;
        type(text);
    }

    private void Keys(bool typing)
    {
        if (DateTime.UtcNow - readKeys > TimeSpan.FromSeconds(2)) ReadKeys();
        var busy = typing || RaptureAtkModule.Instance()->AtkModule.IsTextInputActive();
        var with = (Plugin.KeyState[VirtualKey.SHIFT] ? KeyModifierFlag.Shift : 0) | (Plugin.KeyState[VirtualKey.CONTROL] ? KeyModifierFlag.Ctrl : 0) | (Plugin.KeyState[VirtualKey.MENU] ? KeyModifierFlag.Alt : 0);
        foreach (var (key, needs, act) in keys)
        {
            if (!Plugin.KeyState[key])
            {
                held.Remove(key);
                continue;
            }

            if (busy || with != needs) continue;
            // Taken from the game either way, so that holding it down doesn't open the hidden window.
            Plugin.KeyState[key] = false;
            if (!held.Add(key)) continue;
            opened = DateTime.UtcNow;
            act();
        }
    }

    /// <summary>The keys as set in the game's own keybinds, read again now and then in case they change.</summary>
    private void ReadKeys()
    {
        readKeys = DateTime.UtcNow;
        var input = UIInputData.Instance();
        if (input == null) return;
        var found = new List<(int, KeyModifierFlag, Action)>();
        foreach (var (name, act) in actions)
        {
            var id = Utf8String.FromString(name);
            Keybind bind = default;
            input->GetKeybindByName(id, &bind);
            id->Dtor(true);
            foreach (var setting in bind.KeySettings)
            {
                // The game has its own numbers for the slash and quote keys.
                var key = (int)setting.Key switch { 0x86 => (int)VirtualKey.OEM_2, 0x8C => (int)VirtualKey.OEM_7, var same => same };
                if (key != 0 && Plugin.KeyState.IsVirtualKeyValid(key)) found.Add((key, setting.KeyModifier, act));
            }
        }

        keys = found;
    }

    private bool OnTell(RaptureShellModule* self, Utf8String* name, Utf8String* worldName, ushort world, ulong account, ulong content, ushort reason, bool setChatType)
    {
        try
        {
            if (replacing && name != null && Plugin.DataManager.GetExcelSheet<Lumina.Excel.Sheets.World>().GetRowOrDefault(world) is { } home
                && PlayerId.Parse($"{name->ToString()}@{home.Name.ExtractText()}") is { } player && message(player)) return true;
        }
        catch (Exception e)
        {
            Plugin.Log.Error(e, "Send Tell");
        }

        return tell!.Original(self, name, worldName, world, account, content, reason, setChatType);
    }
}
