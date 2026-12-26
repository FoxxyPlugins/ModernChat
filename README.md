<h1><img src="images/icon.png" width="48" height="48" align="center" alt=""> ModernChat</h1>

## Install

1. In the game, type `/xlsettings` and open the **Experimental** tab.
2. Under **Custom Plugin Repositories**, paste this link, press **+** and save:
   ```
   https://raw.githubusercontent.com/FoxxyPlugins/ModernChat/main/repo.json
   ```
3. Type `/xlplugins`, search for **ModernChat** and install it.

## Privacy

Messages, reactions and all other in-game channels you write in go through the game's own chat system.

Direct messages and channels are saved as text files only on your PC, in the plugin's config folder, and you can turn each of them off.

**Shared group chats:** these are the only chats that are relayed through the server, after being encrypted on your side, and then dumped from the server once it's confirmed all recipients got them. A message someone never picks up is deleted after 7 days. The group's name and member list are kept there too, encrypted, until everyone has left or nobody has used it for 90 days.

ModernChat finds other people who have it through a small server:

- It keeps whether a character has ModernChat: a scrambled ID in place of the name under a scrambled key.
- When you open a direct message or a group chat, it is asked about the people in it to confirm they have ModernChat or not; it keeps no record of who asked about whom.
- Turn it off in the settings, under Sending: your characters are taken out and nobody is looked up any more. Shared group chats still go through the server; everything else works as before.

More details are in the plugin's settings, under About.

## Credits

Emoji pictures are [Twemoji](https://github.com/jdecked/twemoji), licensed [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/), from [emoji-data](https://github.com/iamcal/emoji-data) (MIT).

Words for the spelling checker are from [SCOWL](http://wordlist.aspell.net/), © Kevin Atkinson and others; see `ModernChat/Data/words-license.txt`. `tools/words.py` makes the list.

The default font is [Inter](https://github.com/rsms/inter), © The Inter Project Authors, SIL Open Font License 1.1; see `ModernChat/Data/Inter-license.txt`.

Inspired by XIV Instant Messenger and Chat2; none of its code was used, everything is all original. Group Chat and server side control is proprietary and private for security reasons. The rest of the client is open public access.
