using System.Runtime.InteropServices;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using Dalamud.Game.ClientState.Keys;
using Dalamud.Hooking;
using FFXIVClientStructs.FFXIV.Client.System.Input;
using FFXIVClientStructs.FFXIV.Client.System.String;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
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
    private readonly Action<string> insert;
    private readonly Func<PlayerId, ulong, bool> message;
    private readonly HashSet<string> hidden = [];
    private readonly Dictionary<int, KeyPress> presses = [];
    private readonly Hook<RaptureShellModule.Delegates.SetContextTellTarget>? tell;
    private readonly Hook<RaptureShellModule.Delegates.SetContextTellTargetInForay>? tellInField;
    private readonly List<(string Name, Action Do, bool Chat)> actions;
    private List<(int Key, KeyModifierFlag With, Action Do, bool Chat)> keys = [];
    private DateTime readKeys;
    private bool replacing;
    private bool hiding;
    private bool boxActive;
    private DateTime opened;
    private DateTime left;
    private DateTime linked;
    private string? added;
    private ushort leftTo;

    /// <param name="type">Take the keyboard, starting with this text.</param>
    /// <param name="enter">The same, by the chat key.</param>
    /// <param name="reply">Answer whoever wrote last.</param>
    /// <param name="insert">Put one of the game's codes, such as &lt;item&gt;, behind what is being written.</param>
    /// <param name="message">Open the messages with a player, who comes with the game's number for them. False leaves it to the game.</param>
    public GameChat(Action<string> type, Action enter, Action reply, Action<string> insert, Func<PlayerId, ulong, bool> message)
    {
        (this.type, this.reply, this.insert, this.message) = (type, reply, insert, message);
        // The command key moves to the box and starts a command there. The chat key, Enter for most, only moves there, and only
        // while no window of the game has the keyboard. Last, so that a key set for two of these does the other one.
        actions = [("CMD_COMMAND", () => type("/"), false), ("CMD_REPLY", reply, false), ("CMD_CHAT", enter, true)];
        // Loading screens and cutscenes show the chat window again between two updates, so it is also caught right there.
        Plugin.AddonLifecycle.RegisterListener(AddonEvent.PostShow, Parts, OnShown);
        Plugin.AddonLifecycle.RegisterListener(AddonEvent.PreDraw, Parts, OnShown);
        Plugin.AddonLifecycle.RegisterListener(AddonEvent.PreRefresh, "ChatLog", OnRefresh);
        try
        {
            tell = Plugin.Hooks.HookFromAddress<RaptureShellModule.Delegates.SetContextTellTarget>((nint)RaptureShellModule.MemberFunctionPointers.SetContextTellTarget, OnTell);
            tell.Enable();
            // Eureka and the like have their own.
            tellInField = Plugin.Hooks.HookFromAddress<RaptureShellModule.Delegates.SetContextTellTargetInForay>((nint)RaptureShellModule.MemberFunctionPointers.SetContextTellTargetInForay, OnTellInField);
            tellInField.Enable();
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
        if (added is { } code)
        {
            added = null;
            // The game forgets the item once it was sent. Without one there is nothing to link.
            if (code != ItemLink.Code || AgentChatLog.Instance() is var agent && agent != null && agent->LinkedItem.ItemId != 0) insert(code);
        }

        if (!hide)
        {
            if (Linking) TakeOver();
            Restore();
            return;
        }

        foreach (var name in Parts)
            Hide(Find(name), name);
        if (!replace) return;
        TakeOver();
        Keys(typing);
    }

    /// <summary>
    /// "Link" in the game's menus, for an item, a place on the map and the like: the game tells its chat window to put a code in
    /// its box. That box is out of sight and can't get the keyboard, so the code comes here instead.
    /// </summary>
    private void OnRefresh(AddonEvent happened, AddonArgs args)
    {
        if (!replacing && !Linking || args is not AddonRefreshArgs { AtkValues: not 0, AtkValueCount: > 2 } refresh) return;
        // First what the window is to do, and third the text to add.
        var values = (AtkValue*)refresh.AtkValues;
        var text = values + 2;
        if (((int)text->Type & 0xF) != (int)AtkValueType.String || !text->String.HasValue) return;
        if (ItemLink.Added(values->UInt, text->String.ToString()) is not { } code) return;
        Plugin.Log.Debug("The game adds {Code} to the chat, by {Kind}", code, values->UInt);
        added = code;
        args.PreventOriginal();
    }

    /// <summary>Just after <see cref="Link"/>.</summary>
    private bool Linking => DateTime.UtcNow - linked < TimeSpan.FromMilliseconds(500);

    /// <summary>Makes an item the one the game puts in place of &lt;item&gt;.</summary>
    public void Link(uint item)
    {
        var agent = AgentChatLog.Instance();
        if (agent == null) return;
        (linked, boxActive) = (DateTime.UtcNow, false);
        agent->LinkItem(item);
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
        Plugin.AddonLifecycle.UnregisterListener(OnRefresh);
        hiding = false;
        tell?.Dispose();
        tellInField?.Dispose();
        Restore();
    }

    /// <summary>Shows again only what was hidden here: not every panel is in use.</summary>
    private void Restore()
    {
        foreach (var name in hidden)
            if (Find(name) is var part && part != null)
                part->IsVisible = true;
        hidden.Clear();
        presses.Clear();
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
        // The chat key went to a window, and the game opened its box all the same: back to that window.
        if (text == "" && DateTime.UtcNow - left < TimeSpan.FromMilliseconds(500))
        {
            var window = RaptureAtkModule.Instance()->RaptureAtkUnitManager.GetAddonById(leftTo);
            if (window != null && window->IsVisible) window->Focus();
            return;
        }

        if (text.StartsWith("/t", StringComparison.OrdinalIgnoreCase)) Plugin.Log.Debug("The game starts a direct message in its own box, it moves here");
        type(text);
    }

    private void Keys(bool typing)
    {
        if (DateTime.UtcNow - readKeys > TimeSpan.FromSeconds(2)) ReadKeys();
        var box = RaptureAtkModule.Instance()->AtkModule.IsTextInputActive();
        var window = Focused();
        var with = (Plugin.KeyState[VirtualKey.SHIFT] ? KeyModifierFlag.Shift : 0) | (Plugin.KeyState[VirtualKey.CONTROL] ? KeyModifierFlag.Ctrl : 0) | (Plugin.KeyState[VirtualKey.MENU] ? KeyModifierFlag.Alt : 0);
        foreach (var same in keys.GroupBy(k => k.Key))
        {
            var key = same.Key;
            var use = same.FirstOrDefault(k => k.With == with);
            if (!presses.TryGetValue(key, out var press)) presses[key] = press = new KeyPress();
            var turn = press.Next((GetAsyncKeyState(key) & 0x8000) != 0, Plugin.KeyState[key], typing, box || use.Do == null || (use.Chat && window != null));
            if (turn == KeyTurn.Games && use.Chat && window != null)
            {
                if (DateTime.UtcNow - left > TimeSpan.FromMilliseconds(500)) Plugin.Log.Debug("The chat key goes to {Window}", window->NameString);
                (left, leftTo) = (DateTime.UtcNow, window->Id);
            }

            // Also while it is held, so that the game doesn't open its hidden box.
            if (turn is KeyTurn.Act or KeyTurn.Ours) Plugin.KeyState[key] = false;
            if (turn != KeyTurn.Act) continue;
            opened = DateTime.UtcNow;
            use.Do!();
        }
    }

    /// <summary>
    /// The game's window, menu or prompt that has the keyboard. Parts of the HUD, whose names start with a line, and the hidden
    /// chat don't count.
    /// </summary>
    private static AtkUnitBase* Focused()
    {
        var module = RaptureAtkModule.Instance();
        if (module == null) return null;
        ref var focused = ref module->RaptureAtkUnitManager.FocusedUnitsList;
        for (var i = 0; i < Math.Min((int)focused.Count, focused.Entries.Length); i++)
        {
            var unit = focused.Entries[i].Value;
            if (unit != null && unit->IsVisible && unit->NameString is var name && !name.StartsWith('_') && !Parts.Contains(name)) return unit;
        }

        return null;
    }

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int key);

    /// <summary>The keys as set in the game's own keybinds, read again now and then in case they change.</summary>
    private void ReadKeys()
    {
        readKeys = DateTime.UtcNow;
        var input = UIInputData.Instance();
        if (input == null) return;
        var found = new List<(int, KeyModifierFlag, Action, bool)>();
        foreach (var (name, act, chat) in actions)
        {
            var id = Utf8String.FromString(name);
            Keybind bind = default;
            input->GetKeybindByName(id, &bind);
            id->Dtor(true);
            foreach (var setting in bind.KeySettings)
            {
                // The game has its own numbers for the slash and quote keys.
                var key = (int)setting.Key switch { 0x86 => (int)VirtualKey.OEM_2, 0x8C => (int)VirtualKey.OEM_7, var same => same };
                if (key != 0 && Plugin.KeyState.IsVirtualKeyValid(key)) found.Add((key, setting.KeyModifier, act, chat));
            }
        }

        keys = found;
    }

    private bool OnTell(RaptureShellModule* self, Utf8String* name, Utf8String* worldName, ushort world, ulong account, ulong content, ushort reason, bool setChatType)
    {
        return Opens(name, world, content) || tell!.Original(self, name, worldName, world, account, content, reason, setChatType);
    }

    private void OnTellInField(RaptureShellModule* self, Utf8String* name, Utf8String* worldName, ushort world, ulong account, ulong content, ushort reason)
    {
        if (!Opens(name, world, content)) tellInField!.Original(self, name, worldName, world, account, content, reason);
    }

    private bool Opens(Utf8String* name, ushort world, ulong content)
    {
        try
        {
            return replacing && name != null && Plugin.DataManager.GetExcelSheet<Lumina.Excel.Sheets.World>().GetRowOrDefault(world) is { } home
                && PlayerId.Parse($"{name->ToString()}@{home.Name.ExtractText()}") is { } player && message(player, content);
        }
        catch (Exception e)
        {
            Plugin.Log.Error(e, "Send Tell");
            return false;
        }
    }
}
