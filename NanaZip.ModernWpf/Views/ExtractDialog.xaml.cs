using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using NanaZip.ModernWpf.Services;

namespace NanaZip.ModernWpf.Views
{
    public partial class ExtractDialog : Window
    {
        private readonly string _archivePath;
        private readonly IReadOnlyList<string> _internalPaths;
        private readonly ModernSettings _settings;

        public ExtractDialog(
            string archivePath,
            string defaultOutputDir,
            string? knownPassword,
            IReadOnlyList<string> internalPaths,
            ModernSettings settings)
        {
            InitializeComponent();
            _archivePath = archivePath;
            _internalPaths = internalPaths;
            _settings = settings;
            WpfThemeManager.AttachWindow(this);

            ScopeText.Text = internalPaths.Count > 0
                ? $"源文件：{Path.GetFileName(archivePath)}（仅提取已选 {internalPaths.Count} 项）"
                : $"源文件：{Path.GetFileName(archivePath)}（提取整个压缩包内容）";

            DestDirBox.Text = defaultOutputDir;
            OverwriteCombo.SelectedIndex = 0;
            OpenAfterCheck.IsChecked = settings.OpenOutputFolderAfterExtract;
            if (!string.IsNullOrEmpty(knownPassword))
                PasswordBox.Password = knownPassword;
        }

        public ExtractOptions? ResultOptions { get; private set; }
        public bool OpenOutputFolder => OpenAfterCheck.IsChecked == true;

        private void Browse_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFolderDialog
            {
                Title = "选择解压目标文件夹",
                InitialDirectory = Directory.Exists(DestDirBox.Text)
                    ? DestDirBox.Text
                    : (Path.GetDirectoryName(_archivePath) ?? string.Empty)
            };
            if (dlg.ShowDialog(this) == true)
                DestDirBox.Text = dlg.FolderName;
        }

        private void Ok_Click(object sender, RoutedEventArgs e)
        {
            var dest = DestDirBox.Text.Trim();
            if (string.IsNullOrEmpty(dest))
            {
                MessageBox.Show(this, "请指定有效的解压目标路径。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var overwriteCode = int.TryParse((OverwriteCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString(), out var c) ? c : 2;
            _settings.OpenOutputFolderAfterExtract = OpenAfterCheck.IsChecked == true;
            _settings.Save();

            ResultOptions = new ExtractOptions
            {
                ArchivePath = _archivePath,
                OutputDirectory = dest,
                PreservePaths = PreservePathsCheck.IsChecked == true,
                Overwrite = (OverwriteMode)overwriteCode,
                Password = string.IsNullOrEmpty(PasswordBox.Password) ? null : PasswordBox.Password,
                InternalPaths = _internalPaths
            };

            DialogResult = true;
            Close();
        }
    }
}
