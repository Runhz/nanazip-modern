using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using NanaZip.ModernWpf.Services;

namespace NanaZip.ModernWpf.Views
{
    public partial class CompressDialog : Window
    {
        private readonly IReadOnlyList<string> _sources;
        private readonly ModernSettings _settings;

        public CompressDialog(IReadOnlyList<string> sourcePaths, string defaultOutputArchivePath, ModernSettings settings)
        {
            InitializeComponent();
            _sources = sourcePaths;
            _settings = settings;
            WpfThemeManager.AttachWindow(this);

            SourceSummary.Text = $"已选择 {sourcePaths.Count} 个项目参与压缩";
            OutputPathBox.Text = defaultOutputArchivePath;

            var maxThreads = Environment.ProcessorCount;
            for (var t = maxThreads; t >= 1; t /= 2)
                ThreadsCombo.Items.Add(new ComboBoxItem { Content = $"{t} 线程", Tag = t });
            ThreadsCombo.SelectedIndex = 0;

            FormatCombo.SelectedIndex = settings.DefaultCompressFormat.ToLowerInvariant() switch
            {
                "zip" => 1,
                "tar" => 2,
                "wim" => 3,
                "xz" => 4,
                _ => 0
            };

            LevelCombo.SelectedIndex = settings.DefaultCompressLevel switch
            {
                0 => 0,
                1 => 1,
                3 => 2,
                7 => 4,
                9 => 5,
                _ => 3
            };

            PopulateMethodsForFormat(GetSelectedFormat());
        }

        public CompressOptions? ResultOptions { get; private set; }

        private string GetSelectedFormat() =>
            (FormatCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "7z";

        private void FormatCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var fmt = GetSelectedFormat();
            PopulateMethodsForFormat(fmt);

            SolidCheck.IsEnabled = fmt == "7z";
            SfxCheck.IsEnabled = fmt == "7z";
            EncryptHeadersCheck.IsEnabled = fmt == "7z";

            if (!string.IsNullOrWhiteSpace(OutputPathBox.Text))
            {
                var ext = (SfxCheck.IsChecked == true && fmt == "7z") ? ".exe" : $".{fmt}";
                OutputPathBox.Text = Path.ChangeExtension(OutputPathBox.Text, ext);
            }
        }

        private void PopulateMethodsForFormat(string fmt)
        {
            MethodCombo.Items.Clear();
            string[] methods = fmt switch
            {
                "7z" => new[] { "LZMA2", "LZMA", "ZSTD", "Brotli", "LZ4", "PPMd", "BZip2" },
                "zip" => new[] { "Deflate", "Deflate64", "BZip2", "LZMA", "PPMd", "Copy" },
                _ => new[] { "Default" }
            };

            foreach (var m in methods)
                MethodCombo.Items.Add(new ComboBoxItem { Content = m, Tag = m });
            MethodCombo.SelectedIndex = 0;
        }

        private void Browse_Click(object sender, RoutedEventArgs e)
        {
            var fmt = GetSelectedFormat();
            var dlg = new SaveFileDialog
            {
                Title = "选择输出压缩包文件名",
                FileName = Path.GetFileName(OutputPathBox.Text),
                InitialDirectory = Path.GetDirectoryName(OutputPathBox.Text) ?? string.Empty,
                Filter = $"压缩包 (*.{fmt})|*.{fmt}|自解压 (*.exe)|*.exe|所有文件 (*.*)|*.*",
                AddExtension = true
            };
            if (dlg.ShowDialog(this) == true)
                OutputPathBox.Text = dlg.FileName;
        }

        private void Ok_Click(object sender, RoutedEventArgs e)
        {
            var outPath = OutputPathBox.Text.Trim();
            if (string.IsNullOrEmpty(outPath))
            {
                MessageBox.Show(this, "请指定输出压缩包路径。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var fmt = GetSelectedFormat();
            if (SfxCheck.IsChecked == true && fmt == "7z" && !outPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                outPath = Path.ChangeExtension(outPath, ".exe");

            var level = int.TryParse((LevelCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString(), out var lv) ? lv : 5;
            var method = (MethodCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "LZMA2";
            var threads = ThreadsCombo.SelectedItem is ComboBoxItem ci && ci.Tag is int t ? t : Environment.ProcessorCount;

            _settings.DefaultCompressFormat = fmt;
            _settings.DefaultCompressLevel = level;
            _settings.DefaultCompressMethod = method;
            _settings.Save();

            ResultOptions = new CompressOptions
            {
                ArchivePath = outPath,
                Format = fmt,
                CompressionLevel = level,
                Method = method,
                SolidMode = SolidCheck.IsChecked == true,
                Threads = threads,
                SplitVolume = string.IsNullOrWhiteSpace(SplitCombo.Text) ? null : SplitCombo.Text.Trim(),
                Password = string.IsNullOrEmpty(PasswordBox.Password) ? null : PasswordBox.Password,
                EncryptHeaders = EncryptHeadersCheck.IsChecked == true,
                CreateSelfExtracting = SfxCheck.IsChecked == true,
                DeleteFilesAfterCompression = DeleteAfterCheck.IsChecked == true,
                SourcePaths = _sources
            };

            DialogResult = true;
            Close();
        }
    }
}
