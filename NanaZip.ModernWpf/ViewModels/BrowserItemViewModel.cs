using System;
using System.Collections.Generic;
using System.Globalization;
using NanaZip.ModernWpf.Services;

namespace NanaZip.ModernWpf.ViewModels
{
    public enum ItemKind
    {
        Folder = 0,
        Archive = 1,
        File = 2
    }

    public enum StatusTone
    {
        Neutral = 0,
        Info = 1,
        Warn = 2,
        Ok = 3
    }

    public sealed record FileBadge(string Label, StatusTone Tone);

    public sealed class BrowserItemViewModel : ObservableObject
    {
        private bool _isChecked;

        public event EventHandler? CheckedChanged;

        public required string Name { get; init; }
        public required string FullPath { get; init; }
        public bool IsFromArchive { get; init; }
        public required ItemKind Kind { get; init; }
        public long Size { get; init; }
        public long PackedSize { get; init; }
        public DateTime Modified { get; init; }
        public string Attributes { get; init; } = string.Empty;
        public string Crc { get; init; } = string.Empty;
        public string Method { get; init; } = string.Empty;
        public bool Encrypted { get; init; }
        public string TypeLabel { get; init; } = string.Empty;

        public bool IsFolder => Kind == ItemKind.Folder;
        public bool IsArchive => Kind == ItemKind.Archive;

        // Sort folders first automatically when sorting by Name/Kind
        public int SortGroupRank => Kind == ItemKind.Folder ? 0 : 1;

        public bool IsChecked
        {
            get => _isChecked;
            set
            {
                if (SetProperty(ref _isChecked, value))
                    CheckedChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public string SizeText => Kind == ItemKind.Folder
            ? (IsFromArchive && Size > 0 ? NanaZipEngineService.FormatBytes(Size) : "—")
            : NanaZipEngineService.FormatBytes(Size);

        public string SecondaryColText
        {
            get
            {
                if (IsFromArchive)
                {
                    if (Kind == ItemKind.Folder)
                        return "文件夹";
                    return PackedSize > 0 ? NanaZipEngineService.FormatBytes(PackedSize) : "—";
                }

                return TypeLabel;
            }
        }

        public string ModifiedText => Modified <= DateTime.MinValue.AddYears(1)
            ? "—"
            : Modified.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

        public IReadOnlyList<FileBadge> Badges
        {
            get
            {
                var list = new List<FileBadge>(2);
                if (Encrypted)
                    list.Add(new FileBadge("加密", StatusTone.Warn));

                if (IsArchive)
                {
                    var ext = System.IO.Path.GetExtension(Name).TrimStart('.').ToUpperInvariant();
                    list.Add(new FileBadge(string.IsNullOrEmpty(ext) ? "压缩包" : ext, StatusTone.Info));
                }
                else if (IsFromArchive && !IsFolder && Size > 0 && PackedSize > 0)
                {
                    var ratio = (int)Math.Clamp(Math.Round(PackedSize * 100.0 / Size), 0, 999);
                    list.Add(new FileBadge($"{ratio}%", ratio <= 70 ? StatusTone.Ok : StatusTone.Neutral));
                }

                return list;
            }
        }

        public static string DescribeFileExtension(string ext)
        {
            if (string.IsNullOrWhiteSpace(ext))
                return "文件";

            var clean = ext.TrimStart('.').ToUpperInvariant();
            return clean switch
            {
                "7Z" => "7z 压缩包",
                "ZIP" => "ZIP 压缩包",
                "RAR" => "RAR 压缩包",
                "TAR" or "GZ" or "TGZ" or "XZ" or "TXZ" or "ZST" or "BZ2" or "LZ4" => $"{clean} 归档",
                "ISO" or "IMG" or "WIM" or "ESD" => $"{clean} 映像",
                "EXE" or "MSI" => "可执行程序",
                "DLL" => "动态链接库",
                "TXT" or "MD" or "LOG" => "文本文档",
                "JSON" or "XML" or "YAML" or "CS" or "CPP" or "H" or "XAML" or "PY" => $"{clean} 源码/配置",
                "PNG" or "JPG" or "JPEG" or "WEBP" or "SVG" or "ICO" => $"{clean} 图像",
                "PDF" => "PDF 文档",
                _ => $"{clean} 文件"
            };
        }
    }

    public sealed class BreadcrumbSegment
    {
        public required string Title { get; init; }
        public required string NavigationTarget { get; init; }
        public bool IsArchiveRoot { get; init; }
        public bool IsLast { get; init; }
    }

    public sealed class QuickLocationItem
    {
        public required string Title { get; init; }
        public required string Path { get; init; }
        public required string IconKey { get; init; }
    }

    public sealed class DriveEntryItem
    {
        public required string Label { get; init; }
        public required string RootPath { get; init; }
        public required string CapacityText { get; init; }
        public double UsedPercent { get; init; }
    }
}
