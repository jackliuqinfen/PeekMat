# PeekMat · 隐形桌垫

**只想藏起几排桌面图标，又舍不得挡住壁纸。** 把桌垫拖到文件夹上，移开鼠标，图标和桌垫一起隐形。鼠标经过时，玻璃边缘才会亮起来。

[下载 Windows x64 版](https://github.com/jackliuqinfen/PeekMat/releases/latest/download/PeekMat-win-x64.zip) · [English](README.md) · [版本说明](https://github.com/jackliuqinfen/PeekMat/releases/latest)

![把桌垫拖过九个文件夹，移开鼠标后恢复原壁纸，悬停时反光随鼠标移动](docs/demo.webp)

*演示使用 PeekMat 的实际渲染代码，背景和九个文件夹均为示例。*

## 第一次用

1. 解压后双击 **PeekMat.exe**。无需安装或管理员权限。当前程序未签名，Windows 可能显示安全提示。
2. 回到桌面，在屏幕中间移动鼠标，看到玻璃边缘后，把桌垫拖到想遮住的图标上。
3. 按 **Ctrl + Alt + M** 或单击托盘图标，掀开桌垫就能使用文件。再操作一次即可盖回。

| 想做什么 | 操作 |
| --- | --- |
| 移动桌垫 | 拖动中间 |
| 调整大小 | 拖动边缘或四角 |
| 换成液态玻璃、抛光亚克力或轻薄 PVC | 右键单击桌垫或托盘图标 |
| 调节反光 | 拖动「悬停透明度」滑杆，或在桌垫上按住 **Ctrl** 滚动滚轮 |
| 找不到桌垫 | 再次运行程序，或在托盘菜单选「指针移到桌垫中心」 |
| 退出 | 在托盘菜单选「退出 PeekMat」 |

悬停透明度默认 **72%**，数值越高，玻璃越通透。调到 **100%** 时，悬停也看不到反光。移开鼠标后，任何档位都会直接恢复原壁纸。快捷键如被其他程序占用，可以使用托盘图标。

## 文件去哪里了

文件和文件夹还在原位，资源管理器和搜索仍能找到。任何人都能移开桌垫看到图标，请勿把它用于保密。

PeekMat 调用 Windows 的 [PaintDesktop](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-paintdesktop) 在内存里绘制壁纸，按屏幕坐标取出对应像素，用[分层窗口](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-updatelayeredwindow)遮住图标。只有悬停时才增加折射和高光。程序不扫描桌面目录，不截取其他窗口，不联网。

位置、大小、材质和悬停透明度保存在 `%LOCALAPPDATA%\PeekMat\placement.txt`。如需重置，退出程序后删除这个文件。卸载时退出程序，删除解压文件夹和设置文件即可。

## 适用范围

- 已在 Windows 11 x64、.NET Framework 4.8、单屏和 Windows 静态壁纸上测试。
- 一次使用一块桌垫，限制在单块屏幕的工作区内。多屏实机、不同缩放比例的显示器组合和 Windows 10 尚未验证。
- 动态壁纸或第三方桌面图层可能无法对齐。更换系统壁纸后如有错位，可在右键菜单选择「刷新壁纸」。使用前请退出其他遮盖图标的工具。

## 从源码构建

在 Windows x64 下打开 PowerShell，使用系统自带的 .NET Framework 编译器，无需下载 NuGet 包或另装 .NET SDK。

```powershell
.\build.ps1 -Test
.\bin\PeekMat.exe
```

测试覆盖静止像素一致性、鼠标跟随、透明度、移动与缩放、DPI 和设置保存。运行 `.\build.ps1 -Demo`，再执行 `.\bin\PeekMat.Demo.exe --zh --stills .\bin\stills`，可用同一套渲染代码生成中文演示帧。

移动地毯遮住桌面图标的灵感来自 [Desktop Carpet](https://desktopcarpet.com/)。PeekMat 独立开发，可单独使用。

[MIT 许可证](LICENSE)
