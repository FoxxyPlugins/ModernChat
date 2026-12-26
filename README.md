# ModernChat

A Dalamud plugin for FINAL FANTASY XIV: a small, modern chat window that takes the place of the game's own and works like a messenger.

- **Tabs on the left.** General has everything, Party has your party, and you can make your own from any mix of channels. Everyone you talk to gets a place of their own below.
- **Emoji.** All the standard ones: pick them, type `:heart:`, or type `:)`. The game's chat can't carry emoji, so people without ModernChat see the `:name:`.
- **Reactions** in direct messages, party, alliance, Free Company, PvP team and linkshells. They are sent as a short chat message, `Reacted :heart: to "see you at 8"`, which ModernChat shows as an emoji under the message.
- **Markdown.** `**bold**`, `*italic*`, `__underline__`, `~~strikethrough~~` and `` `code` ``. People without ModernChat see the marks as typed.
- **Line breaks.** Shift+Enter starts a new line. The game's chat has one line per message, so a break is sent as ` // ` and a blank line as ` /// `, and ModernChat turns them back.
- **Long messages** are cut at spaces, numbered `(1/2)`, `(2/2)` and sent 1.5 seconds apart.
- **Name colors.** A steady random color for each name, the channel's color, or your own pick for a person.
- **Alerts** for every direct message, certain people, words, or whole tabs, with a sound, pop-up or taskbar flash. Quiet in combat.
- **RP mode:** a larger window for one person, with what they say, their emotes, your direct messages and party chat in one list. Add more people for a group chat.
- **Also:** nicknames and notes, direct messages saved in a text file per person that you can search, the last 500 messages of every channel back after a restart, pop-out windows, streamer mode, dark and light themes.

`/mchat` opens it. `/mchat First Last@World` starts a conversation. `/mchat settings` opens the settings.

## Install

1. In the game, type `/xlsettings` and open the **Experimental** tab.
2. Under **Custom Plugin Repositories**, paste this link, press **+** and save:
   ```
   https://raw.githubusercontent.com/FoxxyPlugins/ModernChat/main/repo.json
   ```
3. Type `/xlplugins`, search for **ModernChat** and install it.

**Testing versions:** to get new features early, turn on plugin testing builds in `/xlsettings` > Experimental, then right-click ModernChat in `/xlplugins` and choose **Receive plugin testing versions**. They come from the `dev` branch.

## In place of the game's chat

While ModernChat is open, the game's chat window is hidden and its command and reply keys (`/` and reply, or whatever you set in the game's keybinds) work in ModernChat. `/` moves to the chat line without typing a slash, so press it twice to start a command. Enter does not open the chat box, it only sends. "Send Tell" in the game's menus opens the conversation. After sending, or on Enter in an empty box, the keyboard goes back to your character. A bare `/p` or `/fc` changes where the tab sends to.

Close ModernChat, turn the option off or unload the plugin, and the game's chat is back.

## Privacy

There is no server. Direct messages and channels are saved as text files only on your PC, in the plugin's config folder, and you can turn each off.

## Building

Set `DALAMUD_HOME` to a folder with Dalamud's files (XIVLauncher's `addon/Hooks/dev`, or `latest.zip` from goatcorp/dalamud-distrib), then:

```
dotnet test --project ModernChat.Core.Tests/ModernChat.Core.Tests.csproj
dotnet build ModernChat/ModernChat.csproj -c Release
```

- `ModernChat.Core`: chat logic, no game references.
- `ModernChat/Ui`: the screens, which reach the game only through `IChatHost`.
- `tools/preview`: draws the real screens to PNG without the game (Linux). It needs `cimgui.so`, built from goatcorp/gc-cimgui at the commit Dalamud uses, and Font Awesome's `fa-solid-900.ttf`.

## Credits

Emoji pictures are [Twemoji](https://github.com/jdecked/twemoji), licensed [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/), from [emoji-data](https://github.com/iamcal/emoji-data) (MIT). Words for the spelling checker are from [SCOWL](http://wordlist.aspell.net/), © Kevin Atkinson and others; see `ModernChat/Data/words-license.txt`. `tools/words.py` makes the list. Inspired by XIV Instant Messenger; none of its code is used.
