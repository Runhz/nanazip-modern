using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NanaZip.ModernWpf.Services;

namespace NanaZip.ModernWpf.ViewModels
{
    public sealed class MainViewModel : ObservableObject
    {
        private readonly NanaZipEngineService _engine;
        private readonly ModernSettings _settings;
        private readonly IUIService _ui;
        private FilePaneViewModel _activePane;
        private bool _isDualPane;
        private string _globalStatusText = "就绪";

        public MainViewModel(NanaZipEngineService engine, ModernSettings settings, IUIService ui)
        {
            _engine = engine ?? throw new ArgumentNullException(nameof(engine));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _ui = ui ?? throw new ArgumentNullException(nameof(ui));

            ColumnVisibility = new ColumnVisibilityViewModel(_settings);
            LeftPane = new FilePaneViewModel(_engine, _settings, _ui) { IsActivePane = true, HostViewModel = this };
            RightPane = new FilePaneViewModel(_engine, _settings, _ui) { IsActivePane = false, HostViewModel = this };
            _activePane = LeftPane;
            _isDualPane = _settings.DualPaneEnabled;

            LeftPane.SelectionChanged += (_, _) => RaisePaneState();
            RightPane.SelectionChanged += (_, _) => RaisePaneState();
            LeftPane.ArchiveOpened += OnArchiveOpened;
            RightPane.ArchiveOpened += OnArchiveOpened;

            AddToArchiveCommand = new RelayCommand(AddToArchive, CanAddToArchive);
            ExtractCommand = new RelayCommand(ExtractSelected, CanExtract);
            ExtractHereCommand = new RelayCommand(ExtractHere, CanExtract);
            TestArchiveCommand = new RelayCommand(TestSelectedArchive, CanTestArchive);
            DeleteCommand = new RelayCommand(DeleteSelected, () => ActivePane.GetActionTargets().Count > 0);
            RenameCommand = new RelayCommand(RenameSelected, () => ActivePane.GetActionTargets().Count == 1);
            NewFolderCommand = new RelayCommand(CreateNewFolder, () => !ActivePane.IsInsideArchive && !string.IsNullOrEmpty(ActivePane.CurrentLocation));
            CopyToOtherPaneCommand = new RelayCommand(CopyToOtherPane, () => IsDualPane && ActivePane.GetActionTargets().Count > 0);
            ClearChecksCommand = new RelayCommand(() => ActivePane.ClearChecks(), () => ActivePane.HasChecked);
            SelectAllVisibleCommand = new RelayCommand(() => ActivePane.SelectAllVisible());
            InvertSelectionCommand = new RelayCommand(() => ActivePane.InvertSelectionVisible());

            OpenArchiveDialogCommand = new RelayCommand(OpenArchiveViaPicker);
            ComputeHashCommand = new RelayCommand(ComputeHashes, CanComputeHash);
            BenchmarkCommand = new RelayCommand(() => _ui.ShowBenchmarkDialog());
            SplitFileCommand = new RelayCommand(SplitSelectedFile, CanSplitFile);
            CombineFilesCommand = new RelayCommand(CombineSelectedFiles, CanCombineFiles);
            ShowArchiveInfoCommand = new RelayCommand(ShowArchiveInfo);
            ShowEngineCodecsCommand = new RelayCommand(ShowEngineCodecs);
            OpenInExplorerCommand = new RelayCommand(OpenInExplorer, () => !string.IsNullOrEmpty(ActivePane.CurrentPhysicalDirectory));
            CopyPathCommand = new RelayCommand(CopySelectedPaths, () => ActivePane.GetActionTargets().Count > 0);
            ClearSearchCommand = new RelayCommand(() => ActivePane.SearchFilterText = string.Empty);

            ToggleDualPaneCommand = new RelayCommand(() => IsDualPane = !IsDualPane);
            CycleThemeCommand = new RelayCommand(CycleTheme);
            ResetColumnsCommand = new RelayCommand(() => ColumnVisibility.ResetDefaults());
            OpenSettingsCommand = new RelayCommand(OpenSettings);
            OpenAboutCommand = new RelayCommand(() => _ui.ShowAboutDialog());

            NavigateSidebarCommand = new AsyncRelayCommand(p =>
            {
                if (p is string target && !string.IsNullOrEmpty(target))
                    return ActivePane.NavigateAsync(target, pushHistory: true);
                return Task.CompletedTask;
            });

            PopulateSidebar();
        }

        public FilePaneViewModel LeftPane { get; }
        public FilePaneViewModel RightPane { get; }
        public ColumnVisibilityViewModel ColumnVisibility { get; }

        public ObservableCollection<QuickLocationItem> QuickLocations { get; } = new();
        public ObservableCollection<DriveEntryItem> Drives { get; } = new();
        public ObservableCollection<QuickLocationItem> RecentArchives { get; } = new();

        public FilePaneViewModel ActivePane
        {
            get => _activePane;
            set
            {
                if (value == null || _activePane == value)
                    return;

                _activePane.IsActivePane = false;
                _activePane = value;
                _activePane.IsActivePane = true;
                OnPropertyChanged();
                OnPropertyChanged(nameof(ActiveSearchText));
                RaisePaneState();
            }
        }

        public bool IsDualPane
        {
            get => _isDualPane;
            set
            {
                if (SetProperty(ref _isDualPane, value))
                {
                    _settings.DualPaneEnabled = value;
                    _settings.Save();
                    RaisePaneState();
                    if (value && string.IsNullOrEmpty(RightPane.CurrentLocation))
                    {
                        var fallback = string.IsNullOrEmpty(LeftPane.CurrentPhysicalDirectory)
                            ? ResolveInitialDirectory()
                            : LeftPane.CurrentPhysicalDirectory;
                        _ = RightPane.NavigateAsync(fallback, pushHistory: false);
                    }
                }
            }
        }

        public string ActiveSearchText
        {
            get => ActivePane.SearchFilterText;
            set
            {
                if (ActivePane.SearchFilterText != value)
                {
                    ActivePane.SearchFilterText = value;
                    OnPropertyChanged();
                }
            }
        }

        public string GlobalStatusText
        {
            get => _globalStatusText;
            private set => SetProperty(ref _globalStatusText, value);
        }

        public string SelectionSummaryText
        {
            get
            {
                var p = ActivePane;
                if (p.CheckedCount > 0)
                    return $"已勾选 {p.CheckedCount} 项 ({NanaZipEngineService.FormatBytes(p.CheckedSizeBytes)})";
                return p.SelectedItem != null ? $"当前选中：{p.SelectedItem.Name}" : "双击进入目录或直接打开压缩包";
            }
        }

        public bool HasActiveChecked => ActivePane.HasChecked;
        public string ThemeModeLabel => WpfThemeManager.GetThemeDisplayLabel(WpfThemeManager.CurrentPreference);

        // Commands
        public RelayCommand AddToArchiveCommand { get; }
        public RelayCommand ExtractCommand { get; }
        public RelayCommand ExtractHereCommand { get; }
        public RelayCommand TestArchiveCommand { get; }
        public RelayCommand DeleteCommand { get; }
        public RelayCommand RenameCommand { get; }
        public RelayCommand NewFolderCommand { get; }
        public RelayCommand CopyToOtherPaneCommand { get; }
        public RelayCommand ClearChecksCommand { get; }
        public RelayCommand SelectAllVisibleCommand { get; }
        public RelayCommand InvertSelectionCommand { get; }

        public RelayCommand OpenArchiveDialogCommand { get; }
        public RelayCommand ComputeHashCommand { get; }
        public RelayCommand BenchmarkCommand { get; }
        public RelayCommand SplitFileCommand { get; }
        public RelayCommand CombineFilesCommand { get; }
        public RelayCommand ShowArchiveInfoCommand { get; }
        public RelayCommand ShowEngineCodecsCommand { get; }
        public RelayCommand OpenInExplorerCommand { get; }
        public RelayCommand CopyPathCommand { get; }
        public RelayCommand ClearSearchCommand { get; }

        public RelayCommand ToggleDualPaneCommand { get; }
        public RelayCommand CycleThemeCommand { get; }
        public RelayCommand ResetColumnsCommand { get; }
        public RelayCommand OpenSettingsCommand { get; }
        public RelayCommand OpenAboutCommand { get; }
        public AsyncRelayCommand NavigateSidebarCommand { get; }

        public async Task InitializeAsync(string? startupTargetPath = null)
        {
            var initialTarget = !string.IsNullOrWhiteSpace(startupTargetPath) &&
                                (File.Exists(startupTargetPath) || Directory.Exists(startupTargetPath))
                ? startupTargetPath
                : ResolveInitialDirectory();

            await LeftPane.NavigateAsync(initialTarget, pushHistory: false);

            if (IsDualPane)
            {
                var rightStart = LeftPane.CurrentPhysicalDirectory;
                await RightPane.NavigateAsync(rightStart, pushHistory: false);
            }

            GlobalStatusText = _engine.IsEngineAvailable
                ? "NanaZip 核心引擎就绪 (7z / zip / zstd / brotli / rar / wim)"
                : "警告：未检测到 NanaZip.Universal.Console.exe";
        }

        public void NotifyThemeChanged() => OnPropertyChanged(nameof(ThemeModeLabel));

        private void PopulateSidebar()
        {
            QuickLocations.Clear();
            void AddQuick(string title, Environment.SpecialFolder folder, string iconKey)
            {
                var p = Environment.GetFolderPath(folder);
                if (!string.IsNullOrEmpty(p) && Directory.Exists(p))
                    QuickLocations.Add(new QuickLocationItem { Title = title, Path = p, IconKey = iconKey });
            }

            AddQuick("桌面", Environment.SpecialFolder.DesktopDirectory, "Icon.Desktop");
            var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var downloads = Path.Combine(userProfile, "Downloads");
            if (Directory.Exists(downloads))
                QuickLocations.Add(new QuickLocationItem { Title = "下载", Path = downloads, IconKey = "Icon.Extract" });
            AddQuick("文档", Environment.SpecialFolder.MyDocuments, "Icon.File");
            if (Directory.Exists(userProfile))
                QuickLocations.Add(new QuickLocationItem { Title = "用户主目录", Path = userProfile, IconKey = "Icon.Folder" });

            Drives.Clear();
            foreach (var d in DriveInfo.GetDrives())
            {
                try
                {
                    if (!d.IsReady)
                        continue;
                    var total = Math.Max(1L, d.TotalSize);
                    var used = total - d.TotalFreeSpace;
                    var label = string.IsNullOrWhiteSpace(d.VolumeLabel)
                        ? $"本地磁盘 ({d.Name.TrimEnd('\\')})"
                        : $"{d.VolumeLabel} ({d.Name.TrimEnd('\\')})";
                    Drives.Add(new DriveEntryItem
                    {
                        Label = label,
                        RootPath = d.RootDirectory.FullName,
                        CapacityText = $"可用 {NanaZipEngineService.FormatBytes(d.TotalFreeSpace)}",
                        UsedPercent = Math.Clamp(used * 100.0 / total, 0, 100)
                    });
                }
                catch
                {
                }
            }

            SyncRecentArchives();
        }

        private void SyncRecentArchives()
        {
            RecentArchives.Clear();
            foreach (var path in _settings.RecentArchives)
            {
                RecentArchives.Add(new QuickLocationItem
                {
                    Title = Path.GetFileName(path),
                    Path = path,
                    IconKey = "Icon.Archive"
                });
            }
        }

        private void OnArchiveOpened(object? sender, string archivePath)
        {
            _settings.AddRecentArchive(archivePath);
            SyncRecentArchives();
        }

        private string ResolveInitialDirectory()
        {
            if (!string.IsNullOrWhiteSpace(_settings.LastDirectory) && Directory.Exists(_settings.LastDirectory))
                return _settings.LastDirectory;

            var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            return Directory.Exists(desktop) ? desktop : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        }

        private void RaisePaneState()
        {
            OnPropertyChanged(nameof(SelectionSummaryText));
            OnPropertyChanged(nameof(HasActiveChecked));
            AddToArchiveCommand.RaiseCanExecuteChanged();
            ExtractCommand.RaiseCanExecuteChanged();
            ExtractHereCommand.RaiseCanExecuteChanged();
            TestArchiveCommand.RaiseCanExecuteChanged();
            DeleteCommand.RaiseCanExecuteChanged();
            RenameCommand.RaiseCanExecuteChanged();
            NewFolderCommand.RaiseCanExecuteChanged();
            CopyToOtherPaneCommand.RaiseCanExecuteChanged();
            ClearChecksCommand.RaiseCanExecuteChanged();
            ComputeHashCommand.RaiseCanExecuteChanged();
            SplitFileCommand.RaiseCanExecuteChanged();
            CombineFilesCommand.RaiseCanExecuteChanged();
            CopyPathCommand.RaiseCanExecuteChanged();
            OpenInExplorerCommand.RaiseCanExecuteChanged();
        }

        private bool CanAddToArchive()
        {
            if (ActivePane.IsInsideArchive)
                return false;
            return ActivePane.GetActionTargets().Count > 0;
        }

        private void AddToArchive()
        {
            var targets = ActivePane.GetActionTargets();
            if (targets.Count == 0 || ActivePane.IsInsideArchive)
                return;

            var sourcePaths = targets.Select(x => x.FullPath).ToList();
            var baseName = targets.Count == 1
                ? Path.GetFileNameWithoutExtension(targets[0].Name)
                : new DirectoryInfo(ActivePane.CurrentPhysicalDirectory).Name;
            if (string.IsNullOrWhiteSpace(baseName))
                baseName = "Archive";

            var ext = _settings.DefaultCompressFormat.TrimStart('.').ToLowerInvariant();
            var defaultArchive = Path.Combine(ActivePane.CurrentPhysicalDirectory, $"{baseName}.{ext}");

            var options = _ui.ShowCompressDialog(sourcePaths, defaultArchive);
            if (options == null)
                return;

            var ok = _ui.RunProgressOperation($"正在压缩为 {Path.GetFileName(options.ArchivePath)}", async (progress, ct) =>
            {
                var res = await _engine.CompressAsync(options, progress, ct);
                return (res.Success, res.Success ? $"压缩成功：{options.ArchivePath}" : res.ErrorOutput + "\n" + res.Output);
            });

            if (ok)
            {
                GlobalStatusText = $"已创建压缩包：{Path.GetFileName(options.ArchivePath)}";
                _ = ActivePane.RefreshAsync();
            }
        }

        private bool CanExtract()
        {
            if (ActivePane.IsInsideArchive)
                return true;
            return ActivePane.GetActionTargets().Any(x => x.IsArchive);
        }

        private void ExtractSelected()
        {
            if (ActivePane.IsInsideArchive)
            {
                var selected = ActivePane.GetActionTargets().Select(x => x.FullPath).ToList();
                var defaultOut = Path.Combine(
                    ActivePane.CurrentPhysicalDirectory,
                    Path.GetFileNameWithoutExtension(ActivePane.CurrentArchivePath));

                var opts = _ui.ShowExtractDialog(ActivePane.CurrentArchivePath, defaultOut, ActivePane.CurrentArchivePassword, selected);
                if (opts == null)
                    return;

                RunExtractWithOptions(opts);
                return;
            }

            var archives = ActivePane.GetActionTargets().Where(x => x.IsArchive).ToList();
            if (archives.Count == 0)
                return;

            var first = archives[0];
            var suggestedOut = Path.Combine(
                ActivePane.CurrentPhysicalDirectory,
                Path.GetFileNameWithoutExtension(first.Name));

            var extractOpts = _ui.ShowExtractDialog(first.FullPath, suggestedOut, null, Array.Empty<string>());
            if (extractOpts == null)
                return;

            RunExtractWithOptions(extractOpts);
        }

        private void ExtractHere()
        {
            if (ActivePane.IsInsideArchive)
            {
                var selected = ActivePane.GetActionTargets().Select(x => x.FullPath).ToList();
                var dest = Path.Combine(ActivePane.CurrentPhysicalDirectory, Path.GetFileNameWithoutExtension(ActivePane.CurrentArchivePath));
                RunExtractWithOptions(new ExtractOptions
                {
                    ArchivePath = ActivePane.CurrentArchivePath,
                    OutputDirectory = dest,
                    PreservePaths = true,
                    Overwrite = OverwriteMode.AutoRenameExtracting,
                    Password = ActivePane.CurrentArchivePassword,
                    InternalPaths = selected
                });
                return;
            }

            var archives = ActivePane.GetActionTargets().Where(x => x.IsArchive).ToList();
            foreach (var arc in archives)
            {
                var dest = Path.Combine(ActivePane.CurrentPhysicalDirectory, Path.GetFileNameWithoutExtension(arc.Name));
                RunExtractWithOptions(new ExtractOptions
                {
                    ArchivePath = arc.FullPath,
                    OutputDirectory = dest,
                    PreservePaths = true,
                    Overwrite = OverwriteMode.AutoRenameExtracting
                });
            }
        }

        private void RunExtractWithOptions(ExtractOptions options)
        {
            var ok = _ui.RunProgressOperation($"正在解压 {Path.GetFileName(options.ArchivePath)}", async (progress, ct) =>
            {
                var res = await _engine.ExtractAsync(options, progress, ct);
                return (res.Success, res.Success ? $"已解压至：{options.OutputDirectory}" : res.ErrorOutput + "\n" + res.Output);
            });

            if (ok)
            {
                GlobalStatusText = $"解压完成：{options.OutputDirectory}";
                if (_settings.OpenOutputFolderAfterExtract)
                    _ui.OpenFolderInShell(options.OutputDirectory);
                if (!ActivePane.IsInsideArchive)
                    _ = ActivePane.RefreshAsync();
            }
        }

        private bool CanTestArchive() =>
            ActivePane.IsInsideArchive || ActivePane.GetActionTargets().Any(x => x.IsArchive);

        private void TestSelectedArchive()
        {
            string? archivePath = null;
            string? pwd = null;
            if (ActivePane.IsInsideArchive)
            {
                archivePath = ActivePane.CurrentArchivePath;
                pwd = ActivePane.CurrentArchivePassword;
            }
            else
            {
                archivePath = ActivePane.GetActionTargets().FirstOrDefault(x => x.IsArchive)?.FullPath;
            }

            if (string.IsNullOrEmpty(archivePath))
                return;

            _ui.RunProgressOperation($"正在检验完整性：{Path.GetFileName(archivePath)}", async (progress, ct) =>
            {
                var res = await _engine.TestArchiveAsync(archivePath, pwd, progress, ct);
                if (!res.Success && res.RequiresPassword)
                {
                    return (false, "该压缩包已加密。请双击打开输入密码后再执行测试，或在解压时提供密码。");
                }
                return (res.Success, res.Output + (string.IsNullOrWhiteSpace(res.ErrorOutput) ? string.Empty : "\n" + res.ErrorOutput));
            });
        }

        private async void DeleteSelected()
        {
            var targets = ActivePane.GetActionTargets();
            if (targets.Count == 0)
                return;

            var label = targets.Count == 1 ? $"「{targets[0].Name}」" : $"这 {targets.Count} 个项目";
            if (!_ui.Confirm("确认删除", $"确定要永久删除 {label} 吗？"))
                return;

            if (ActivePane.IsInsideArchive)
            {
                var paths = targets.Select(x => x.FullPath).ToList();
                var ok = _ui.RunProgressOperation("正在从压缩包中删除条目", async (progress, ct) =>
                {
                    var res = await _engine.DeleteFromArchiveAsync(ActivePane.CurrentArchivePath, paths, ActivePane.CurrentArchivePassword, progress, ct);
                    return (res.Success, res.Success ? "已从压缩包中移除选定项。" : res.ErrorOutput + "\n" + res.Output);
                });

                if (ok)
                    await ActivePane.RefreshAsync();
                return;
            }

            try
            {
                foreach (var t in targets)
                {
                    if (t.IsFolder)
                        Directory.Delete(t.FullPath, recursive: true);
                    else
                        File.Delete(t.FullPath);
                }
                await ActivePane.RefreshAsync();
            }
            catch (Exception ex)
            {
                _ui.ShowWarning("删除失败", ex.Message);
            }
        }

        private async void RenameSelected()
        {
            var target = ActivePane.GetActionTargets().FirstOrDefault();
            if (target == null)
                return;

            var newName = _ui.PromptText("重命名", $"将「{target.Name}」重命名为：", target.Name);
            if (string.IsNullOrWhiteSpace(newName) || newName == target.Name)
                return;

            if (ActivePane.IsInsideArchive)
            {
                var slash = target.FullPath.LastIndexOf('/');
                var newInternal = slash >= 0 ? $"{target.FullPath[..slash]}/{newName}" : newName;
                var res = await _engine.RenameInArchiveAsync(ActivePane.CurrentArchivePath, target.FullPath, newInternal, ActivePane.CurrentArchivePassword);
                if (!res.Success)
                {
                    _ui.ShowWarning("压缩包内重命名失败", res.ErrorOutput + "\n" + res.Output);
                    return;
                }
                await ActivePane.RefreshAsync();
                return;
            }

            try
            {
                var parent = Path.GetDirectoryName(target.FullPath) ?? ActivePane.CurrentPhysicalDirectory;
                var dest = Path.Combine(parent, newName);
                if (target.IsFolder)
                    Directory.Move(target.FullPath, dest);
                else
                    File.Move(target.FullPath, dest);
                await ActivePane.RefreshAsync();
            }
            catch (Exception ex)
            {
                _ui.ShowWarning("重命名失败", ex.Message);
            }
        }

        private async void CreateNewFolder()
        {
            if (ActivePane.IsInsideArchive)
                return;

            var name = _ui.PromptText("新建文件夹", "请输入文件夹名称：", "新建文件夹");
            if (string.IsNullOrWhiteSpace(name))
                return;

            try
            {
                var dir = Path.Combine(ActivePane.CurrentPhysicalDirectory, name.Trim());
                Directory.CreateDirectory(dir);
                await ActivePane.RefreshAsync();
            }
            catch (Exception ex)
            {
                _ui.ShowWarning("创建失败", ex.Message);
            }
        }

        private async void CopyToOtherPane()
        {
            if (!IsDualPane)
                return;

            var sourcePane = ActivePane;
            var destPane = ReferenceEquals(ActivePane, LeftPane) ? RightPane : LeftPane;
            if (destPane.IsInsideArchive)
            {
                _ui.ShowInfo("提示", "目标面板正位于压缩包内部。请先在目标面板返回到具体磁盘目录后再执行提取或复制。");
                return;
            }

            var targets = sourcePane.GetActionTargets();
            if (targets.Count == 0)
                return;

            if (sourcePane.IsInsideArchive)
            {
                RunExtractWithOptions(new ExtractOptions
                {
                    ArchivePath = sourcePane.CurrentArchivePath,
                    OutputDirectory = destPane.CurrentPhysicalDirectory,
                    PreservePaths = true,
                    Overwrite = OverwriteMode.AutoRenameExtracting,
                    Password = sourcePane.CurrentArchivePassword,
                    InternalPaths = targets.Select(x => x.FullPath).ToList()
                });
                await destPane.RefreshAsync();
                return;
            }

            var destDir = destPane.CurrentPhysicalDirectory;
            var ok = _ui.RunProgressOperation("正在复制到对侧面板目录", async (progress, ct) =>
            {
                await Task.Run(() =>
                {
                    for (var i = 0; i < targets.Count; i++)
                    {
                        ct.ThrowIfCancellationRequested();
                        var t = targets[i];
                        var targetDest = Path.Combine(destDir, t.Name);
                        progress.Report(new ProgressUpdate
                        {
                            Percent = (i + 1) * 100 / targets.Count,
                            CurrentItem = t.Name,
                            StatusLine = $"正在复制 {t.Name}..."
                        });

                        if (t.IsFolder)
                            CopyDirectoryRecursive(t.FullPath, targetDest);
                        else
                            File.Copy(t.FullPath, targetDest, overwrite: true);
                    }
                }, ct);
                return (true, $"已复制 {targets.Count} 项至 {destDir}");
            });

            if (ok)
                await destPane.RefreshAsync();
        }

        private bool CanComputeHash() =>
            ActivePane.IsInsideArchive || ActivePane.GetActionTargets().Count > 0;

        private void ComputeHashes()
        {
            if (ActivePane.IsInsideArchive)
            {
                _ui.ShowHashDialog(new[] { ActivePane.CurrentArchivePath });
                return;
            }

            var paths = ActivePane.GetActionTargets().Select(x => x.FullPath).ToList();
            if (paths.Count > 0)
                _ui.ShowHashDialog(paths);
        }

        private bool CanSplitFile()
        {
            if (ActivePane.IsInsideArchive)
                return false;
            var targets = ActivePane.GetActionTargets();
            return targets.Count == 1 && !targets[0].IsFolder;
        }

        private void SplitSelectedFile()
        {
            var t = ActivePane.GetActionTargets().FirstOrDefault();
            if (t != null && !t.IsFolder && !ActivePane.IsInsideArchive)
            {
                _ui.ShowSplitCombineDialog(t.FullPath, isCombineMode: false);
                _ = ActivePane.RefreshAsync();
            }
        }

        private bool CanCombineFiles()
        {
            if (ActivePane.IsInsideArchive)
                return false;
            var targets = ActivePane.GetActionTargets();
            return targets.Count == 1 && targets[0].Name.EndsWith(".001", StringComparison.OrdinalIgnoreCase);
        }

        private void CombineSelectedFiles()
        {
            var t = ActivePane.GetActionTargets().FirstOrDefault();
            if (t != null && !ActivePane.IsInsideArchive)
            {
                _ui.ShowSplitCombineDialog(t.FullPath, isCombineMode: true);
                _ = ActivePane.RefreshAsync();
            }
        }

        private void ShowArchiveInfo()
        {
            if (ActivePane.IsInsideArchive && ActivePane.CurrentArchiveTree != null)
            {
                _ui.ShowArchiveInfoDialog(ActivePane.CurrentArchiveTree.Header, null);
                return;
            }

            var selected = ActivePane.GetActionTargets().FirstOrDefault(x => x.IsArchive);
            if (selected != null)
            {
                _ = ShowHeaderForArchiveAsync(selected.FullPath);
                return;
            }

            ShowEngineCodecs();
        }

        private async Task ShowHeaderForArchiveAsync(string archivePath)
        {
            var (res, tree) = await _engine.ListArchiveAsync(archivePath);
            if (res.Success && tree != null)
                _ui.ShowArchiveInfoDialog(tree.Header, null);
            else
                _ui.ShowWarning("读取归档信息失败", res.ErrorOutput + "\n" + res.Output);
        }

        private async void ShowEngineCodecs()
        {
            var res = await _engine.GetCodecInfoAsync();
            _ui.ShowArchiveInfoDialog(null, res.Output);
        }

        private void OpenArchiveViaPicker()
        {
            var file = _ui.PickOpenArchive();
            if (!string.IsNullOrEmpty(file))
                _ = ActivePane.NavigateAsync(file, pushHistory: true);
        }

        private void OpenInExplorer()
        {
            var target = ActivePane.GetActionTargets().FirstOrDefault();
            var dir = ActivePane.CurrentPhysicalDirectory;
            try
            {
                if (!ActivePane.IsInsideArchive && target != null && File.Exists(target.FullPath))
                    Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{target.FullPath}\"") { UseShellExecute = true });
                else if (Directory.Exists(dir))
                    Process.Start(new ProcessStartInfo("explorer.exe", $"\"{dir}\"") { UseShellExecute = true });
            }
            catch
            {
            }
        }

        private void CopySelectedPaths()
        {
            var lines = ActivePane.GetActionTargets().Select(x => x.FullPath).ToList();
            if (lines.Count > 0)
            {
                _ui.CopyText(string.Join(Environment.NewLine, lines));
                GlobalStatusText = $"已复制 {lines.Count} 条路径";
            }
        }

        private void CycleTheme()
        {
            var next = WpfThemeManager.CycleThemeMode();
            _settings.ThemeMode = next;
            _settings.Save();
            OnPropertyChanged(nameof(ThemeModeLabel));
        }

        private void OpenSettings()
        {
            if (_ui.ShowSettingsDialog())
            {
                OnPropertyChanged(nameof(ThemeModeLabel));
                _ = LeftPane.RefreshAsync();
                if (IsDualPane)
                    _ = RightPane.RefreshAsync();
            }
            else
            {
                OnPropertyChanged(nameof(ThemeModeLabel));
            }
        }

        private static void CopyDirectoryRecursive(string sourceDir, string destinationDir)
        {
            Directory.CreateDirectory(destinationDir);
            foreach (var file in Directory.GetFiles(sourceDir))
                File.Copy(file, Path.Combine(destinationDir, Path.GetFileName(file)), overwrite: true);
            foreach (var sub in Directory.GetDirectories(sourceDir))
                CopyDirectoryRecursive(sub, Path.Combine(destinationDir, Path.GetFileName(sub)));
        }
    }
}
