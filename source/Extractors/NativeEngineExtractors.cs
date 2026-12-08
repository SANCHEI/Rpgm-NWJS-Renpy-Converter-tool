using System;
using System.Collections.Generic;
using System.IO;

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
}
