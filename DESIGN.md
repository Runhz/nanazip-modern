# NanaZip Modern (Style B · 极简线性工作室风) 设计与架构文档

## 1. 项目概览与架构选型

本仓库基于上游 [M2Team/NanaZip](https://github.com/M2Team/NanaZip)（基准提交标记于 `baseline-upstream`），在不删减核心压缩/解压引擎能力的前提下，保留原汁原味的 C++ 核心压缩引擎与编解码器，并为其构建了一套全新独立、现代化的 **.NET 8 WPF（`NanaZipModern`）** 桌面工作台前端。

```
+-------------------------------------------------------------------+
|  NanaZip.ModernWpf (.NET 8 WPF · Style B Light/Dark Dual Theme)   |
|  - MainShellView / FilePaneView (单栏 & F9 双栏浏览器)              |
|  - Views/* (压缩/解压/哈希/性能测试/分卷合并/压缩包信息/设置/关于)    |
|  - WpfThemeManager (Win11 DWM 标题栏 + 注册表浅色/深色自动跟随)      |
+---------------------------------+---------------------------------+
                                  | UTF-8 (-sccUTF-8) Async Process
                                  v
+-------------------------------------------------------------------+
|  NanaZipEngineService                                              |
|  调用同目录编译产出的原生引擎：NanaZip.Universal.Console.exe        |
+---------------------------------+---------------------------------+
                                  | 加载同目录原生编解码器与 SFX 模块
                                  v
+-------------------------------------------------------------------+
|  NanaZip Native C++ Core (Release x64)                            |
|  - NanaZip.Core.dll (7z/ZIP/WIM/RAR/ISO/TAR/GZIP/XZ 等)           |
|  - NanaZip.Codecs.dll & K7Base.dll                                |
|  - NanaZip.ZS.Codecs.dll (Zstandard / Brotli / LZ4 / LZ5 / Lizard)|
|  - NanaZip.Core.Console.sfx / NanaZip.Core.Windows.sfx            |
+-------------------------------------------------------------------+
```

> **为什么没有直接给上游 Win32 界面套壳或依赖 `NanaZipPackage.wapproj`？**
> - 上游桌面界面为经典 Win32 控件与多窗口模式，直接在老控件上强行重绘会导致布局错位、字体锯齿、深色模式文字对比度异常等问题（在 BCU 项目中已验证此教训）。
> - 上游 `NanaZip.slnx` 中的 `NanaZipPackage.wapproj` 依赖 Visual Studio MSIX/DesktopBridge Workload，不适合直接产出绿色便携 `.exe`。因此我们独立编译了原生核心 `NanaZip.Universal.Console.vcxproj` + `NanaZip.Core.Sfx.Windows.vcxproj`（x64 Release 0 警告 0 错误），并通过 `NanaZipEngineService` 在本地进程内异步调用全部原生压缩与校验能力。

---

## 2. 开源协议与图标/品牌合规 (`CC BY-ND 4.0`)

根据仓库根目录 [License.md](License.md)：
- NanaZip 源码主体采用 MIT 协议；7-Zip 编解码组件采用 GNU LGPL-2.1 / BSD-3-Clause / unRAR 限制条款；构建输出目录均自动复制 `License.md` 与 `ReadMe.md`。
- **关键限制**：上游 `Assets\` 中的官方 Logo 与文件图标采用 **Creative Commons Attribution-NoDerivatives 4.0 (CC BY-ND 4.0)** 协议，**禁止裁剪、变色或二次衍生**。
- **合规落地**：本项目完全未使用或复制上游 `Assets\` 图像，而是为 `NanaZipModern` 原创绘制了整套矢量图标与多分辨率图标资源：
  - `NanaZip.ModernWpf\Resources\app_original.ico`（16 / 24 / 32 / 48 / 64 / 256 px 原创深炭灰圆角矩形与 `#5E6AD2` 线性折盒徽标）
  - `NanaZip.ModernWpf\Themes\Icons.xaml`（对称几何 `<Path>` 矢量图标集，全部放置于 24×24 `<Canvas>` 并随按钮前景色自动继承对比度）

---

## 3. 视觉体系（Style B · Linear / Raycast）与双主题

### 3.1 设计令牌
实现于 [StyleBLight.xaml](NanaZip.ModernWpf/Themes/StyleBLight.xaml)、[StyleBDark.xaml](NanaZip.ModernWpf/Themes/StyleBDark.xaml) 与 [StyleBThemeTokens.cs](NanaZip.ModernWpf/Services/StyleBThemeTokens.cs)：
- **Light 模式**：画布 `#FFFFFF`，侧栏 `#FAFAFA`，表面 `#FFFFFF`，次表层 `#F4F4F5`，1px 线条 `#E4E4E7`，主强调 `#18181B`，聚焦/高亮 Indigo `#5E6AD2`，主文字 `#09090B`，次文字 `#71717A`。
- **Dark 模式**：画布 `#09090B`，侧栏 `#111113`，表面 `#141417`，次表层 `#1C1C21`，1px 线条 `#27272A`，主强调 Indigo `#5E6AD2`，悬停 `#6F7BF7`，选中高亮文本显式锁定 `#FAFAFA`，次文字 `#A1A1AA`。
- **对比度验证**：`StyleB_LightPalette_MeetsWcagAaContrast` 与 `StyleB_DarkPalette_MeetsWcagAaContrast` 自动化测试校验所有文字/背景组合及高亮选中行均满足 **WCAG AA** 对比度要求。

### 3.2 主题跟随与设置持久化
- [WpfThemeManager.cs](NanaZip.ModernWpf/Services/WpfThemeManager.cs)：支持 `System`（读取 `HKCU\...\Personalize\AppsUseLightTheme` 并监听 `SystemEvents.UserPreferenceChanged`）、`Light`、`Dark` 三态切换，同时通过 Win11 DWM `DWMWA_USE_IMMERSIVE_DARK_MODE` 更新原生窗口标题栏配色。
- [ModernSettings.cs](NanaZip.ModernWpf/Services/ModernSettings.cs)：保存于 `%LocalAppData%\NanaZipModern\settings.json`，记录主题模式、单/双栏状态、显隐文件开关、默认压缩格式与等级、列可见性及最近打开的压缩包列表。

---

## 4. 功能覆盖与操作体验

- **全量压缩/解压工作流**：新建/添加到压缩包（`7z` / `zip` / `tar` / `wim` 等、LZMA2 / Deflate / Zstandard / Brotli、加密与文件名加密 `mhe=on`、分卷大小、SFX `.exe` 自解压生成 `NanaZip.Core.Windows.sfx` / `NanaZip.Core.Console.sfx`、保留 NT 安全信息/符号链接）。
- **单栏 & 双栏协同 (`F9`)**：支持直接进入 `.7z`/`.zip` 内部目录树（`ArchiveVirtualTree`）浏览、预览单文件、提取到当前文件夹或指定目录、拖动/复制条目到对侧面板、原地重命名（`F2`）、归档内删除（`Delete`）、动态切换「类型」/「压缩后」列头。
- **工具集**：支持多种校验哈希计算与对比（CRC32 / CRC64 / SHA-1 / SHA-256 / BLAKE2sp / XXH64）、多线程性能基准测试（Benchmark）、`.001` 分卷分割与合并、详细归档属性面板、列设置弹窗、面包屑折叠与可编辑地址栏。
- **独立工程隔离**：`NanaZip.ModernWpf\Directory.Build.props` 与 `NanaZip.ModernWpf.Tests\Directory.Build.props` 隔离了根目录的 C++ `Mile.Project.Build.props`，互不干扰。

---

## 5. 本地构建与测试命令

### 5.1 原生 C++ 引擎编译（Release x64）
```powershell
cmd /c "call `"C:\Program Files\Microsoft Visual Studio\2022\Community\VC\Auxiliary\Build\vcvarsall.bat`" x64 && set _CL_=/wd4127 && msbuild d:\antigravity\nanazip-modern\NanaZip.Universal\NanaZip.Universal.Console.vcxproj /p:Configuration=Release /p:Platform=x64 /p:PlatformToolset=v143 /p:PlatformToolsetVersion=143 /m"
msbuild d:\antigravity\nanazip-modern\NanaZip.Core\NanaZip.Core.Sfx.Windows.vcxproj -restore /p:Configuration=Release /p:Platform=x64 /p:PlatformToolset=v143 /p:PlatformToolsetVersion=143 /m
```

### 5.2 WPF 前端与自动化测试（.NET 8 SDK 便携版）
```powershell
$env:DOTNET_ROOT = 'd:\antigravity\.dotnet-sdk'
d:\antigravity\.dotnet-sdk\dotnet.exe build d:\antigravity\nanazip-modern\NanaZip.ModernWpf\NanaZip.ModernWpf.csproj -c Release
d:\antigravity\.dotnet-sdk\dotnet.exe test d:\antigravity\nanazip-modern\NanaZip.ModernWpf.Tests\NanaZip.ModernWpf.Tests.csproj -c Release --logger "console;verbosity=detailed"
```
输出目录：`d:\antigravity\nanazip-modern\Output\Modern\Release\x64\NanaZipModern.exe`
