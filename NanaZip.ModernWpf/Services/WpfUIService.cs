using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Win32;
using NanaZip.ModernWpf.ViewModels;
using NanaZip.ModernWpf.Views;

namespace NanaZip.ModernWpf.Services
{
    public sealed class WpfUIService : IUIService
    {
        private readonly NanaZipEngineService _engine;
        private readonly ModernSettings _settings;

        public WpfUIService(NanaZipEngineService engine, ModernSettings settings)
        {
            _engine = engine;
            _settings = settings;
        }

        public Window? OwnerWindow { get; set; }

        public void ShowInfo(string title, string message)
        {
            if (OwnerWindow != null)
                MessageBox.Show(OwnerWindow, message, title, MessageBoxButton.OK, MessageBoxImage.Information);
            else
                MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Information);
        }

        public void ShowWarning(string title, string message)
        {
            if (OwnerWindow != null)
                MessageBox.Show(OwnerWindow, message, title, MessageBoxButton.OK, MessageBoxImage.Warning);
            else
                MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        public bool Confirm(string title, string message)
        {
            var r = OwnerWindow != null
                ? MessageBox.Show(OwnerWindow, message, title, MessageBoxButton.YesNo, MessageBoxImage.Question)
                : MessageBox.Show(message, title, MessageBoxButton.YesNo, MessageBoxImage.Question);
            return r == MessageBoxResult.Yes;
        }

        public string? PromptText(string title, string label, string initialValue)
        {
            var dlg = new TextInputDialog(title, label, initialValue) { Owner = OwnerWindow };
            return dlg.ShowDialog() == true ? dlg.ResultText : null;
        }

        public string? PromptPassword(string prompt)
        {
            var dlg = new PasswordPromptDialog(prompt) { Owner = OwnerWindow };
            return dlg.ShowDialog() == true ? dlg.Password : null;
        }

        public string? PickSaveArchive(string defaultFileName)
        {
            var dlg = new SaveFileDialog
            {
                Title = "保存压缩包",
                FileName = defaultFileName,
                Filter = "7z (*.7z)|*.7z|ZIP (*.zip)|*.zip|所有文件 (*.*)|*.*",
                AddExtension = true
            };
            return dlg.ShowDialog(OwnerWindow) == true ? dlg.FileName : null;
        }

        public string? PickOpenArchive()
        {
            var dlg = new OpenFileDialog
            {
                Title = "打开压缩包或磁盘映像",
                Filter = "常见压缩格式 (*.7z;*.zip;*.rar;*.tar;*.gz;*.xz;*.zst;*.wim;*.iso)|*.7z;*.zip;*.rar;*.tar;*.gz;*.tgz;*.xz;*.txz;*.zst;*.tzst;*.wim;*.iso;*.cab;*.msi;*.apk;*.001|所有文件 (*.*)|*.*"
            };
            return dlg.ShowDialog(OwnerWindow) == true ? dlg.FileName : null;
        }

        public string? PickFolder(string title, string? initialDir = null)
        {
            var dlg = new OpenFolderDialog
            {
                Title = title,
                InitialDirectory = !string.IsNullOrEmpty(initialDir) && Directory.Exists(initialDir) ? initialDir : string.Empty
            };
            return dlg.ShowDialog(OwnerWindow) == true ? dlg.FolderName : null;
        }

        public void CopyText(string text)
        {
            try { Clipboard.SetText(text); }
            catch { }
        }

        public CompressOptions? ShowCompressDialog(IReadOnlyList<string> sourcePaths, string defaultOutputArchivePath)
        {
            var dlg = new CompressDialog(sourcePaths, defaultOutputArchivePath, _settings) { Owner = OwnerWindow };
            return dlg.ShowDialog() == true ? dlg.ResultOptions : null;
        }

        public ExtractOptions? ShowExtractDialog(
            string archivePath,
            string defaultOutputDir,
            string? knownPassword,
            IReadOnlyList<string> internalPaths)
        {
            var dlg = new ExtractDialog(archivePath, defaultOutputDir, knownPassword, internalPaths, _settings)
            {
                Owner = OwnerWindow
            };

            if (dlg.ShowDialog() != true || dlg.ResultOptions == null)
                return null;

            return dlg.ResultOptions;
        }

        public bool RunProgressOperation(
            string title,
            Func<IProgress<ProgressUpdate>, CancellationToken, Task<(bool Success, string Summary)>> operation)
        {
            var dlg = new OperationProgressDialog(title, operation) { Owner = OwnerWindow };
            return dlg.ShowDialog() == true;
        }

        public void OpenFolderInShell(string folderPath)
        {
            if (Directory.Exists(folderPath))
            {
                try { Process.Start(new ProcessStartInfo("explorer.exe", $"\"{folderPath}\"") { UseShellExecute = true }); }
                catch { }
            }
        }

        public void ShowHashDialog(IReadOnlyList<string> targetPaths)
        {
            var dlg = new HashDialog(_engine, targetPaths) { Owner = OwnerWindow };
            dlg.ShowDialog();
        }

        public void ShowBenchmarkDialog()
        {
            var dlg = new BenchmarkDialog(_engine) { Owner = OwnerWindow };
            dlg.ShowDialog();
        }

        public void ShowArchiveInfoDialog(ArchiveHeaderInfo? header, string? rawCodecsInfo)
        {
            var dlg = new ArchiveInfoDialog(header, rawCodecsInfo) { Owner = OwnerWindow };
            dlg.ShowDialog();
        }

        public void ShowSplitCombineDialog(string initialFilePath, bool isCombineMode)
        {
            var dlg = new SplitCombineDialog(_engine, initialFilePath, isCombineMode) { Owner = OwnerWindow };
            dlg.ShowDialog();
        }

        public bool ShowSettingsDialog()
        {
            var dlg = new SettingsDialog(_settings) { Owner = OwnerWindow };
            return dlg.ShowDialog() == true && dlg.RefreshFilesNeeded;
        }

        public void ShowAboutDialog()
        {
            var dlg = new AboutDialog { Owner = OwnerWindow };
            dlg.ShowDialog();
        }
    }
}
