using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace NanaZip.ModernWpf.Services
{
    public enum ThemeModePreference
    {
        System = 0,
        Light = 1,
        Dark = 2
    }

    public sealed class ColumnVisibilitySettings
    {
        public bool ShowAttributes { get; set; }
        public bool ShowMethod { get; set; }
        public bool ShowCrc { get; set; }
    }

    public sealed class ModernSettings
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true,
            Converters = { new JsonStringEnumConverter() }
        };

        public ThemeModePreference ThemeMode { get; set; } = ThemeModePreference.System;
        public bool DualPaneEnabled { get; set; }
        public bool ShowHiddenFiles { get; set; } = true;
        public string LastDirectory { get; set; } = string.Empty;
        public string DefaultCompressFormat { get; set; } = "7z";
        public int DefaultCompressLevel { get; set; } = 5;
        public string DefaultCompressMethod { get; set; } = "LZMA2";
        public bool OpenOutputFolderAfterExtract { get; set; } = true;

        public List<string> RecentArchives { get; set; } = new();
        public ColumnVisibilitySettings Columns { get; set; } = new();

        public static string ResolveSettingsPath()
        {
            var baseDir = AppContext.BaseDirectory;
            var portablePath = Path.Combine(baseDir, "NanaZipModern.json");
            try
            {
                if (File.Exists(portablePath))
                    return portablePath;

                var probe = Path.Combine(baseDir, $".write-probe-{Environment.ProcessId}.tmp");
                File.WriteAllText(probe, string.Empty);
                File.Delete(probe);
                return portablePath;
            }
            catch
            {
                var dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "NanaZipModern");
                Directory.CreateDirectory(dir);
                return Path.Combine(dir, "NanaZipModern.json");
            }
        }

        public static ModernSettings Load(string? overridePath = null)
        {
            var path = overridePath ?? ResolveSettingsPath();
            try
            {
                if (File.Exists(path))
                {
                    var loaded = JsonSerializer.Deserialize<ModernSettings>(File.ReadAllText(path), JsonOptions);
                    if (loaded != null)
                    {
                        loaded.Columns ??= new ColumnVisibilitySettings();
                        loaded.RecentArchives ??= new List<string>();
                        return loaded;
                    }
                }
            }
            catch
            {
            }

            return new ModernSettings();
        }

        public void AddRecentArchive(string archivePath)
        {
            if (string.IsNullOrWhiteSpace(archivePath))
                return;

            RecentArchives.RemoveAll(x => string.Equals(x, archivePath, StringComparison.OrdinalIgnoreCase));
            RecentArchives.Insert(0, archivePath);
            if (RecentArchives.Count > 10)
                RecentArchives.RemoveRange(10, RecentArchives.Count - 10);
            Save();
        }

        public void Save(string? overridePath = null)
        {
            var path = overridePath ?? ResolveSettingsPath();
            try
            {
                var dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir))
                    Directory.CreateDirectory(dir);
                File.WriteAllText(path, JsonSerializer.Serialize(this, JsonOptions));
            }
            catch
            {
            }
        }
    }
}
