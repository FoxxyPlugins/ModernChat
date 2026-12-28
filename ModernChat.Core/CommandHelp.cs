using System.Text.RegularExpressions;

namespace ModernChat.Core;

/// <summary>A command some plugin added to the game.</summary>
/// <param name="Name">With its slash.</param>
/// <param name="Id">The plugin's internal name, which stays the same in every language.</param>
/// <param name="Listed">False for ones the plugin keeps out of Dalamud's own list, often a second name for another.</param>
public sealed record PluginCommand(string Name, string Plugin, string Id, string Help, bool Listed = true);

/// <summary>Names that only the game or another plugin knows, for what comes after a command.</summary>
public enum NameKind { World, FarWorld, DataCenter, Aetheryte, Aethernet, TravelAddress, TravelAlias, Friend, Design, Collection, Mod, Profile, Title, Moodle, MoodlePreset }

public interface ICommandSource
{
    IReadOnlyList<PluginCommand> Commands { get; }

    /// <summary>Empty when the plugin that knows them is missing or too old.</summary>
    IReadOnlyList<Choice> Names(NameKind kind);
}

/// <summary>What can stand at one place after a command.</summary>
/// <param name="Bare">It is often all there is, so nothing is put behind it when it is picked.</param>
public sealed record Choice(string Text, string Help = "", bool Bare = false)
{
    /// <summary>What can follow, and what stands between: a space, or a sign such as "|".</summary>
    public IReadOnlyList<(string Between, Arg Next)> Then { get; init; } = [];

    public Choice With(Arg next, string between = " ") => this with { Then = [.. Then, (between, next)] };
}

/// <summary>One place after a command.</summary>
/// <param name="Hint">Shown when none of the choices fit, because anything can be typed there.</param>
/// <param name="Choices">Asked again each time, because names come and go.</param>
public sealed class Arg(string Hint, Func<ICommandSource, IEnumerable<Choice>> Choices)
{
    public string Hint { get; } = Hint;
    public IEnumerable<Choice> For(ICommandSource source) => Choices(source);

    /// <summary>What follows text that is none of the choices, such as a number.</summary>
    public (string Between, Arg Next)? Then { get; set; }

    public static Arg Of(params Choice[] choices) => new("", _ => choices);
    public static Arg Free(string hint) => new(hint, _ => []);
}

/// <param name="Text">The whole line once it is picked.</param>
/// <param name="Tag">The plugin it comes from, unless a heading says so.</param>
public sealed record Suggestion(string Text, string Label, string Help, string Tag = "", string Heading = "");

/// <param name="Note">Said when there is nothing to pick from.</param>
public sealed record Suggestions(IReadOnlyList<Suggestion> Items, string Note = "");

/// <summary>Finds what could be meant while someone types a command. It only offers text, and never runs anything.</summary>
public sealed partial class CommandHelp(ICommandSource source)
{
    private const int Most = 300;
    private readonly Dictionary<(string Name, string Help), Arg?> read = [];

    /// <param name="line">Everything up to the cursor.</param>
    public Suggestions? Find(string line)
    {
        if (line.Length == 0 || line[0] != '/' || line.StartsWith("//")) return null;
        var space = line.IndexOf(' ');
        var found = space < 0 ? Commands(line) : Command(line[..space]) is { } command ? Options(command, line[..(space + 1)], line[(space + 1)..]) : null;
        return found is { Items.Count: 0, Note: "" } ? null : found;
    }

    /// <summary>Whether a line runs a plugin's command.</summary>
    public bool Runs(string line) => line.StartsWith('/') && Command(line.Split(' ', 2)[0]) != null;

    private PluginCommand? Command(string name) => source.Commands.FirstOrDefault(c => c.Name == name) ?? source.Commands.FirstOrDefault(c => c.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    private Suggestions Commands(string typed)
    {
        // Only a slash: everything there is, plugin by plugin.
        if (typed == "/")
            return new(source.Commands.Where(c => c.Listed).OrderBy(c => c.Plugin, StringComparer.OrdinalIgnoreCase).ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
                .Select(c => new Suggestion(c.Name + " ", c.Name, OneLine(c.Help), Heading: c.Plugin)).ToList());

        var word = typed[1..];
        int Rank(PluginCommand c) =>
            c.Name.Equals(typed, StringComparison.OrdinalIgnoreCase) ? 0
            : c.Name.StartsWith(typed, StringComparison.OrdinalIgnoreCase) ? c.Listed ? 1 : 2
            : !c.Listed || word.Length < 2 ? -1
            : Fits(c.Plugin, word) is 0 or 1 or 2 ? 3
            : c.Name.Contains(word, StringComparison.OrdinalIgnoreCase) ? 4 : -1;
        // A whole command already shows what can come behind it, below the others that begin the same way.
        var whole = Command(typed) is { } command ? Options(command, command.Name + " ", "").Items.Select(o => o with { Label = o.Text.TrimEnd() }) : [];
        return new(source.Commands.Select(c => (Command: c, Rank: Rank(c))).Where(c => c.Rank >= 0).OrderBy(c => c.Rank).ThenBy(c => c.Command.Name, StringComparer.OrdinalIgnoreCase)
            .Select(c => new Suggestion(c.Command.Name + " ", c.Command.Name, OneLine(c.Command.Help), c.Command.Plugin)).Concat(whole).ToList());
    }

    private Suggestions Options(PluginCommand command, string before, string rest)
    {
        var arg = KnownCommands.Find(command) ?? Read(command);
        if (arg == null) return new([], command.Help.Trim());

        // Goes past everything that is already there.
        while (true)
        {
            var next = arg.For(source).SelectMany(c => c.Then.Select(t => (After: Past(rest, c.Text, t.Between), c.Text.Length, t.Next))).Where(n => n.After >= 0)
                .OrderByDescending(n => n.Length).Select(n => ((int After, Arg Next)?)(n.After, n.Next)).FirstOrDefault();
            if (next == null && arg.Then is { } then && rest.IndexOf(then.Between.Trim() is { Length: > 0 } sign ? sign : " ", StringComparison.Ordinal) is > 0 and var end)
                next = (Past(rest, rest[..end].TrimEnd(), then.Between), then.Next);
            if (next is not { } found) break;
            before += rest[..found.After];
            rest = rest[found.After..];
            arg = found.Next;
        }

        var items = arg.For(source).Select(c => (Choice: c, Rank: Fits(c.Text, rest))).Where(c => c.Rank >= 0).OrderBy(c => c.Rank).Take(Most).ToList();
        // Already written out, with nothing to add.
        if (items is [{ Rank: 0, Choice: { Bare: true } or { Then.Count: 0 } }]) return new([]);
        return new(items.Select(c => new Suggestion(before + c.Choice.Text + (c.Choice is { Bare: false, Then: [var (between, _), ..] } ? between : ""), c.Choice.Text, c.Choice.Help)).ToList(), arg.Hint);
    }

    /// <summary>Where the text goes on behind a choice and what stands after it, or -1.</summary>
    private static int Past(string rest, string text, string between)
    {
        if (!rest.StartsWith(text, StringComparison.OrdinalIgnoreCase)) return -1;
        var at = text.Length;
        while (at < rest.Length && rest[at] == ' ') at++;
        if (between.Trim() is not { Length: > 0 } sign) return at > text.Length ? at : -1;
        if (!rest.AsSpan(at).StartsWith(sign)) return -1;
        at += sign.Length;
        while (at < rest.Length && rest[at] == ' ') at++;
        return at;
    }

    /// <summary>How well a name fits what was typed: 0 is the same, 1 begins with it, 2 has a word that does (AutoRetainer is two), 3 has it anywhere. -1 is not at all.</summary>
    internal static int Fits(string name, string typed)
    {
        if (name.Equals(typed, StringComparison.OrdinalIgnoreCase)) return 0;
        if (name.StartsWith(typed, StringComparison.OrdinalIgnoreCase)) return 1;
        var best = -1;
        for (var at = 0; (at = name.IndexOf(typed, at, StringComparison.OrdinalIgnoreCase)) >= 0; at++)
        {
            if (at == 0 || !char.IsLetterOrDigit(name[at - 1]) || (char.IsUpper(name[at]) && char.IsLower(name[at - 1]))) return 2;
            best = 3;
        }

        return best;
    }

    private static string OneLine(string help) => help.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault() ?? "";

    private Arg? Read(PluginCommand command)
    {
        var key = (command.Name, command.Help);
        if (!read.TryGetValue(key, out var arg)) read[key] = arg = ReadHelp(command.Name, command.Help);
        return arg;
    }

    /// <summary>
    /// Many plugins list what their command takes in its help text, a line each: "/name word → what it does". Null when this one doesn't.
    /// </summary>
    public static Arg? ReadHelp(string name, string help)
    {
        var root = new Node();
        foreach (var line in help.Split('\n'))
        {
            var text = line.Trim();
            if (!text.StartsWith(name + " ", StringComparison.OrdinalIgnoreCase) || Divider.Match(text) is not { Success: true } divider) continue;
            var places = new List<Node> { root };
            foreach (var word in text[name.Length..divider.Index].Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                // From here on it says what kind of thing to type.
                if (!Word.IsMatch(word)) break;
                places = places.SelectMany(p => word.Split('|', StringSplitOptions.RemoveEmptyEntries).Select(p.At)).ToList();
            }

            if (places[0] == root) continue;
            foreach (var place in places.Where(p => p.Help.Length == 0)) place.Help = text[(divider.Index + divider.Length)..].Trim();
        }

        return root.Under.Count == 0 ? null : root.ToArg();
    }

    private sealed class Node
    {
        public Dictionary<string, Node> Under { get; } = new(StringComparer.OrdinalIgnoreCase);
        public string Help { get; set; } = "";

        public Node At(string word) => Under.TryGetValue(word, out var node) ? node : Under[word] = new Node();

        public Arg ToArg() => Arg.Of(Under.Select(u => u.Value.Under.Count == 0 ? new Choice(u.Key, u.Value.Help) : new Choice(u.Key, u.Value.Help).With(u.Value.ToArg())).ToArray());
    }

    [GeneratedRegex(@"\s*(?:→|->|=>|\s[-–—]\s|:\s)\s*")]
    private static partial Regex Divider { get; }

    [GeneratedRegex(@"^[\w+][\w+|-]*$")]
    private static partial Regex Word { get; }
}
