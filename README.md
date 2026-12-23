# BakaStandaloneSim

Basically lets you practice FFXIV ultimate mechanics without logging in. You run the exe, the game opens straight into an inn, and you can practice whatever you want with bots or with friends. Has most NAUR and LPDU for most mechanics, and some JP strats.

It's based on [AnoMech](https://github.com/anomek/AnoMech), a plugin that does this inside your normal game. This one launches an offline disconnected game client that has nothing to do with Square Enix. You never connect to any Square Enix server, you are basically running a local server emulator. You must have purchased the game though, and have the client updated to work with Dalamud.

## How to use it

Download the latest one for your system and run it:

- **Windows:** [BakaStandaloneSim.exe](https://github.com/Evernow/StandaloneSim/releases/latest/download/BakaStandaloneSim.exe)
- **Linux:** [BakaStandaloneSim-x86_64.AppImage](https://github.com/Evernow/StandaloneSim/releases/latest/download/BakaStandaloneSim-x86_64.AppImage), make it executable (`chmod +x`) first

Shouldn't matter where you put it. Every time it launches it checks for a newer version and asks if you want to update. Your normal game can stay open while you use it, doesn't have to, doesn't matter, this is an independent game client being launched.

## What it has

- Dancing Mad, FRU, TOP, DSR, TEA and UWU, plus the UCoB exaflares and the final boss of Another Sil'dihn Subterrane. It's split by mechanic, so you can do just Black Hole over and over without playing through everything before it.
- Most strats for most of those fights in NA and EU, and some of the JP ones. You pick your region and strat, and the bots follow it. Every mechanic and strat is listed [here](MECHANICS.md).
- Multiplayer for up to 8 people. One person hosts and gets a code, everyone else types it in, and bots take any spot that's left. Everyone has to be on the same version. You can see each other's emotes and markers, and there's a chat. There's a server in the US and one in Germany, or [you can run your own](https://github.com/Evernow/StandaloneSim/blob/main/AnoMech.Relay.Host/README.md).
- Your gearsets, hotbars, keybinds and HUD, same as your normal game. Controllers work too.
- Your plugins from your normal game, if you turn them on in the settings. Splatoon, BossMod, BossMod Reborn and Chibi Chaos are tested. You can turn on most of your other ones too, but nobody has checked those, so they might not work or might crash the game.
- Your job's combos, gauges and procs. This should work for every job except BLU and BST, but it's still pretty new. Some tankbusters will also kill you if you don't use mits.
- Mechanics are random like in the real fight, but for most of them you can pick what you get, for example a specific debuff or number.
- Auto-restart if you want to keep doing the same mechanic, and a god mode if you want to keep going after a mistake. Those two don't work in multiplayer.

## What's missing

- Some mechanics aren't in yet, if you want one feel free to ask. I like to focus on content that is long lived (for example, ultis, criterion, field op raids).
- JP strats are still missing for most of TOP, TEA and DSR. A few mechanics only have the NA strat, like Predation in UWU and all of Another Sil'dihn Subterrane.
- The EU and JP strats are mostly new and not all of them have been tested in game. If a bot goes somewhere it shouldn't, open an issue.

## What you need

- Windows or Linux
- XIVLauncher (XIVLauncher.Core on Linux), and you've launched the game with it at least once since the last patch


## Your stuff

It only reads your game settings, characters and plugins, it never changes them. It makes its own copy and keeps everything in `%LOCALAPPDATA%\BakaStandaloneSim` on Windows, or `~/.local/share/BakaStandaloneSim` on Linux.

The game doesn't keep your character's look or name on your PC. If you want it to look like you, save your appearance data in the character creator, and you can type in the name yourself.
