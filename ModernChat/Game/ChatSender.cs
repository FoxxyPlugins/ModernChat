using System.Text;
using Dalamud.Game.Text.SeStringHandling.Payloads;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.System.String;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Shell;
using World = Lumina.Excel.Sheets.World;
using ModernChat.Core;

namespace ModernChat.Game;

/// <summary>Sends lines through the game's chat box as if typed. Long messages go out a little apart, not all at once.</summary>
/// <param name="fieldId">Someone's number when they are in the same field zone, where a direct message needs it. 0 for anyone else.</param>
public sealed class ChatSender(IPluginLog log, PhraseBook phrases, Func<PlayerId, ulong> fieldId)
{
    private static readonly TimeSpan Gap = TimeSpan.FromSeconds(1.5);
    private readonly Queue<(string Line, Action? Sent)> waiting = [];
    private DateTime next;

    /// <summary>When a line with a <see cref="Mark"/> last went out, or null when the last line had none.</summary>
    public DateTime? Marked { get; private set; }

    public void Send(IEnumerable<string> lines)
    {
        foreach (var line in lines) waiting.Enqueue((line, null));
    }

    /// <param name="sent">Runs when the line really goes out.</param>
    public void Send(string line, Action sent) => waiting.Enqueue((line, sent));

    /// <summary>Call every frame, on the game's thread.</summary>
    public void Update()
    {
        if (waiting.Count == 0 || DateTime.UtcNow < next) return;
        next = DateTime.UtcNow + Gap;
        var (line, sent) = waiting.Dequeue();
        sent?.Invoke();
        if (!TellHere(line)) Type(line);
    }

    /// <summary>Forgets what is still waiting, so that nothing goes out as another character.</summary>
    public void Clear() => waiting.Clear();

    /// <summary>What the game gets for a line. A phrase goes as its number, so that everyone sees it in their own language.</summary>
    private byte[] Write(string line)
    {
        var bytes = new List<byte>();
        foreach (var (text, isPhrase) in Phrases.Split(line))
            bytes.AddRange(isPhrase && phrases.Find(text) is { } phrase ? new AutoTranslatePayload(phrase.Group, phrase.Key).Encode() : Encoding.UTF8.GetBytes(text));
        return [.. bytes];
    }

    /// <summary>
    /// In a field zone the game picks who a direct message goes to by number, as "Send Tell" in its own menu does, and the text is
    /// then typed without a command. False when the line is something else or that didn't work, so that it goes out as it is.
    /// </summary>
    private unsafe bool TellHere(string line)
    {
        var body = Outgoing.Body(line);
        if (body.Length == 0 || body[0] == '/' || Outgoing.Recipient(line[..^body.Length]) is not { } player || fieldId(player) is not (> 0 and var id)) return false;
        var shell = RaptureShellModule.Instance();
        var world = Plugin.DataManager.GetExcelSheet<World>().FirstOrDefault(w => w.Name.ExtractText().Equals(player.World, StringComparison.OrdinalIgnoreCase));
        if (shell == null || world.RowId == 0) return false;
        var before = shell->ChatType;
        var name = Utf8String.FromString(player.Name);
        var home = Utf8String.FromString(world.Name.ExtractText());
        var none = Utf8String.CreateEmpty();
        try
        {
            var set = shell->SetTellTargetInForay(name, home, (ushort)world.RowId, 0, id, 0, false);
            // Without a command the text goes wherever the game's chat is set to, which must never be everyone nearby.
            var ready = set && (shell->TempContentId == id && shell->TempTellName.ToString() == player.Name
                || shell->ContentId == id && shell->TellName.ToString() == player.Name && shell->ChatType is 0 or 17 or 18);
            log.Debug("Direct message in a field zone: {Set}, chat {Before} to {After}, for now {Temporary}, {Ready}", set, before, shell->ChatType, shell->TempChatType, ready ? "sent" : "sent by name");
            if (ready) Type(body, Mark.Has(body) == true);
            return ready;
        }
        finally
        {
            if (shell->ChatType != before && Shell(before) is { } index) shell->ChangeChatChannel(before, index, none, true);
            name->Dtor(true);
            home->Dtor(true);
            none->Dtor(true);
        }
    }

    /// <summary>The number of a linkshell among its kind, 0 for the other channels, and null for direct messages, which need a person.</summary>
    private static uint? Shell(int chat) => chat switch
    {
        >= 1 and <= 8 => 0,
        >= 9 and <= 16 => (uint)chat - 9,
        >= 19 and <= 26 => (uint)chat - 19,
        _ => null,
    };

    private void Type(string line) => Type(line, Mark.Has(Outgoing.Body(line)) == true);

    private unsafe void Type(string line, bool marked)
    {
        var ui = UIModule.Instance();
        if (ui == null) return;
        var text = Utf8String.FromSequence(Write(line));
        try
        {
            // The kinds of characters the game lets people type; anything else is taken out.
            text->SanitizeString((AllowedEntities)0x27F);
            if (text->Length is > 0 and <= Outgoing.LineLimit)
            {
                Marked = marked ? DateTime.UtcNow : null;
                ui->ProcessChatBoxEntry(text);
            }
            else log.Warning("A chat line was not sent: {Length} bytes after cleaning", text->Length);
        }
        finally
        {
            text->Dtor(true);
        }
    }
}
