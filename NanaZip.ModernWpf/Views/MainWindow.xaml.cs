using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using NanaZip.ModernWpf.Services;
using NanaZip.ModernWpf.ViewModels;

namespace NanaZip.ModernWpf.Views
{
    public partial class MainWindow : Window
    {
        private readonly MainViewModel _viewModel;
        private readonly string? _startupTarget;
        private bool _initialized;

        public MainWindow(MainViewModel viewModel, string? startupTarget = null)
        {
            InitializeComponent();
            _viewModel = viewModel;
            _startupTarget = startupTarget;
            DataContext = _viewModel;
            WpfThemeManager.AttachWindow(this);
            Loaded += MainWindow_Loaded;
        }

        private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            if (_initialized)
                return;
            _initialized = true;
            await _viewModel.InitializeAsync(_startupTarget);
        }

        private async void Window_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.F && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
            {
                ShellView.FocusSearchBox();
                e.Handled = true;
            }
            else if (e.Key == Key.F5)
            {
                await _viewModel.ActivePane.RefreshAsync();
                e.Handled = true;
            }
            else if (e.Key == Key.F9)
            {
                _viewModel.ToggleDualPaneCommand.Execute(null);
                e.Handled = true;
            }
            else if (e.Key == Key.F2 && Keyboard.FocusedElement is not TextBox)
            {
                if (_viewModel.RenameCommand.CanExecute(null))
                {
                    _viewModel.RenameCommand.Execute(null);
                    e.Handled = true;
                }
            }
            else if (e.Key == Key.Delete && Keyboard.FocusedElement is not TextBox)
            {
                if (_viewModel.DeleteCommand.CanExecute(null))
                {
                    _viewModel.DeleteCommand.Execute(null);
                    e.Handled = true;
                }
            }
            else if (e.Key == Key.Back && Keyboard.FocusedElement is not TextBox)
            {
                await _viewModel.ActivePane.GoUpAsync();
                e.Handled = true;
            }
        }
    }
}
