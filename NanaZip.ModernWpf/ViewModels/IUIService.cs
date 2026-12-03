using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NanaZip.ModernWpf.Services;

namespace NanaZip.ModernWpf.ViewModels
{
    public interface IUIService
    {
        void ShowInfo(string title, string message);
        void ShowWarning(string title, string message);
        bool Confirm(string title, string message);
        string? PromptText(string title, string label, string initialValue);
        string? PromptPassword(string prompt);
        string? PickSaveArchive(string defaultFileName);
        string? PickOpenArchive();
        string? PickFolder(string title, string? initialDir = null);
        void CopyText(string text);
        CompressOptions? ShowCompressDialog(IReadOnlyList<string> sourcePaths, string defaultOutputArchivePath);
        ExtractOptions? ShowExtractDialog(string archivePath, string defaultOutputDir, string? knownPassword, IReadOnlyList<string> internalPaths);
        bool RunProgressOperation(string title, Func<IProgress<ProgressUpdate>, CancellationToken, Task<(bool Success, string Summary)>> operation);
        void ShowHashDialog(IReadOnlyList<string> targetPaths);
        void ShowBenchmarkDialog();
        void ShowArchiveInfoDialog(ArchiveHeaderInfo? header, string? rawCodecsInfo);
        void ShowSplitCombineDialog(string initialFilePath, bool isCombineMode);
        bool ShowSettingsDialog();
        void ShowAboutDialog();
        void OpenFolderInShell(string folderPath);
    }
}
