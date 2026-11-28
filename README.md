<p align="center"><img src="docs/icon.png" width="96" alt="claudeshot icon: an orange pixel critter holding a camera"></p>

<h1 align="center">claudeshot</h1>

<p align="center">A small Windows screenshot tool for Claude Code.<br>
Press <b>PrtSc</b>, drag over an area, press <b>Ctrl+V</b> in Claude Code.</p>

<p align="center"><img src="docs/demo.gif" width="840" alt="Demo: PrtSc, drag a selection, resize it, hover the toolbar buttons, copy the path and paste it into Claude Code"></p>

<p align="center"><a href="docs/demo.mp4">Watch the demo as MP4</a></p>

## Why

Claude Code running in a native Windows terminal can't paste an image from the clipboard. It can attach an image when you paste its **file path**. claudeshot saves every capture as a PNG and puts the path on your clipboard, so the paste just works.

## What it does

- **PrtSc** freezes all your monitors and lets you drag a rectangle (Lightshot style).
- **Resize or move** the selection after you let go: drag the round handles or drag from inside. The size in pixels follows your cursor.
- **PrtSc again** (or **Ctrl+A**) selects the whole monitor under the mouse.
- A **toolbar** under the selection picks what happens next.
- **Pin** keeps a capture floating above all windows, handy as a reference while you work.
- Lives in the **tray** and starts with Windows.

## The toolbar

<img src="docs/toolbar.png" width="566" alt="Toolbar: Copy path (Enter), Copy image (Ctrl+C), Save as (Ctrl+S), Pin (P), Cancel (Esc)">

| Button | Key | What it does |
|---|---|---|
| Copy path | `Enter` | Saves the PNG and copies its path. Paste it into Claude Code. |
| Copy image | `Ctrl+C` | Saves the PNG and copies the image itself, for WhatsApp, Word, Slack… |
| Save as | `Ctrl+S` | Lets you choose where to save, then copies that path. |
| Pin | `P` | Opens the capture in a small always-on-top window. Drag to move, double-click or `Esc` to close, right-click to copy. |
| Cancel | `Esc` or right-click | Closes without saving. |

## The selection screen

<img src="docs/screenshot.png" width="840" alt="Selection screen: lightly dimmed desktop, dashed white border, round handles, size label next to the corner, toolbar below">

- The rest of the screen is only lightly dimmed, so you still see what's around.
- Dashed white border with a faint dark line under it, visible on light and dark windows.
- Eight round handles for resizing.
- The size label sits next to the bottom-right corner, where your cursor is.

## Install

Requirements: Windows 10 or 11. Nothing else: the app is compiled with the C# compiler that ships with Windows (.NET Framework 4).

```powershell
git clone https://github.com/iosuamagie/claudeshot.git
cd claudeshot
powershell -ExecutionPolicy Bypass -File .\install.ps1
```

`install.ps1` builds `claudeshot.exe`, adds a shortcut to your Startup folder and starts the app.

- **Where captures go:** `D:\Claude-Projects\claude-screenshots\`. To change it, edit `Folder` at the top of `claudeshot.cs` and run `install.ps1` again.
- **Lightshot, ShareX, Greenshot** and similar tools also want PrtSc. Close them (and remove them from startup), otherwise claudeshot tells you the key is taken. The tray menu still works meanwhile.
- **Uninstall:** tray icon → Exit, then delete `claudeshot.lnk` from `shell:startup`.

## How it's built

One C# file, no dependencies.

| Part | Job |
|---|---|
| `TrayApp` | Hidden window that owns the tray icon and the global PrtSc hotkey (`RegisterHotKey`). |
| `Overlay` | Full-screen frozen copy of all monitors. Handles the drag, resize, move, size label and the hand-drawn toolbar. |
| `PinWindow` | Borderless always-on-top window for pinned captures. |
| `make-icon.ps1` | Draws `claudeshot.ico` from a 16×16 pixel map. |
| `docs/make-demo.ps1` | Renders this README's GIF, MP4 and images with the app's own drawing code on a made-up desktop, then encodes them with ffmpeg. |

The app is DPI aware (per-monitor v2), so captures and selections line up on scaled displays.

## Test

```powershell
(Start-Process .\claudeshot.exe --selftest -Wait -PassThru).ExitCode   # 0 = OK
```

Checks the selection math, toolbar hit-testing at 100% and 150% scaling, saving, both clipboard modes and the embedded icon. It overwrites your clipboard.

---

claudeshot is a personal project and is not affiliated with or endorsed by Anthropic.
