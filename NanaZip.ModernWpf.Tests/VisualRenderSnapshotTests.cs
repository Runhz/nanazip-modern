using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NanaZip.ModernWpf.Services;
using NanaZip.ModernWpf.ViewModels;
using NanaZip.ModernWpf.Views;

namespace NanaZip.ModernWpf.Tests
{
    [TestClass]
    public sealed class VisualRenderSnapshotTests
    {
        private static readonly string OutputDir =
            Environment.GetEnvironmentVariable("SNAPSHOT_OUT_DIR")
            ?? Path.Combine(Path.GetTempPath(), "NanaZipModernSnapshots");

        [TestMethod]
        public void RenderMainShellView_LightAndDark_SavesCrispPngSnapshots()
        {
            Exception? staEx = null;
            var thread = new Thread(() =>
            {
                try
                {
                    RenderBothThemesOnSta();
                }
                catch (Exception ex)
                {
                    staEx = ex;
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();

            if (staEx != null)
                throw new AggregateException("STA visual snapshot rendering failed", staEx);

            var lightPath = Path.Combine(OutputDir, "nanazip_wpf_light.png");
            var darkPath = Path.Combine(OutputDir, "nanazip_wpf_dark.png");
            Assert.IsTrue(File.Exists(lightPath) && new FileInfo(lightPath).Length > 10_000, "Light PNG missing or too small");
            Assert.IsTrue(File.Exists(darkPath) && new FileInfo(darkPath).Length > 10_000, "Dark PNG missing or too small");
        }

        private static void RenderBothThemesOnSta()
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
            Directory.CreateDirectory(OutputDir);
            EnsureApplicationResources();

            var sampleRoot = Path.Combine(Path.GetTempPath(), $"nanazip-snap-{Guid.NewGuid():N}");
            try
            {
                var subFolder = Path.Combine(sampleRoot, "发布归档包");
                var docsFolder = Path.Combine(sampleRoot, "设计资料");
                Directory.CreateDirectory(subFolder);
                Directory.CreateDirectory(docsFolder);

                var docPath = Path.Combine(sampleRoot, "README_说明.md");
                var binPath = Path.Combine(sampleRoot, "BuildArtifact_v2.bin");
                File.WriteAllText(docPath, "NanaZip Modern Style B workspace sample.", new UTF8Encoding(false));
                File.WriteAllBytes(binPath, new byte[245_760]);

                var archive7z = Path.Combine(sampleRoot, "ReleaseBundle_x64.7z");
                var archiveZip = Path.Combine(sampleRoot, "AssetsBackup.zip");

                var engine = new NanaZipEngineService();
                AwaitWithDispatcherPump(engine.CompressAsync(new CompressOptions
                {
                    ArchivePath = archive7z,
                    Format = "7z",
                    CompressionLevel = 5,
                    Method = "LZMA2",
                    SourcePaths = new[] { docPath, binPath }
                }));

                AwaitWithDispatcherPump(engine.CompressAsync(new CompressOptions
                {
                    ArchivePath = archiveZip,
                    Format = "zip",
                    CompressionLevel = 5,
                    Method = "Deflate",
                    SourcePaths = new[] { docPath }
                }));

                var settings = new ModernSettings { DualPaneEnabled = true };
                var vm = new MainViewModel(engine, settings, new HeadlessTestUIService());
                AwaitWithDispatcherPump(vm.LeftPane.NavigateAsync(sampleRoot, pushHistory: false));
                AwaitWithDispatcherPump(vm.RightPane.NavigateAsync(archive7z, pushHistory: false));

                // Realistic selection in active LeftPane & highlighted row in RightPane
                var firstArchive = vm.LeftPane.Items.FirstOrDefault(x => x.IsArchive);
                if (firstArchive != null)
                {
                    firstArchive.IsChecked = true;
                    vm.LeftPane.SelectedItem = firstArchive;
                }

                var rightFirst = vm.RightPane.Items.FirstOrDefault();
                if (rightFirst != null)
                {
                    rightFirst.IsChecked = true;
                    vm.RightPane.SelectedItem = rightFirst;
                }

                // Light Snapshot
                WpfThemeManager.SetThemeMode(ThemeModePreference.Light);
                vm.NotifyThemeChanged();
                RenderShellToPng(vm, Path.Combine(OutputDir, "nanazip_wpf_light.png"));

                // Dark Snapshot
                WpfThemeManager.SetThemeMode(ThemeModePreference.Dark);
                vm.NotifyThemeChanged();
                RenderShellToPng(vm, Path.Combine(OutputDir, "nanazip_wpf_dark.png"));
            }
            finally
            {
                if (Directory.Exists(sampleRoot))
                    Directory.Delete(sampleRoot, recursive: true);
            }
        }

        private static void EnsureApplicationResources()
        {
            if (Application.Current == null)
            {
                _ = new Application
                {
                    ShutdownMode = ShutdownMode.OnExplicitShutdown
                };
            }

            var merged = Application.Current!.Resources.MergedDictionaries;
            merged.Clear();
            merged.Add(new ResourceDictionary { Source = new Uri("/NanaZipModern;component/Themes/StyleBLight.xaml", UriKind.RelativeOrAbsolute) });
            merged.Add(new ResourceDictionary { Source = new Uri("/NanaZipModern;component/Themes/Icons.xaml", UriKind.RelativeOrAbsolute) });
            merged.Add(new ResourceDictionary { Source = new Uri("/NanaZipModern;component/Themes/Controls.xaml", UriKind.RelativeOrAbsolute) });
        }

        private static void RenderShellToPng(MainViewModel vm, string outputPath)
        {
            const int width = 1360;
            const int height = 840;

            var view = new MainShellView
            {
                DataContext = vm,
                Width = width,
                Height = height
            };

            view.Measure(new Size(width, height));
            view.Arrange(new Rect(0, 0, width, height));
            view.UpdateLayout();

            var frame = new System.Windows.Threading.DispatcherFrame();
            System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(
                System.Windows.Threading.DispatcherPriority.ApplicationIdle,
                new Action(() => frame.Continue = false));
            System.Windows.Threading.Dispatcher.PushFrame(frame);
            view.UpdateLayout();

            var rtb = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(view);

            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(rtb));
            using var fs = new FileStream(outputPath, FileMode.Create, FileAccess.Write, FileShare.None);
            encoder.Save(fs);
        }

        private static void AwaitWithDispatcherPump(Task task)
        {
            var frame = new DispatcherFrame();
            task.ContinueWith(
                _ => frame.Continue = false,
                CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.FromCurrentSynchronizationContext());
            if (!task.IsCompleted)
                Dispatcher.PushFrame(frame);
            task.GetAwaiter().GetResult();
        }
    }
}
