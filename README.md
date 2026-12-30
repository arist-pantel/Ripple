# Ripple

**Your music, your desktop, your style.** Ripple is a lightweight Windows
desktop music widget that takes its colours from Spotify's album artwork.
It stays available without cluttering the taskbar or Alt+Tab, and Ripple
Studio lets you make its animations your own.

![Original widget, warm album artwork](docs/Afterglow.png)
![Original widget, cool album artwork](docs/Undertow.png)

[Download Ripple for Windows](https://github.com/arist-pantel/Ripple/releases/latest/download/RippleSetup.exe) ·
[Release history](https://github.com/arist-pantel/Ripple/releases)

> **macOS test branch:** a native SwiftUI/AppKit macOS port is under evaluation.
> See the [Mac tester instructions](macos/README.md). The current public release
> remains Windows-only.

## What's new in v1.2.0

- **Ripple Studio**: a polished editor for playback animations and song transitions.
- Select a preset, add, remove, reorder and toggle effects, then save your own template.
- Choose procedural motion or optional live audio-reactive effects.
- Stronger bass response: wave lines and the original ribbon swell on hits, and Beat Pulse draws a visible ring.
- Improved system-tray integration: the floating widget stays out of Alt+Tab, while the Studio editor remains switchable.
- Low-performance mode for lighter drawing, with no external runtime dependencies.

![Ripple Studio visualiser editor](docs/StudioVisualiser.png)

![Ripple Studio track transition editor](docs/StudioTransitions.png)

## Install

1. Download **RippleSetup.exe** from the [latest release](https://github.com/arist-pantel/Ripple/releases/latest).
2. Exit any running Ripple instance from its system-tray menu before installing or upgrading.
3. Run Setup, choose whether to launch Ripple at sign-in, and open Ripple from the Start menu.
4. Start a song in the Spotify desktop application. Ripple detects the Windows media session automatically.

**Requirements:** 64-bit Windows 10 version 1809 or later, or Windows 11;
.NET Framework 4.8; Spotify desktop for live playback controls. The installer
is unsigned and installs for the current Windows user. No Spotify developer
account or API key is required. Uninstall through **Settings > Apps**.

## Using Ripple

| Action | How |
| --- | --- |
| Move the widget | Drag its cover or song title |
| Play or pause | Click the center button or press Space with Ripple focused |
| Change tracks | Click the previous or next button |
| Seek | Click the progress bar |
| Resize or keep on top | Right-click the widget or click the three dots |
| Customize animations | Open **Ripple Studio** from the widget or tray menu |
| Preview without Spotify | Choose either preview in the menu |
| Return to Spotify | Choose **Connect to Spotify** |
| Launch at sign-in | Toggle **Launch at sign-in** in the menu |
| Hide or restore | Click the tray icon or launch Ripple again |
| Quit | Choose **Exit Ripple**, or press Escape with Ripple focused |

Ripple remembers the monitor and relative position after a drag. If that
monitor is disconnected, Ripple temporarily uses the primary display.
If playback is still waiting, open the desktop Spotify application, start a
track and choose **Connect to Spotify**. Browser players are not targeted.
Artwork, duration and seek support depend on the Windows media session.

## Ripple Studio

- **Visualiser:** Original, Wave, Spectrum, Pulse, Minimal and Particles.
  Stack up to 12 effects and tune their strength, opacity, count, thickness
  and speed where applicable.
- **Track transitions:** Original, Crossfade, Slide, Ripple and Dissolve.
  Combine effects and adjust duration and easing.
- **Save template** creates a named preset. **Apply to Ripple** persists your
  draft and updates the widget. Reset a tab to the original style without
  deleting saved templates.
- Preview without Spotify using locally drawn sample covers and synthetic
  animation values. The preview does not start audio capture.

### Audio and privacy

Live audio reactivity is optional and disabled by default. Applying a template
that enables capture requires a separate confirmation; declining keeps the
procedural animation. While enabled, visible and playing, Ripple uses Windows
WASAPI loopback to derive 12 frequency bands, bass, RMS level and a bass-onset
envelope in memory. It reads the default speaker output, which can include
other apps, not the microphone or exclusively Spotify. Ripple does not save
recordings or listening history, upload audio, or call a Spotify web API.

Capture stops when hidden, paused, switched to preview or disabled.
Unavailable output falls back to procedural motion. Low-performance mode
reduces redraw frequency and bounds per-effect drawing. Soft Flash is a
limited, localized accent effect, not a bright rapid strobe.

Layout and Studio preferences live separately in
`%LOCALAPPDATA%\Ripple\layout.txt` and `%LOCALAPPDATA%\Ripple\studio.xml`.
Your animation settings and templates are preserved during upgrades.

Ripple is an independent project unaffiliated with Spotify.

## Build from source

Install the Windows 10/11 SDK (10.0.17763.0 or newer) with Windows metadata and
.NET Framework 4.8. The build uses the included C# compiler, WPF and WinRT;
there are no NuGet dependencies.

From the repository root in PowerShell:

```powershell
.\build.ps1
.\bin\Ripple.exe
```

To compile and run automated tests:

```powershell
.\build.ps1 -Test
```

To build the installer, install Inno Setup 6 and run:

```powershell
.\build.ps1 -Test -Installer
```

Use `-Iscc` to specify a custom compiler path. The installer is at
`bin\RippleSetup.exe`. The [Windows CI](https://github.com/arist-pantel/Ripple/actions)
builds the executable and runs the regression tests.

## Architecture

| Component | Responsibility |
| --- | --- |
| `Widget.cs`, `Desktop.cs`, `Placement.cs` | Window, tray, positioning, startup and playback input |
| `Playback.cs` | Windows media sessions, artwork loading and playback commands |
| `Palette.cs` | 40×40 artwork sampling, colour clustering and contrast |
| `Rendering.cs`, `Preview.cs` | WPF widget rendering, effects and sample covers |
| `StudioWindow.cs`, `StudioTheme.cs`, `StudioPreview.cs` | Editor, custom controls and shared-renderer preview |
| `StudioSettings.cs`, `WidgetStudio.cs` | Templates, atomic settings storage and transitions |
| `AudioAnalysis.cs`, `Loopback.cs` | Frequency and bass-onset analysis, Windows output capture |
| `tests/PreviewTest.cs`, `tests/StudioTest.cs` | Visual, native shell, template and synthetic audio regression tests |

Automated tests cover settings round-trips, bounded effect parameters,
synthetic audio response, original preview images, preset rendering, editor
layout and the native window styles. Real-device Spotify playback, audio
permissions and subjective animation quality should also be checked manually.
