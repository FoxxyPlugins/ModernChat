using System.Text;

namespace ModernChat.Core;

/// <summary>
/// Moves the saved messages to another folder: first everything is copied and what is there already is kept, and only
/// then, with <see cref="Clear"/>, the old files go. When anything fails in between, the old folder is still whole.
/// </summary>
public static class HistoryPlace
{
    /// <summary>The folder made inside one that has other things in it.</summary>
    public const string Name = "ModernChat history";

    /// <summary>Where the messages go when this folder is picked: right in it when it is empty or has saved messages, otherwise in a folder of their own.</summary>
    public static string In(string picked)
    {
        picked = Path.TrimEndingDirectorySeparator(Path.GetFullPath(picked));
        return !Directory.Exists(picked) || !Directory.EnumerateFileSystemEntries(picked).Any() || Characters(picked).Any() ? picked : Path.Combine(picked, Name);
    }

    public static bool Same(string a, string b) => string.Equals(Full(a), Full(b), StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether a folder is somewhere below another.</summary>
    public static bool Inside(string folder, string other) => Full(folder).StartsWith(Full(other), StringComparison.OrdinalIgnoreCase) && !Same(folder, other);

    private static string Full(string folder) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)) + Path.DirectorySeparatorChar;

    /// <summary>Whether it can be used now. A drive that isn't plugged in can't.</summary>
    public static bool Ready(string folder)
    {
        try
        {
            Directory.CreateDirectory(folder);
            var probe = Path.Combine(folder, $"{Guid.NewGuid():N}.tmp");
            File.WriteAllText(probe, "");
            File.Delete(probe);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return false;
        }
    }

    /// <summary>Only the characters' folders: whatever else someone keeps next to them is not ours to move.</summary>
    private static IEnumerable<DirectoryInfo> Characters(string root) => new DirectoryInfo(root) is { Exists: true } folder
        ? folder.EnumerateDirectories().Where(d => PlayerId.Parse(d.Name) != null && (d.EnumerateDirectories().Any(s => s.Name is History.Direct or History.Groups or ChannelLog.Folder) || d.EnumerateFiles("*.jsonl").Any()))
        : [];

    /// <summary>Copies everything and gives back the files that were copied, to be cleared once the new folder is in use.</summary>
    public static List<string> Copy(string from, string to)
    {
        var files = Characters(from).SelectMany(d => d.EnumerateFiles("*", SearchOption.AllDirectories)).Where(f => f.Extension != ".tmp").ToList();
        var made = new List<string>();
        try
        {
            foreach (var file in files)
            {
                var target = Path.Combine(to, Path.GetRelativePath(from, file.FullName));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                var there = new FileInfo(target);
                var isNew = !there.Exists;
                // Who was talked to last is told from the files' dates.
                var written = isNew || file.LastWriteTimeUtc > there.LastWriteTimeUtc ? file.LastWriteTimeUtc : there.LastWriteTimeUtc;
                var part = target + ".tmp";
                try
                {
                    if (isNew) file.CopyTo(part, true);
                    else if (file.Extension is ".txt" or ".jsonl") File.WriteAllLines(part, Merge(File.ReadAllLines(target), File.ReadAllLines(file.FullName)), Encoding.UTF8);
                    else throw new IOException($"{target} is there already");
                    if (isNew && new FileInfo(part).Length != file.Length) throw new IOException($"{target} was not copied whole");
                    File.SetLastWriteTimeUtc(part, written);
                    File.Move(part, target, true);
                }
                catch
                {
                    File.Delete(part);
                    throw;
                }

                if (isNew) made.Add(target);
            }
        }
        catch
        {
            Clear(to, made);
            throw;
        }

        return files.Select(f => f.FullName).ToList();
    }

    /// <summary>Deletes these files, and the folders that are empty without them. What can't be deleted stays.</summary>
    /// <returns>Whether all of them are gone.</returns>
    public static bool Clear(string root, IReadOnlyList<string> files)
    {
        var all = true;
        foreach (var file in files) all &= Try(() => File.Delete(file));
        var folders = files.Select(f => Path.GetDirectoryName(f)!).ToHashSet();
        foreach (var folder in folders.ToList())
            for (var up = Path.GetDirectoryName(folder); up != null && Inside(up, root); up = Path.GetDirectoryName(up)) folders.Add(up);
        foreach (var folder in folders.Where(f => Inside(f, root)).OrderByDescending(f => f.Length))
            Try(() =>
            {
                if (Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any()) Directory.Delete(folder);
            });
        return all;
    }

    private static bool Try(Action work)
    {
        try
        {
            work();
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Both files' lines in the order of their times. A line that is in both is there once; one said twice stays twice.</summary>
    public static List<string> Merge(IReadOnlyList<string> first, IReadOnlyList<string> second)
    {
        var known = first.GroupBy(l => l).ToDictionary(g => g.Key, g => g.Count());
        var more = second.Where(l =>
        {
            if (known.GetValueOrDefault(l) == 0) return true;
            known[l]--;
            return false;
        });
        return Timed(first).Concat(Timed(more)).OrderBy(l => l.Time, StringComparer.Ordinal).Select(l => l.Line).ToList();
    }

    // The time is written so that it sorts as text. A line without one, such as a note someone added, stays below the one before it.
    private static IEnumerable<(string Time, string Line)> Timed(IEnumerable<string> lines)
    {
        var time = "";
        foreach (var line in lines)
        {
            if (line.Length > 21 && line[0] == '[' && char.IsAsciiDigit(line[1]) && line[20] == ']') time = line[1..20];
            yield return (time, line);
        }
    }
}
