using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ModernChat.Core;

/// <summary>
/// Direct messages saved on this PC: one folder for each of your characters, one text file for each person, with
/// everything ever said. Nothing here leaves the computer.
/// </summary>
public sealed class History(string root)
{
    internal const string Direct = "Direct messages";
    internal const string Groups = "Group chats";

    private static readonly JsonSerializerOptions Json = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault,
        Converters = { new JsonStringEnumConverter() },
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly Lock gate = new();

    /// <summary>Uses another folder from now on. The files are moved by <see cref="HistoryPlace"/>.</summary>
    public void Use(string folder)
    {
        lock (gate) root = folder;
    }

    public void Append(PlayerId me, ChatLine line)
    {
        if (line.With is not { } with) return;
        lock (gate)
        {
            var file = PathFor(me, with);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.AppendAllText(file, TextLog.Write(line) + Environment.NewLine, Encoding.UTF8);
        }
    }

    /// <summary>Takes out one line, the last that is like this.</summary>
    public void Remove(PlayerId me, ChatLine line)
    {
        if (line.With is not { } with) return;
        lock (gate)
        {
            var file = PathFor(me, with);
            if (!File.Exists(file)) return;
            var lines = File.ReadAllLines(file).ToList();
            if (lines.LastIndexOf(TextLog.Write(line)) is not (>= 0 and var at)) return;
            lines.RemoveAt(at);
            TextLog.Save(file, lines);
        }
    }

    /// <summary>A shared group chat has a file of its own, with the code it goes by.</summary>
    public void Append(PlayerId me, string code, ChatLine line)
    {
        lock (gate)
        {
            var file = PathFor(me, code);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.AppendAllText(file, TextLog.Write(line) + Environment.NewLine, Encoding.UTF8);
        }
    }

    public List<ChatLine> Load(PlayerId me, string code, int count = 500)
    {
        lock (gate)
        {
            var file = PathFor(me, code);
            return File.Exists(file) ? File.ReadLines(file).TakeLast(count).Select(l => TextLog.Read(l, Channel.Tell, me)?.In(code)).OfType<ChatLine>().ToList() : [];
        }
    }

    public void Delete(PlayerId me, string code)
    {
        lock (gate) File.Delete(PathFor(me, code));
    }

    /// <summary>The last messages with someone, oldest first.</summary>
    public List<ChatLine> Load(PlayerId me, PlayerId with, int count = 500)
    {
        lock (gate)
        {
            var file = PathFor(me, with);
            return File.Exists(file) ? File.ReadLines(file).TakeLast(count).Select(l => TextLog.Read(l, Channel.Tell, me, with)).OfType<ChatLine>().ToList() : [];
        }
    }

    /// <summary>The people talked to most recently.</summary>
    public List<(PlayerId Player, DateTimeOffset Last)> Recent(PlayerId me)
    {
        lock (gate)
            return Files(me).OrderByDescending(f => f.LastWriteTimeUtc)
                .Select(f => (Player: PlayerId.Parse(Path.GetFileNameWithoutExtension(f.Name)), Last: new DateTimeOffset(f.LastWriteTimeUtc)))
                .Where(f => f.Player != null).Select(f => (f.Player!.Value, f.Last)).ToList();
    }

    /// <summary>The direct messages and the lines of shared group chats that fit, in no particular order.</summary>
    public List<ChatLine> Search(PlayerId me, ChatSearch search)
    {
        var hits = new List<ChatLine>();
        if (!search.Wants(Channel.Tell)) return hits;
        foreach (var file in Files(me))
        {
            if (PlayerId.Parse(Path.GetFileNameWithoutExtension(file.Name)) is not { } with || search.Person is { } person && person != with) continue;
            lock (gate) hits.AddRange(File.ReadLines(file.FullName).Select(l => TextLog.Read(l, Channel.Tell, me, with)).OfType<ChatLine>().Where(search.Fits));
        }

        var groups = new DirectoryInfo(Path.Combine(Folder(root, me), Groups));
        if (!groups.Exists) return hits;
        foreach (var file in groups.GetFiles("*.txt"))
        {
            var code = Path.GetFileNameWithoutExtension(file.Name);
            lock (gate) hits.AddRange(File.ReadLines(file.FullName).Select(l => TextLog.Read(l, Channel.Tell, me)?.In(code)).OfType<ChatLine>().Where(search.Fits));
        }

        return hits;
    }

    public void Delete(PlayerId me, PlayerId with)
    {
        lock (gate) File.Delete(PathFor(me, with));
    }

    private IEnumerable<FileInfo> Files(PlayerId me)
    {
        var folder = new DirectoryInfo(Folder(me));
        return folder.Exists ? folder.GetFiles("*.txt") : [];
    }

    // A line cut short by a crash is skipped, not the whole file.
    private static ChatLine? ReadOld(string line)
    {
        try
        {
            return JsonSerializer.Deserialize<ChatLine>(line, Json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Turns the files of versions before 0.4 into text files.</summary>
    public void Convert(PlayerId me)
    {
        lock (gate)
        {
            var folder = new DirectoryInfo(Folder(root, me));
            if (!folder.Exists) return;
            foreach (var old in folder.GetFiles("*.jsonl"))
            {
                if (PlayerId.Parse(Path.GetFileNameWithoutExtension(old.Name)) is not { } with) continue;
                var file = PathFor(me, with);
                var since = File.Exists(file) ? File.ReadAllLines(file) : [];
                var written = old.LastWriteTimeUtc;
                TextLog.Save(file, File.ReadLines(old.FullName).Select(ReadOld).OfType<ChatLine>().Select(TextLog.Write).Concat(since));
                // Who was talked to last is told from the files' dates.
                if (since.Length == 0) File.SetLastWriteTimeUtc(file, written);
                old.Delete();
            }
        }
    }

    internal static string Folder(string root, PlayerId me) => Path.Combine(root, Safe(me.Key));
    private string Folder(PlayerId me) => Path.Combine(Folder(root, me), Direct);
    private string PathFor(PlayerId me, PlayerId with) => Path.Combine(Folder(me), Safe(with.Key) + ".txt");

    private string PathFor(PlayerId me, string code) => Path.Combine(Folder(root, me), Groups, Safe(code) + ".txt");

    internal static string Safe(string name) => string.Concat(name.Select(c => char.IsLetterOrDigit(c) || c is ' ' or '\'' or '-' or '@' ? c : '_'));
}
