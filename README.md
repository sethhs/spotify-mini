# Spotify Mini

<p align="center"><img src="docs/player.png" alt="Spotify Mini player" width="336"></p>

A tiny, always-on-top mini player for Spotify on Windows. A single small exe with no installer and no dependencies beyond Windows itself.

> Not affiliated with, endorsed by, or connected to Spotify AB.

## Features

- Cover art, title and artist (long names scroll), play/pause, skip, shuffle, repeat and a draggable progress bar
- Space toggles play/pause when the player is focused
- Featured artists filled in from Deezer when Spotify only reports the main artist (can be turned off)
- Default, Dark and Light themes, plus Custom: pick any of the 20 colors the app uses with the built-in color picker
- Optional global keybinds for play/pause, next, previous, shuffle, repeat and show/hide. Set only the ones you want; duplicates are blocked
- Tray menu showing the current track, with show/hide, settings and quit
- Stays out of the way:
  - Hides while you take a screenshot with the Snipping Tool
  - Stays below the taskbar and tray flyouts
  - Hides completely while a fullscreen game has your mouse, and comes back when you alt-tab
- Optional: hide while Spotify itself is in front
- Optional: open automatically whenever Spotify starts
- Save separate positions for desktop use and for fullscreen apps
- Uses almost no CPU and little memory

![Default, Dark and Light themes](docs/themes.png)

![Settings, colors, color picker, keybinds and tray menu](docs/settings.png)

## Install

1. Download `spotify-mini.exe` from the [latest release](../../releases/latest).
2. Put it anywhere, for example `%LOCALAPPDATA%\Programs\Spotify Mini`, and run it.
3. If Windows shows "Windows protected your PC", click **More info**, then **Run anyway**. The exe isn't code-signed, so Windows shows this for new downloads.

The first run registers the app to start at sign-in. At sign-in it only stays open if **Open with Spotify** is turned on in settings. Otherwise it exits straight away.

To uninstall, open settings (hover the top-right corner of the player and click the gear), then click **Uninstall Spotify Mini**. This removes the startup entry, the saved settings and the exe.

## Usage

- **Move:** drag the player anywhere.
- **Settings and minimize:** hover the top-right corner.
- **Bring it back:** click the tray icon or run the exe again.

## Requirements

- Windows 10 (1809 or later) or Windows 11
- .NET Framework 4.8, which ships with Windows
- The Spotify desktop app

## Privacy

The only network request the app makes is the optional featured-artist lookup. It sends the current track's title and main artist to `api.deezer.com`. Turn off **Look up all artists online** in settings to stop it. Settings are stored in the registry under `HKCU\Software\Spotify Mini`.

## Build from source

No SDK needed. The C# compiler that ships with Windows builds it.

```bat
src\build.cmd
```

This builds `spotify-mini.exe` in the repo root.

| File | What it holds |
| --- | --- |
| `Mini.cs` | The player window, media session, playback controls and keybinds |
| `Settings.cs` | Settings window with its Colors and Keybinds pages |
| `ColorPicker.cs` | The color picker popup |
| `TrayMenu.cs` | The tray icon menu |
| `Theme.cs` | Theme presets and custom palette |
| `Scroller.cs` | Scrolling text for long titles |
| `Native.cs` | Windows API imports |

## License

MIT. See [LICENSE](LICENSE).
