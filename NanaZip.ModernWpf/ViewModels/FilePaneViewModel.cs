using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Data;
using System.Windows.Threading;
using NanaZip.ModernWpf.Services;

namespace NanaZip.ModernWpf.ViewModels
{
    public sealed class FilePaneViewModel : ObservableObject
    {
        private readonly object _itemsLock = new();
        private readonly NanaZipEngineService _engine;
        private readonly ModernSettings _settings;
        private readonly IUIService _ui;
        private readonly Stack<string> _backStack = new();
        private readonly Stack<string> _forwardStack = new();

        private string _currentLocation = string.Empty;
        private string _addressInputText = string.Empty;
        private ArchiveVirtualTree? _currentTree;
        private string _currentArchivePath = string.Empty;
        private string _archiveSubPath = string.Empty;
        private string? _archivePassword;
        private string _searchFilterText = string.Empty;
        private BrowserItemViewModel? _selectedItem;
        private bool _isLoading;
        private bool _isActivePane = true;
        private string _paneStatusText = "就绪";
        private int _checkedCount;
        private long _checkedSizeBytes;
        private CancellationTokenSource? _navCts;

        public FilePaneViewModel(NanaZipEngineService engine, ModernSettings settings, IUIService ui)
        {
            _engine = engine;
            _settings = settings;
            _ui = ui;

            BindingOperations.EnableCollectionSynchronization(Items, _itemsLock);
            BindingOperations.EnableCollectionSynchronization(Breadcrumbs, _itemsLock);

            var view = CollectionViewSource.GetDefaultView(Items);
            view.Filter = FilterItem;
            view.SortDescriptions.Add(new SortDescription(nameof(BrowserItemViewModel.SortGroupRank), ListSortDirection.Ascending));
            view.SortDescriptions.Add(new SortDescription(nameof(BrowserItemViewModel.Name), ListSortDirection.Ascending));
            FilteredView = view;

            GoBackCommand = new AsyncRelayCommand(GoBackAsync, () => CanGoBack);
            GoForwardCommand = new AsyncRelayCommand(GoForwardAsync, () => CanGoForward);
            GoUpCommand = new AsyncRelayCommand(GoUpAsync, () => CanGoUp);
            RefreshCommand = new AsyncRelayCommand(RefreshAsync);
            NavigateToCommand = new AsyncRelayCommand(p =>
            {
                if (p is string target && !string.IsNullOrWhiteSpace(target))
                    return NavigateAsync(target, pushHistory: true);
                return Task.CompletedTask;
            });
        }

        public ObservableCollection<BrowserItemViewModel> Items { get; } = new();
        public ObservableCollection<BreadcrumbSegment> Breadcrumbs { get; } = new();
        public ICollectionView FilteredView { get; }
        public MainViewModel? HostViewModel { get; set; }

        public bool IsActivePane
        {
            get => _isActivePane;
            set => SetProperty(ref _isActivePane, value);
        }

        public bool IsInsideArchive => _currentTree != null && !string.IsNullOrEmpty(_currentArchivePath);
        public string CurrentArchivePath => _currentArchivePath;
        public string ArchiveSubPath => _archiveSubPath;
        public ArchiveVirtualTree? CurrentArchiveTree => _currentTree;
        public string? CurrentArchivePassword => _archivePassword;

        public string CurrentLocation
        {
            get => _currentLocation;
            private set
            {
                if (SetProperty(ref _currentLocation, value))
                {
                    AddressInputText = value;
                    OnPropertyChanged(nameof(CurrentPhysicalDirectory));
                    OnPropertyChanged(nameof(SecondaryColumnHeader));
                    OnPropertyChanged(nameof(IsInsideArchive));
                }
            }
        }

        public string AddressInputText
        {
            get => _addressInputText;
            set => SetProperty(ref _addressInputText, value);
        }

        public string CurrentPhysicalDirectory => IsInsideArchive
            ? (Path.GetDirectoryName(_currentArchivePath) ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile))
            : CurrentLocation;

        public string SecondaryColumnHeader => IsInsideArchive ? "压缩后" : "类型";

        public string SearchFilterText
        {
            get => _searchFilterText;
            set
            {
                if (SetProperty(ref _searchFilterText, value))
                {
                    RefreshFilteredViewSafe();
                    UpdatePaneSummary();
                }
            }
        }

        public BrowserItemViewModel? SelectedItem
        {
            get => _selectedItem;
            set
            {
                if (SetProperty(ref _selectedItem, value))
                    SelectionChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public bool IsLoading
        {
            get => _isLoading;
            private set => SetProperty(ref _isLoading, value);
        }

        public string PaneStatusText
        {
            get => _paneStatusText;
            private set => SetProperty(ref _paneStatusText, value);
        }

        public int CheckedCount
        {
            get => _checkedCount;
            private set
            {
                if (SetProperty(ref _checkedCount, value))
                {
                    OnPropertyChanged(nameof(HasChecked));
                    SelectionChanged?.Invoke(this, EventArgs.Empty);
                }
            }
        }

        public long CheckedSizeBytes
        {
            get => _checkedSizeBytes;
            private set => SetProperty(ref _checkedSizeBytes, value);
        }

        public bool HasChecked => CheckedCount > 0;

        public bool CanGoBack => _backStack.Count > 0;
        public bool CanGoForward => _forwardStack.Count > 0;
        public bool CanGoUp
        {
            get
            {
                if (IsInsideArchive)
                    return true;
                if (string.IsNullOrEmpty(CurrentLocation))
                    return false;
                return Directory.GetParent(CurrentLocation) != null;
            }
        }

        public AsyncRelayCommand GoBackCommand { get; }
        public AsyncRelayCommand GoForwardCommand { get; }
        public AsyncRelayCommand GoUpCommand { get; }
        public AsyncRelayCommand RefreshCommand { get; }
        public AsyncRelayCommand NavigateToCommand { get; }

        public event EventHandler? SelectionChanged;
        public event EventHandler<string>? ArchiveOpened;

        public IReadOnlyList<BrowserItemViewModel> GetActionTargets()
        {
            var checkedItems = Items.Where(x => x.IsChecked).ToList();
            if (checkedItems.Count > 0)
                return checkedItems;
            return SelectedItem != null ? new[] { SelectedItem } : Array.Empty<BrowserItemViewModel>();
        }

        public void ClearChecks()
        {
            foreach (var item in Items)
                item.IsChecked = false;
        }

        public void SelectAllVisible()
        {
            foreach (var obj in FilteredView)
            {
                if (obj is BrowserItemViewModel item)
                    item.IsChecked = true;
            }
        }

        public void InvertSelectionVisible()
        {
            foreach (var obj in FilteredView)
            {
                if (obj is BrowserItemViewModel item)
                    item.IsChecked = !item.IsChecked;
            }
        }

        public void LoadDirectorySnapshot(string path, IReadOnlyList<BrowserItemViewModel> items)
        {
            _currentTree = null;
            _currentArchivePath = string.Empty;
            _archiveSubPath = string.Empty;
            _archivePassword = null;

            ApplyItems(items);
            CurrentLocation = path;
            RebuildBreadcrumbs();
            RaiseNavCommands();
            UpdatePaneSummary();
        }

        public async Task NavigateAsync(string target, bool pushHistory = true)
        {
            if (string.IsNullOrWhiteSpace(target))
                return;

            target = target.Trim().Trim('"');

            if (pushHistory && !string.IsNullOrEmpty(CurrentLocation) &&
                !string.Equals(CurrentLocation, target, StringComparison.OrdinalIgnoreCase))
            {
                _backStack.Push(CurrentLocation);
                _forwardStack.Clear();
            }

            // Virtual archive path format: "<archivePath>|sub/dir" OR a real archive file path
            var pipeIdx = target.IndexOf('|');
            if (pipeIdx > 0)
            {
                var arcPath = target[..pipeIdx];
                var subPath = target[(pipeIdx + 1)..];
                await OpenArchiveAtAsync(arcPath, subPath);
                return;
            }

            if (File.Exists(target) && NanaZipEngineService.IsSupportedArchiveFile(target))
            {
                await OpenArchiveAtAsync(target, string.Empty);
                return;
            }

            if (Directory.Exists(target))
            {
                await LoadPhysicalDirectoryAsync(target);
                return;
            }

            _ui.ShowWarning("路径不存在", $"找不到目录或压缩包：\n{target}");
        }

        public Task OpenItemAsync(BrowserItemViewModel item)
        {
            if (IsInsideArchive)
            {
                if (item.IsFolder)
                    return OpenArchiveAtAsync(_currentArchivePath, item.FullPath);

                // Extract single item to temp and launch default viewer cleanly
                return PreviewArchiveItemAsync(item);
            }

            if (item.IsFolder || item.IsArchive)
                return NavigateAsync(item.FullPath, pushHistory: true);

            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(item.FullPath)
                {
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                _ui.ShowWarning("无法打开文件", ex.Message);
            }
            return Task.CompletedTask;
        }

        public Task GoBackAsync()
        {
            if (_backStack.Count == 0)
                return Task.CompletedTask;

            var prev = _backStack.Pop();
            if (!string.IsNullOrEmpty(CurrentLocation))
                _forwardStack.Push(CurrentLocation);

            return NavigateAsync(prev, pushHistory: false);
        }

        public Task GoForwardAsync()
        {
            if (_forwardStack.Count == 0)
                return Task.CompletedTask;

            var next = _forwardStack.Pop();
            if (!string.IsNullOrEmpty(CurrentLocation))
                _backStack.Push(CurrentLocation);

            return NavigateAsync(next, pushHistory: false);
        }

        public Task GoUpAsync()
        {
            if (IsInsideArchive)
            {
                var norm = ArchiveVirtualTree.NormalizeArchiveFolder(_archiveSubPath);
                if (string.IsNullOrEmpty(norm))
                {
                    var parentDir = Path.GetDirectoryName(_currentArchivePath)
                                    ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                    return NavigateAsync(parentDir, pushHistory: true);
                }

                var slash = norm.LastIndexOf('/');
                var parentArcSub = slash >= 0 ? norm[..slash] : string.Empty;
                return NavigateAsync(FormatArchiveLocation(_currentArchivePath, parentArcSub), pushHistory: true);
            }

            var parent = Directory.GetParent(CurrentLocation);
            return parent != null ? NavigateAsync(parent.FullName, pushHistory: true) : Task.CompletedTask;
        }

        public async Task RefreshAsync()
        {
            if (IsInsideArchive)
            {
                _currentTree = null;
                await OpenArchiveAtAsync(_currentArchivePath, _archiveSubPath);
            }
            else if (!string.IsNullOrEmpty(CurrentLocation))
            {
                await LoadPhysicalDirectoryAsync(CurrentLocation);
            }
        }

        private async Task LoadPhysicalDirectoryAsync(string directoryPath)
        {
            _navCts?.Cancel();
            _navCts = new CancellationTokenSource();
            var ct = _navCts.Token;

            IsLoading = true;
            PaneStatusText = "正在读取目录...";

            try
            {
                var showHidden = _settings.ShowHiddenFiles;
                var list = await Task.Run(() =>
                {
                    var dirInfo = new DirectoryInfo(directoryPath);
                    var buffer = new List<BrowserItemViewModel>(128);

                    foreach (var sub in dirInfo.EnumerateDirectories())
                    {
                        ct.ThrowIfCancellationRequested();
                        if (!showHidden && (sub.Attributes & FileAttributes.Hidden) != 0)
                            continue;

                        buffer.Add(new BrowserItemViewModel
                        {
                            Name = sub.Name,
                            FullPath = sub.FullName,
                            IsFromArchive = false,
                            Kind = ItemKind.Folder,
                            Size = 0,
                            Modified = sub.LastWriteTime,
                            Attributes = FormatAttributes(sub.Attributes),
                            TypeLabel = "文件夹"
                        });
                    }

                    foreach (var file in dirInfo.EnumerateFiles())
                    {
                        ct.ThrowIfCancellationRequested();
                        if (!showHidden && (file.Attributes & FileAttributes.Hidden) != 0)
                            continue;

                        var isArchive = NanaZipEngineService.IsSupportedArchiveFile(file.FullName);
                        buffer.Add(new BrowserItemViewModel
                        {
                            Name = file.Name,
                            FullPath = file.FullName,
                            IsFromArchive = false,
                            Kind = isArchive ? ItemKind.Archive : ItemKind.File,
                            Size = file.Length,
                            Modified = file.LastWriteTime,
                            Attributes = FormatAttributes(file.Attributes),
                            TypeLabel = BrowserItemViewModel.DescribeFileExtension(file.Extension)
                        });
                    }

                    return buffer;
                }, ct);

                if (ct.IsCancellationRequested)
                    return;

                _currentTree = null;
                _currentArchivePath = string.Empty;
                _archiveSubPath = string.Empty;
                _archivePassword = null;

                ApplyItems(list);
                CurrentLocation = Path.GetFullPath(directoryPath);
                _settings.LastDirectory = CurrentLocation;
                RebuildBreadcrumbs();
                RaiseNavCommands();
                UpdatePaneSummary();
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                PaneStatusText = $"无法访问目录：{ex.Message}";
            }
            finally
            {
                IsLoading = false;
            }
        }

        private async Task OpenArchiveAtAsync(string archivePath, string subPath)
        {
            _navCts?.Cancel();
            _navCts = new CancellationTokenSource();
            var ct = _navCts.Token;

            var normalizedSub = ArchiveVirtualTree.NormalizeArchiveFolder(subPath);
            var needReload = _currentTree == null || !string.Equals(_currentArchivePath, archivePath, StringComparison.OrdinalIgnoreCase);

            if (needReload)
            {
                IsLoading = true;
                PaneStatusText = $"正在解析压缩包 {Path.GetFileName(archivePath)}...";
                try
                {
                    var password = _archivePassword;
                    var (res, tree) = await _engine.ListArchiveAsync(archivePath, password, ct);

                    if (!res.Success && res.RequiresPassword)
                    {
                        password = _ui.PromptPassword($"需要密码才能打开「{Path.GetFileName(archivePath)}」");
                        if (password == null)
                        {
                            IsLoading = false;
                            return;
                        }
                        (res, tree) = await _engine.ListArchiveAsync(archivePath, password, ct);
                    }

                    if (!res.Success || tree == null)
                    {
                        _ui.ShowWarning("打开压缩包失败", string.IsNullOrWhiteSpace(res.ErrorOutput) ? res.Output : res.ErrorOutput);
                        UpdatePaneSummary();
                        return;
                    }

                    _currentTree = tree;
                    _currentArchivePath = archivePath;
                    _archivePassword = password;
                    ArchiveOpened?.Invoke(this, archivePath);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                finally
                {
                    IsLoading = false;
                }
            }

            _archiveSubPath = normalizedSub;
            var children = _currentTree!.GetChildren(normalizedSub);
            var vms = children.Select(x => new BrowserItemViewModel
            {
                Name = x.Name,
                FullPath = x.FullPath,
                IsFromArchive = true,
                Kind = x.IsFolder
                    ? ItemKind.Folder
                    : (NanaZipEngineService.IsSupportedArchiveFile(x.Name) ? ItemKind.Archive : ItemKind.File),
                Size = x.Size,
                PackedSize = x.PackedSize,
                Modified = x.Modified,
                Attributes = x.Attributes,
                Crc = x.Crc,
                Method = x.Method,
                Encrypted = x.Encrypted
            }).ToList();

            ApplyItems(vms);
            CurrentLocation = FormatArchiveLocation(archivePath, normalizedSub);
            RebuildBreadcrumbs();
            RaiseNavCommands();
            UpdatePaneSummary();
        }

        private async Task PreviewArchiveItemAsync(BrowserItemViewModel item)
        {
            var tempRoot = Path.Combine(Path.GetTempPath(), "NanaZipModernPreview", Guid.NewGuid().ToString("N")[..8]);
            Directory.CreateDirectory(tempRoot);

            var res = await _engine.ExtractAsync(new ExtractOptions
            {
                ArchivePath = _currentArchivePath,
                OutputDirectory = tempRoot,
                PreservePaths = true,
                Overwrite = OverwriteMode.AskOrOverwriteAll,
                Password = _archivePassword,
                InternalPaths = new[] { item.FullPath }
            });

            if (!res.Success)
            {
                _ui.ShowWarning("预览提取失败", res.ErrorOutput);
                return;
            }

            var extracted = Path.Combine(tempRoot, item.FullPath.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(extracted))
            {
                try
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(extracted) { UseShellExecute = true });
                }
                catch (Exception ex)
                {
                    _ui.ShowWarning("打开预览文件失败", ex.Message);
                }
            }
        }

        private void ApplyItems(IEnumerable<BrowserItemViewModel> newItems)
        {
            lock (_itemsLock)
            {
                foreach (var old in Items)
                    old.CheckedChanged -= OnItemCheckedChanged;

                Items.Clear();
                foreach (var item in newItems)
                {
                    item.CheckedChanged += OnItemCheckedChanged;
                    Items.Add(item);
                }
            }

            RefreshFilteredViewSafe();
            RecalculateChecked();
        }

        private void RefreshFilteredViewSafe()
        {
            if (FilteredView is not DispatcherObject dispObj || dispObj.CheckAccess())
                FilteredView.Refresh();
        }

        private void OnItemCheckedChanged(object? sender, EventArgs e)
        {
            RecalculateChecked();
        }

        private void RecalculateChecked()
        {
            var cnt = 0;
            long bytes = 0;
            lock (_itemsLock)
            {
                foreach (var item in Items)
                {
                    if (!item.IsChecked) continue;
                    cnt++;
                    bytes += item.Size;
                }
            }
            CheckedCount = cnt;
            CheckedSizeBytes = bytes;
        }

        private void UpdatePaneSummary()
        {
            List<BrowserItemViewModel> visible;
            lock (_itemsLock)
            {
                visible = string.IsNullOrWhiteSpace(SearchFilterText)
                    ? Items.ToList()
                    : Items.Where(x => FilterItem(x)).ToList();
            }

            var totalBytes = visible.Sum(x => x.Size);
            if (IsInsideArchive && _currentTree != null)
            {
                var hdr = _currentTree.Header;
                var typeInfo = string.IsNullOrEmpty(hdr.Type) ? "Archive" : hdr.Type;
                PaneStatusText = $"{typeInfo} 归档视图 · {visible.Count} 项 ({NanaZipEngineService.FormatBytes(totalBytes)})";
            }
            else
            {
                PaneStatusText = $"{visible.Count} 项 · {NanaZipEngineService.FormatBytes(totalBytes)}";
            }
        }

        private bool FilterItem(object obj)
        {
            if (obj is not BrowserItemViewModel item)
                return false;

            if (string.IsNullOrWhiteSpace(SearchFilterText))
                return true;

            var q = SearchFilterText.Trim();
            return item.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
                   || item.TypeLabel.Contains(q, StringComparison.OrdinalIgnoreCase)
                   || item.Method.Contains(q, StringComparison.OrdinalIgnoreCase);
        }

        private void RebuildBreadcrumbs()
        {
            lock (_itemsLock)
            {
                Breadcrumbs.Clear();
                if (IsInsideArchive)
                {
                    var parentDir = Path.GetDirectoryName(_currentArchivePath);
                    if (!string.IsNullOrEmpty(parentDir))
                        BuildPhysicalSegments(parentDir, markLast: false);

                    var subParts = string.IsNullOrEmpty(_archiveSubPath)
                        ? Array.Empty<string>()
                        : _archiveSubPath.Split('/', StringSplitOptions.RemoveEmptyEntries);

                    Breadcrumbs.Add(new BreadcrumbSegment
                    {
                        Title = Path.GetFileName(_currentArchivePath),
                        NavigationTarget = FormatArchiveLocation(_currentArchivePath, string.Empty),
                        IsArchiveRoot = true,
                        IsLast = subParts.Length == 0
                    });

                    var accum = string.Empty;
                    for (var i = 0; i < subParts.Length; i++)
                    {
                        accum = string.IsNullOrEmpty(accum) ? subParts[i] : $"{accum}/{subParts[i]}";
                        Breadcrumbs.Add(new BreadcrumbSegment
                        {
                            Title = subParts[i],
                            NavigationTarget = FormatArchiveLocation(_currentArchivePath, accum),
                            IsArchiveRoot = false,
                            IsLast = i == subParts.Length - 1
                        });
                    }
                }
                else if (!string.IsNullOrEmpty(CurrentLocation))
                {
                    BuildPhysicalSegments(CurrentLocation, markLast: true);
                }
            }
        }

        private void BuildPhysicalSegments(string path, bool markLast)
        {
            var root = Path.GetPathRoot(path) ?? string.Empty;
            var parts = new List<(string Label, string Full)>();
            var cur = new DirectoryInfo(path);
            while (cur.Parent != null)
            {
                parts.Add((cur.Name, cur.FullName));
                cur = cur.Parent;
            }
            parts.Reverse();

            Breadcrumbs.Add(new BreadcrumbSegment
            {
                Title = root.TrimEnd('\\'),
                NavigationTarget = root,
                IsLast = markLast && parts.Count == 0
            });

            var keepTailCount = markLast ? 2 : 0;
            if (parts.Count > keepTailCount + 1)
            {
                var collapseIdx = parts.Count - keepTailCount - 1;
                Breadcrumbs.Add(new BreadcrumbSegment
                {
                    Title = "…",
                    NavigationTarget = parts[collapseIdx].Full,
                    IsLast = false
                });
                parts = parts.Skip(parts.Count - keepTailCount).ToList();
            }

            for (var i = 0; i < parts.Count; i++)
            {
                Breadcrumbs.Add(new BreadcrumbSegment
                {
                    Title = parts[i].Label,
                    NavigationTarget = parts[i].Full,
                    IsLast = markLast && i == parts.Count - 1
                });
            }
        }

        private void RaiseNavCommands()
        {
            OnPropertyChanged(nameof(CanGoBack));
            OnPropertyChanged(nameof(CanGoForward));
            OnPropertyChanged(nameof(CanGoUp));
            GoBackCommand.RaiseCanExecuteChanged();
            GoForwardCommand.RaiseCanExecuteChanged();
            GoUpCommand.RaiseCanExecuteChanged();
        }

        private static string FormatArchiveLocation(string archivePath, string subPath) =>
            string.IsNullOrEmpty(subPath) ? archivePath : $"{archivePath}|{subPath}";

        private static string FormatAttributes(FileAttributes attr)
        {
            var chars = new char[4];
            chars[0] = (attr & FileAttributes.ReadOnly) != 0 ? 'R' : '-';
            chars[1] = (attr & FileAttributes.Hidden) != 0 ? 'H' : '-';
            chars[2] = (attr & FileAttributes.System) != 0 ? 'S' : '-';
            chars[3] = (attr & FileAttributes.Archive) != 0 ? 'A' : '-';
            return new string(chars);
        }
    }
}
