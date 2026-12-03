using System.Windows;
using NanaZip.ModernWpf.Services;

namespace NanaZip.ModernWpf.Views
{
    public partial class PasswordPromptDialog : Window
    {
        public PasswordPromptDialog(string prompt)
        {
            InitializeComponent();
            PromptLabel.Text = prompt;
            WpfThemeManager.AttachWindow(this);
            Loaded += (_, _) => PwdBox.Focus();
        }

        public string Password => PwdBox.Password;

        private void Ok_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = true;
            Close();
        }
    }
}
