using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using NanaZip.ModernWpf.Services;

namespace NanaZip.ModernWpf.Views
{
    public partial class OperationProgressDialog : Window
    {
        private readonly Func<IProgress<ProgressUpdate>, CancellationToken, Task<(bool Success, string Summary)>> _operation;
        private readonly CancellationTokenSource _cts = new();
        private readonly Stopwatch _stopwatch = Stopwatch.StartNew();
        private readonly DispatcherTimer _timer;
        private bool _completed;

        public OperationProgressDialog(
            string title,
            Func<IProgress<ProgressUpdate>, CancellationToken, Task<(bool Success, string Summary)>> operation)
        {
            InitializeComponent();
            Title = title;
            TitleHeader.Text = title;
            _operation = operation;
            WpfThemeManager.AttachWindow(this);

            _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            _timer.Tick += (_, _) => ElapsedText.Text = _stopwatch.Elapsed.ToString(@"mm\:ss");
            Loaded += OperationProgressDialog_Loaded;
        }

        public bool OperationSucceeded { get; private set; }

        private async void OperationProgressDialog_Loaded(object sender, RoutedEventArgs e)
        {
            _timer.Start();

            var progress = new Progress<ProgressUpdate>(u =>
            {
                if (u.Percent >= 0)
                {
                    ProgressBar.IsIndeterminate = false;
                    ProgressBar.Value = u.Percent;
                    PercentText.Text = $"{u.Percent}%";
                }

                if (!string.IsNullOrWhiteSpace(u.CurrentItem))
                    DetailText.Text = u.CurrentItem;
                else if (!string.IsNullOrWhiteSpace(u.StatusLine))
                    DetailText.Text = u.StatusLine;
            });

            try
            {
                var (success, summary) = await _operation(progress, _cts.Token);
                _completed = true;
                _timer.Stop();
                _stopwatch.Stop();

                OperationSucceeded = success;
                ProgressBar.IsIndeterminate = false;
                ProgressBar.Value = success ? 100 : ProgressBar.Value;
                PercentText.Text = success ? "100%" : "失败";
                LogBox.Text = summary;

                if (success)
                {
                    DialogResult = true;
                    Close();
                }
                else
                {
                    TitleHeader.Text = "操作未完成或存在警告";
                    DetailText.Text = "请展开下方引擎日志查看详情。";
                    LogExpander.IsExpanded = true;
                    ActionBtn.Content = "关闭";
                    ActionBtn.Style = (Style)FindResource("StyleB.Button.Primary");
                }
            }
            catch (OperationCanceledException)
            {
                _completed = true;
                _timer.Stop();
                OperationSucceeded = false;
                DialogResult = false;
                Close();
            }
            catch (Exception ex)
            {
                _completed = true;
                _timer.Stop();
                OperationSucceeded = false;
                TitleHeader.Text = "执行异常";
                DetailText.Text = ex.Message;
                LogBox.Text = ex.ToString();
                LogExpander.IsExpanded = true;
                ActionBtn.Content = "关闭";
            }
        }

        private void ActionBtn_Click(object sender, RoutedEventArgs e)
        {
            if (!_completed)
            {
                ActionBtn.IsEnabled = false;
                DetailText.Text = "正在安全中止操作...";
                _cts.Cancel();
            }
            else
            {
                DialogResult = OperationSucceeded;
                Close();
            }
        }

        private void Window_Closing(object? sender, CancelEventArgs e)
        {
            _timer.Stop();
            if (!_completed)
            {
                _cts.Cancel();
            }
            _cts.Dispose();
        }
    }
}
