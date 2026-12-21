<p align="center">
  <img src="docs/banner.png" alt="Spotify Mini" width="100%">
</p>

<p align="center">
  <a href="../../releases/latest"><img src="https://img.shields.io/badge/download-latest-1ED760?style=for-the-badge&logo=windows&logoColor=white" alt="Download latest"></a>
  <img src="https://img.shields.io/badge/windows-10%20%7C%2011-1A1A1A?style=for-the-badge" alt="Windows 10 | 11">
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-1A1A1A?style=for-the-badge" alt="MIT license"></a>
</p>

<p align="center">
  <b>Always-on-top Mini Player for Spotify on Windows.</b><br>
  One small exe. No installer, no login, nothing else to install.
</p>

<p align="center">
  <img src="docs/themes.png" alt="Default, Dark and Light themes" width="760">
</p>

## Features

- **Everything you need, nothing you don't.** Cover art, title and artist, play/pause, skip, shuffle, repeat and a draggable progress bar. Long names scroll.
- **Themes and custom colors.** Default, Dark and Light, or change any of the app's 20 colors with the built-in color picker.
- **Global keybinds.** Optional shortcuts for play/pause, next, previous, shuffle, repeat and show/hide. Any key or combo works, and you only set the ones you want.
- **Opens with Spotify.** It can start with Windows and pop up whenever Spotify does, even after you move the exe.
- **Featured artists.** Fills in the artists Spotify leaves out, with a quick Deezer lookup you can turn off.
- **Stays out of the way.** Hides during screenshots and under fullscreen games, and stays below the taskbar and tray flyouts.
- **Remembers where it goes.** One saved spot for the desktop and another for fullscreen apps.
- **Light on resources.** Uses almost no CPU and little memory.

## Download

Grab `spotify-mini.exe` from the [latest release](../../releases/latest), put it anywhere (for example `%LOCALAPPDATA%\Programs\Spotify Mini`) and run it. You can move it later, and **Open with Spotify** follows it.

It updates itself. On launch it checks for a newer release and swaps in the new exe in the background. Click the notification to restart now, or the update loads the next time it opens.

> [!NOTE]
> The exe isn't code-signed, so Windows may show **"Windows protected your PC"** the first time. Click **More info**, then **Run anyway**.

**Requirements:** Windows 10 (1809 or later) or 11, and the Spotify desktop app. .NET Framework 4.8 already comes with Windows.

## How to use

1. Open Spotify and play something.
2. Run `spotify-mini.exe`. The player appears and follows whatever Spotify is playing.
3. Drag the player wherever you want it.
4. Hover the top-right corner for the **settings** and **minimize** buttons.
5. Click the tray icon or run the exe again to bring it back.
6. Press **Space** while the player is focused to play or pause.

### Settings

<img src="docs/settings.png" alt="Settings" width="300" align="right">

Hover the top-right corner of the player and click the gear.

- **Theme:** Default, Dark, Light or Custom.
- **Always on top**, **Hide when Spotify is in front** and **Open with Spotify**. Open with Spotify keeps working if you move the exe.
- **Scroll long titles and artists**, and **Look up all artists online**.
- **Position:** one spot for normal use and another for when a fullscreen app is open.
- **Uninstall** removes the startup entry, the saved settings and the exe.

<br clear="right">

### Custom colors

<p align="center">
  <img src="docs/colors.png" alt="Colors page and color picker" width="580">
</p>

Pick **Custom** in the theme picker to open the Colors page. Click any swatch to change it with the color picker, or type a hex code. Changes show up live, and **Reset to default colors** puts everything back.

### Keybinds

<img src="docs/keybinds.png" alt="Keybinds" width="300" align="right">

Turn on **Enable keybinds**, click an action and press any key or combo. Keybinds work in any app, even while the player is hidden.

- Every action is optional. Leave any of them blank.
- Any key works, with or without Ctrl, Alt or Shift. A key with no modifier is taken over everywhere while it's bound.
- Binding a key another action already uses moves it to the new action. You're told if another app already owns it.
- Press **Esc** to cancel, or the **×** in the box to clear one.

<br clear="right">

### Tray menu

<img src="docs/tray.png" alt="Tray menu" width="240" align="right">

Right-click the tray icon to see the current track, show or hide the player, open settings or quit. The menu widens to fit long song titles.

<br clear="right">

## When it hides

The player gets out of your way on its own and comes back when you're done.

| Situation | What happens |
| --- | --- |
| Taking a screenshot with the Snipping Tool | Hides, so it never ends up in your snip. Open settings stay open and come back afterwards |
| Playing a fullscreen game | Hides while the game has your mouse, comes back when you alt-tab |
| Spotify itself is in front | Hides, if **Hide when Spotify is in front** is on |
| Taskbar or tray flyouts open | Stays underneath them |
| Minimized or closed | Click the tray icon and it returns to its saved spot |

## Where things go

| What | Where |
| --- | --- |
| The app | Wherever you put `spotify-mini.exe` |
| Your settings, colors and keybinds | `HKCU\Software\Spotify Mini` in the registry |

Nothing is written next to the exe, except a `spotify-mini.exe.old` left during an update and removed on the next launch.

## Privacy

> [!NOTE]
> On launch the app asks `api.github.com` for the latest release, and downloads it from GitHub if it's newer. It sends nothing about you or your music.
>
> The optional featured-artist lookup sends the current track's title and main artist to `api.deezer.com`. Turn off **Look up all artists online** in settings to stop it.

## FAQ

<details>
<summary><b>Does it work with Spotify Free?</b></summary>
<br>
Yes. It uses the Windows media controls, so it works with any Spotify account. Skipping is still limited by your plan.
</details>

<details>
<summary><b>Does it work with the Spotify web player?</b></summary>
<br>
No. It needs the Spotify desktop app, and it stays hidden while the desktop app isn't running.
</details>

<details>
<summary><b>Why is there no like button?</b></summary>
<br>
Liking a song needs you signed in to your Spotify account. Spotify Mini never asks for a login, so it leaves that out.
</details>

<details>
<summary><b>Will it get in the way of my games?</b></summary>
<br>
No. It hides while a fullscreen game has your mouse and never takes focus from it. It comes back when you alt-tab out.
</details>

<details>
<summary><b>How do I uninstall it?</b></summary>
<br>
Open settings and click <b>Uninstall Spotify Mini</b>. It removes the startup entry, the saved settings and the exe.
</details>

## Build from source

No SDK needed. The C# compiler that comes with Windows builds it.

```powershell
source\build.cmd
```

It writes `spotify-mini.exe` to the repo root. The `.gitignore` keeps it out of commits.

<details>
<summary><b>What's in the repo</b></summary>
<br>

| File | What it holds |
| --- | --- |
| `source/Mini.cs` | The player window, media session, playback controls and keybinds |
| `source/Settings.cs` | The settings window with its Colors and Keybinds pages |
| `source/ColorPicker.cs` | The color picker popup |
| `source/TrayMenu.cs` | The tray icon menu |
| `source/Theme.cs` | The theme presets and custom palette |
| `source/Scroller.cs` | Scrolling text for long titles |
| `source/Native.cs` | Windows API imports |
| `source/Updater.cs` | Checks GitHub for a newer release and swaps in the new exe |
| `source/AssemblyInfo.cs` | The exe's name, description and version |
| `source/build.cmd` | Builds the exe |
| `docs/` | The banner and screenshots in this README |

</details>

## License

[MIT](LICENSE)

<sub>Spotify Mini isn't affiliated with or endorsed by Spotify AB or Deezer. Spotify is a trademark of Spotify AB.</sub>
