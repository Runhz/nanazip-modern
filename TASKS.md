# NanaZip Modern 开发与验证清单 (`TASKS.md`)

## 1. 已完成里程碑

- [x] **Step 1 · 原生引擎构建与 CLI 探针验证**
  - 克隆上游 `M2Team/NanaZip` 至 `d:\antigravity\nanazip-modern`，在 `HEAD` 标记 `baseline-upstream`。
  - 编译 Release x64 `NanaZip.Universal.Console.vcxproj` 与 `NanaZip.Core.Sfx.Windows.vcxproj`：**0 警告，0 错误**。
  - 实测 `NanaZip.Universal.Console.exe i`、`l -slt -sccUTF-8`、`h` 输出，确认 `NanaZip 7.0 Preview, version 2610.2 (x64)` 与 Zstd/Brotli 扩展编解码器就绪。
- [x] **Step 2 · 原创图标与工程体系搭建**
  - 原创生成多分辨率图标 `NanaZip.ModernWpf\Resources\app_original.ico`（零复用上游 `CC BY-ND 4.0` 图标）。
  - 创建 `NanaZip.ModernWpf` 与 `NanaZip.ModernWpf.Tests`，通过各自 `Directory.Build.props` 隔离根目录 C++ MSBuild 规则，并自动复制原生核心 DLL/EXE/SFX/License。
- [x] **Step 3 · Style B 双主题设计与控件系统**
  - 完成 `StyleBLight.xaml`、`StyleBDark.xaml`、`Icons.xaml`、`Controls.xaml` 与 `WpfThemeManager.cs`。
  - 深色模式选中行前景色显式绑定至 `Brush.TextPrimary` (`#FAFAFA`)，圆形/半圆形对称图标通过 24×24 `<Canvas>` 与 `Viewbox` 包裹。
- [x] **Step 4 · 原生引擎适配器 (`NanaZipEngineService.cs`)**
  - 实现压缩、解压、测试完整性、虚拟目录树列表解析（含加密头重试）、归档删除/重命名、多算法哈希计算、基准测试、编解码器查询以及流式 `.001` 分卷分割/合并。
- [x] **Step 5 · 单/双栏工作台与全部交互对话框**
  - 完成 `MainShellView`、`FilePaneView` 与 10+ 业务对话框（压缩、解压、进度、密码、文本重命名/新建、哈希、基准测试、归档属性、分卷合并、设置、关于）。
- [x] **Step 6 · 构建、自动化测试与视觉巡检修复**
  - 修复 `AsyncRelayCommand` 构造函数、补全 `BindingOperations.EnableCollectionSynchronization` 跨线程集合同步。
  - 首轮视觉巡检发现双栏模式下出现水平滚动条、`修改时间` 右侧裁切、长路径面包屑挤出归档名、最近打开列表显示全路径、主副面板激活边界不够明显等问题，全部修正并二次验证。

---

## 2. 本轮实测结果（全部在修改后重新构建并验证通过）

### 2.1 构建验证
| 项目 | 配置 | 结果 |
| --- | --- | --- |
| `NanaZip.Universal.Console.vcxproj` & `NanaZip.Core.Sfx.Windows.vcxproj` | Release x64 | **0 警告, 0 错误** |
| `NanaZip.ModernWpf.csproj` | Release x64 | **0 警告, 0 错误** |
| `NanaZip.ModernWpf.csproj` | Debug x64 | **0 警告, 0 错误** |
| `NanaZip.ModernWpf.Tests.csproj` | Release x64 | **0 警告, 0 错误** |

运行目录 `d:\antigravity\nanazip-modern\Output\Modern\Release\x64\` 核心文件齐全：`NanaZipModern.exe`、`NanaZip.Universal.Console.exe`、`NanaZip.Core.dll`、`NanaZip.Codecs.dll`、`NanaZip.ZS.Codecs.dll`、`K7Base.dll`、`NanaZip.Core.Console.sfx`、`NanaZip.Core.Windows.sfx`、`License.md`、`ReadMe.md`。

### 2.2 自动化测试 (`dotnet test -c Release`，总数 5，通过 5，总耗时 2.0674 秒)
| 测试用例 | 耗时 | 验证内容 | 结果 |
| --- | --- | --- | --- |
| `CompressListTestExtractHashMutate_EndToEnd7zAndZip` | 531 ms | 在隔离临时目录真实调用原生引擎执行 7z/ZIP 压缩、`l -slt` 解析、完整性测试、加密归档与错密码校验、文件解压与内容比对、SHA256 哈希计算、归档内重命名与删除、`001`/`002` 分卷分割与合并还原 | **通过** |
| `FilePaneNavigation_And_ModernSettings_WorkFast` | 74 ms | JSON 设置持久化读写与目录加载性能（< 500ms） | **通过** |
| `StyleB_LightPalette_MeetsWcagAaContrast` | 2 ms | 浅色模式主体与徽标配色 WCAG AA 对比度断言 | **通过** |
| `StyleB_DarkPalette_MeetsWcagAaContrast` | < 1 ms | 深色模式主体、Indigo 强调及选中行对比度断言 | **通过** |
| `RenderMainShellView_LightAndDark_SavesCrispPngSnapshots` | 969 ms | STA UI 线程加载真实目录（左栏）+ 打开真实 `.7z`（右栏），离屏渲染 1360×840 浅色/深色 PNG | **通过** |

### 2.3 渲染截图人工读图核查 (`read_file`)
已查看最新生成的浅色 (`nanazip_wpf_light.png`) 与深色 (`nanazip_wpf_dark.png`) 截图，确认：
- 左右双栏无水平滚动条，6 列（勾选、名称、大小、类型/压缩后、修改时间、状态标签 `ZIP`/`7Z`/`0%`）全部完整显示无裁切；
- 右栏归档面包屑 `[压缩包] C: / … / ReleaseBundle_x64.7z` 清晰完整，左侧激活面板带 Indigo 边框区分；
- 深色模式选中行白色高亮文字与深靛蓝底色对比清晰，原创圆角矩形图标与对称线性图标显示端正，侧栏磁盘容量条与最近压缩包文件名正常。

---

## 3. 待人工验证清单（真实桌面交互项）

以下功能未在无头测试环境中模拟用户鼠标/系统壳层操作，建议在桌面环境打开 `d:\antigravity\nanazip-modern\Output\Modern\Release\x64\NanaZipModern.exe` 进行人工点检：

- [ ] **无 UAC 弹窗启动与常规浏览**：双击启动 `NanaZipModern.exe`，确认毫秒级打开，侧栏快速访问/本机驱动器点击跳转流畅。
- [ ] **Windows 资源管理器拖放交互**：从桌面或 Explorer 直接拖拽文件夹/文件/压缩包到工作台左栏或右栏（打开压缩包或添加到当前归档）。
- [ ] **Windows GUI SFX 自解压包实际运行**：使用“添加压缩”勾选创建自解压（`.exe`），双击生成的 `.exe` 验证 Windows 自解压界面正常弹出解压。
- [ ] **跟随 Windows 系统主题实时切换**：将主题设回“自动跟随系统”，在 Windows 设置中切换深色/浅色模式，观察主界面与原生标题栏即时联动切换。
- [ ] **Win11 右键菜单集成说明**：本交付产物为绿色便携版 `.exe`（面向独立运行与快捷方式启动），未打包部署 MSIX Explorer 右键扩展；如需注册系统右键“用 NanaZip 打开”，需结合 MSIX 包签名或自行配置右键命令。
