# Game Launcher

A lightweight Windows launcher that puts your installed games in one neon grid. Built with OLED screens in mind: pure black, nothing bright sitting still, and close to no CPU use when idle or in the tray.

![The game grid](docs/grid.png)

## Features

- **Your games in one place.** Finds installed games from Steam, Epic Games, GOG, the Xbox app, Ubisoft Connect, Battle.net, the EA app and itch.io, or from any folder. You choose what to add, and it skips duplicates.
- **Emulators.** Add a ROM, or a whole folder of them, and each game gets its own tile that opens straight in the emulator you choose.
- **Covers.** Uses Steam's own covers, looks up missing ones, and can search [SteamGridDB](https://www.steamgriddb.com) with your own free key. You can also use any picture.
- **Play time, favorites and search.** Sort by name or time played, or let it pick a random game.
- **Categories, if you want them.** Turn on tabs for shooters, simulation, emulation and more, or make your own. Games can be sorted automatically or by hand.
- **Launch options and mod profiles.** Give a game extra arguments, run it as administrator, or open another program first. Add profiles for tools like Mod Organizer 2, so one tile can start the game either way. Nothing changes until you set it.
- **Save backups.** Right-click a game to copy its saves into a dated .zip in a folder you choose. Earlier backups are never replaced.
- **Status and notes.** Mark games as playing, finished, backlog or dropped, filter by that, and keep a note for each game.
- **Tidying up.** See how much disk space each game takes, and find games again when their files have moved.
- **Themes.** Twelve to choose from, from Sunset and Nova to Inferno, Frost and Glitch, each with its own animations. Keep up to four favorites at hand, or make your own from three colors. Rumor has it there is one more.
- **OLED mode.** On by default. Turn it off to give each theme a background of its own.
- **Theater.** A full-screen mode for the couch. The launcher can open in it every time, or maximized.
- **Performance or quality.** Keep animations light on the battery, give them more frames, or turn them off and keep the colors.
- **Controllers.** Xbox controllers, DualShock 4 and DualSense, over USB or Bluetooth.
- **Stays out of the way.** Hides in the tray while you play, and lists your last five games there.

![Six of the themes](docs/themes.png)

![Theater](docs/theater.png)

## Install

1. Install the [.NET 11 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/11.0) (x64).
2. Download `GameLauncher.exe` from this repository's Releases page and run it.
3. Select **Add a game** and pick a store or folder.

The program isn't signed, so Windows may show a SmartScreen warning the first time.

## Controls

| | Keyboard and mouse | Xbox | PlayStation |
|---|---|---|---|
| Play | Double-click or Enter | A | Cross |
| Back | Esc | B | Circle |
| Random game | Sidebar | X | Square |
| Favorite | Right-click menu | Y | Triangle |
| Game options | Right-click | Menu | Options |
| Switch tabs | Sidebar | LB / RB | L1 / R1 |
| Theater | F11 | View | Touchpad or Share/Create |
| Search | Just type, or Ctrl+F | | |

## Your data

Everything is saved on your PC in `%LOCALAPPDATA%\GameLauncher`. There is no account and no tracking.

- It reads the files that the stores keep on your PC to find games. For Steam play time, that includes the settings file of the Steam account used last. It never signs in to anything.
- When a game has no cover, its name is sent to Steam's public store search to find one.
- If you turn on categories with automatic sorting, your games are looked up in Steam's public store the same way, to see what kind they are.
- SteamGridDB is contacted only when you search it. Your key is encrypted with Windows' own protection and sent only there.
- Save backups go only to the folder you pick. The launcher reads your saves and never changes them.
- **Settings → Reset launcher** deletes all of it, except your save backups.

## Build it yourself

You need Windows and the [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0).

```
dotnet publish -c Release
```

This puts a single `GameLauncher.exe` next to the project file. For development, use `dotnet run`.

| Folder | What is in it |
|---|---|
| `Library` | Finding games, covers and play time, and saving the library |
| `Platform` | Windows features: tray icon, starting games, encryption |
| `Input` | Reading controllers |
| `UI` | Windows, tiles, themes and their animations |
| `Snake` | You'll find out |

## Known limits

- Older Microsoft Store games outside an `XboxGames` folder aren't found.
- World of Warcraft Classic and test versions of Battle.net games can't be started directly. The launcher opens their page in Battle.net, where you press Play.
- Epic, Xbox, Ubisoft and Battle.net start their games themselves, so launch options for those can only open another program first or use a mod profile.
- EA games open the EA app themselves when they need it. Games on itch.io that are made for a browser open in the itch app.
- RetroArch needs a core for the type of game installed. The launcher picks a common one for each console, and can't do so for disc images such as .iso and .chd.
- Folder scans leave out .iso, .bin, .zip and similar files, since they could be anything. Add those one at a time.
- There is no button to restore a save backup. Open the .zip and copy the files back yourself.
- With Steam running, its desktop controller layout may move the mouse at the same time. You can turn that off in Steam's controller settings.

Not affiliated with Valve, Epic Games, GOG, Microsoft, Sony, Ubisoft, Blizzard, Electronic Arts, itch.io or SteamGridDB. Their names belong to them.
