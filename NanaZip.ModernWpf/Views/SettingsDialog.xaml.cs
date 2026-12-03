using System.Windows;
using System.Windows.Controls;
using NanaZip.ModernWpf.Services;

namespace NanaZip.ModernWpf.Views
{
    public partial class SettingsDialog : Window
    {
        private readonly ModernSettings _settings;

        public SettingsDialog(ModernSettings settings)
        {
            InitializeComponent();
            _settings = settings;
            WpfThemeManager.AttachWindow(this);

            ThemeCombo.SelectedIndex = settings.ThemeMode switch
            {
                ThemeModePreference.Light => 1,
                ThemeModePreference.Dark => 2,
                _ => 0
            };

            DualPaneCheck.IsChecked = settings.DualPaneEnabled;
            ShowHiddenCheck.IsChecked = settings.ShowHiddenFiles;
            OpenAfterExtractCheck.IsChecked = settings.OpenOutputFolderAfterExtract;

            DefaultFmtCombo.SelectedIndex = settings.DefaultCompressFormat.ToLowerInvariant() switch
            {
                "zip" => 1,
                "tar" => 2,
                _ => 0
            };
        }

        public bool RefreshFilesNeeded { get; private set; }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            var tag = (ThemeCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString();
            var mode = tag switch
            {
                "Light" => ThemeModePreference.Light,
                "Dark" => ThemeModePreference.Dark,
                _ => ThemeModePreference.System
            };

            RefreshFilesNeeded = _settings.ShowHiddenFiles != (ShowHiddenCheck.IsChecked == true);

            _settings.ThemeMode = mode;
            _settings.DualPaneEnabled = DualPaneCheck.IsChecked == true;
            _settings.ShowHiddenFiles = ShowHiddenCheck.IsChecked == true;
            _settings.OpenOutputFolderAfterExtract = OpenAfterExtractCheck.IsChecked == true;
            _settings.DefaultCompressFormat = (DefaultFmtCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "7z";

            _settings.Save();
            WpfThemeManager.SetThemeMode(mode);

            DialogResult = true;
            Close();
        }
    }
}
