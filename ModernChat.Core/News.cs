namespace ModernChat.Core;

/// <summary>What the pop-up after an update says. For the next one, change <see cref="Latest"/> and count <see cref="Number"/> up.</summary>
public static class News
{
    /// <summary>Goes up only when there is something new to tell, not with every version.</summary>
    public const int Number = 7;

    /// <summary>Under each heading its news: a few words in bold, which can be empty, and the rest.</summary>
    private static readonly IReadOnlyList<(string Heading, IReadOnlyList<(string Name, string Text)> Lines)> Latest =
    [
        ("Fixed",
        [
            ("", "Corrected issue with Tell tab in main chat window when pop-out window was scrolled."),
        ]),
    ];

    /// <summary>The big update just before, number 6. Whoever skipped it still gets to read it.</summary>
    private static readonly IReadOnlyList<(string Heading, IReadOnlyList<(string Name, string Text)> Lines)> Before =
    [
        ("New",
        [
            ("Offline tells:", "a tell to a friend who is offline waits up to 14 days and arrives when they log in. You both need ModernChat."),
            ("Search everything:", "find messages from every channel, with filters for Say, Party, Shout, Yell and DM in the search box."),
            ("Better emotes:", "the game's own emotes, jobs, markers and minions, plus over 200 emotes"),
            ("Player actions:", "right-click a name for Adventurer Plate, Add Friend, Blacklist and Party Options"),
            ("Items in chat:", "hover an item for the game's own tooltip, or click it for a menu to try it on, find recipes, link it and more."),
            ("Link from the game:", "Link in the game's item menu puts the item in ModernChat's message box; preview the items name before sending."),
            ("Auto-translate:", "type the start of a phrase and press Tab. Everyone reads it in their own language."),
            ("Battle log filters:", "pick what each tab shows, and whose, in Settings > Tabs."),
            ("Auto-hide:", "hide the chat in combat, in duties or when idle. Turn it on in Settings > General."),
            ("Dalamud Theme:", "give ModernChat the same look as your Dalamud Theme (May not be fully integrated yet)"),
            ("DMs in field zones:", "direct messages work in Eureka, Bozja and Occult Crescent with people you've seen in your zone."),
        ]),
        ("Changed",
        [
            ("", "Channel tabs show new messages with the same colored number as DMs."),
            ("", "The chat fits neatly around the game's own windows, round corners included."),
            ("", "Clicking an item opens its menu instead of trying it on or searching for it right away."),
            ("", "The Window settings page is now called General."),
            ("", "Scroll bars in Settings are thicker and easier to see."),
            ("", "UI updates and fixes to small issues."),
        ]),
    ];

    /// <param name="seen">The number of the news someone read last.</param>
    public static IReadOnlyList<(string Heading, IReadOnlyList<(string Name, string Text)> Lines)> For(int seen) => seen < 6 ? [.. Latest, .. Before] : Latest;

    /// <summary>Above the button to the Discord.</summary>
    public const string Help = "Have a suggestion or need support?";
    public const string Discord = "https://discord.gg/xQrtDr2V7z";
}
