using System.Text;
using System.Windows;
using NanaZip.ModernWpf.Services;

namespace NanaZip.ModernWpf.Views
{
    public partial class ArchiveInfoDialog : Window
    {
        public ArchiveInfoDialog(ArchiveHeaderInfo? header, string? rawCodecsInfo)
        {
            InitializeComponent();
            WpfThemeManager.AttachWindow(this);

            if (header != null)
            {
                Title = $"归档属性 — {System.IO.Path.GetFileName(header.ArchivePath)}";
                var sb = new StringBuilder();
                sb.AppendLine($"文件路径: {header.ArchivePath}");
                sb.AppendLine($"归档类型: {header.Type}");
                sb.AppendLine($"物理大小: {NanaZipEngineService.FormatBytes(header.PhysicalSize)} ({header.PhysicalSize:N0} 字节)");
                sb.AppendLine($"文件头大小: {NanaZipEngineService.FormatBytes(header.HeadersSize)} ({header.HeadersSize:N0} 字节)");
                sb.AppendLine($"压缩算法链: {(string.IsNullOrEmpty(header.Method) ? "—" : header.Method)}");
                sb.AppendLine($"固实压缩: {(header.IsSolid ? "是 (+)" : "否 (-)")}");
                sb.AppendLine($"数据块数量: {(string.IsNullOrEmpty(header.Blocks) ? "—" : header.Blocks)}");
                sb.AppendLine($"头文件清单加密: {(header.EncryptedHeaders ? "是 (+)" : "否 (-)")}");
                InfoBox.Text = sb.ToString();
            }
            else
            {
                Title = "NanaZip 支持的格式与编解码器 (NanaZipC i)";
                InfoBox.Text = rawCodecsInfo ?? string.Empty;
            }
        }
    }
}
