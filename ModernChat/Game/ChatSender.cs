using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.System.String;
using FFXIVClientStructs.FFXIV.Client.UI;
using ModernChat.Core;

namespace ModernChat.Game;

/// <summary>Sends lines through the game's chat box as if typed. Long messages go out a little apart, not all at once.</summary>
public sealed class ChatSender(IPluginLog log)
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
        Type(line);
    }

    /// <summary>Forgets what is still waiting, so that nothing goes out as another character.</summary>
    public void Clear() => waiting.Clear();

    private unsafe void Type(string line)
    {
        var ui = UIModule.Instance();
        if (ui == null) return;
        var text = Utf8String.FromString(line);
        try
        {
            // The kinds of characters the game lets people type; anything else is taken out.
            text->SanitizeString((AllowedEntities)0x27F);
            if (text->Length is > 0 and <= Outgoing.LineLimit)
            {
                Marked = Mark.Has(Outgoing.Body(line)) == true ? DateTime.UtcNow : null;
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
