<h1><img src="images/icon.png" width="48" height="48" align="center" alt=""> ModernChat</h1>

## Install

1. In the game, type `/xlsettings` and open the **Experimental** tab.
2. Under **Custom Plugin Repositories**, paste this link, press **+** and save:
   ```
   https://raw.githubusercontent.com/FoxxyPlugins/ModernChat/main/repo.json
   ```
3. Type `/xlplugins`, search for **ModernChat** and install it.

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
