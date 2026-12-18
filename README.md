# PeekMat

**Hide a few desktop icons without covering up your wallpaper.** Slide a clear mat over a cluster of folders and move the pointer away. Hover to catch the light. Pull a rounded corner inward to peek underneath, then let go.

[简体中文](README.zh-CN.md) · [Release notes](https://github.com/jackliuqinfen/PeekMat/releases/latest) · [MIT license](LICENSE)

![A soft mat slides over nine folders, disappears into the wallpaper and curls back to reveal the folders.](docs/demo.webp)

*The demo uses PeekMat's renderer, a generated wallpaper and nine sample folders.*

## Download

| Platform | Package | Install |
| --- | --- | --- |
| Windows x64 | [Windows installer (.msi)](https://github.com/jackliuqinfen/PeekMat/releases/latest/download/PeekMat-win-x64.msi) | Install for your account and launch PeekMat from Start. |
| Windows x64 | [Portable (.zip)](https://github.com/jackliuqinfen/PeekMat/releases/latest/download/PeekMat-win-x64.zip) | Extract the ZIP and run **PeekMat.exe**. |
| macOS 14+ · Apple silicon and Intel | [Universal disk image (.dmg)](https://github.com/jackliuqinfen/PeekMat/releases/latest/download/PeekMat-macOS-universal.dmg) | Drag **PeekMat** to **Applications**, eject the image, then open the installed app. |

Windows needs .NET Framework 4.8. The Mac app includes its runtime. Quit any running copy and other desktop covers before installing.

The Windows binaries are unsigned. The Mac app is ad hoc signed and lacks Developer ID signing and Apple notarization. Your OS may warn or block the first launch. Check the [release hashes](https://github.com/jackliuqinfen/PeekMat/releases/latest/download/SHA256SUMS.txt) and review [Apple's guidance](https://support.apple.com/en-us/102445) before opening downloaded software.

## How to use it

Hover near the center of your desktop. Drag the middle over the icons you want to hide. To open a folder, lift the whole mat using the shortcut or menu.

| Action | Windows | macOS |
| --- | --- | --- |
| Lift or replace the whole mat | **Ctrl + Alt + M** or click the tray icon | **Control + Option + M** or use the menu bar |
| Peek and release | Pull an edge or corner inward in **Flexible PVC rug** mode | Same |
| Move or resize | Drag the middle to move. Hold **Shift** and drag an edge to resize. | Same |
| Change material, adjust transparency or quit | Right-click the mat or tray icon | Right-click the mat or click the menu bar icon |
| Adjust transparency over the mat | **Ctrl** + scroll | **Control** + scroll, when available |
| Find the mat | Run PeekMat again to move your pointer to it. | Choose **Center mat** from the menu bar. |

Choose flexible PVC, liquid glass, polished acrylic or clear film. **Hover transparency** starts at **72%**. Higher values soften the reflections. At **100%** they disappear even on hover. Icons stay covered at every setting. If a shortcut is taken, use the menu.

## Files, privacy and limitations

Your files stay in place and remain accessible in Explorer, Finder and search. Anyone can lift the mat. Do not rely on it to protect sensitive files.

PeekMat draws a desktop-level window using the matching part of the wallpaper. Windows supplies the image via [PaintDesktop](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-paintdesktop). The Mac app reads the image selected in macOS or a picture you choose. It does not change the system wallpaper. The app does not enumerate desktop items, capture other windows or send usage data.

- A static wallpaper works best. Live wallpapers, changing light/dark variants, custom crops and third-party desktop layers may leave visible seams. Reload the wallpaper from the menu after changing it. On Mac, use **Choose matching image** if macOS doesn't return the picture. A manual selection lasts for the current session.
- Use one mat on one display at a time. macOS currently targets the primary display. Windows 11 x64 with a single static desktop was checked locally. Multi-monitor and mixed-DPI hardware configurations remain unverified.
- The [Windows test](.github/workflows/windows.yml) checks rendering, installation, launch, exit and uninstall. The [macOS test](.github/workflows/macos.yml) mounts the same DMG on Apple silicon and Intel macOS 15 runners and launches a copied app after ejecting the image. It checks the window, image loading, controls and renderer. A visual comparison on a physical Mac is still pending.

To uninstall, quit first. Remove the MSI through **Installed apps**, delete the extracted portable folder or move the Mac app to the Trash. Position, size, finish and transparency are saved separately in `%LOCALAPPDATA%\PeekMat\placement.txt` on Windows and in the `io.github.jackliuqinfen.PeekMat` user defaults domain on macOS.

## Build from source

Run on Windows x64 in PowerShell. The app builds with the included .NET Framework compiler. The packaging step downloads a hash-checked WiX Toolset archive or accepts a local WiX 3.14.1 directory via `-WixBin`.

```powershell
.\build.ps1 -Test
.\windows\package.ps1
```

On macOS, use Xcode, the .NET 10 SDK and Python 3 for the launch test. AppKit hosts the same C# renderer compiled to a universal native library. The script signs locally with an ad hoc identity.

```bash
bash script/build_and_run.sh --package
bash macos/test-dmg.sh
```

Both platforms write packages to `dist/`. The shared tests cover wallpaper pixels, lighting, rounded corners, folding, settling, scaling and settings. On Windows, build the demo with `.\build.ps1 -Demo`, then run `.\bin\PeekMat.Demo.exe --stills .\bin\stills` to generate sample frames.

The movable rug idea was inspired by [Desktop Carpet](https://desktopcarpet.com/). PeekMat is an independent implementation.
