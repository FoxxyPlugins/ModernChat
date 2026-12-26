# ModernChat

A Dalamud plugin for FINAL FANTASY XIV: a small, modern chat window that takes the place of the game's own and works like a messenger.

- **Tabs on the left.** General has everything, Party has your party, and you can make your own from any mix of channels. Everyone you talk to gets a place of their own below.
- **Emoji.** All the standard ones: pick them, type `:heart:`, or type `:)`. The game's chat can't carry emoji, so people without ModernChat see the `:name:`.
- **Reactions** in direct messages, party, alliance, Free Company, PvP team and linkshells. They are sent as a short chat message, `Reacted :heart: to "see you at 8"`, which ModernChat shows as an emoji under the message.
- **Markdown.** `**bold**`, `*italic*`, `__underline__`, `~~strikethrough~~` and `` `code` ``. People without ModernChat see the marks as typed.
- **Line breaks.** Shift+Enter starts a new line. The game's chat has one line per message, so a break is sent as ` // ` and a blank line as ` /// `, and ModernChat turns them back.
- **Long messages** are cut at spaces, numbered `(1/2)`, `(2/2)` and sent 1.5 seconds apart.
- **Name colors.** A steady random color for each name, the channel's color, or your own pick for a person.
- **Alerts** for every direct message, certain people, words, or whole tabs, with a sound and a taskbar flash. Quiet in combat.
- **RP mode:** a larger window for one person, with what they say, their emotes, your direct messages and party chat in one list. Add more people for a group chat.
- **Shared group chats.** Invite the people in a group chat who have ModernChat. Whoever joins has the same chat, and everyone's messages and reactions reach all of them, as direct messages with a short code in front that ModernChat hides. People without ModernChat get ordinary direct messages, and their answers go only to the person they answer. Only the one who started the chat can change who is in it.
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

While ModernChat is open, the game's chat window is hidden and its command and reply keys (`/` and reply, or whatever you set in the game's keybinds) work in ModernChat. `/` moves to the chat line and types the slash, so a command goes on from there; something half written there is kept as it is. Enter moves there too, but only while no window, menu or prompt of the game has the keyboard; there the game gets it as usual. "Send Tell" in the game's menus opens the conversation. After sending, or on Enter in an empty box, the keyboard goes back to your character. A bare `/p` or `/fc` changes where the tab sends to.

Close ModernChat, turn the option off or unload the plugin, and the game's chat is back.

## Privacy

Messages, reactions and everything else you write go only through the game's own chat. Direct messages and channels are saved as text files only on your PC, in the plugin's config folder, and you can turn each off.

ModernChat finds other people who have it through a small server (its code is in `server`):

- It keeps whether a character has ModernChat: a scrambled ID in place of the name, a scrambled key so that only your PC can take the entry out, and the day it was last renewed. After 30 days without you it is deleted.
- When you open a direct message or a group chat, it is asked about the people in it. It keeps no record of who asked about whom.
- Someone who already knows a character's name and world can find out whether it has ModernChat, and could make a false entry for it. A false entry only means that they get your formatting marks as plain characters until they write back.
- Turn it off in the settings, under Sending: your characters are taken out and nothing is sent there any more. Without the server everything else works as before.

## Building

Set `DALAMUD_HOME` to a folder with Dalamud's files (XIVLauncher's `addon/Hooks/dev`, or `latest.zip` from goatcorp/dalamud-distrib), then:

```
dotnet test --project ModernChat.Core.Tests/ModernChat.Core.Tests.csproj
dotnet build ModernChat/ModernChat.csproj -c Release
```

- `ModernChat.Core`: chat logic, no game references.
- `ModernChat/Ui`: the screens, which reach the game only through `IChatHost`.
- `server`: the Cloudflare Worker that knows who has ModernChat. `npm install`, then `npm test`.
- `tools/preview`: draws the real screens to PNG without the game (Linux). It needs `cimgui.so`, built from goatcorp/gc-cimgui at the commit Dalamud uses, and Font Awesome's `fa-solid-900.ttf`.

## Credits

Emoji pictures are [Twemoji](https://github.com/jdecked/twemoji), licensed [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/), from [emoji-data](https://github.com/iamcal/emoji-data) (MIT). Words for the spelling checker are from [SCOWL](http://wordlist.aspell.net/), © Kevin Atkinson and others; see `ModernChat/Data/words-license.txt`. `tools/words.py` makes the list. The default font is [Inter](https://github.com/rsms/inter), © The Inter Project Authors, SIL Open Font License 1.1; see `ModernChat/Data/Inter-license.txt`. Inspired by XIV Instant Messenger; none of its code is used.
