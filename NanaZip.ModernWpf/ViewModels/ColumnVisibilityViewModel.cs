using NanaZip.ModernWpf.Services;

namespace NanaZip.ModernWpf.ViewModels
{
    public sealed class ColumnVisibilityViewModel : ObservableObject
    {
        private readonly ModernSettings _settings;

        public ColumnVisibilityViewModel(ModernSettings settings)
        {
            _settings = settings;
        }

        public bool ShowAttributes
        {
            get => _settings.Columns.ShowAttributes;
            set { if (_settings.Columns.ShowAttributes != value) { _settings.Columns.ShowAttributes = value; OnPropertyChanged(); _settings.Save(); } }
        }

        public bool ShowMethod
        {
            get => _settings.Columns.ShowMethod;
            set { if (_settings.Columns.ShowMethod != value) { _settings.Columns.ShowMethod = value; OnPropertyChanged(); _settings.Save(); } }
        }

        public bool ShowCrc
        {
            get => _settings.Columns.ShowCrc;
            set { if (_settings.Columns.ShowCrc != value) { _settings.Columns.ShowCrc = value; OnPropertyChanged(); _settings.Save(); } }
        }

        public void ResetDefaults()
        {
            ShowAttributes = false;
            ShowMethod = false;
            ShowCrc = false;
        }
    }
}
