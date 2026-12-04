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
    internal sealed class LegacyRpgMakerExtractorAdapter : IAssetExtractor
    {
        public string Id { get { return "legacy-rpgmaker"; } }
        public string DisplayName { get { return "RPG Maker XP/VX/VX Ace (RGSS)"; } }

        public bool CanExtract(string inputPath)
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

        public CollectorResult Extract(string inputPath, string outputDir)
        {
            int extracted = 0;
            long bytes = 0;
            int renamed = 0;
            int skipped = 0;
            Directory.CreateDirectory(outputDir);

            List<string> archives;
            if (File.Exists(inputPath))
                archives = new List<string> { Path.GetFullPath(inputPath) };
            else
                archives = Directory.EnumerateFiles(inputPath, "*.rgss*", SearchOption.AllDirectories)
                    .Where(p => p.EndsWith(".rgssad", StringComparison.OrdinalIgnoreCase)
                             || p.EndsWith(".rgss2a", StringComparison.OrdinalIgnoreCase)
                             || p.EndsWith(".rgss3a", StringComparison.OrdinalIgnoreCase))
                    .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
                    .ToList();

            foreach (string archive in archives)
            {
                try
                {
                    string archiveName = Path.GetFileNameWithoutExtension(archive);
                    string archiveOutput = ExtractionPathUtils.GetSafeOutputPath(outputDir, Path.Combine("archives", archiveName));
                    archiveOutput = GetUniqueDirectoryPath(archiveOutput, out bool _);
                    Directory.CreateDirectory(archiveOutput);
                    CollectorResult stats = LegacyRpgMakerExtractor.ExtractArchive(archive, archiveOutput);
                    extracted += stats.Extracted;
                    bytes += stats.Bytes;
                    renamed += stats.Renamed;
                    skipped += stats.Skipped;
                }
                catch
                {
                    skipped++;
                }
            }
            return new CollectorResult(extracted, bytes, renamed, skipped);
        }

        private static string GetUniqueDirectoryPath(string path, out bool renamed)
        {
            string candidate = path;
            int suffix = 2;
            while (Directory.Exists(candidate))
            {
                candidate = path + " (" + suffix + ")";
                suffix++;
            }
            renamed = !string.Equals(candidate, path, StringComparison.OrdinalIgnoreCase);
            return candidate;
        }
    }
}
