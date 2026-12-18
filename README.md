# PeekMat

**Hide a few Windows desktop icons and keep the wallpaper.** Drag a sheet of glass over a group of folders. Move the pointer away and the edges, reflections and icons disappear together.

[Download for Windows x64](https://github.com/jackliuqinfen/PeekMat/releases/latest/download/PeekMat-win-x64.zip) · [简体中文](README.zh-CN.md) · [Release notes](https://github.com/jackliuqinfen/PeekMat/releases/latest)

![A glass mat slides over nine folders. It disappears when the pointer leaves, reflects light on hover, and lifts to reveal the folders.](docs/demo.webp)

*The demo uses PeekMat's renderer with a generated wallpaper and nine sample folders.*

## Get started

1. Extract the ZIP and run **PeekMat.exe**. There's no installer or administrator prompt. The first release is unsigned, so Windows may display a warning.
2. Move the pointer near the middle of the desktop to find the mat. Drag it over the icons you want to cover.
3. Press **Ctrl + Alt + M** or click the tray icon to lift the mat. Click or press again to put it back. You can open the uncovered folders normally.

| Action | Control |
| --- | --- |
| Move the mat | Drag the middle |
| Resize | Drag an edge or corner |
| Choose liquid glass, polished acrylic or thin PVC | Right-click the mat or its tray icon |
| Adjust the reflection | Use the **Hover transparency** slider or hold **Ctrl** and scroll over the mat |
| Find a lost mat | Run the app again or use **Move pointer to mat** in the tray menu |
| Stop covering icons | Choose **Quit PeekMat** in the tray menu |

Hover transparency starts at **72%**. Higher values make the glass clearer. At **100%** the reflection disappears even on hover. The covered icons stay hidden at every setting. If another app owns the shortcut, use the tray icon.

## What happens to my files?

The mat is a visual cover. Your files remain accessible in Explorer and through search. Anyone who moves or quits the mat can see the icons.

PeekMat asks Windows to draw the wallpaper into memory with [PaintDesktop](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-paintdesktop). It copies the matching screen coordinates to a [layered window](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-updatelayeredwindow) above the icons. Only the hover effect bends or tints those pixels. The app never scans the Desktop folder, captures other windows, or connects to a server.

The location, size, material and hover transparency are saved in `%LOCALAPPDATA%\PeekMat\placement.txt`. To reset, quit the app and remove that file. To uninstall, quit and delete the extracted folder and preferences.

## Compatibility

- Tested on Windows 11 x64 with .NET Framework 4.8 and a single display using a static Windows wallpaper.
- One mat fits on one display at a time. Mixed DPI, multiple physical monitors and Windows 10 haven't been verified on hardware.
- Live wallpaper apps and third-party desktop layers may show a different surface. If you change the Windows background and notice a mismatch, choose **Refresh wallpaper**. Quit other desktop covers before starting PeekMat.

## Build and test

Run in PowerShell on Windows x64. The build uses the .NET Framework compiler included with Windows. It needs no NuGet packages or separate .NET SDK.

```powershell
.\build.ps1 -Test
.\bin\PeekMat.exe
```

The tests check pixel identity at rest, pointer-dependent lighting, transparency, geometry, DPI scaling and settings. To generate sample frames with the same renderer, run `.\build.ps1 -Demo` and then `.\bin\PeekMat.Demo.exe --stills .\bin\stills`. Add `--zh` for Chinese captions.

The idea of covering icons with a movable rug was inspired by [Desktop Carpet](https://desktopcarpet.com/). PeekMat is an independent implementation.

[MIT license](LICENSE)
