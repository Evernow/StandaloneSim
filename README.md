# BakaStandaloneSim

Basically lets you practice AnoMech without logging in. It launches an offline disconnected game client that has nothing to do with Square Enix, although you must have purchased the game and have the client updated to work with Dalamud. You never connect to any Square Enix server, you are basically running a local server emulator. You run the exe, the game opens straight into an inn with your character, and you can practice whatever you want.

## What you need

- Windows or Linux
- XIVLauncher (XIVLauncher.Core on Linux), and you've launched the game with it at least once since the last patch

## How to use it

Download the latest one for your system and run it:

- **Windows:** [BakaStandaloneSim.exe](https://github.com/Evernow/StandaloneSim/releases/latest/download/BakaStandaloneSim.exe)
- **Linux:** [BakaStandaloneSim-x86_64.AppImage](https://github.com/Evernow/StandaloneSim/releases/latest/download/BakaStandaloneSim-x86_64.AppImage), make it executable (`chmod +x`) first

Shouldn't matter where you put it.

Every time it launches it checks for a newer version and asks if you want to update.

Your normal game can stay open while you use it.

## Your stuff

It only reads your game settings and characters, it never changes them. It makes its own copy and keeps everything in `%LOCALAPPDATA%\BakaStandaloneSim` on Windows, or `~/.local/share/BakaStandaloneSim` on Linux.
