<h1><img src="images/icon.png" width="48" height="48" align="center" alt=""> ModernChat</h1>

Help, bugs and ideas: [join the FoxxyMods Discord](https://discord.gg/xQrtDr2V7z)

## Install

1. In the game, type `/xlsettings` and open the **Experimental** tab.
2. Under **Custom Plugin Repositories**, paste this link, press **+** and save:
   ```
   https://raw.githubusercontent.com/FoxxyPlugins/ModernChat/main/repo.json
   ```
3. Type `/xlplugins`, search for **ModernChat** and install it.

## Features and Info

ModernChat replaces the in-game chat with a small, modern yet clean window that works just like the messenger in game but with many advanced features, including real-time group chat.

- **Tabs:** General, Party, any Custom combination of channels, and DM Tabs for each person.
- **Group chats:** start one from the + button. Everyone you invite gets a pop-up, and needs ModernChat to join.
- **RP Mode:** a larger window for one person or a group, with their says, emotes and tells together making RP cohesive either publicly or private, filtering out everyone else.
- **Emoji and reactions:** pick them, or type `:heart:` or `:)`.
- **Text formatting:** bold, italics, underline, strikethrough and line breaks.
- **Long messages:** split and sent in order for you.
- **Spell checker:** works offline, with your own dictionary.
- **Slash Commands ( / )** list all plugin commands to quickly find.
- **Name colors, nicknames and notes** for the people you talk to.
- **Alerts:** a sound and a taskbar flash, set per person, word or tab.
- **History:** your messages are saved on your PC, and you can search them.

People without ModernChat just see normal chat messages. If they have ModernChat that is indicated in the DM at the top.

**Commands**

- `/mchat` opens ModernChat.
- `/mchat First Last@World` starts a conversation.
- `/mchat settings` opens the settings.

## Privacy

Messages, reactions and all other in-game channels you write in go through the game's own chat system.

Direct messages and channels are saved as text files only on your PC, in the plugin's config folder, and you can turn each of them off.

**Group chats:** these are relayed through the server, after being encrypted on your side, and then dumped from the server once it's confirmed all recipients got them. A message someone never picks up is deleted after 7 days. The group's name and member list are kept there too, encrypted, until everyone has left or nobody has used it for 90 days. Invites go through the server too, encrypted for the person you invite, and are deleted once they answer or after 14 days. The people in a group chat see who of them is online. The first time, one hidden tell between the two of you checks that you are who you say.

**Tells to people who are offline:** if you both have ModernChat and have written to each other before, the tell waits on the server, encrypted on your side, until they are back. It is deleted there once they have it, when you take it back, or after 14 days. The server doesn't know who it is from or for. The key for it goes from one of you to the other in one hidden tell. You can turn this off in the settings, under Sending.

ModernChat finds other people who have it through a small server:

- It keeps whether a character has ModernChat: a scrambled ID in place of the name under a scrambled key, and a public key to encrypt invites to group chats with.
- When you open a direct message or a group chat, or are in a party, it is asked about the people in it to confirm they have ModernChat or not; it keeps no record of who asked about whom.
- Turn it off in the settings, under Sending: your characters are taken out and nobody is looked up any more, and you can't invite or be invited to group chats. Group chats you are in and tells to people who are offline still go through the server; everything else works as before.

More details are in the plugin's settings, under About.

## Credits

Emoji pictures are [Twemoji](https://github.com/jdecked/twemoji), licensed [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/), from [emoji-data](https://github.com/iamcal/emoji-data) (MIT).

FFXIV emotes are shown from your own game files, © SQUARE ENIX. [BetterTTV](https://betterttv.com) emotes belong to the people who made them.

Words for the spelling checker are from [SCOWL](http://wordlist.aspell.net/), © Kevin Atkinson and others; see `ModernChat/Data/words-license.txt`. `tools/words.py` makes the list.

The default font is [Inter](https://github.com/rsms/inter), © The Inter Project Authors, SIL Open Font License 1.1; see `ModernChat/Data/Inter-license.txt`.

Inspired by XIV Instant Messenger and Chat2; none of its code was used, everything is all original. Group Chat and server side control is proprietary and private for security reasons. The rest of the client is open public access.
