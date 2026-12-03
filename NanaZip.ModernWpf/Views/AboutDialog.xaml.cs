using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using NanaZip.ModernWpf.Services;

namespace NanaZip.ModernWpf.Views
{
    public partial class AboutDialog : Window
    {
        public AboutDialog()
        {
            InitializeComponent();
            WpfThemeManager.AttachWindow(this);
        }

        private void OpenLicense_Click(object sender, RoutedEventArgs e)
        {
            OpenDoc("License.md");
        }

        private void OpenReadMe_Click(object sender, RoutedEventArgs e)
        {
            OpenDoc("ReadMe.md");
        }

        private static void OpenDoc(string name)
        {
            var p = Path.Combine(AppContext.BaseDirectory, name);
            if (File.Exists(p))
            {
                try { Process.Start(new ProcessStartInfo(p) { UseShellExecute = true }); }
                catch { }
            }
        }
    }
}
