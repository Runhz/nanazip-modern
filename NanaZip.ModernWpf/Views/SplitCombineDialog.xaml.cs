using System;
using System.IO;
using System.Threading;
using System.Windows;
using Microsoft.Win32;
using NanaZip.ModernWpf.Services;

namespace NanaZip.ModernWpf.Views
{
    public partial class SplitCombineDialog : Window
    {
        private readonly NanaZipEngineService _engine;
        private readonly string _sourceFile;
        private readonly bool _isCombine;
        private readonly CancellationTokenSource _cts = new();

        public SplitCombineDialog(NanaZipEngineService engine, string sourceFile, bool isCombineMode)
        {
            InitializeComponent();
            _engine = engine;
            _sourceFile = sourceFile;
            _isCombine = isCombineMode;
            WpfThemeManager.AttachWindow(this);

            SourcePathText.Text = sourceFile;

            if (_isCombine)
            {
                ModeTitle.Text = "合并分卷文件 (.001 + .002 + ...)";
                TargetLabel.Text = "合并后的输出文件名";
                VolumePanel.Visibility = Visibility.Collapsed;
                var dir = Path.GetDirectoryName(sourceFile) ?? string.Empty;
                var name = Path.GetFileNameWithoutExtension(sourceFile);
                TargetBox.Text = Path.Combine(dir, name);
            }
            else
            {
                ModeTitle.Text = "分割文件为多个连续分卷";
                TargetLabel.Text = "分卷输出目录";
                TargetBox.Text = Path.GetDirectoryName(sourceFile) ?? string.Empty;
            }

            Closed += (_, _) => _cts.Cancel();
        }

        private void Browse_Click(object sender, RoutedEventArgs e)
        {
            if (_isCombine)
            {
                var dlg = new SaveFileDialog
                {
                    Title = "选择合并输出文件名",
                    FileName = Path.GetFileName(TargetBox.Text),
                    InitialDirectory = Path.GetDirectoryName(TargetBox.Text) ?? string.Empty
                };
                if (dlg.ShowDialog(this) == true)
                    TargetBox.Text = dlg.FileName;
            }
            else
            {
                var dlg = new OpenFolderDialog
                {
                    Title = "选择分卷输出文件夹",
                    InitialDirectory = Directory.Exists(TargetBox.Text) ? TargetBox.Text : string.Empty
                };
                if (dlg.ShowDialog(this) == true)
                    TargetBox.Text = dlg.FolderName;
            }
        }

        private async void Run_Click(object sender, RoutedEventArgs e)
        {
            var dest = TargetBox.Text.Trim();
            if (string.IsNullOrEmpty(dest))
                return;

            RunBtn.IsEnabled = false;
            Progress.Visibility = Visibility.Visible;
            var progress = new Progress<ProgressUpdate>(p =>
            {
                if (p.Percent >= 0)
                    Progress.Value = p.Percent;
            });

            try
            {
                if (_isCombine)
                {
                    await _engine.CombineFilesAsync(_sourceFile, dest, progress, _cts.Token);
                    MessageBox.Show(this, $"合并完成：\n{dest}", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    var volBytes = ParseVolumeBytes(VolumeCombo.Text);
                    await _engine.SplitFileAsync(_sourceFile, dest, volBytes, progress, _cts.Token);
                    MessageBox.Show(this, $"分割完成，分卷已保存在：\n{dest}", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
                }

                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                RunBtn.IsEnabled = true;
                MessageBox.Show(this, ex.Message, "操作失败", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private static long ParseVolumeBytes(string input)
        {
            var s = (input ?? string.Empty).Trim().ToUpperInvariant();
            long multiplier = 1024L * 1024L;
            if (s.EndsWith("GB") || s.EndsWith('G'))
            {
                multiplier = 1024L * 1024L * 1024L;
                s = s.TrimEnd('G', 'B');
            }
            else if (s.EndsWith("MB") || s.EndsWith('M'))
            {
                multiplier = 1024L * 1024L;
                s = s.TrimEnd('M', 'B');
            }
            else if (s.EndsWith("KB") || s.EndsWith('K'))
            {
                multiplier = 1024L;
                s = s.TrimEnd('K', 'B');
            }

            return long.TryParse(s.Trim(), out var v) && v > 0 ? v * multiplier : 100L * 1024L * 1024L;
        }
    }
}
