using System;
using System.Windows;
using System.Windows.Controls;
using NanaZip.ModernWpf.ViewModels;

namespace NanaZip.ModernWpf.Views
{
    public partial class MainShellView : UserControl
    {
        public MainShellView()
        {
            InitializeComponent();
        }

        public void FocusSearchBox()
        {
            FilterSearchBox.Focus();
            FilterSearchBox.SelectAll();
        }

        private void ColumnsButton_Click(object sender, RoutedEventArgs e)
        {
            ColumnsPopup.IsOpen = !ColumnsPopup.IsOpen;
        }

        private void MoreMenuButton_Click(object sender, RoutedEventArgs e)
        {
            if (MoreMenuButton.ContextMenu != null)
            {
                MoreMenuButton.ContextMenu.PlacementTarget = MoreMenuButton;
                MoreMenuButton.ContextMenu.IsOpen = true;
            }
        }

        private void LeftPaneView_Activated(object? sender, EventArgs e)
        {
            if (DataContext is MainViewModel vm)
                vm.ActivePane = vm.LeftPane;
        }

        private void RightPaneView_Activated(object? sender, EventArgs e)
        {
            if (DataContext is MainViewModel vm)
                vm.ActivePane = vm.RightPane;
        }
    }
}
