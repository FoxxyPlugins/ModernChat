namespace ModernChat.Core;

/// <summary>
/// What the commands of some popular plugins take, for which their own help text is not enough: names of places, designs and the
/// like. Checked against each plugin on 2026-12-27. Everything else is read from the plugin's help text, see <see cref="CommandHelp.ReadHelp"/>.
/// </summary>
public static class KnownCommands
{
    public static Arg? Find(PluginCommand command) => Known.GetValueOrDefault((command.Id, command.Name.ToLowerInvariant()));

    /// <summary>Someone, in the way Penumbra and Glamourer take them.</summary>
    private static readonly Arg Who = new("Or a name: First Last@World", _ => [new("<me>", "You"), new("<t>", "Your target"), new("<mo>", "Under the mouse"), new("<f>", "Your focus target")]);

    private static readonly Arg OnOff = Arg.Of(new("on"), new("off"));

    private static readonly Dictionary<(string Id, string Command), Arg> Known = new()
    {
        [("Lifestream", "/li")] = Travel(),
        [("Lifestream", "/lifestream")] = Travel(),
        [("SimpleHeels", "/heels")] = Heels(),
        [("Glamourer", "/glamour")] = Glamour(),
        [("Glamourer", "/glamourer")] = Arg.Of(new Choice("qdb", "Quick design bar", true).With(OnOff), new Choice("equip", "Small equipment bar", true).With(Who),
            new Choice("lock", "Keep the main window in place", true).With(OnOff), new Choice("automation", "Automatic designs", true).With(OnOff)),
        [("Penumbra", "/penumbra")] = Mods(),
        [("CustomizePlus", "/customize")] = Profiles(),
        [("CustomizePlus", "/c+")] = Profiles(),
        [("Honorific", "/honorific")] = Titles(),
        [("Moodles", "/moodle")] = Moodles(),
    };

    private static Arg Named(NameKind kind, string hint, Arg? next = null, string between = " ") =>
        new(hint, s => next == null ? s.Names(kind) : s.Names(kind).Select(c => c.With(next, between))) { Then = next == null ? null : (between, next) };

    private static Arg Travel()
    {
        var friend = Named(NameKind.Friend, "A friend's name, or part of it");
        var place = new Arg("A place, or part of its name", s => s.Names(NameKind.Aetheryte).Concat(s.Names(NameKind.Aethernet)));
        var company = Arg.Of(new("maelstrom", "Limsa Lominsa"), new("twin", "Gridania"), new("flames", "Ul'dah"));
        var there = Arg.Of(new("mb", "Market board there"), new("gc", "Grand company there"), new("inn", "Inn there"));
        var then = Arg.Of(new Choice("tp", "Teleport there").With(place));
        Choice[] own =
        [
            new("home", "Your house"), new("apartment", "Your apartment"), new("fc", "Your free company's house"), new("workshop", "Your free company's workshop"),
            new("shared", "A shared house"), new("auto", "Whichever of your homes you set in Lifestream"), new("inn", "The inn"), new("mb", "Market board"),
            new Choice("gc", "Grand company", true).With(company), new Choice("gcc", "Free company chest at the grand company", true).With(company),
            new Choice("hc", "Grand company on your home world", true).With(company), new Choice("hcc", "Free company chest on your home world", true).With(company),
            new("island", "Island Sanctuary"), new("cosmic", "Cosmic Exploration"), new("occult", "Occult Crescent, North Horn"), new("occult s", "Occult Crescent, South Horn"),
            new("firmament", "The Firmament"), new Choice("tp", "Teleport to a place").With(place),
            new Choice("f", "To a friend's home").With(friend), new Choice("fh", "To a friend's house").With(friend), new Choice("fa", "To a friend's apartment").With(friend),
            new Choice("ff", "To a friend's free company house").With(friend), new("w", "World travel window"), new("stop", "Stop travelling"),
        ];
        return new("A world, place or address, like mist 1 30", s =>
            // Someone's own names come first: they made them to be used.
            s.Names(NameKind.TravelAddress).Concat(s.Names(NameKind.TravelAlias)).Concat(own)
            .Concat(s.Names(NameKind.World).Concat(s.Names(NameKind.FarWorld)).Select(w => (w with { Bare = true }).With(there).With(then, ", ")))
            .Concat(s.Names(NameKind.DataCenter)).Concat(s.Names(NameKind.Aetheryte)).Concat(s.Names(NameKind.Aethernet)).DistinctBy(c => c.Text.ToLowerInvariant()));
    }

    private static Arg Heels()
    {
        // One after another, as many as wanted: up 0.2 forward 0.1 rotate 90.
        Arg? moves = null;
        var move = new Arg("", s => moves!.For(s));
        var number = Arg.Free("A number, like 0.2");
        var degrees = Arg.Free("Degrees, like 90");
        number.Then = degrees.Then = (" ", move);
        moves = Arg.Of(new Choice("up").With(number), new Choice("down").With(number), new Choice("forward").With(number), new Choice("backward").With(number),
            new Choice("left").With(number), new Choice("right").With(number), new Choice("rotate").With(degrees), new Choice("pitch", "When turned on in Simple Heels").With(degrees),
            new Choice("roll", "When turned on in Simple Heels").With(degrees), new("silent", "Without a chat message"));
        var seconds = Arg.Free("Seconds");
        return Arg.Of(
            new Choice("temp", "Temporary offset window", true).With(Arg.Of(new Choice("set", "Put yourself at this offset").With(moves), new Choice("add", "Move from where you are now").With(moves), new("reset", "Take the offset away"))),
            new("toggle", "Turn Simple Heels on or off"), new("enable"), new("disable"),
            new Choice("emotesync", "Start everyone's emotes at the same moment", true).With(Arg.Of(new("random"), new("force"), new Choice("delay").With(seconds))),
            new("clearemoteoverride", "Forget overridden emotes"),
            new Choice("identity", "Use another character's settings").With(Arg.Of(new Choice("set").With(Arg.Free("First Last | World")), new("reset"))),
            new Choice("renamechar", "Move settings to a new character name").With(Arg.Free("\"Old Name|World\" \"New Name|World\"")));
    }

    private static Arg Glamour()
    {
        var design = new Arg("A design's name", s => s.Names(NameKind.Design).Concat([new("Random", "Any design"), new("Quick", "The one in the quick design bar"), new("Selection", "The one selected in Glamourer"), new("Clipboard", "A copied design")])
            .Select(c => c.With(Who, " | "))) { Then = (" | ", Who) };
        var set = Arg.Free("The name or number of an automation set");
        var item = Arg.Free("An item's name or number, then | and who: | <me>");
        item.Then = (" | ", Who);
        var feature = Arg.Free("What to change, a value, next or previous, then | and who: | <me>");
        feature.Then = (" | ", Who);
        var name = Arg.Free("A name for it, then | and who: | <me>");
        name.Then = (" | ", Who);
        return Arg.Of(
            new Choice("apply", "Put a design on someone").With(design), new Choice("revert", "Back to the game's look").With(Who), new Choice("reapply", "Apply the current look again").With(Who),
            new Choice("reapplyautomation", "Apply automatic designs on top").With(Who), new Choice("reverttoautomation", "Back to the automatic designs").With(Who), new Choice("resetdesign", "Automatic designs, with a new random one").With(Who),
            new Choice("automation", "Turn an automation set on or off").With(Arg.Of(new Choice("enable").With(set), new Choice("disable").With(set), new Choice("toggle").With(set))),
            new Choice("copy", "Copy someone's look").With(Who), new Choice("save", "Save someone's look as a new design").With(name),
            new Choice("update", "Save someone's look over a design").With(Named(NameKind.Design, "A design's name", Who, " | ")),
            new Choice("applyitem", "Put on one item").With(item), new Choice("applycustomization", "Change one feature").With(feature),
            new Choice("clearsettings", "Clear Glamourer's temporary mod settings").With(new Arg(Who.Hint, s => Who.For(s).Append(new("all", "Everyone")))),
            // No list of designs here: a slip would delete one.
            new Choice("delete", "Delete a design").With(Arg.Free("The design's whole name")), new("help", "Lists all of this in chat"));
    }

    private static Arg Mods()
    {
        var mod = Named(NameKind.Mod, "A mod's name");
        var inCollection = Named(NameKind.Collection, "A collection's name", mod, " | ");
        var tagged = Named(NameKind.Collection, "A collection's name", Arg.Free("A tag"), " | ");
        var options = Named(NameKind.Collection, "A collection's name", Named(NameKind.Mod, "A mod's name", Arg.Free("Option group | option; option"), " | "), " | ");
        Choice[] States(Arg next) => [new Choice("enable").With(next), new Choice("disable").With(next), new Choice("toggle").With(next), new Choice("inherit").With(next)];
        var collection = new Arg("A collection's name", s => s.Names(NameKind.Collection).Append(new("None", "No mods")));
        var forOne = new Arg("A collection's name", s => collection.For(s).Select(c => c.With(Who, " | "))) { Then = (" | ", Who) };
        return Arg.Of(
            new Choice("redraw", "Draw everyone again, or one person", true).With(Who),
            new Choice("collection", "Switch a collection").With(Arg.Of(new Choice("Base", "For everything").With(collection, " | "), new Choice("Ui", "For the interface").With(collection, " | "),
                new Choice("Selected", "The one open in Penumbra").With(collection, " | "), new Choice("Individual", "For one person").With(forOne, " | "))),
            new Choice("mod", "Change one mod").With(Arg.Of([.. States(inCollection), new Choice("setting", "Pick its options").With(options)])),
            new Choice("bulktag", "Change all mods with a tag").With(Arg.Of(States(tagged))),
            new("toggle", "Turn all mods on or off"), new("enable", "All mods on"), new("disable", "All mods off"), new("reload", "Look for new mods"),
            new Choice("window", "Main window", true).With(OnOff), new("size", "Main window back to its smallest size"),
            new Choice("clearsettings", "Clear temporary mod settings", true).With(Arg.Of(new Choice("all", "In every collection"))), new("help", "Lists all of this in chat"));
    }

    private static Arg Profiles()
    {
        var profile = Named(NameKind.Profile, "A profile's name");
        var who = new Arg("Or a character's name", _ => [new Choice("<me>", "You").With(profile, ","), new Choice("<t>", "Your target").With(profile, ",")]) { Then = (",", profile) };
        return Arg.Of(new Choice("profile", "Turn a profile on or off").With(Arg.Of(new Choice("enable").With(who), new Choice("disable").With(who), new Choice("toggle").With(who))), new("help", "Lists all of this in chat"));
    }

    private static Arg Titles()
    {
        var title = new Arg("A title", s => s.Names(NameKind.Title).Append(new("meta:all", "All of them")));
        return Arg.Of(
            new Choice("title", "Turn one of your titles on or off").With(Arg.Of(new Choice("enable").With(title), new Choice("disable").With(title), new Choice("toggle").With(title))),
            new("random", "Another random title"),
            new Choice("force", "Wear any title for now").With(Arg.Of(new Choice("set").With(Arg.Free("Title | prefix | #color | #glow")), new("clear", "Take it off"))),
            new Choice("identity", "Use another character's titles").With(Arg.Of(new Choice("set").With(Arg.Free("First Last | World")), new("reset"))), new("help", "Lists all of this in chat"));
    }

    private static Arg Moodles()
    {
        Choice all = new("all", "All of them");
        var kinds = Arg.Of(
            new Choice("moodle").With(new Arg("Its name in quotes", s => s.Names(NameKind.Moodle).Append(all))),
            new Choice("preset").With(new Arg("Its name in quotes", s => s.Names(NameKind.MoodlePreset).Append(all))),
            new Choice("automation").With(Arg.Free("Its name in quotes")));
        var who = new Arg("Or \"First Last@World\", with the quotes", _ => [new Choice("self", "You").With(kinds), new Choice("target", "Your target").With(kinds)]);
        return Arg.Of(new Choice("apply", "Put it on").With(who), new Choice("remove", "Take it off").With(who), new Choice("toggle", "On or off").With(who), new("help", "Lists all of this in chat"));
    }
}
