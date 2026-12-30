# Ripple for macOS — test version

This native SwiftUI/AppKit port is a separate preview of Ripple 1.2.0 for
Apple Silicon and Intel Macs running **macOS 14.2 or newer**. It is not a
public Mac release. Windows development and releases remain independent.

## Install the test build

1. Download the `Ripple-macOS-Universal.zip` build from a successful
   macOS test workflow on the `mac-version-test` branch, then unzip it.
2. Move `Ripple.app` to Applications and open it. This test bundle uses
   free ad-hoc signing, not Apple Developer ID notarization. macOS may
   display a warning; verify it came from this project's test build.
   If your Mac blocks it, review the app-specific message in System Settings
   → Privacy & Security. Do not disable Gatekeeper globally.
3. Start Spotify for desktop. If prompted, grant Automation access for
   Ripple to read and control Spotify. No web API token is needed.
4. Open Ripple Studio via the waveform icon in the menu bar or the widget's
   menu. For purely offline testing, select a warm or cool sample preview.
5. Apply an audio-reactive template only if comfortable with the separate
   prompt and macOS's system audio permission prompt. Denying permission
   leaves procedural effects available.

The Mac widget uses a native floating panel; its menu-bar icon restores it.
Studio opens as a regular window and the app returns to accessory mode when
Studio closes. Always-on-top, widget size, position, themes and login item
controls are available in the menu. macOS may require approval of a login
item in System Settings.

## Tester checklist

Use the Spotify **desktop app**, playing locally, not the web player or a
different Spotify Connect device. Record the Mac model/chip, macOS version,
Spotify version and the test commit. No account credentials or screenshots
of unrelated personal information are needed.

- [ ] App opens; widget appears without a persistent Dock icon; menu bar shows Ripple.
- [ ] Move the widget, resize, toggle always-on-top, hide and restore, quit and relaunch.
- [ ] Open and close Studio; check both tabs and switch between apps.
- [ ] Sample warm/cool artwork, track title and controls render correctly.
- [ ] Choose a visualiser, add/reorder/toggle/remove layers, change sliders,
  save a template, Apply, quit and relaunch. Check that edits persist.
- [ ] Preview each transition; select crossfade or ripple and apply.
- [ ] Spotify title, artist, artwork, duration and progress update.
- [ ] Pause, play, skip and seek; verify track changes and album colours.
- [ ] Enable real audio and accept the macOS prompt. Check the Studio status
  becomes **Live system audio** (not just synthetic preview). Try several quiet
  and loud songs: Pulse and Wave Lines should visibly respond to bass hits.
- [ ] Pause or hide the widget and confirm audio status returns to Off; restore
  and resume. Deny/revoke audio permission and verify procedural fallback.
- [ ] Try changing audio output device. Report if audio does not recover.
- [ ] Test low-performance mode and note any animation lag, CPU or RAM concerns.
- [ ] Confirm the input sliders, preset library and menu work on your display.

The Core Audio tap is private and unmuted; when opted in it analyzes outgoing
system audio, including other apps, only while Spotify plays and the widget is
visible. It never writes or uploads audio recordings. Playback controls use
Spotify's local AppleScript dictionary, which can vary between Spotify
versions. If access or a feature is unavailable, the widget displays a notice
and sample/low-power procedural motion remains usable.

Settings are stored in `~/Library/Application Support/Ripple/studio.xml`, with
Windows-compatible XML fields for templates and effects. The Mac app has a
separate settings location and does not change Windows settings.

## Build and verification

On a Mac with Xcode command-line tools:

```bash
bash macos/test.sh
bash macos/build.sh
bash macos/smoke.sh
```

The build produces a universal `macos/dist/Ripple.app` and ZIP using free
ad-hoc signing. Apple's Developer ID / notarization is not included.
Automated tests cover settings round trips, Windows XML schema, effect limits,
flash cap and synthetic FFT/beat response. The launch smoke test uses only
sample artwork and animation. Real Spotify controls, permissions and live
system-output capture need the volunteer tester's actual Mac.

Tester credit will be added after the volunteer has completed testing and
provided their preferred credit name.
