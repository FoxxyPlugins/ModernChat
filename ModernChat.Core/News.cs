namespace ModernChat.Core;

/// <summary>What the pop-up after an update says. For the next one, change <see cref="Latest"/> and count <see cref="Number"/> up.</summary>
public static class News
{
    /// <summary>Goes up only when there is something new to tell, not with every version.</summary>
    public const int Number = 10;

    /// <summary>In place of the bold words: a remark in small letters that belongs to the line above it, as "-#" does on Discord.</summary>
    public const string Small = "-#";

    /// <summary>Under each heading its news: a few words in bold, which can be empty, and the rest.</summary>
    private static readonly IReadOnlyList<(string Heading, IReadOnlyList<(string Name, string Text)> Lines)> Latest =
    [
        ("New",
        [
            ("", "Able to pin popped out messages. Once pinned, they cant move and will reopen after restart."),
        ]),
        ("Removed",
        [
            ("", "Old double space check for seeing if other users had MC, this was causing issues with other plugin commands. MC now uses server side checks anyway, so it was un-needed"),
        ]),
    ];

    /// <summary>Number 9, for whoever skipped it.</summary>
    private static readonly IReadOnlyList<(string Heading, IReadOnlyList<(string Name, string Text)> Lines)> Ninth =
    [
        ("New",
        [
            ("", "Roll button for Deathroll: when someone rolls, click Roll to roll from their number."),
            ("", "Send Tell is now in the right-click menu when clicking on a name"),
            ("", "/dice in Say now rolls as /random"),
            (Small, "* /dice only works in Party, FC, Alliance and Linkshell chats. You can turn this off in Settings > Sending. (Never knew this myself! Should play some more gamba! :sweat_smile: )"),
        ]),
        ("Changed",
        [
            ("", "New GroupChat's start with the channel filters at the top turned off."),
        ]),
        ("Fixed",
        [
            ("", "Chat no longer shows on the login screens"),
            ("", "/dice and /random rolls are now processed corrected like Game Chat"),
            ("", "Fixed a crash at startup when the chat was docked with another plugin's window."),
            ("", "/dice now rolls in the channel of the tab you're in (in Say it rolls /random instead)"),
        ]),
    ];

    /// <summary>Number 8, for whoever skipped it.</summary>
    private static readonly IReadOnlyList<(string Heading, IReadOnlyList<(string Name, string Text)> Lines)> Eighth =
    [
        ("Updates",
        [
            ("", "Enter goes back to the window you last used, including pop-outs."),
            ("", "New option to open every new tell in a pop-out."),
            ("", "Tells that couldn't be sent now say so in the DM too."),
            ("", "Created Simple Item info popup for items linked in chat (will improve)"),
            ("", "Active Help, quest, achievement and Party Finder links are clickable."),
            ("", "Message times are off by default and show when you hover to free up space for more text (Options can enable them all the time)"),
        ]),
        ("Changes",
        [
            ("", "Removed old method so Multi-Tell is no longer a feature in lieu of GroupChat"),
            ("", "Reactions only go to people with ModernChat, and you can turn them off all together in settings"),
        ]),
        ("Fixes",
        [
            ("", "Group Chats not sending correctly"),
            ("", "Windows will not pop out while your chat is focused on the main window (all other notifs fire)"),
            ("", "Send Tell replaces leftover text in the chat box."),
            ("", "emote autocomplete tabbing now places it correctly in chat"),
            ("", "Items no longer link in chat when trying to sell (sorry!)"),
        ]),
    ];

    /// <summary>The big update, number 6. Whoever skipped it still gets to read it.</summary>
    private static readonly IReadOnlyList<(string Heading, IReadOnlyList<(string Name, string Text)> Lines)> Sixth =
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
    public static IReadOnlyList<(string Heading, IReadOnlyList<(string Name, string Text)> Lines)> For(int seen) => seen switch
    {
        < 6 => [.. Latest, .. Ninth, .. Eighth, .. Sixth],
        < 8 => [.. Latest, .. Ninth, .. Eighth],
        < 9 => [.. Latest, .. Ninth],
        _ => Latest,
    };

    /// <summary>Above the button to the Discord.</summary>
    public const string Help = "Have a suggestion or need support?";
    public const string Discord = "https://discord.gg/xQrtDr2V7z";
}
