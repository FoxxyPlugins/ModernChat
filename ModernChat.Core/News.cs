namespace ModernChat.Core;

/// <summary>What the pop-up after an update says. For the next one, change the lines and count <see cref="Number"/> up.</summary>
public static class News
{
    /// <summary>Goes up only when there is something new to tell, not with every version.</summary>
    public const int Number = 5;

    /// <summary>Under each heading its news: a few words in bold, which can be empty, and the rest.</summary>
    public static readonly IReadOnlyList<(string Heading, IReadOnlyList<(string Name, string Text)> Lines)> Parts =
    [
        ("New",
        [
            ("Channel colors:", "every channel now uses the colors from in-game settings. Pick your own for any channel in Settings > Tabs."),
            ("Target from chat:", "right-click a name or an @mention to target that person when they're nearby; does not work in PvP."),
            ("@mentions:", "@names now show in that person's color."),
            ("Party formatting:", "party chat uses full formatting by itself when everyone in the party has ModernChat."),
            ("Turn off LinkPearl:", "one button in Settings > Alerts silences LinkPearl in Aetherphone, and turns it back on with your old settings."),
            ("History location:", "choose where your chats are saved in Settings > History. Everything saved so far moves along."),
            ("Full names:", "settings and menus can show full names while the main chat and RP windows keep them short."),
        ]),
        ("Changed",
        [
            ("", "ModernChat finds other users automatically with a single option. \"Check for ModernChat\" is gone."),
            ("", "\"Always formatted\" on a person is now called \"ModernChat Enabled\"."),
            ("", "UI updates and fixes to small issues."),
        ]),
    ];

    /// <summary>Above the button to the Discord.</summary>
    public const string Help = "Have a suggestion or need support?";
    public const string Discord = "https://discord.gg/xQrtDr2V7z";
}
