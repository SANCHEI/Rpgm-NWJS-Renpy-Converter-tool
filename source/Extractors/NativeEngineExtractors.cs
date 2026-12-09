using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

namespace RpgmvpConverterWinForms
{
    internal static class NativeExtractorHelpers
    {
        public static string Root(string inputPath)
        {
            return GameFileLocator.InputDirectory(inputPath);
        }

        public static string DefaultOutput(string inputPath)
        {
            return Path.Combine(Root(inputPath), "extracted");
        }
    }

    internal sealed class KirikiriXp3ExtractorAdapter : AssetExtractorBase
    {
        public override string Id { get { return "kirikiri-xp3"; } }
        public override string DisplayName { get { return "KiriKiri XP3"; } }

        public override bool CanExtract(string inputPath)
        {
            string root = NativeExtractorHelpers.Root(inputPath);
            return Directory.Exists(root) && KirikiriXp3Extractor.FindArchives(root, NativeExtractorHelpers.DefaultOutput(root)).Count > 0;
        }

        public override CollectorResult Run(ExtractionRequest request)
        {
            string rootPath = NativeExtractorHelpers.Root(request.InputPath);
            Directory.CreateDirectory(request.OutputDir);
            int archiveCount = KirikiriXp3Extractor.FindArchives(rootPath, request.OutputDir).Count;
            int processed = 0;
            request.ReportProgress(DisplayName, 0, archiveCount, 0);
            Xp3ExtractionResult total = KirikiriXp3Extractor.ExtractAll(
                rootPath,
                request.OutputDir,
                delegate(string line)
                {
                    request.Log(line);
                    processed++;
                    request.ReportProgress(DisplayName, Math.Min(processed, archiveCount), archiveCount, 0);
                },
                delegate { return request.IsCancellationRequested; });
            return new CollectorResult(total.Extracted, total.Bytes, total.Renamed, 0, total.Errors);
        }
    }

    internal sealed class DataArcExtractorAdapter : AssetExtractorBase
    {
        public override string Id { get { return "data-arc"; } }
        public override string DisplayName { get { return "Data ARC"; } }

        public override bool CanExtract(string inputPath)
        {
            string root = NativeExtractorHelpers.Root(inputPath);
            return Directory.Exists(root) && ArcExtractor.FindArchives(root, NativeExtractorHelpers.DefaultOutput(root)).Count > 0;
        }

        public override CollectorResult Run(ExtractionRequest request)
        {
            string rootPath = NativeExtractorHelpers.Root(request.InputPath);
            Directory.CreateDirectory(request.OutputDir);
            int processed = 0;
            ArcExtractionResult total = ArcExtractor.ExtractAll(
                rootPath,
                request.OutputDir,
                delegate(string line)
                {
                    request.Log(line);
                    request.ReportProgress(DisplayName, ++processed, 0, 0);
                },
                delegate { return request.IsCancellationRequested; });
            return new CollectorResult(total.Extracted, total.Bytes, total.Renamed, total.Skipped, total.Errors);
        }
    }

    internal sealed class GameMakerExtractorAdapter : AssetExtractorBase
    {
        public override string Id { get { return "gamemaker"; } }
        public override string DisplayName { get { return "GameMaker"; } }

        public override bool CanExtract(string inputPath)
        {
            string root = NativeExtractorHelpers.Root(inputPath);
            return Directory.Exists(root) && GameMakerExtractor.HasNativeSupport(root, Path.Combine(root, "extracted", "gamemaker"));
        }

        public override CollectorResult Run(ExtractionRequest request)
        {
            string rootPath = NativeExtractorHelpers.Root(request.InputPath);
            Directory.CreateDirectory(request.OutputDir);
            int processed = 0;
            GameMakerResult total = GameMakerExtractor.ExtractAll(
                rootPath,
                request.OutputDir,
                delegate(string line)
                {
                    request.Log(line);
                    request.ReportProgress(DisplayName, ++processed, 0, 0);
                },
                delegate { return request.IsCancellationRequested; });
            return new CollectorResult(total.Extracted, total.Bytes, total.Renamed, total.Skipped, total.Errors);
        }
    }

    internal sealed class AliceSactExtractorAdapter : AssetExtractorBase
    {
        public override string Id { get { return "alice-sact"; } }
        public override string DisplayName { get { return "AliceSoft SACT"; } }

        public override bool CanExtract(string inputPath)
        {
            string root = NativeExtractorHelpers.Root(inputPath);
            return Directory.Exists(root) && AliceSactExtractor.FindArchives(root, NativeExtractorHelpers.DefaultOutput(root)).Count > 0;
        }

        public override CollectorResult Run(ExtractionRequest request)
        {
            string rootPath = NativeExtractorHelpers.Root(request.InputPath);
            Directory.CreateDirectory(request.OutputDir);
            AliceSactResult archives = AliceSactExtractor.ExtractAll(
                rootPath,
                request.OutputDir,
                delegate(string line) { request.Log(line); },
                delegate { return request.IsCancellationRequested; });
            List<string> loose = AssetCollectors.GetLooseResourceFiles(rootPath, request.OutputDir);
            CollectorResult copied = AssetCollectors.CopyFiles(rootPath, loose, request.OutputDir, "loose");
            request.Log("AliceSoft SACT: " + archives.Archives + " archive(s), " + archives.Files
                + " entries listed, " + archives.OpaqueEntries + " opaque CG entries kept inside archives");
            return new CollectorResult(
                copied.Extracted + archives.Files, copied.Bytes + archives.Bytes,
                copied.Renamed + archives.Renamed, copied.Skipped, archives.Errors);
        }
    }

    internal sealed class HspDpmExtractorAdapter : AssetExtractorBase
    {
        public override string Id { get { return "hsp-dpm"; } }
        public override string DisplayName { get { return "HSP DPM"; } }

        public override bool CanExtract(string inputPath)
        {
            string root = NativeExtractorHelpers.Root(inputPath);
            return Directory.Exists(root) && HspDpmExtractor.FindArchives(root, NativeExtractorHelpers.DefaultOutput(root)).Count > 0;
        }

        public override CollectorResult Run(ExtractionRequest request)
        {
            string rootPath = NativeExtractorHelpers.Root(request.InputPath);
            Directory.CreateDirectory(request.OutputDir);
            DpmManifestResult manifests = HspDpmExtractor.WriteManifests(
                rootPath,
                request.OutputDir,
                delegate(string line) { request.Log(line); },
                delegate { return request.IsCancellationRequested; });
            List<string> loose = AssetCollectors.GetLooseResourceFiles(rootPath, request.OutputDir);
            CollectorResult copied = AssetCollectors.CopyFiles(rootPath, loose, request.OutputDir, "loose");
            request.Log("HSP DPM: " + manifests.Archives + " archive(s), " + manifests.Files + " file(s) listed (encrypted, kept inside archives)");
            return new CollectorResult(copied.Extracted, copied.Bytes, copied.Renamed, copied.Skipped, manifests.Errors);
        }
    }

    internal sealed class TyranoExtractorAdapter : AssetExtractorBase
    {
        public override string Id { get { return "tyrano"; } }
        public override string DisplayName { get { return "TyranoScript"; } }

        public override bool CanExtract(string inputPath)
        {
            string root = NativeExtractorHelpers.Root(inputPath);
            return Directory.Exists(root) && GameFileLocator.GetTyranoFiles(root, NativeExtractorHelpers.DefaultOutput(root)).Count > 0;
        }

        public override CollectorResult Run(ExtractionRequest request)
        {
            string rootPath = NativeExtractorHelpers.Root(request.InputPath);
            Directory.CreateDirectory(request.OutputDir);
            List<string> files = GameFileLocator.GetTyranoFiles(rootPath, request.OutputDir);
            FileExporter exporter = new FileExporter(request.ThrowIfCancellationRequested, request.Log);
            NwjsCopyStats stats = exporter.CopyLooseFiles(rootPath, files, request.OutputDir, "");
            return new CollectorResult(stats.Extracted, stats.Bytes, stats.Renamed, stats.Skipped, 0);
        }
    }

    internal sealed class AndroidApkExtractorAdapter : AssetExtractorBase
    {
        public override string Id { get { return "android-apk"; } }
        public override string DisplayName { get { return "Android APK"; } }

        public override bool CanExtract(string inputPath)
        {
            return AssetCollectors.FindInputFiles(inputPath, ".apk").Count > 0;
        }

        public override CollectorResult Run(ExtractionRequest request)
        {
            AndroidApkExtractorService service = new AndroidApkExtractorService(
                delegate { return request.IsCancellationRequested; },
                request.Log,
                delegate(int processed, int total, long bytes) { request.ReportProgress(DisplayName, processed, total, bytes); });
            ApkExtractionResult result = service.Extract(request.InputPath, request.OutputDir);
            return new CollectorResult(result.Extracted, result.Bytes, result.Renamed, result.Skipped, result.Errors);
        }
    }

    /// <summary>Godot PCK extraction without the Python runtime. The optional "key" option is the encryption key.</summary>
    internal sealed class GodotExtractorAdapter : AssetExtractorBase
    {
        public override string Id { get { return "godot"; } }
        public override string DisplayName { get { return "Godot"; } }

        public override bool CanExtract(string inputPath)
        {
            string root = NativeExtractorHelpers.Root(inputPath);
            string gamePath = File.Exists(inputPath) ? inputPath : root;
            List<string> archives = GodotExtractor.FindArchives(gamePath, NativeExtractorHelpers.DefaultOutput(root));
            if (archives.Count == 0) return false;
            foreach (string archive in archives)
                if (!GodotExtractor.HasNativeSupport(archive)) return false;
            return true;
        }

        public override CollectorResult Run(ExtractionRequest request)
        {
            string rootPath = NativeExtractorHelpers.Root(request.InputPath);
            string gamePath = File.Exists(request.InputPath) ? request.InputPath : rootPath;
            GodotExtractionResult total = GodotExtractor.ExtractAll(
                gamePath,
                request.OutputDir,
                request.GetOption("key", ""),
                request.Log,
                delegate { return request.IsCancellationRequested; });
            return new CollectorResult(total.Extracted, total.Bytes, total.Renamed, total.Skipped, total.Errors);
        }
    }

    /// <summary>
    /// Java JAR archives and loose "res" folders. Option "mode": images, images-text, text, all or
    /// images-svg (default; also renders SVG previews through resvg).
    /// </summary>
    internal sealed class JavaExtractorAdapter : AssetExtractorBase
    {
        private static JavaSvgPreviewRenderer activeRenderer;
        private static readonly object ActiveSync = new object();

        public override string Id { get { return "java"; } }
        public override string DisplayName { get { return "Java game / JAR"; } }

        /// <summary>Kills the SVG renderer processes of a running Java extraction, if any.</summary>
        public static void CancelActive()
        {
            JavaSvgPreviewRenderer renderer;
            lock (ActiveSync) renderer = activeRenderer;
            if (renderer != null) renderer.Cancel();
        }

        public override bool CanExtract(string inputPath)
        {
            string root = NativeExtractorHelpers.Root(inputPath);
            if (!Directory.Exists(root)) return false;
            if (GameFileLocator.FindJavaArchives(inputPath).Count > 0) return true;
            return GameFileLocator.GetJavaLooseFiles(root, NativeExtractorHelpers.DefaultOutput(root), "images-svg").Count > 0;
        }

        public override CollectorResult Run(ExtractionRequest request)
        {
            string mode = request.GetOption("mode", "images-svg");
            string inputPath = request.InputPath;
            string outputDir = request.OutputDir;
            string rootPath = GameFileLocator.InputDirectory(inputPath);
            Directory.CreateDirectory(outputDir);
            List<string> archives = GameFileLocator.FindJavaArchives(inputPath);
            bool allResources = string.Equals(mode, "all", StringComparison.OrdinalIgnoreCase);
            bool textOnly = string.Equals(mode, "text", StringComparison.OrdinalIgnoreCase);
            bool imagesText = string.Equals(mode, "images-text", StringComparison.OrdinalIgnoreCase);
            bool renderPreviews = string.Equals(mode, "images-svg", StringComparison.OrdinalIgnoreCase);
            FileExporter exporter = new FileExporter(request.ThrowIfCancellationRequested, request.Log);
            List<string> looseFiles = GameFileLocator.GetJavaLooseFiles(rootPath, outputDir, mode);
            List<string> extractedPaths = new List<string>();
            NwjsCopyStats loose = exporter.CopyLooseFiles(rootPath, looseFiles, outputDir, "loose", extractedPaths, true);
            int extracted = loose.Extracted;
            long bytes = loose.Bytes;
            int errors = 0;
            int renamed = loose.Renamed;
            int skipped = loose.Skipped;
            int total = looseFiles.Count + archives.Count;

            if (looseFiles.Count > 0)
                request.ReportProgress("Java", looseFiles.Count, total, bytes);

            Func<string, bool> filter = allResources ? null : (textOnly ? (Func<string, bool>)GameFileLocator.IsJavaTextFile : (imagesText ? (Func<string, bool>)GameFileLocator.IsJavaImageOrTextFile : (Func<string, bool>)GameFileLocator.IsJavaImageFile));
            for (int i = 0; i < archives.Count; i++)
            {
                request.ThrowIfCancellationRequested();
                string archive = archives[i];
                try
                {
                    NwjsCopyStats stats = exporter.ExtractZipArchive(
                        archive,
                        outputDir,
                        Path.Combine("archives", Path.GetFileNameWithoutExtension(archive)),
                        filter,
                        extractedPaths,
                        true);
                    extracted += stats.Extracted;
                    bytes += stats.Bytes;
                    renamed += stats.Renamed;
                    skipped += stats.Skipped;
                }
                catch (InvalidDataException ex)
                {
                    skipped++;
                    request.Log("Java JAR skipped: " + archive + ": " + ex.Message);
                }
                catch (Exception ex)
                {
                    errors++;
                    request.Log("WARN:" + archive + ":" + ex.Message);
                }
                request.ReportProgress("Java", looseFiles.Count + i + 1, total, bytes);
            }

            if (renderPreviews)
            {
                JavaSvgPreviewRenderer renderer = new JavaSvgPreviewRenderer(
                    delegate { return request.IsCancellationRequested; },
                    request.ThrowIfCancellationRequested,
                    request.Log,
                    request.ReportProgress);
                lock (ActiveSync) activeRenderer = renderer;
                try
                {
                    SvgPreviewResult previews = renderer.Render(extractedPaths, outputDir);
                    extracted += previews.Converted;
                    bytes += previews.Bytes;
                    errors += previews.Errors;
                    renamed += previews.Renamed;
                    skipped += previews.Skipped;
                }
                finally
                {
                    lock (ActiveSync) { if (ReferenceEquals(activeRenderer, renderer)) activeRenderer = null; }
                }
            }

            return new CollectorResult(extracted, bytes, renamed, skipped, errors);
        }
    }

    /// <summary>
    /// WOLF RPG: copies loose Data files and unpacks encrypted archives with the embedded UberWolfCli.
    /// The optional "wolf-cli" option overrides the CLI path (tests, custom builds).
    /// </summary>
    internal sealed class WolfExtractorAdapter : AssetExtractorBase
    {
        public override string Id { get { return "wolf"; } }
        public override string DisplayName { get { return "WOLF RPG"; } }

        public override bool CanExtract(string inputPath)
        {
            string root = NativeExtractorHelpers.Root(inputPath);
            if (!Directory.Exists(root)) return false;
            return GameFileLocator.FindWolfArchiveFiles(root).Count > 0
                || GameFileLocator.GetWolfLooseFiles(root, NativeExtractorHelpers.DefaultOutput(root)).Count > 0;
        }

        public override CollectorResult Run(ExtractionRequest request)
        {
            string rootPath = GameFileLocator.InputDirectory(request.InputPath);
            string outputDir = request.OutputDir;
            Directory.CreateDirectory(outputDir);
            FileExporter exporter = new FileExporter(request.ThrowIfCancellationRequested, request.Log);
            List<string> looseFiles = GameFileLocator.GetWolfLooseFiles(rootPath, outputDir);
            List<string> archives = GameFileLocator.FindWolfArchiveFiles(rootPath);
            NwjsCopyStats loose = exporter.CopyLooseFiles(rootPath, looseFiles, outputDir, "loose");
            int extracted = loose.Extracted;
            long bytes = loose.Bytes;
            int errors = 0;
            int renamed = loose.Renamed;
            int skipped = loose.Skipped;

            if (archives.Count > 0)
            {
                string staging = ToolRuntime.CreateSessionDirectory("wolf-run-" + Guid.NewGuid().ToString("N"));
                try
                {
                    List<string> stagedArchives = WolfStaging.StageWolfFiles(rootPath, archives, staging);
                    string cliPath = request.GetOption("wolf-cli", null) ?? ToolRuntime.EnsureWolfCliExtracted();
                    string gameExe = WolfStaging.FindWolfGameExecutable(staging);
                    ProcessStartInfo psi = new ProcessStartInfo
                    {
                        FileName = cliPath,
                        WorkingDirectory = staging,
                        Arguments = !string.IsNullOrWhiteSpace(gameExe)
                            ? ExtractionPathUtils.QuoteArg(gameExe)
                            : string.Join(" ", stagedArchives.Select(ExtractionPathUtils.QuoteArg)),
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        CreateNoWindow = true,
                        StandardOutputEncoding = Encoding.UTF8,
                        StandardErrorEncoding = Encoding.UTF8
                    };
                    ExternalProcessRunner runner = request.ProcessRunner ?? new ExternalProcessRunner();
                    int exitCode = runner.Run(psi, delegate(string line) { request.Log(line); });
                    if (exitCode != 0) errors++;

                    foreach (string stagedArchive in stagedArchives)
                    {
                        string unpacked = Path.Combine(Path.GetDirectoryName(stagedArchive), Path.GetFileNameWithoutExtension(stagedArchive));
                        if (!Directory.Exists(unpacked))
                        {
                            skipped++;
                            continue;
                        }

                        string relative = Path.ChangeExtension(ExtractionPathUtils.MakeRelativePath(staging, stagedArchive), null);
                        NwjsCopyStats copied = exporter.CopyLooseFiles(unpacked, GameFileLocator.EnumerateFilesSafe(unpacked, "*.*").ToList(), outputDir, Path.Combine("archives", relative));
                        extracted += copied.Extracted;
                        bytes += copied.Bytes;
                        renamed += copied.Renamed;
                        skipped += copied.Skipped;
                    }
                }
                finally
                {
                    ToolRuntime.DeleteSessionDirectory(staging);
                }
            }

            WolfStaging.WriteWolfDiagnostics(rootPath, outputDir, archives, looseFiles, errors, skipped);
            return new CollectorResult(extracted, bytes, renamed, skipped, errors);
        }
    }

    /// <summary>NW.js games: loose www files plus package.nw / app.nw zip archives.</summary>
    internal sealed class NwjsExtractorAdapter : AssetExtractorBase
    {
        public override string Id { get { return "nwjs"; } }
        public override string DisplayName { get { return "NWJS"; } }

        public override bool CanExtract(string inputPath)
        {
            string root = NativeExtractorHelpers.Root(inputPath);
            return Directory.Exists(root) && GameProbes.IsNwjsGame(root);
        }

        public override CollectorResult Run(ExtractionRequest request)
        {
            string rootPath = GameFileLocator.InputDirectory(request.InputPath);
            string outputDir = request.OutputDir;
            Directory.CreateDirectory(outputDir);
            List<string> looseFiles = GameFileLocator.GetNwjsLooseFiles(rootPath, outputDir);
            List<string> archives = GameFileLocator.FindNwjsPackageArchives(rootPath);
            int total = looseFiles.Count + archives.Count;
            int processed = 0;
            int extracted = 0;
            long bytes = 0;
            int errors = 0;
            int renamed = 0;
            int skipped = 0;
            FileExporter exporter = new FileExporter(request.ThrowIfCancellationRequested, request.Log);

            request.Log("NWJS: found " + looseFiles.Count + " loose file(s), " + archives.Count + " archive(s)");
            request.ReportProgress("NWJS", 0, total, 0);

            foreach (string source in looseFiles)
            {
                request.ThrowIfCancellationRequested();
                try
                {
                    string originalRelative = ExtractionPathUtils.MakeRelativePath(rootPath, source);
                    string relative = HiddenMediaExtensions.NormalizeRelativePath(originalRelative, source);
                    FileExporter.DeleteStaleRenamedOutput(outputDir, Path.Combine("loose", originalRelative), Path.Combine("loose", relative));
                    string destination = ExtractionPathUtils.GetSafeOutputPath(outputDir, Path.Combine("loose", relative));
                    Directory.CreateDirectory(Path.GetDirectoryName(destination));
                    File.Copy(source, destination, true);
                    extracted++;
                    bytes += ExtractionPathUtils.SafeFileLength(destination);
                }
                catch (Exception ex)
                {
                    errors++;
                    request.Log("WARN:" + source + ":" + ex.Message);
                }
                processed++;
                request.ReportProgress("NWJS", processed, total, bytes);
            }

            foreach (string archive in archives)
            {
                request.ThrowIfCancellationRequested();
                try
                {
                    NwjsCopyStats stats = exporter.ExtractZipArchive(archive, outputDir, Path.Combine("archives", Path.GetFileNameWithoutExtension(archive)), null, null, true);
                    extracted += stats.Extracted;
                    bytes += stats.Bytes;
                    renamed += stats.Renamed;
                    skipped += stats.Skipped;
                }
                catch (InvalidDataException ex)
                {
                    skipped++;
                    request.Log("NWJS package skipped: " + archive + ": " + ex.Message);
                }
                catch (Exception ex)
                {
                    errors++;
                    request.Log("WARN:" + archive + ":" + ex.Message);
                }
                processed++;
                request.ReportProgress("NWJS", processed, total, bytes);
            }

            return new CollectorResult(extracted, bytes, renamed, skipped, errors);
        }
    }

    /// <summary>
    /// Ren'Py RPA archives: native reader where possible, unrpa through the portable runtime otherwise.
    /// Option "archives" (paths separated by '|') overrides the discovered archive list.
    /// </summary>
    internal sealed class RenpyExtractorAdapter : AssetExtractorBase
    {
        public override string Id { get { return "renpy"; } }
        public override string DisplayName { get { return "Ren'Py"; } }

        public override bool CanExtract(string inputPath)
        {
            return GameFileLocator.FindRenpyArchives(inputPath).Count > 0;
        }

        public override CollectorResult Run(ExtractionRequest request)
        {
            string archivesOption = request.GetOption("archives", "");
            List<string> archives = archivesOption.Length > 0
                ? archivesOption.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries).ToList()
                : GameFileLocator.FindRenpyArchives(request.InputPath);
            string gameFolder = archivesOption.Length > 0 ? request.InputPath : GameFileLocator.GetRenpyGameFolder(request.InputPath);
            string outputDir = request.OutputDir;
            int errors = 0;
            int renamed = 0;
            Directory.CreateDirectory(outputDir);
            for (int i = 0; i < archives.Count; i++)
            {
                request.ThrowIfCancellationRequested();
                string archive = archives[i];
                string relative = ExtractionPathUtils.MakeRelativePath(gameFolder, archive);
                string subfolder = Path.ChangeExtension(relative, null);
                string archiveOutput = Path.Combine(outputDir, ExtractionPathUtils.SanitizeRelativePath(subfolder));
                bool pathRenamed;
                archiveOutput = ExtractionPathUtils.GetUniqueDirectoryPath(archiveOutput, out pathRenamed);
                if (pathRenamed) renamed++;
                Directory.CreateDirectory(archiveOutput);

                request.ReportProgress("Ren'Py", i, archives.Count, 0);
                request.Log("Processing RPA: " + relative);

                if (RpaExtractor.HasNativeSupport(archive))
                {
                    try
                    {
                        RpaExtractionResult native = RpaExtractor.ExtractArchive(archive, archiveOutput, delegate(string line) { request.Log(line); });
                        request.Log("Ren'Py native: " + native.Extracted + " file(s), " + PathAndFormatUtils.FormatBytes(native.Bytes));
                    }
                    catch (Exception ex)
                    {
                        errors++;
                        request.Log("WARN:" + Path.GetFileName(archive) + ": " + ex.Message);
                    }
                    continue;
                }

                ProcessStartInfo psi = PortableRuntime.CreatePythonProcessInfo();
                psi.Arguments = "-m unrpa -m -p " + ExtractionPathUtils.QuoteArg(archiveOutput) + " " + ExtractionPathUtils.QuoteArg(archive);
                ExternalProcessRunner runner = request.ProcessRunner ?? new ExternalProcessRunner();
                int exitCode = runner.Run(psi, delegate(string line) { request.Log(line); });
                if (exitCode != 0) errors++;
            }

            FileStats stats = PathAndFormatUtils.GetFileStats(outputDir);
            return new CollectorResult(stats.Count, stats.Bytes, renamed, 0, errors);
        }
    }

    /// <summary>Unreal Engine: PAK archives (native reader) followed by IoStore containers (portable script) when present. Option "key" is the AES key.</summary>
    internal sealed class UnrealExtractorAdapter : AssetExtractorBase
    {
        public override string Id { get { return "unreal"; } }
        public override string DisplayName { get { return "Unreal experimental"; } }

        public override bool CanExtract(string inputPath)
        {
            string root = NativeExtractorHelpers.Root(inputPath);
            return new PythonUnrealPakExtractor().CanExtract(root) || GameFileLocator.HasIoStoreArchives(root);
        }

        public override CollectorResult Run(ExtractionRequest request)
        {
            Directory.CreateDirectory(request.OutputDir);
            UnrealPakExtractionResult pak = new PythonUnrealPakExtractor().ExtractArchive(request.InputPath, request.OutputDir, delegate(string line) { request.Log(line); });
            CollectorResult result = new CollectorResult(pak.Extracted, pak.Bytes, 0, pak.Skipped, pak.Errors);
            if (!GameFileLocator.HasIoStoreArchives(request.InputPath)) return result;
            CollectorResult ioStore = new PythonScriptExtractor("Unreal IoStore", "extract_iostore.py", "RpgmvpConverterWinForms.scripts.extract_iostore.py").Run(request);
            return result.Plus(ioStore);
        }
    }
}
