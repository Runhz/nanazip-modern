using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using NanaZip.ModernWpf.ViewModels;

namespace NanaZip.ModernWpf.Views
{
    public partial class FilePaneView : UserControl
    {
        public FilePaneView()
        {
            InitializeComponent();
        }

        public event EventHandler? Activated;

        public void SetColumnVisibility(ColumnVisibilityViewModel? colVis)
        {
            // Reserved hook if dynamic DataGridTextColumns are bound from parent MainViewModel
            _ = colVis;
        }

        private void Pane_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            Activated?.Invoke(this, EventArgs.Empty);
        }

        private void HeaderCheckBox_Click(object sender, RoutedEventArgs e)
        {
            if (DataContext is not FilePaneViewModel vm)
                return;

            if (HeaderCheckBox.IsChecked == true)
                vm.SelectAllVisible();
            else
                vm.ClearChecks();
        }

        private async void FilesGrid_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (DataContext is not FilePaneViewModel vm || vm.SelectedItem == null)
                return;

            if (e.OriginalSource is DependencyObject dep && FindParentCheckBox(dep) != null)
                return;

            await vm.OpenItemAsync(vm.SelectedItem);
        }

        private void BreadcrumbSurface_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            // Switch to raw editable address mode when clicking empty area of breadcrumb bar
            if (e.OriginalSource is Border or ScrollViewer)
            {
                EnterAddressEditMode();
                e.Handled = true;
            }
        }

        public void EnterAddressEditMode()
        {
            if (DataContext is not FilePaneViewModel vm)
                return;

            vm.AddressInputText = vm.CurrentLocation;
            BreadcrumbContainer.Visibility = Visibility.Collapsed;
            AddressTextBox.Visibility = Visibility.Visible;
            AddressTextBox.Focus();
            AddressTextBox.SelectAll();
        }

        private async void AddressTextBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && DataContext is FilePaneViewModel vm)
            {
                ExitAddressEditMode();
                await vm.NavigateAsync(vm.AddressInputText, pushHistory: true);
                e.Handled = true;
            }
            else if (e.Key == Key.Escape)
            {
                ExitAddressEditMode();
                e.Handled = true;
            }
        }

        private void AddressTextBox_LostFocus(object sender, RoutedEventArgs e)
        {
            ExitAddressEditMode();
        }

        private void ExitAddressEditMode()
        {
            AddressTextBox.Visibility = Visibility.Collapsed;
            BreadcrumbContainer.Visibility = Visibility.Visible;
        }

        private void Pane_DragOver(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
                e.Effects = DragDropEffects.Copy;
            else
                e.Effects = DragDropEffects.None;
            e.Handled = true;
        }

        private async void Pane_Drop(object sender, DragEventArgs e)
        {
            if (DataContext is not FilePaneViewModel vm || !e.Data.GetDataPresent(DataFormats.FileDrop))
                return;

            if (e.Data.GetData(DataFormats.FileDrop) is not string[] dropped || dropped.Length == 0)
                return;

            var first = dropped[0];
            if (dropped.Length == 1 && (Directory.Exists(first) || Services.NanaZipEngineService.IsSupportedArchiveFile(first)))
            {
                await vm.NavigateAsync(first, pushHistory: true);
                return;
            }

            if (Window.GetWindow(this)?.DataContext is MainViewModel mainVm)
            {
                foreach (var item in vm.Items)
                    item.IsChecked = dropped.Any(d => string.Equals(d, item.FullPath, StringComparison.OrdinalIgnoreCase));

                if (!vm.IsInsideArchive)
                    mainVm.AddToArchiveCommand.Execute(null);
            }
        }

        private static CheckBox? FindParentCheckBox(DependencyObject current)
        {
            var cur = current;
            while (cur != null)
            {
                if (cur is CheckBox cb)
                    return cb;
                cur = System.Windows.Media.VisualTreeHelper.GetParent(cur);
            }
            return null;
        }
    }
}
