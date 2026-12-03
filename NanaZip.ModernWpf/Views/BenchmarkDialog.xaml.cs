using System;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using NanaZip.ModernWpf.Services;

namespace NanaZip.ModernWpf.Views
{
    public partial class BenchmarkDialog : Window
    {
        private readonly NanaZipEngineService _engine;
        private CancellationTokenSource? _cts;

        public BenchmarkDialog(NanaZipEngineService engine)
        {
            InitializeComponent();
            _engine = engine;
            WpfThemeManager.AttachWindow(this);

            for (var t = Environment.ProcessorCount; t >= 1; t /= 2)
                ThreadsCombo.Items.Add(new ComboBoxItem { Content = $"{t} 线程", Tag = t });
            ThreadsCombo.SelectedIndex = 0;

            OutputBox.Text = "点击右上角「开始测试」将运行单轮 NanaZipC 压缩/解压 MIPS 基准测试。";
            Closed += (_, _) => _cts?.Cancel();
        }

        private async void RunBtn_Click(object sender, RoutedEventArgs e)
        {
            if (_cts != null)
            {
                _cts.Cancel();
                return;
            }

            _cts = new CancellationTokenSource();
            RunBtn.Content = "停止";
            OutputBox.Text = "正在初始化基准测试...\r\n";

            var threads = ThreadsCombo.SelectedItem is ComboBoxItem ti && ti.Tag is int t ? t : Environment.ProcessorCount;
            var dict = (DictCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "32m";

            var progress = new Progress<ProgressUpdate>(u =>
            {
                if (!string.IsNullOrWhiteSpace(u.StatusLine))
                {
                    OutputBox.AppendText(u.StatusLine + Environment.NewLine);
                    OutputBox.ScrollToEnd();
                }
            });

            try
            {
                var res = await _engine.RunBenchmarkAsync(threads, dict, progress, _cts.Token);
                if (!string.IsNullOrWhiteSpace(res.Output))
                    OutputBox.Text = res.Output;
            }
            catch (OperationCanceledException)
            {
                OutputBox.AppendText("\r\n[已取消基准测试]");
            }
            finally
            {
                _cts.Dispose();
                _cts = null;
                RunBtn.Content = "重新测试";
            }
        }
    }
}
