# Ripple

A small Windows desktop widget that changes colors with your Spotify album art.
Ripple uses Windows media controls, so you can keep Spotify minimized and use
your existing sign-in. No Spotify developer account or API keys are needed.

![Afterglow preview with orange controls and a plum background](docs/Afterglow.png)

![Undertow preview with turquoise controls and a deep blue background](docs/Undertow.png)

## Install Ripple

Download [RippleSetup.exe](https://github.com/arist-pantel/Ripple/releases/latest/download/RippleSetup.exe)
from the latest release. Run it and choose whether Ripple should launch at sign-in
(enabled by default). Setup adds Ripple to the Start menu for your Windows account.
The installer is unsigned. To uninstall, find Ripple in **Settings > Apps**.


Use 64-bit Windows 10 version 1809 or later, or Windows 11, with .NET Framework 4.8.
Start a song in the Spotify desktop app, then open `Ripple.exe`. Ripple looks
for a Spotify media session once a second and prefers one that is playing.

If you have the source code, follow the build instructions below. You can also
download **Ripple-Windows** from a successful GitHub Actions run and extract it.

| Action | How |
| --- | --- |
| Move the widget | Drag the cover or song title |
| Pause or resume | Click the center button or press Space with Ripple focused |
| Change tracks | Click the previous or next button |
| Seek | Click the progress bar |
| Resize or keep on top | Right-click the widget or click the three dots |
| Try a theme without Spotify | Choose either preview in the menu |
| Leave preview mode | Choose **Connect to Spotify** |
| Start automatically | Right-click the widget and toggle **Launch at sign-in** |
| Hide or restore | Click the tray icon, or launch Ripple again to restore it |
| Quit | Press Escape with Ripple focused or choose **Exit Ripple** |

If the widget keeps waiting, start playback on this PC and choose **Connect to
Spotify**. The browser player may appear under the browser's name and is not
targeted. Artwork, duration and seek support depend on what Spotify exposes to
Windows. The waves animate during playback without recording audio.

## Build from source

Install the Windows 10 or 11 SDK (10.0.17763.0 or newer) with Windows metadata.
The script uses the C# compiler included with .NET Framework and selects the
newest installed SDK. It requires no NuGet packages.

From the repository root in PowerShell, run

```powershell
.\build.ps1
.\bin\Ripple.exe
```

The executable is self-contained apart from Windows and .NET Framework.
The build script and SDK are only needed for development.

Ripple remembers the monitor and relative position after a drag. If that monitor is disconnected, Ripple uses the primary display until it returns. Dragging the widget to a new location updates the preference. Monitor identification can change when switching docks or ports.

Ripple saves size, position and the always-on-top preference in `%LOCALAPPDATA%\Ripple\layout.txt`. The tray icon and Windows integration live in `src/Desktop.cs`.

## Build the installer

Install Inno Setup 6 and run `.\build.ps1 -Test -Installer`. Use `-Iscc` to specify
a custom compiler path. The installer script is `installer/Ripple.iss` and the
release asset is `bin/RippleSetup.exe`.

## Check a change

Run `.\build.ps1 -Test` to compile the app and compare the two offline preview
renders against the images in `docs/`. The test allows small font rendering
differences. It does not open Spotify or send playback commands.

For a live check, play two tracks with different covers and confirm the colors
change. Pause and resume, seek within a track, then try changing tracks.
Switch to a preview and back to verify that live updates resume.

## Source guide

| File | Responsibility |
| --- | --- |
| `src/Placement.cs` | Monitor selection, layout storage and display changes |
| `src/Widget.cs` | Entry point, window, timers, menu and input |
| `src/Playback.cs` | Windows media sessions, artwork loading and playback commands |
| `src/Palette.cs` | Color sampling, clustering, contrast and transitions |
| `src/Rendering.cs` | WPF drawing, animated waves and controls |
| `src/Preview.cs` | Locally drawn sample covers and demo tracks |
| `tests/PreviewTest.cs` | Offline visual regression checks |

Ripple samples a 40 by 40 pixel copy of each cover and groups similar colors
into five clusters. The largest cluster sets the surface color. Brightness
and saturation help select contrasting text and an accent for the controls.
The widget blends toward the new palette while the track plays.

Ripple processes artwork in memory. It does not save listening history or
contact a Spotify web API. This is an independent project unaffiliated with Spotify.
