# Music Pill

A small floating music widget for Windows. Music Pill reads playback information from Windows media sessions and shows the current track in a compact pill on your desktop.

## Features

- Album artwork, track title, artist, and playback status
- Blurred album-artwork backdrop clipped to the pill's rounded shape
- Elapsed and total track time when the media session provides timeline data
- Play/pause, previous, and next controls when supported by the player
- Automatic scrolling for long track titles
- Dragging, edge and corner resizing, and a collapsed state when no media is active
- Appearance and behavior settings, including opacity, artwork, text size, roundness, always-on-top, and position lock
- Optional launch at Windows sign-in

Media controls depend on the player exposing a Windows System Media Transport Controls session. Some apps may provide only part of the track information or controls.

## Build

Music Pill targets .NET Framework 4.8 and uses WPF plus Windows media-session APIs. The project file restores the Windows SDK contracts and .NET Framework reference assemblies through NuGet, so the build does not depend on hard-coded Windows SDK paths.

Install the .NET SDK, then build from the project folder:

```powershell
dotnet build MusicPillWidget.csproj --configuration Release
```

The executable is created at `bin\Release\net48\MusicPillWidget.exe`. You can also run `.\Build.ps1` from PowerShell as a convenience wrapper.

The project uses the SDK-style C# project format. Its source files are included automatically, including `PillTextBlock.cs`.

## Use

- Drag the pill to move it.
- Drag an edge or corner to resize it while media is active.
- Right-click the pill to open **Settings**, toggle position lock or always-on-top, or quit.
- In Settings, adjust the layout and appearance. Changes are applied live.

When no active media session is available, the widget collapses to a small music-note pill. Start or resume media in a supported app to show track details.

## Changelog

- **Blurred backdrop fix** — the blurred album-art background no longer bleeds past the pill's rounded corners. The deprecated `BitmapEffect` was replaced with a GPU `BlurEffect`, and the backdrop is clipped by a host layer matching the pill's inner corner radius.
- **Blurred background toggle** — new "Blurred artwork background" checkbox in Settings → Appearance for switching between the blurred backdrop and the normal solid background.
- **Settings redesign** — options are now grouped into cards (Size, Appearance, Display, Startup) with plain-English descriptions, the window remembers its position and size, and changes still apply live.
- **Pill color & backdrop intensity** — pick from preset pill tints and control the strength of the blurred background.
- **Color UI** — each settings section has its own accent color, sliders show a colored fill and thumb, and value readouts are tinted to match.
- **Emoji icons** — settings options now use real color emoji images (WPF on .NET Framework can't render color fonts, so monochrome glyphs were replaced with bundled Twemoji assets).
- **Settings crash fix** — fixed a `FormatException` that prevented the Settings window from opening.

## Settings and logs

The app stores its settings and error log under:

```text
%LOCALAPPDATA%\MusicPillWidget\
```

Settings are saved in `settings.json`; errors are appended to `error.log`.
