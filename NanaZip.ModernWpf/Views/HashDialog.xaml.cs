using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using NanaZip.ModernWpf.Services;

namespace NanaZip.ModernWpf.Views
{
    public sealed record DigestDisplayRow(string Algorithm, string Value);

    public partial class HashDialog : Window
    {
        private readonly NanaZipEngineService _engine;
        private readonly IReadOnlyList<string> _targets;
        private readonly CancellationTokenSource _cts = new();
        private List<DigestDisplayRow> _rows = new();
        private string _rawOutput = string.Empty;

        public HashDialog(NanaZipEngineService engine, IReadOnlyList<string> targets)
        {
            InitializeComponent();
            _engine = engine;
            _targets = targets;
            WpfThemeManager.AttachWindow(this);
            SubtitleText.Text = targets.Count == 1 ? targets[0] : $"共 {targets.Count} 个项目（含总和摘要）";
            Loaded += HashDialog_Loaded;
            Closed += (_, _) => _cts.Cancel();
        }

        private async void HashDialog_Loaded(object sender, RoutedEventArgs e)
        {
            var res = await _engine.ComputeHashesAsync(_targets, null, _cts.Token);
            _rawOutput = res.RawOutput;

            if (!res.Success)
            {
                TitleText.Text = "校验失败";
                _rows = new List<DigestDisplayRow> { new("错误信息", res.RawOutput) };
                DigestsGrid.ItemsSource = _rows;
                return;
            }

            TitleText.Text = "哈希计算完成";
            _rows = res.SummaryDigests
                .Select(kv => new DigestDisplayRow(kv.Key, kv.Value))
                .ToList();

            if (_rows.Count == 0 && res.Items.Count > 0)
            {
                var first = res.Items[0];
                _rows = new List<DigestDisplayRow>
                {
                    new("CRC32", first.Crc32),
                    new("CRC64", first.Crc64),
                    new("SHA256", first.Sha256),
                    new("SHA1", first.Sha1),
                    new("BLAKE2sp", first.Blake2sp),
                    new("XXH64", first.Xxh64)
                }.Where(r => !string.IsNullOrEmpty(r.Value)).ToList();
            }

            DigestsGrid.ItemsSource = _rows;
            UpdateCompareMatch();
        }

        private void CompareBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            UpdateCompareMatch();
        }

        private void UpdateCompareMatch()
        {
            var expected = CompareBox.Text?.Trim();
            if (string.IsNullOrEmpty(expected))
            {
                MatchStatusText.Text = "等待输入";
                MatchStatusText.SetResourceReference(TextBlock.ForegroundProperty, "Brush.TextMuted");
                return;
            }

            var matched = _rows.FirstOrDefault(r => string.Equals(r.Value, expected, StringComparison.OrdinalIgnoreCase));
            if (matched != null)
            {
                MatchStatusText.Text = $"✓ 匹配 ({matched.Algorithm})";
                MatchStatusText.SetResourceReference(TextBlock.ForegroundProperty, "Brush.OkText");
            }
            else
            {
                MatchStatusText.Text = "✕ 不匹配任何摘要";
                MatchStatusText.SetResourceReference(TextBlock.ForegroundProperty, "Brush.DangerText");
            }
        }

        private void CopyAll_Click(object sender, RoutedEventArgs e)
        {
            var text = _rows.Count > 0
                ? string.Join(Environment.NewLine, _rows.Select(r => $"{r.Algorithm}: {r.Value}"))
                : _rawOutput;
            if (!string.IsNullOrEmpty(text))
                Clipboard.SetText(text);
        }
    }
}
