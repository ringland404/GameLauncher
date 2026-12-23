# Game Launcher

A lightweight Windows launcher that puts your installed games in one neon grid. Built for OLED screens: pure black, nothing bright sitting still, and close to no CPU use when idle or in the tray.

![The game grid](docs/grid.png)

## Features

- **Your games in one place.** Finds installed games from Steam, Epic Games, GOG, the Xbox app and Ubisoft Connect, or from any folder. You choose what to add, and it skips duplicates.
- **Covers.** Uses Steam's own covers, looks up missing ones, and can search [SteamGridDB](https://www.steamgriddb.com) with your own free key. You can also use any picture.
- **Play time, favorites and search.** Sort by name or time played, or let it pick a random game.
- **Themes.** Sunset, Nova and Toxic, each with its own animations. Rumor has it there is one more.
- **Theater.** A full-screen mode for the couch.
- **Controllers.** Xbox controllers, DualShock 4 and DualSense, over USB or Bluetooth.
- **Stays out of the way.** Hides in the tray while you play, and lists your last five games there.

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
- SteamGridDB is contacted only when you search it. Your key is encrypted with Windows' own protection and sent only there.
- **Settings → Reset launcher** deletes all of it.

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
- With Steam running, its desktop controller layout may move the mouse at the same time. You can turn that off in Steam's controller settings.

Not affiliated with Valve, Epic Games, GOG, Microsoft, Sony, Ubisoft or SteamGridDB. Their names belong to them.
