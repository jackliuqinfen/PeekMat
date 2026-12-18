# PeekMat · 隐形桌垫

**把几排桌面图标藏进壁纸里。** 拖动桌垫盖住文件夹，鼠标移开，桌垫也跟着隐形。悬停时能看到跟随鼠标的反光。拉起圆润的边角，就能看见底下的文件，松手后桌垫自然铺回。

[English](README.md) · [版本说明](https://github.com/jackliuqinfen/PeekMat/releases/latest) · [MIT 许可证](LICENSE)

![桌垫盖住九个文件夹，移开鼠标后隐形，向内掀角时露出下面的文件夹](docs/demo.webp)

*动图使用 PeekMat 的实际渲染代码。背景和九个文件夹均为演示素材。*

## 下载安装

| 平台 | 下载 | 安装方式 |
| --- | --- | --- |
| Windows x64 | [安装包 MSI](https://github.com/jackliuqinfen/PeekMat/releases/latest/download/PeekMat-win-x64.msi) | 为当前用户安装，然后从开始菜单打开 PeekMat。 |
| Windows x64 | [便携包 ZIP](https://github.com/jackliuqinfen/PeekMat/releases/latest/download/PeekMat-win-x64.zip) | 解压，双击 **PeekMat.exe**。 |
| macOS 14 及以上，Apple 芯片和 Intel | [通用安装包 DMG](https://github.com/jackliuqinfen/PeekMat/releases/latest/download/PeekMat-macOS-universal.dmg) | 把 **PeekMat** 拖到「应用程序」，推出安装盘，再从「应用程序」启动。 |

Windows 需要 .NET Framework 4.8。Mac 版已包含运行环境。安装前请退出正在运行的 PeekMat 和其他桌面遮盖工具。

Windows 安装包和程序未签名。Mac 版仅做了本地临时签名，尚无 Apple 开发者 ID 签名和公证。首次打开时，系统可能提示风险或阻止运行。请核对[下载文件校验值](https://github.com/jackliuqinfen/PeekMat/releases/latest/download/SHA256SUMS.txt)，Mac 用户也可查看 [Apple 官方说明](https://support.apple.com/zh-cn/102445)。

## 怎么用

先把鼠标移到桌面中间，看到桌垫后，拖住中间移到想遮住的图标上。要打开文件时，可以用快捷键或菜单掀开整张桌垫。

| 操作 | Windows | macOS |
| --- | --- | --- |
| 整张掀开或盖回 | **Ctrl + Alt + M** 或单击托盘图标 | **Control + Option + M** 或使用菜单栏 |
| 只看下面的一角 | 选择「柔软 PVC 地毯」，抓住边角往里拉，松手铺回 | 同左 |
| 移动或调整大小 | 拖中间移动。按住 **Shift** 拖边缘或四角缩放。 | 同左 |
| 换材质、调透明度或退出 | 右键单击桌垫或托盘图标 | 右键单击桌垫或点菜单栏图标 |
| 边看边调透明度 | 在桌垫上按住 **Ctrl** 滚动 | 按住 **Control** 滚动，若被系统占用可用菜单 |
| 找不到桌垫 | 再次启动程序，鼠标会移到桌垫上 | 在菜单栏选择「桌垫居中」 |

提供柔软 PVC 地毯、液态玻璃、抛光亚克力和薄膜四种材质。「悬停透明度」默认 **72%**，数值越高反光越淡。调到 **100%** 时，悬停反光也会消失，图标依然被遮住。若快捷键被其他程序占用，可以改用菜单。

## 文件与壁纸

文件仍在原位，资源管理器、访达和系统搜索都能找到。任何人都能移开桌垫，请勿用它保护隐私文件。

PeekMat 在桌面图标上方绘制与当前位置相同的壁纸。Windows 版使用 [PaintDesktop](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-paintdesktop) 取得系统壁纸。Mac 版读取系统提供的图片或你手动选择的图片，不更改系统壁纸。程序不扫描桌面目录，不截取其他窗口，不发送使用统计。

- 推荐使用静态壁纸。动态壁纸、明暗主题切换、手动裁切或其他桌面图层可能导致接缝。更换壁纸后，可从菜单重新载入。Mac 读不到壁纸时，可用「选择相同的壁纸图片」，手选图片仅本次运行有效。
- 一次使用一块桌垫。Mac 版目前支持主显示器。Windows 11 x64 单屏静态壁纸已在本机验证。多显示器及混合缩放尚未在实机上验证。
- [Windows 测试](.github/workflows/windows.yml)覆盖渲染、安装、启动、退出和卸载。[Mac 测试](.github/workflows/macos.yml)在 Apple 芯片与 Intel 两种 macOS 15 构建机上挂载同一份 DMG，复制应用，推出磁盘后启动，检查窗口、图片读取、菜单和渲染。尚未在实体 Mac 上目测壁纸接缝与拖动手感。

卸载前请先退出程序。Windows 安装版在「已安装的应用」里卸载，便携版删除解压目录，Mac 版将应用移到废纸篓。位置、大小、材质和透明度单独保存。Windows 使用 `%LOCALAPPDATA%\PeekMat\placement.txt`，Mac 使用 `io.github.jackliuqinfen.PeekMat` 用户偏好设置。

## 从源码构建

在 Windows x64 的 PowerShell 中执行下列命令。编译程序使用系统自带的 .NET Framework 编译器。打包脚本会下载 WiX 工具并校验哈希，也可用 `-WixBin` 指定本地 WiX 3.14.1 目录。

```powershell
.\build.ps1 -Test
.\windows\package.ps1
```

在 Mac 上准备 Xcode 和 .NET 10 SDK，启动测试还会使用 Python 3。AppKit 窗口调用两端共用的 C# 渲染程序，构建脚本会生成双架构原生库和本地签名的应用。

```bash
bash script/build_and_run.sh --package
bash macos/test-dmg.sh
```

两端的安装包都生成在 `dist/`。共享测试覆盖静止像素、反光、圆角、掀角、回弹、缩放和设置保存。要生成示例画面，在 Windows 上执行 `.\build.ps1 -Demo`，然后运行 `.\bin\PeekMat.Demo.exe --zh --stills .\bin\stills`。

移动地毯遮住图标的灵感来自 [Desktop Carpet](https://desktopcarpet.com/)。PeekMat 独立开发，可单独使用。
