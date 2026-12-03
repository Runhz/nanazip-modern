using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace NanaZip.ModernWpf.Services
{
    public enum OverwriteMode
    {
        AskOrOverwriteAll = 0,
        SkipExisting = 1,
        AutoRenameExtracting = 2,
        AutoRenameExisting = 3
    }

    public sealed class ArchiveEntryItem
    {
        public string FullPath { get; init; } = string.Empty;
        public string Name { get; init; } = string.Empty;
        public bool IsFolder { get; init; }
        public long Size { get; init; }
        public long PackedSize { get; init; }
        public DateTime Modified { get; init; }
        public string Attributes { get; init; } = string.Empty;
        public string Crc { get; init; } = string.Empty;
        public bool Encrypted { get; init; }
        public string Method { get; init; } = string.Empty;
    }

    public sealed class ArchiveHeaderInfo
    {
        public string ArchivePath { get; init; } = string.Empty;
        public string Type { get; init; } = string.Empty;
        public long PhysicalSize { get; init; }
        public long HeadersSize { get; init; }
        public string Method { get; init; } = string.Empty;
        public bool IsSolid { get; init; }
        public string Blocks { get; init; } = string.Empty;
        public bool EncryptedHeaders { get; init; }
    }

    public sealed class ArchiveVirtualTree
    {
        private readonly Dictionary<string, List<ArchiveEntryItem>> _childrenByDir = new(StringComparer.OrdinalIgnoreCase);

        public ArchiveVirtualTree(ArchiveHeaderInfo header, IReadOnlyList<ArchiveEntryItem> allEntries)
        {
            Header = header;
            AllEntries = allEntries;
            BuildHierarchy(allEntries);
        }

        public ArchiveHeaderInfo Header { get; }
        public IReadOnlyList<ArchiveEntryItem> AllEntries { get; }

        public IReadOnlyList<ArchiveEntryItem> GetChildren(string? folderPath)
        {
            var key = NormalizeArchiveFolder(folderPath);
            return _childrenByDir.TryGetValue(key, out var list) ? list : Array.Empty<ArchiveEntryItem>();
        }

        public static string NormalizeArchiveFolder(string? path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return string.Empty;

            return path.Replace('\\', '/').Trim('/');
        }

        private void BuildHierarchy(IReadOnlyList<ArchiveEntryItem> entries)
        {
            _childrenByDir[string.Empty] = new List<ArchiveEntryItem>();
            var syntheticDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var existingPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var raw in entries)
            {
                var norm = raw.FullPath.Replace('\\', '/').Trim('/');
                if (string.IsNullOrEmpty(norm))
                    continue;

                existingPaths.Add(norm);
                var lastSlash = norm.LastIndexOf('/');
                var parent = lastSlash >= 0 ? norm[..lastSlash] : string.Empty;
                var leafName = lastSlash >= 0 ? norm[(lastSlash + 1)..] : norm;

                var item = new ArchiveEntryItem
                {
                    FullPath = norm,
                    Name = leafName,
                    IsFolder = raw.IsFolder,
                    Size = raw.Size,
                    PackedSize = raw.PackedSize,
                    Modified = raw.Modified,
                    Attributes = raw.Attributes,
                    Crc = raw.Crc,
                    Encrypted = raw.Encrypted,
                    Method = raw.Method
                };

                EnsureDirList(parent).Add(item);

                // Ensure synthetic intermediate directories exist when archives omit explicit folder records
                var walk = parent;
                while (!string.IsNullOrEmpty(walk))
                {
                    if (!syntheticDirs.Add(walk))
                        break;

                    var idx = walk.LastIndexOf('/');
                    walk = idx >= 0 ? walk[..idx] : string.Empty;
                }
            }

            foreach (var dirPath in syntheticDirs.OrderBy(x => x.Length))
            {
                if (existingPaths.Contains(dirPath))
                    continue;

                var idx = dirPath.LastIndexOf('/');
                var parent = idx >= 0 ? dirPath[..idx] : string.Empty;
                var name = idx >= 0 ? dirPath[(idx + 1)..] : dirPath;

                EnsureDirList(parent).Add(new ArchiveEntryItem
                {
                    FullPath = dirPath,
                    Name = name,
                    IsFolder = true
                });
            }
        }

        private List<ArchiveEntryItem> EnsureDirList(string dir)
        {
            if (!_childrenByDir.TryGetValue(dir, out var list))
            {
                list = new List<ArchiveEntryItem>();
                _childrenByDir[dir] = list;
            }
            return list;
        }
    }

    public sealed class CompressOptions
    {
        public string ArchivePath { get; init; } = string.Empty;
        public string Format { get; init; } = "7z";
        public int CompressionLevel { get; init; } = 5;
        public string Method { get; init; } = "LZMA2";
        public string? DictionarySize { get; init; }
        public bool SolidMode { get; init; } = true;
        public int Threads { get; init; } = Environment.ProcessorCount;
        public string? SplitVolume { get; init; }
        public string? Password { get; init; }
        public bool EncryptHeaders { get; init; } = true;
        public bool CreateSelfExtracting { get; init; }
        public bool DeleteFilesAfterCompression { get; init; }
        public IReadOnlyList<string> SourcePaths { get; init; } = Array.Empty<string>();
    }

    public sealed class ExtractOptions
    {
        public string ArchivePath { get; init; } = string.Empty;
        public string OutputDirectory { get; init; } = string.Empty;
        public bool PreservePaths { get; init; } = true;
        public OverwriteMode Overwrite { get; init; } = OverwriteMode.AskOrOverwriteAll;
        public string? Password { get; init; }
        public IReadOnlyList<string> InternalPaths { get; init; } = Array.Empty<string>();
    }

    public sealed class EngineOperationResult
    {
        public bool Success { get; init; }
        public bool RequiresPassword { get; init; }
        public int ExitCode { get; init; }
        public string Output { get; init; } = string.Empty;
        public string ErrorOutput { get; init; } = string.Empty;
    }

    public sealed class HashDigestItem
    {
        public string FileName { get; init; } = string.Empty;
        public long Size { get; init; }
        public string Crc32 { get; init; } = string.Empty;
        public string Crc64 { get; init; } = string.Empty;
        public string Sha1 { get; init; } = string.Empty;
        public string Sha256 { get; init; } = string.Empty;
        public string Blake2sp { get; init; } = string.Empty;
        public string Xxh64 { get; init; } = string.Empty;
    }

    public sealed class HashComputationResult
    {
        public bool Success { get; init; }
        public string RawOutput { get; init; } = string.Empty;
        public IReadOnlyList<HashDigestItem> Items { get; init; } = Array.Empty<HashDigestItem>();
        public Dictionary<string, string> SummaryDigests { get; init; } = new(StringComparer.OrdinalIgnoreCase);
    }

    public sealed class ProgressUpdate
    {
        public int Percent { get; init; }
        public string CurrentItem { get; init; } = string.Empty;
        public string StatusLine { get; init; } = string.Empty;
    }

    public sealed class NanaZipEngineService
    {
        private static readonly HashSet<string> ArchiveExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".7z", ".zip", ".rar", ".tar", ".gz", ".tgz", ".bz2", ".tbz", ".tbz2",
            ".xz", ".txz", ".zst", ".tzst", ".lz4", ".br", ".wim", ".esd", ".swm",
            ".iso", ".cab", ".msi", ".msp", ".dmg", ".rpm", ".deb", ".cpio", ".arj",
            ".lzh", ".lha", ".vhd", ".vhdx", ".vmdk", ".vdi", ".qcow2", ".apk", ".jar",
            ".war", ".ear", ".epub", ".xpi", ".crx", ".nupkg", ".asar", ".nsis", ".001"
        };

        private static readonly Regex PercentRegex = new(@"(?:^|\s)(\d{1,3})%(?:\s+(.*))?$", RegexOptions.Compiled);

        public NanaZipEngineService(string? engineExecutablePath = null)
        {
            EngineExecutablePath = engineExecutablePath ?? ResolveDefaultEnginePath();
        }

        public string EngineExecutablePath { get; }

        public bool IsEngineAvailable => File.Exists(EngineExecutablePath);

        public static bool IsSupportedArchiveFile(string? path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return false;

            var ext = Path.GetExtension(path);
            return !string.IsNullOrEmpty(ext) && ArchiveExtensions.Contains(ext);
        }

        public static string ResolveDefaultEnginePath()
        {
            var local = Path.Combine(AppContext.BaseDirectory, "NanaZip.Universal.Console.exe");
            if (File.Exists(local))
                return local;

            // Dev tree fallback
            var devCandidate = Path.GetFullPath(Path.Combine(
                AppContext.BaseDirectory, "..", "..", "..", "Binaries", "Release", "x64", "NanaZip.Universal.Console.exe"));
            return File.Exists(devCandidate) ? devCandidate : local;
        }

        public async Task<(EngineOperationResult Result, ArchiveVirtualTree? Tree)> ListArchiveAsync(
            string archivePath,
            string? password = null,
            CancellationToken cancellationToken = default)
        {
            var args = new List<string> { "l", "-slt", "-sccUTF-8" };
            if (!string.IsNullOrEmpty(password))
                args.Add($"-p{password}");
            args.Add(archivePath);

            var res = await RunProcessAsync(args, null, cancellationToken);
            if (!res.Success)
                return (res, null);

            var tree = ParseStructuredList(archivePath, res.Output);
            return (res, tree);
        }

        public async Task<EngineOperationResult> CompressAsync(
            CompressOptions options,
            IProgress<ProgressUpdate>? progress = null,
            CancellationToken cancellationToken = default)
        {
            var args = new List<string>
            {
                "a",
                "-y",
                "-sccUTF-8",
                "-bsp1",
                $"-t{options.Format}",
                $"-mx={options.CompressionLevel}"
            };

            if (!string.IsNullOrWhiteSpace(options.Method) &&
                !string.Equals(options.Method, "Default", StringComparison.OrdinalIgnoreCase))
            {
                if (string.Equals(options.Format, "7z", StringComparison.OrdinalIgnoreCase))
                    args.Add($"-m0={options.Method}");
                else if (string.Equals(options.Format, "zip", StringComparison.OrdinalIgnoreCase))
                    args.Add($"-mm={options.Method}");
            }

            if (!string.IsNullOrWhiteSpace(options.DictionarySize) &&
                string.Equals(options.Format, "7z", StringComparison.OrdinalIgnoreCase) &&
                options.CompressionLevel > 0)
            {
                args.Add($"-md={options.DictionarySize}");
            }

            if (string.Equals(options.Format, "7z", StringComparison.OrdinalIgnoreCase))
                args.Add(options.SolidMode ? "-ms=on" : "-ms=off");

            if (options.Threads > 0)
                args.Add($"-mmt={options.Threads}");

            if (!string.IsNullOrWhiteSpace(options.SplitVolume))
                args.Add($"-v{options.SplitVolume.Trim()}");

            if (!string.IsNullOrEmpty(options.Password))
            {
                args.Add($"-p{options.Password}");
                if (options.EncryptHeaders && string.Equals(options.Format, "7z", StringComparison.OrdinalIgnoreCase))
                    args.Add("-mhe=on");
            }

            if (options.CreateSelfExtracting && string.Equals(options.Format, "7z", StringComparison.OrdinalIgnoreCase))
            {
                var guiSfx = Path.Combine(Path.GetDirectoryName(EngineExecutablePath) ?? string.Empty, "NanaZip.Core.Windows.sfx");
                args.Add(File.Exists(guiSfx) ? $"-sfx{guiSfx}" : "-sfx");
            }

            if (options.DeleteFilesAfterCompression)
                args.Add("-sdel");

            args.Add(options.ArchivePath);
            foreach (var src in options.SourcePaths)
                args.Add(src);

            return await RunProcessAsync(args, progress, cancellationToken);
        }

        public async Task<EngineOperationResult> ExtractAsync(
            ExtractOptions options,
            IProgress<ProgressUpdate>? progress = null,
            CancellationToken cancellationToken = default)
        {
            var args = new List<string>
            {
                options.PreservePaths ? "x" : "e",
                "-y",
                "-sccUTF-8",
                "-bsp1",
                $"-o{options.OutputDirectory}"
            };

            args.Add(options.Overwrite switch
            {
                OverwriteMode.SkipExisting => "-aos",
                OverwriteMode.AutoRenameExtracting => "-aou",
                OverwriteMode.AutoRenameExisting => "-aot",
                _ => "-aoa"
            });

            if (!string.IsNullOrEmpty(options.Password))
                args.Add($"-p{options.Password}");

            args.Add(options.ArchivePath);

            string? tempListFile = null;
            try
            {
                if (options.InternalPaths.Count > 0)
                {
                    tempListFile = Path.Combine(Path.GetTempPath(), $"nz-extract-{Guid.NewGuid():N}.txt");
                    File.WriteAllLines(tempListFile, options.InternalPaths, new UTF8Encoding(false));
                    args.Add($"@{tempListFile}");
                }

                return await RunProcessAsync(args, progress, cancellationToken);
            }
            finally
            {
                if (tempListFile != null && File.Exists(tempListFile))
                {
                    try { File.Delete(tempListFile); }
                    catch { }
                }
            }
        }

        public Task<EngineOperationResult> TestArchiveAsync(
            string archivePath,
            string? password = null,
            IProgress<ProgressUpdate>? progress = null,
            CancellationToken cancellationToken = default)
        {
            var args = new List<string> { "t", "-y", "-sccUTF-8", "-bsp1" };
            if (!string.IsNullOrEmpty(password))
                args.Add($"-p{password}");
            args.Add(archivePath);
            return RunProcessAsync(args, progress, cancellationToken);
        }

        public async Task<EngineOperationResult> DeleteFromArchiveAsync(
            string archivePath,
            IReadOnlyList<string> internalPaths,
            string? password = null,
            IProgress<ProgressUpdate>? progress = null,
            CancellationToken cancellationToken = default)
        {
            var args = new List<string> { "d", "-y", "-sccUTF-8", "-bsp1" };
            if (!string.IsNullOrEmpty(password))
                args.Add($"-p{password}");
            args.Add(archivePath);

            var tempListFile = Path.Combine(Path.GetTempPath(), $"nz-del-{Guid.NewGuid():N}.txt");
            try
            {
                File.WriteAllLines(tempListFile, internalPaths, new UTF8Encoding(false));
                args.Add($"@{tempListFile}");
                return await RunProcessAsync(args, progress, cancellationToken);
            }
            finally
            {
                try { File.Delete(tempListFile); }
                catch { }
            }
        }

        public Task<EngineOperationResult> RenameInArchiveAsync(
            string archivePath,
            string oldInternalPath,
            string newInternalPath,
            string? password = null,
            CancellationToken cancellationToken = default)
        {
            var args = new List<string> { "rn", "-y", "-sccUTF-8" };
            if (!string.IsNullOrEmpty(password))
                args.Add($"-p{password}");
            args.Add(archivePath);
            args.Add(oldInternalPath);
            args.Add(newInternalPath);
            return RunProcessAsync(args, null, cancellationToken);
        }

        public async Task<HashComputationResult> ComputeHashesAsync(
            IReadOnlyList<string> fileOrDirPaths,
            IProgress<ProgressUpdate>? progress = null,
            CancellationToken cancellationToken = default)
        {
            var args = new List<string>
            {
                "h",
                "-sccUTF-8",
                "-bsp1",
                "-scrcCRC32",
                "-scrcCRC64",
                "-scrcSHA256",
                "-scrcSHA1",
                "-scrcBLAKE2sp",
                "-scrcXXH64"
            };
            foreach (var path in fileOrDirPaths)
                args.Add(path);

            var res = await RunProcessAsync(args, progress, cancellationToken);
            return ParseHashOutput(res);
        }

        public Task<EngineOperationResult> RunBenchmarkAsync(
            int threads,
            string? dictionary,
            IProgress<ProgressUpdate>? progress = null,
            CancellationToken cancellationToken = default)
        {
            var args = new List<string> { "b", "-sccUTF-8" };
            if (threads > 0)
                args.Add($"-mmt={threads}");
            if (!string.IsNullOrWhiteSpace(dictionary))
                args.Add($"-md={dictionary}");
            return RunProcessAsync(args, progress, cancellationToken);
        }

        public Task<EngineOperationResult> GetCodecInfoAsync(CancellationToken cancellationToken = default)
        {
            return RunProcessAsync(new[] { "i", "-sccUTF-8" }, null, cancellationToken);
        }

        public async Task SplitFileAsync(
            string sourceFile,
            string outputDirectory,
            long volumeSizeBytes,
            IProgress<ProgressUpdate>? progress = null,
            CancellationToken cancellationToken = default)
        {
            if (volumeSizeBytes <= 0)
                throw new ArgumentOutOfRangeException(nameof(volumeSizeBytes));

            Directory.CreateDirectory(outputDirectory);
            var fileName = Path.GetFileName(sourceFile);
            var buffer = new byte[1024 * 1024];

            await using var src = new FileStream(sourceFile, FileMode.Open, FileAccess.Read, FileShare.Read, buffer.Length, useAsync: true);
            var totalBytes = src.Length;
            long writtenTotal = 0;
            var partIndex = 1;

            while (writtenTotal < totalBytes || partIndex == 1)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var partPath = Path.Combine(outputDirectory, $"{fileName}.{partIndex:D3}");
                await using var dst = new FileStream(partPath, FileMode.Create, FileAccess.Write, FileShare.None, buffer.Length, useAsync: true);

                long partRemaining = volumeSizeBytes;
                while (partRemaining > 0)
                {
                    var toRead = (int)Math.Min(buffer.Length, partRemaining);
                    var read = await src.ReadAsync(buffer.AsMemory(0, toRead), cancellationToken);
                    if (read == 0)
                        break;

                    await dst.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                    writtenTotal += read;
                    partRemaining -= read;

                    var pct = totalBytes > 0 ? (int)Math.Min(100, writtenTotal * 100 / totalBytes) : 100;
                    progress?.Report(new ProgressUpdate
                    {
                        Percent = pct,
                        CurrentItem = Path.GetFileName(partPath),
                        StatusLine = $"正在分卷 {Path.GetFileName(partPath)}..."
                    });
                }

                if (writtenTotal >= totalBytes)
                    break;
                partIndex++;
            }
        }

        public async Task CombineFilesAsync(
            string firstPartFile,
            string destinationFile,
            IProgress<ProgressUpdate>? progress = null,
            CancellationToken cancellationToken = default)
        {
            var dir = Path.GetDirectoryName(firstPartFile) ?? string.Empty;
            var name = Path.GetFileName(firstPartFile);
            var ext = Path.GetExtension(name);
            var baseName = name[..^ext.Length];

            var parts = new List<string>();
            for (var idx = 1; ; idx++)
            {
                var candidate = Path.Combine(dir, $"{baseName}.{idx:D3}");
                if (!File.Exists(candidate))
                    break;
                parts.Add(candidate);
            }

            if (parts.Count == 0)
                throw new FileNotFoundException("未找到编号为 .001/.002 的连续分卷文件。", firstPartFile);

            var destDir = Path.GetDirectoryName(destinationFile);
            if (!string.IsNullOrEmpty(destDir))
                Directory.CreateDirectory(destDir);

            var totalBytes = parts.Sum(p => new FileInfo(p).Length);
            long written = 0;
            var buffer = new byte[1024 * 1024];

            await using var dst = new FileStream(destinationFile, FileMode.Create, FileAccess.Write, FileShare.None, buffer.Length, useAsync: true);
            foreach (var part in parts)
            {
                cancellationToken.ThrowIfCancellationRequested();
                await using var src = new FileStream(part, FileMode.Open, FileAccess.Read, FileShare.Read, buffer.Length, useAsync: true);
                int read;
                while ((read = await src.ReadAsync(buffer.AsMemory(), cancellationToken)) > 0)
                {
                    await dst.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                    written += read;
                    var pct = totalBytes > 0 ? (int)Math.Min(100, written * 100 / totalBytes) : 100;
                    progress?.Report(new ProgressUpdate
                    {
                        Percent = pct,
                        CurrentItem = Path.GetFileName(part),
                        StatusLine = $"正在合并 {Path.GetFileName(part)}..."
                    });
                }
            }
        }

        private async Task<EngineOperationResult> RunProcessAsync(
            IEnumerable<string> arguments,
            IProgress<ProgressUpdate>? progress,
            CancellationToken cancellationToken)
        {
            if (!IsEngineAvailable)
            {
                return new EngineOperationResult
                {
                    Success = false,
                    ExitCode = -1,
                    ErrorOutput = $"未找到 NanaZip 核心引擎可执行文件：{EngineExecutablePath}"
                };
            }

            var psi = new ProcessStartInfo
            {
                FileName = EngineExecutablePath,
                WorkingDirectory = Path.GetDirectoryName(EngineExecutablePath) ?? AppContext.BaseDirectory,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };

            foreach (var arg in arguments)
                psi.ArgumentList.Add(arg);

            using var process = new Process { StartInfo = psi };
            if (!process.Start())
            {
                return new EngineOperationResult
                {
                    Success = false,
                    ExitCode = -1,
                    ErrorOutput = "无法启动 NanaZip.Universal.Console.exe 进程。"
                };
            }

            // Close stdin immediately so password/overwrite prompts never block GUI worker threads
            try { process.StandardInput.Close(); }
            catch { }

            using var ctr = cancellationToken.Register(() =>
            {
                try
                {
                    if (!process.HasExited)
                        process.Kill(entireProcessTree: true);
                }
                catch
                {
                }
            });

            var stdoutBuilder = new StringBuilder();
            var stderrBuilder = new StringBuilder();

            var outTask = ReadStreamAsync(process.StandardOutput, stdoutBuilder, progress, cancellationToken);
            var errTask = ReadStreamAsync(process.StandardError, stderrBuilder, null, cancellationToken);

            await process.WaitForExitAsync(cancellationToken);
            await Task.WhenAll(outTask, errTask);

            var outStr = stdoutBuilder.ToString();
            var errStr = stderrBuilder.ToString();
            var combined = outStr + "\n" + errStr;
            var needsPwd = combined.Contains("Wrong password", StringComparison.OrdinalIgnoreCase)
                           || combined.Contains("Enter password", StringComparison.OrdinalIgnoreCase)
                           || combined.Contains("Can not open encrypted archive", StringComparison.OrdinalIgnoreCase);

            return new EngineOperationResult
            {
                Success = process.ExitCode == 0,
                RequiresPassword = needsPwd && process.ExitCode != 0,
                ExitCode = process.ExitCode,
                Output = outStr,
                ErrorOutput = errStr
            };
        }

        private static async Task ReadStreamAsync(
            StreamReader reader,
            StringBuilder buffer,
            IProgress<ProgressUpdate>? progress,
            CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var line = await reader.ReadLineAsync(cancellationToken);
                if (line == null)
                    break;

                buffer.AppendLine(line);
                if (progress != null)
                {
                    var trimmed = line.Trim();
                    var m = PercentRegex.Match(trimmed);
                    if (m.Success && int.TryParse(m.Groups[1].Value, out var pct))
                    {
                        progress.Report(new ProgressUpdate
                        {
                            Percent = Math.Clamp(pct, 0, 100),
                            CurrentItem = m.Groups[2].Value.Trim(),
                            StatusLine = trimmed
                        });
                    }
                    else if (!string.IsNullOrWhiteSpace(trimmed))
                    {
                        progress.Report(new ProgressUpdate
                        {
                            Percent = -1,
                            StatusLine = trimmed
                        });
                    }
                }
            }
        }

        internal static ArchiveVirtualTree ParseStructuredList(string archivePath, string stdout)
        {
            var lines = stdout.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
            var inHeader = false;
            var inEntries = false;

            string type = string.Empty, method = string.Empty, blocks = string.Empty;
            long physSize = 0, hdrSize = 0;
            bool solid = false, encHeaders = false;

            var entries = new List<ArchiveEntryItem>();
            string curPath = string.Empty, curAttr = string.Empty, curCrc = string.Empty, curMethod = string.Empty;
            bool curFolder = false, curEncrypted = false, hasPending = false;
            long curSize = 0, curPacked = 0;
            DateTime curMod = DateTime.MinValue;

            void FlushEntry()
            {
                if (!hasPending || string.IsNullOrEmpty(curPath))
                    return;

                var isFolder = curFolder || (!string.IsNullOrEmpty(curAttr) && curAttr.StartsWith('D'));
                entries.Add(new ArchiveEntryItem
                {
                    FullPath = curPath,
                    IsFolder = isFolder,
                    Size = curSize,
                    PackedSize = curPacked,
                    Modified = curMod,
                    Attributes = curAttr,
                    Crc = curCrc,
                    Encrypted = curEncrypted,
                    Method = curMethod
                });

                curPath = curAttr = curCrc = curMethod = string.Empty;
                curFolder = curEncrypted = hasPending = false;
                curSize = curPacked = 0;
                curMod = DateTime.MinValue;
            }

            foreach (var rawLine in lines)
            {
                var line = rawLine.TrimEnd();
                if (!inEntries)
                {
                    if (line == "--")
                    {
                        inHeader = true;
                        continue;
                    }
                    if (line == "----------")
                    {
                        inHeader = false;
                        inEntries = true;
                        continue;
                    }

                    if (inHeader)
                    {
                        var eq = line.IndexOf(" = ", StringComparison.Ordinal);
                        if (eq > 0)
                        {
                            var k = line[..eq];
                            var v = line[(eq + 3)..];
                            switch (k)
                            {
                                case "Type": type = v; break;
                                case "Physical Size": long.TryParse(v, out physSize); break;
                                case "Headers Size": long.TryParse(v, out hdrSize); break;
                                case "Method": method = v; break;
                                case "Solid": solid = v == "+"; break;
                                case "Blocks": blocks = v; break;
                                case "Encrypted": encHeaders = v == "+"; break;
                            }
                        }
                    }
                    continue;
                }

                if (string.IsNullOrWhiteSpace(line))
                {
                    FlushEntry();
                    continue;
                }

                var sep = line.IndexOf(" = ", StringComparison.Ordinal);
                if (sep <= 0)
                    continue;

                var key = line[..sep];
                var val = line[(sep + 3)..];
                switch (key)
                {
                    case "Path":
                        FlushEntry();
                        curPath = val;
                        hasPending = true;
                        break;
                    case "Folder":
                        curFolder = val == "+";
                        break;
                    case "Size":
                        long.TryParse(val, out curSize);
                        break;
                    case "Packed Size":
                        long.TryParse(val, out curPacked);
                        break;
                    case "Modified":
                        DateTime.TryParse(val, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out curMod);
                        break;
                    case "Attributes":
                        curAttr = val;
                        break;
                    case "CRC":
                        curCrc = val;
                        break;
                    case "Encrypted":
                        curEncrypted = val == "+";
                        break;
                    case "Method":
                        curMethod = val;
                        break;
                }
            }

            FlushEntry();

            var header = new ArchiveHeaderInfo
            {
                ArchivePath = archivePath,
                Type = type,
                PhysicalSize = physSize,
                HeadersSize = hdrSize,
                Method = method,
                IsSolid = solid,
                Blocks = blocks,
                EncryptedHeaders = encHeaders
            };

            return new ArchiveVirtualTree(header, entries);
        }

        internal static HashComputationResult ParseHashOutput(EngineOperationResult res)
        {
            var summary = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var items = new List<HashDigestItem>();

            var lines = res.Output.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
            string? headerLine = null;
            string? dashLine = null;
            var inTable = false;

            foreach (var raw in lines)
            {
                var line = raw.TrimEnd();
                if (line.StartsWith("CRC32 ", StringComparison.Ordinal) && line.Contains("Name", StringComparison.Ordinal))
                {
                    headerLine = line;
                    continue;
                }

                if (headerLine != null && line.StartsWith("---", StringComparison.Ordinal) && line.Contains(' '))
                {
                    if (!inTable)
                    {
                        dashLine = line;
                        inTable = true;
                        continue;
                    }

                    inTable = false;
                    continue;
                }

                if (inTable && headerLine != null && dashLine != null && !string.IsNullOrWhiteSpace(line))
                {
                    var item = ParseHashTableRow(headerLine, dashLine, line);
                    if (item != null)
                        items.Add(item);
                    continue;
                }

                var forDataIdx = line.IndexOf(" for data:", StringComparison.OrdinalIgnoreCase);
                if (forDataIdx > 0)
                {
                    var alg = line[..forDataIdx].Trim();
                    var digest = line[(forDataIdx + " for data:".Length)..].Trim();
                    if (!string.IsNullOrEmpty(alg) && !string.IsNullOrEmpty(digest))
                        summary[alg] = digest;
                }
            }

            return new HashComputationResult
            {
                Success = res.Success,
                RawOutput = res.Output,
                Items = items,
                SummaryDigests = summary
            };
        }

        private static HashDigestItem? ParseHashTableRow(string header, string dashes, string row)
        {
            var cols = new List<(string Header, int Start, int End)>();
            var i = 0;
            while (i < dashes.Length)
            {
                if (dashes[i] != '-')
                {
                    i++;
                    continue;
                }

                var start = i;
                while (i < dashes.Length && dashes[i] == '-')
                    i++;
                var end = i;
                var hdrSlice = start < header.Length
                    ? header[start..Math.Min(end, header.Length)].Trim()
                    : string.Empty;
                cols.Add((hdrSlice, start, end));
            }

            if (cols.Count < 2)
                return null;

            string GetSlice(int idx)
            {
                var col = cols[idx];
                if (col.Start >= row.Length)
                    return string.Empty;

                // Last column ("Name") can extend past header dashes
                if (idx == cols.Count - 1)
                    return row[col.Start..].Trim();

                return row[col.Start..Math.Min(col.End, row.Length)].Trim();
            }

            string crc32 = string.Empty, crc64 = string.Empty, sha256 = string.Empty,
                   sha1 = string.Empty, blake2sp = string.Empty, xxh64 = string.Empty, fileName = string.Empty;
            long size = 0;

            for (var c = 0; c < cols.Count; c++)
            {
                var h = cols[c].Header;
                var val = GetSlice(c);
                if (h.Equals("CRC32", StringComparison.OrdinalIgnoreCase)) crc32 = val;
                else if (h.Equals("CRC64", StringComparison.OrdinalIgnoreCase)) crc64 = val;
                else if (h.Equals("SHA256", StringComparison.OrdinalIgnoreCase)) sha256 = val;
                else if (h.Equals("SHA1", StringComparison.OrdinalIgnoreCase)) sha1 = val;
                else if (h.Equals("BLAKE2sp", StringComparison.OrdinalIgnoreCase)) blake2sp = val;
                else if (h.Equals("XXH64", StringComparison.OrdinalIgnoreCase)) xxh64 = val;
                else if (h.Equals("Size", StringComparison.OrdinalIgnoreCase)) long.TryParse(val, out size);
                else if (h.Equals("Name", StringComparison.OrdinalIgnoreCase)) fileName = val;
            }

            return new HashDigestItem
            {
                FileName = fileName,
                Size = size,
                Crc32 = crc32,
                Crc64 = crc64,
                Sha256 = sha256,
                Sha1 = sha1,
                Blake2sp = blake2sp,
                Xxh64 = xxh64
            };
        }

        public static string FormatBytes(long bytes)
        {
            if (bytes < 0)
                return "—";
            if (bytes == 0)
                return "0 B";

            const double kb = 1024.0;
            const double mb = kb * 1024.0;
            const double gb = mb * 1024.0;

            if (bytes >= gb) return $"{bytes / gb:0.##} GB";
            if (bytes >= mb) return $"{bytes / mb:0.#} MB";
            if (bytes >= kb) return $"{bytes / kb:0.#} KB";
            return $"{bytes} B";
        }
    }
}
