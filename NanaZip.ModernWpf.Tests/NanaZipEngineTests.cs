using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NanaZip.ModernWpf.Services;
using NanaZip.ModernWpf.ViewModels;

namespace NanaZip.ModernWpf.Tests
{
    internal sealed class HeadlessTestUIService : IUIService
    {
        public void ShowInfo(string title, string message) { }
        public void ShowWarning(string title, string message) { }
        public bool Confirm(string title, string message) => true;
        public string? PromptText(string title, string label, string initialValue) => null;
        public string? PromptPassword(string prompt) => null;
        public string? PickSaveArchive(string defaultFileName) => null;
        public string? PickOpenArchive() => null;
        public string? PickFolder(string title, string? initialDir = null) => null;
        public void CopyText(string text) { }
        public CompressOptions? ShowCompressDialog(IReadOnlyList<string> sourcePaths, string defaultOutputArchivePath) => null;
        public ExtractOptions? ShowExtractDialog(string archivePath, string defaultOutputDir, string? knownPassword, IReadOnlyList<string> internalPaths) => null;
        public bool RunProgressOperation(string title, Func<IProgress<ProgressUpdate>, CancellationToken, Task<(bool Success, string Summary)>> operation) => true;
        public void ShowHashDialog(IReadOnlyList<string> targetPaths) { }
        public void ShowBenchmarkDialog() { }
        public void ShowArchiveInfoDialog(ArchiveHeaderInfo? header, string? rawCodecsInfo) { }
        public void ShowSplitCombineDialog(string initialFilePath, bool isCombineMode) { }
        public bool ShowSettingsDialog() => false;
        public void ShowAboutDialog() { }
        public void OpenFolderInShell(string folderPath) { }
    }

    [TestClass]
    public sealed class NanaZipEngineTests
    {
        [TestMethod]
        public async Task CompressListTestExtractHashMutate_EndToEnd7zAndZip()
        {
            var engine = new NanaZipEngineService();
            Assert.IsTrue(engine.IsEngineAvailable, $"Missing native engine at {engine.EngineExecutablePath}");

            var workRoot = Path.Combine(Path.GetTempPath(), $"nanazip-e2e-{Guid.NewGuid():N}");
            var srcDir = Path.Combine(workRoot, "src");
            var subDir = Path.Combine(srcDir, "子目录");
            var out7z = Path.Combine(workRoot, "archive.7z");
            var outZip = Path.Combine(workRoot, "archive.zip");
            var extractDir = Path.Combine(workRoot, "extracted");

            try
            {
                Directory.CreateDirectory(subDir);
                var file1 = Path.Combine(srcDir, "测试文档.txt");
                var file2 = Path.Combine(subDir, "nested.json");
                File.WriteAllText(file1, "NanaZip Style B 极简线性工作台验证文本 - UTF8 内容。", new UTF8Encoding(false));
                var randomBytes = new byte[4096];
                new Random(42).NextBytes(randomBytes);
                File.WriteAllBytes(file2, randomBytes);

                // 1. Compress into 7z & zip
                var cmp7z = await engine.CompressAsync(new CompressOptions
                {
                    ArchivePath = out7z,
                    Format = "7z",
                    CompressionLevel = 5,
                    Method = "LZMA2",
                    SolidMode = true,
                    SourcePaths = new[] { Path.Combine(srcDir, "*") }
                });
                Assert.IsTrue(cmp7z.Success, $"7z compression failed: {cmp7z.ErrorOutput}\n{cmp7z.Output}");
                Assert.IsTrue(File.Exists(out7z));

                var cmpZip = await engine.CompressAsync(new CompressOptions
                {
                    ArchivePath = outZip,
                    Format = "zip",
                    CompressionLevel = 5,
                    Method = "Deflate",
                    SourcePaths = new[] { file1 }
                });
                Assert.IsTrue(cmpZip.Success, $"zip compression failed: {cmpZip.ErrorOutput}");

                // 2. List & verify virtual directory tree with Chinese names
                var (listRes, tree) = await engine.ListArchiveAsync(out7z);
                Assert.IsTrue(listRes.Success && tree != null, "ListArchiveAsync failed");
                Assert.AreEqual("7z", tree.Header.Type);
                var rootChildren = tree.GetChildren(string.Empty);
                Assert.IsTrue(rootChildren.Any(x => x.Name == "测试文档.txt" && !x.IsFolder), "Missing Chinese filename in root");
                Assert.IsTrue(rootChildren.Any(x => x.Name == "子目录" && x.IsFolder), "Missing Chinese subdir in root");
                var subChildren = tree.GetChildren("子目录");
                Assert.IsTrue(subChildren.Any(x => x.Name == "nested.json" && x.Size == 4096), "Missing nested.json in subdir");

                // 3. Test archive integrity
                var testRes = await engine.TestArchiveAsync(out7z);
                Assert.IsTrue(testRes.Success, $"TestArchiveAsync failed: {testRes.Output}");

                // 4. Extract & verify byte-for-byte fidelity
                var extRes = await engine.ExtractAsync(new ExtractOptions
                {
                    ArchivePath = out7z,
                    OutputDirectory = extractDir,
                    PreservePaths = true,
                    Overwrite = OverwriteMode.AskOrOverwriteAll
                });
                Assert.IsTrue(extRes.Success, $"ExtractAsync failed: {extRes.ErrorOutput}");
                CollectionAssert.AreEqual(File.ReadAllBytes(file1), File.ReadAllBytes(Path.Combine(extractDir, "测试文档.txt")));
                CollectionAssert.AreEqual(randomBytes, File.ReadAllBytes(Path.Combine(extractDir, "子目录", "nested.json")));

                // 5. Rename & delete inside archive
                var rnRes = await engine.RenameInArchiveAsync(outZip, "测试文档.txt", "renamed.txt");
                Assert.IsTrue(rnRes.Success, $"RenameInArchiveAsync failed: {rnRes.ErrorOutput}");
                var (_, renamedTree) = await engine.ListArchiveAsync(outZip);
                Assert.IsNotNull(renamedTree);
                Assert.IsTrue(renamedTree.GetChildren(string.Empty).Any(x => x.Name == "renamed.txt"));

                var delRes = await engine.DeleteFromArchiveAsync(outZip, new[] { "renamed.txt" });
                Assert.IsTrue(delRes.Success, $"DeleteFromArchiveAsync failed: {delRes.ErrorOutput}");

                // 6. Real hash computation matches .NET SHA256
                var hashRes = await engine.ComputeHashesAsync(new[] { file2 });
                Assert.IsTrue(hashRes.Success);
                var expectedSha256 = Convert.ToHexString(SHA256.HashData(randomBytes)).ToLowerInvariant();
                Assert.IsTrue(hashRes.SummaryDigests.TryGetValue("SHA256", out var actualSha256));
                Assert.AreEqual(expectedSha256, actualSha256.ToLowerInvariant());

                // 7. Split & combine round-trip
                var splitDir = Path.Combine(workRoot, "split");
                await engine.SplitFileAsync(file2, splitDir, volumeSizeBytes: 1500);
                var part1 = Path.Combine(splitDir, "nested.json.001");
                Assert.IsTrue(File.Exists(part1));
                Assert.IsTrue(File.Exists(Path.Combine(splitDir, "nested.json.003")));

                var combinedFile = Path.Combine(workRoot, "combined.bin");
                await engine.CombineFilesAsync(part1, combinedFile);
                CollectionAssert.AreEqual(randomBytes, File.ReadAllBytes(combinedFile));
            }
            finally
            {
                if (Directory.Exists(workRoot))
                    Directory.Delete(workRoot, recursive: true);
            }
        }

        [TestMethod]
        public async Task FilePaneNavigation_And_ModernSettings_WorkFast()
        {
            var settingsPath = Path.Combine(Path.GetTempPath(), $"nz-settings-{Guid.NewGuid():N}.json");
            var tempDir = Path.Combine(Path.GetTempPath(), $"nz-nav-{Guid.NewGuid():N}");
            try
            {
                Directory.CreateDirectory(tempDir);
                File.WriteAllText(Path.Combine(tempDir, "demo.7z"), "stub");
                File.WriteAllText(Path.Combine(tempDir, "notes.txt"), "hello");

                var s = new ModernSettings { ThemeMode = ThemeModePreference.Dark, DualPaneEnabled = true };
                s.Save(settingsPath);
                var loaded = ModernSettings.Load(settingsPath);
                Assert.AreEqual(ThemeModePreference.Dark, loaded.ThemeMode);
                Assert.IsTrue(loaded.DualPaneEnabled);

                var pane = new FilePaneViewModel(new NanaZipEngineService(), loaded, new HeadlessTestUIService());
                var sw = Stopwatch.StartNew();
                await pane.NavigateAsync(tempDir);
                sw.Stop();

                Assert.IsTrue(sw.ElapsedMilliseconds < 500, $"Expected fast directory load < 500ms, took {sw.ElapsedMilliseconds}ms");
                Assert.AreEqual(2, pane.Items.Count);
                Assert.AreEqual(1, pane.Items.Count(x => x.IsArchive));
            }
            finally
            {
                if (File.Exists(settingsPath)) File.Delete(settingsPath);
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
            }
        }
    }
}
