using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace RpgmvpConverterWinForms
{
    /// <summary>
    /// Wraps <see cref="LegacyRpgMakerExtractor"/> as an <see cref="IAssetExtractor"/>
    /// so legacy RPG Maker archives (RGSSAD/RGSS2A/RGSS3A) can be discovered and
    /// extracted through the unified extractor registry.
    /// </summary>
    internal sealed class LegacyRpgMakerExtractorAdapter : AssetExtractorBase
    {
        public override string Id { get { return "legacy-rpgmaker"; } }
        public override string DisplayName { get { return "RPG Maker XP/VX/VX Ace (RGSS)"; } }

        public override bool CanExtract(string inputPath)
        {
            if (string.IsNullOrWhiteSpace(inputPath)) return false;
            try
            {
                if (Directory.Exists(inputPath))
                    return Directory.EnumerateFiles(inputPath, "*.rgssad", SearchOption.AllDirectories)
                        .Concat(Directory.EnumerateFiles(inputPath, "*.rgss2a", SearchOption.AllDirectories))
                        .Concat(Directory.EnumerateFiles(inputPath, "*.rgss3a", SearchOption.AllDirectories))
                        .Any();
                if (File.Exists(inputPath))
                    return inputPath.EndsWith(".rgssad", StringComparison.OrdinalIgnoreCase)
                        || inputPath.EndsWith(".rgss2a", StringComparison.OrdinalIgnoreCase)
                        || inputPath.EndsWith(".rgss3a", StringComparison.OrdinalIgnoreCase);
            }
            catch { }
            return false;
        }

        public override CollectorResult Run(ExtractionRequest request)
        {
            Directory.CreateDirectory(request.OutputDir);
            List<string> archives = GameFileLocator.FindLegacyRpgMakerArchives(request.InputPath);
            int extracted = 0;
            long bytes = 0;
            int errors = 0;
            int renamed = 0;
            int skipped = 0;
            for (int i = 0; i < archives.Count; i++)
            {
                request.ThrowIfCancellationRequested();
                string archive = archives[i];
                try
                {
                    bool renamedDirectory;
                    string destination = ExtractionPathUtils.GetSafeOutputPath(request.OutputDir, Path.Combine("archives", Path.GetFileNameWithoutExtension(archive)));
                    destination = ExtractionPathUtils.GetUniqueDirectoryPath(destination, out renamedDirectory);
                    Directory.CreateDirectory(destination);
                    CollectorResult stats = LegacyRpgMakerExtractor.ExtractArchive(archive, destination);
                    extracted += stats.Extracted;
                    bytes += stats.Bytes;
                    renamed += stats.Renamed;
                    skipped += stats.Skipped;
                    if (renamedDirectory) renamed++;
                }
                catch (Exception ex)
                {
                    errors++;
                    request.Log("WARN:" + archive + ":" + ex.Message);
                }
                request.ReportProgress("RPG Maker RGSS", i + 1, archives.Count, bytes);
            }

            if (archives.Count == 0) skipped++;
            return new CollectorResult(extracted, bytes, renamed, skipped, errors);
        }
    }
}
