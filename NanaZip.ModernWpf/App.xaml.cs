using System;
using System.Linq;
using System.Windows;
using NanaZip.ModernWpf.Services;
using NanaZip.ModernWpf.ViewModels;
using NanaZip.ModernWpf.Views;

namespace NanaZip.ModernWpf
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            DispatcherUnhandledException += (_, args) =>
            {
                MessageBox.Show(
                    $"NanaZip Modern 发生异常：{args.Exception.Message}",
                    "NanaZip Modern",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
                args.Handled = true;
            };

            var settings = ModernSettings.Load();
            WpfThemeManager.Initialize(settings.ThemeMode);

            var engine = new NanaZipEngineService();
            var ui = new WpfUIService(engine, settings);
            var mainVm = new MainViewModel(engine, settings, ui);

            var initialTarget = e.Args?.FirstOrDefault(a => !string.IsNullOrWhiteSpace(a) && !a.StartsWith('/'));
            var window = new MainWindow(mainVm, initialTarget);
            ui.OwnerWindow = window;

            MainWindow = window;
            window.Show();
        }
    }
}
