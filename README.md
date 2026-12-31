<picture>
  <source media="(prefers-color-scheme: light)" srcset="assets/readme/hero-light.png">
  <img src="assets/readme/hero-dark.png" width="800" alt="Zoom in. Draw on it. Let go. A folding loupe stands on a sheet and enlarges the pencil stroke that runs under it. Win + wheel zooms from 1x to 4x, Win + drag draws on screen, releasing Win clears it all.">
</picture>

# WinZoomDraw

**Hold Win to zoom the screen and draw on it.** A small Windows 11 tray app for pointing things out while you present, teach or share your screen, written in [Blood](https://github.com/anomalyco/blood).

<img src="assets/demo/demo.gif" width="800" alt="Demo on a sheet with a table: Win is held and the pointer becomes a cross; five wheel notches zoom to 2.49x at the pointer; one drag circles the value 2.49x in red and another underlines the last number of its row; releasing Win returns to 1x and the ink is gone.">

Most zoom and annotation tools are a mode: you enter it, use it and have to leave it. Here the Win key is the mode. It lasts exactly as long as you hold the key.

Letting go puts the screen back to 1x and erases the ink. Tapping Win still opens Start, and shortcuts such as Win+E still work.

## Features

- **Zoom at the pointer.** 1.2x per wheel notch, from 1x to 4x; the view follows the pointer to its edge.
- **Ink on top of everything.** Red freehand strokes, 3 desktop pixels wide, that grow with the zoom.
- **Nothing underneath reacts.** While Win is held, the wheel and clicks stay out of your windows.
- **No stuck zoom.** A missed key-up, a session lock, a display change or exiting all return to 1x.
- **Works over elevated windows.** The app runs as administrator, at logon without a UAC prompt.
- **One native exe.** No installer, no .NET, no console window.

## Requirements

- Windows 11 on x86-64, tested at 1920x1080 on one monitor.
- Administrator rights.
- To build: Blood **0.0.25** on `PATH`, Visual Studio Build Tools 2022 with Clang, a Windows SDK and PowerShell 7.

## Install

> [!NOTE]
> There is no prebuilt download yet. Build it from a clone.

```powershell
git clone https://github.com/bvironn/winzoom-draw.git
cd winzoom-draw
.\build.ps1
.\dist\WinZoomDraw.exe
```

The first start asks for administrator rights and turns on **Start with Windows**. To update, run `git pull` and `.\build.ps1`, then start the app again.

## Usage

### Zoom and draw

| Do this | To |
| --- | --- |
| Hold Win | Turn the drawing layer on; the pointer becomes a cross |
| Win + mouse wheel | Zoom in or out at the pointer |
| Win + left drag | Draw |
| Release Win | Go back to 1x and erase everything |

Pressing another key with Win, as in Win+Shift+S, turns the layer off until you release Win, so shortcuts and screenshot tools work as usual. Once you have zoomed or drawn, other keys no longer do that.

### Turn it off

Double-click the tray icon to turn the app off or on. Its right-click menu has **Enabled**, **Start with Windows** and **Exit**. While it is off, all input passes through untouched. `WinZoomDraw.exe --disabled` starts it turned off.

### Start with Windows

This is a scheduled task named `WinZoomDraw`. It runs at logon with administrator rights, without a time limit, also on battery. If you turn it off in the menu, it stays off.

If you move the exe, start it once from its new place to update the task.

## How it works

- **Zoom** is the Windows Magnification API, so the whole desktop is enlarged, not a screenshot of it.
- **Ink** is a transparent window on top of the others. The magnifier enlarges it like the rest of the screen.
- **Input** comes from keyboard and mouse hooks on their own high-priority thread, so drawing does not hold up the pointer. The mouse hook exists only while Win is held or a blocked button is still down.
- **Start stays closed** because the app sends an unassigned key after you zoom or draw, and again when you release Win. Windows then sees Win as part of a combination, not a tap.
- **A timer** checks the Win key every 50 ms while it is held, in case its release was missed.

## Compatibility and caveats

- Only the primary monitor is supported.
- It cannot work on the lock screen or on UAC prompts.
- Magnified pixels are not smoothed.
- Pressing Win closes the app's own tray menu.
- Blood is pre-alpha and its Windows support is experimental. Other versions may not build this code.

## Troubleshooting

| Symptom | Fix |
| --- | --- |
| `mt.exe not found` | Install a Windows 10 or 11 SDK. |
| Nothing happens while holding Win | Check that **Enabled** is ticked in the tray menu. |
| It no longer starts at logon | Start the exe once from where it is now, and check **Start with Windows**. |

## Design

The identity is a **cuentahilos**, the folding loupe that printers stand on a sheet to inspect it. See the [brand sheet](docs/brand.md).

## Development

```powershell
blood test src     # the logic
.\tests\e2e.ps1    # the real exe; run it as administrator
```

The end-to-end test takes about 15 seconds and takes over the screen, mouse and keyboard. It first waits until nobody has used them for 10 seconds; `-IdleSeconds 0` skips that. Afterwards it puts autostart back and restarts the app if it was running.

| Path | What it holds |
| --- | --- |
| `src/input.blood`, `view.blood`, `ink.blood`, `task.blood` | Logic without Windows calls: input decisions, zoom, strokes, the task's XML |
| `src/hooks.blood` | Keyboard and mouse hooks |
| `src/app.blood` | The main window: applies zoom and ink, handles the tray and resets |
| `src/layer.blood`, `tray.blood`, `autostart.blood` | The drawing window, the tray icon, Task Scheduler |
| `src/win.blood` | Windows API declarations |
| `tests/` | The end-to-end test, in PowerShell and C# |

All app code is Blood. It cannot request administrator rights in the exe's manifest yet, so `build.ps1` replaces the manifest with `mt.exe`.

## License

MIT. See [LICENSE](LICENSE). The fonts under `assets/fonts` are under the SIL Open Font License 1.1.
