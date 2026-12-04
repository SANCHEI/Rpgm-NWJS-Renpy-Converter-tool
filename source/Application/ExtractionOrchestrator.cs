using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace RpgmvpConverterWinForms
{
    /// <summary>
    /// Pure extraction logic extracted from <see cref="RpgmvpConverterForm.Extraction.cs"/>.
    /// All methods here are static and have no dependency on WinForms controls or UI state,
    /// making them directly testable without a form instance.
    /// </summary>
    public static class ExtractionOrchestrator
    {
        // ========================================================================
        // Path & path safety helpers
        // ========================================================================

        public static string MakeRelativePathLocal(string rootPath, string filePath)
        {
            Uri root = new Uri(AppendDirectorySeparator(Path.GetFullPath(rootPath)));
            Uri file = new Uri(Path.GetFullPath(filePath));
            return Uri.UnescapeDataString(root.MakeRelativeUri(file).ToString()).Replace('/', Path.DirectorySeparatorChar);
        }

        private static string UniqueOutputPathLocal(string path, ref int renamed)
        {
            if (!File.Exists(path)) return path;
            string dir = Path.GetDirectoryName(path);
            string stem = Path.GetFileNameWithoutExtension(path);
            string ext = Path.GetExtension(path);
            int suffix = 2;
            while (true)
            {
                string candidate = Path.Combine(dir, stem + " (" + suffix + ")" + ext);
                if (!File.Exists(candidate))
                {
                    renamed++;
                    return candidate;
                }
                suffix++;
            }
        }

        public static string MakeRelativePath(string rootPath, string path)
        {
            Uri root = new Uri(AppendDirectorySeparator(rootPath));
            Uri file = new Uri(path);
            string relative = Uri.UnescapeDataString(root.MakeRelativeUri(file).ToString()).Replace('/', Path.DirectorySeparatorChar);
            // Uri treats a trailing slash on root as a directory, which can produce "..\file"
            // when root and file are the same. Normalize to empty string for same-path.
            if (string.Equals(rootPath, path, StringComparison.OrdinalIgnoreCase))
                return "";
            return relative;
        }

        internal static string AppendDirectorySeparator(string path)
        {
            return path.EndsWith(Path.DirectorySeparatorChar.ToString()) ? path : path + Path.DirectorySeparatorChar;
        }

        public static string SanitizeRelativePath(string path)
        {
            string[] parts = path.Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar)
                .Split(new[] { Path.DirectorySeparatorChar }, StringSplitOptions.RemoveEmptyEntries);
            string[] cleaned = parts.Select(delegate(string part)
            {
                string value = string.Concat(part.Where(delegate(char c) { return !Path.GetInvalidFileNameChars().Contains(c); }));
                return string.IsNullOrWhiteSpace(value) || value == "." || value == ".." ? "archive" : value;
            }).ToArray();
            return cleaned.Length == 0 ? "archive" : Path.Combine(cleaned);
        }

        public static string GetSafeOutputPath(string outputDir, string relativePath)
        {
            string root = AppendDirectorySeparator(Path.GetFullPath(outputDir));
            string destination = Path.GetFullPath(Path.Combine(outputDir, SanitizeRelativePath(relativePath)));
            if (!destination.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Output path escapes extraction folder: " + relativePath);
            return destination;
        }

        internal static string GetSafeChildPath(string rootPath, string relativePath)
        {
            string root = AppendDirectorySeparator(Path.GetFullPath(rootPath));
            string destination = Path.GetFullPath(Path.Combine(rootPath, SanitizeRelativePath(relativePath)));
            if (!destination.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Path escapes temporary folder: " + relativePath);
            return destination;
        }

        public static string GetUniqueFilePath(string path, out bool renamed)
        {
            string directory = Path.GetDirectoryName(path);
            string filename = Path.GetFileNameWithoutExtension(path);
            string extension = Path.GetExtension(path);
            string candidate = path;
            int suffix = 2;
            while (File.Exists(candidate))
            {
                candidate = Path.Combine(directory, filename + " (" + suffix + ")" + extension);
                suffix++;
            }
            renamed = !string.Equals(candidate, path, StringComparison.OrdinalIgnoreCase);
            return candidate;
        }

        internal static string GetUniqueDirectoryPath(string path, out bool renamed)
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

        public static string QuoteArg(string value)
        {
            return "\"" + value.Replace("\"", "\\\"") + "\"";
        }

        public static int ParseInt(string value, int index)
        {
            int result;
            string[] parts = value.Split(':');
            return parts.Length > index && int.TryParse(parts[index], out result) ? result : 0;
        }

        public static long ParseLong(string value, int index)
        {
            long result;
            string[] parts = value.Split(':');
            return parts.Length > index && long.TryParse(parts[index], out result) ? result : 0;
        }

        public static long SafeFileLength(string path)
        {
            try { return new FileInfo(path).Length; }
            catch { return 0; }
        }

        public static string FormatBytes(long bytes)
        {
            if (bytes < 1024) return bytes + " B";
            if (bytes < 1024L * 1024L) return (bytes / 1024d).ToString("N1") + " KB";
            if (bytes < 1024L * 1024L * 1024L) return (bytes / (1024d * 1024d)).ToString("N1") + " MB";
            return (bytes / (1024d * 1024d * 1024d)).ToString("N2") + " GB";
        }

        public static string FormatDuration(double seconds)
        {
            TimeSpan span = TimeSpan.FromSeconds(Math.Max(seconds, 0));
            if (span.TotalHours >= 1) return string.Format("{0:00}:{1:00}:{2:00}", (int)span.TotalHours, span.Minutes, span.Seconds);
            return string.Format("{0:00}:{1:00}", span.Minutes, span.Seconds);
        }

        // ========================================================================
        // File scanning & discovery helpers
        // ========================================================================

        public static IEnumerable<string> EnumerateFilesSafe(string rootPath, string pattern)
        {
            if (string.IsNullOrWhiteSpace(rootPath) || !Directory.Exists(rootPath))
                return Enumerable.Empty<string>();
            try
            {
                return Directory.EnumerateFiles(rootPath, pattern, SearchOption.AllDirectories);
            }
            catch
            {
                return Enumerable.Empty<string>();
            }
        }

        public static bool IsPygamePyInstallerGame(string rootPath)
        {
            return Directory.GetFiles(rootPath, "*.exe", SearchOption.TopDirectoryOnly).Length > 0
                && Directory.Exists(Path.Combine(rootPath, "_internal"));
        }

        public static bool IsKirikiriGame(string rootPath)
        {
            return Directory.GetFiles(rootPath, "*.xp3", SearchOption.TopDirectoryOnly).Length > 0;
        }

        public static bool IsNarukiGame(string rootPath)
        {
            return false;
        }

        public static List<string> FindNarukiArchives(string rootPath)
        {
            return new List<string>();
        }

        public static bool IsNwjsGame(string rootPath)
        {
            return Directory.Exists(Path.Combine(rootPath, "www"))
                || File.Exists(Path.Combine(rootPath, "package.json"))
                || Directory.GetFiles(rootPath, "package.nw", SearchOption.TopDirectoryOnly).Length > 0
                || Directory.GetFiles(rootPath, "app.nw", SearchOption.TopDirectoryOnly).Length > 0;
        }

        public static List<string> FindNwjsPackageArchives(string rootPath)
        {
            List<string> result = new List<string>();
            string[] candidates = { Path.Combine(rootPath, "package.nw"), Path.Combine(rootPath, "app.nw") };
            foreach (string c in candidates)
                if (File.Exists(c)) result.Add(c);
            return result;
        }

        public static List<string> GetWolfLooseFiles(string rootPath, string outputDir)
        {
            return AssetCollectors.GetLooseResourceFiles(rootPath, outputDir);
        }

        public static List<string> FindWolfArchiveFiles(string rootPath)
        {
            return Directory.GetFiles(rootPath, "*.dat", SearchOption.TopDirectoryOnly).ToList();
        }

        public static string FindWolfGameExecutable(string rootPath)
        {
            foreach (string name in new[] { "GamePro.exe", "Game.exe" })
            {
                string path = Path.Combine(rootPath, name);
                if (File.Exists(path)) return path;
            }
            return "";
        }

        public static List<string> StageWolfFiles(string rootPath, IEnumerable<string> archives, string staging)
        {
            List<string> result = new List<string>();
            foreach (string archive in archives)
            {
                string relative = MakeRelativePath(rootPath, archive);
                string destination = GetSafeChildPath(staging, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(destination));
                File.Copy(archive, destination, true);
                result.Add(destination);
            }

            foreach (string name in new[] { "GamePro.exe", "Game.exe" })
            {
                string source = Path.Combine(rootPath, name);
                if (File.Exists(source))
                    File.Copy(source, GetSafeChildPath(staging, name), true);
            }
            return result;
        }


        public static List<string> FindLegacyRpgMakerArchives(string inputPath)
        {
            return Directory.GetFiles(inputPath, "*.rgssad", SearchOption.TopDirectoryOnly)
                .Concat(Directory.GetFiles(inputPath, "*.rgss2a", SearchOption.TopDirectoryOnly))
                .Concat(Directory.GetFiles(inputPath, "*.rgss3a", SearchOption.TopDirectoryOnly))
                .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        public static List<string> GetSrpgStudioFiles(string inputPath, string outputDir)
        {
            return AssetCollectors.GetLooseResourceFiles(inputPath, outputDir);
        }

        public static List<string> GetPixelGameMakerFiles(string inputPath, string outputDir)
        {
            return AssetCollectors.GetLooseResourceFiles(inputPath, outputDir);
        }

        public static string GetPygamePyInstallerRoot(string inputPath)
        {
            if (Directory.Exists(inputPath))
            {
                string inner = Path.Combine(inputPath, "_internal");
                if (Directory.Exists(inner)) return inputPath;
                return inputPath;
            }
            if (File.Exists(inputPath))
            {
                string dir = Path.GetDirectoryName(inputPath);
                if (dir != null)
                {
                    string inner = Path.Combine(dir, "_internal");
                    if (Directory.Exists(inner)) return dir;
                }
                return Path.GetDirectoryName(inputPath);
            }
            return inputPath;
        }

        public static List<string> GetPygamePyInstallerFiles(string rootPath, string outputDir)
        {
            return AssetCollectors.GetLooseResourceFiles(rootPath, outputDir);
        }

        public static string TryFindGameRoot(string path)
        {
            if (Directory.Exists(path)) return path;
            return null;
        }

        // ========================================================================
        // ZIP archive helpers
        // ========================================================================

        public static string DiagnosticZipLine(string archivePath, string entry, string message)
        {
            return archivePath + "\t" + entry + "\t" + (message ?? "").Replace("\r", " ").Replace("\n", " ");
        }

        public static void WriteZipDiagnostics(string outputDir, List<string> diagnostics)
        {
            if (diagnostics == null || diagnostics.Count == 0) return;
            try
            {
                string path = Path.Combine(outputDir, "GameAssetTool-zip-diagnostics.tsv");
                List<string> lines = new List<string>();
                if (File.Exists(path)) lines.AddRange(File.ReadAllLines(path, Encoding.UTF8));
                else lines.Add("archive\tentry\tmessage");
                lines.AddRange(diagnostics);
                File.WriteAllLines(path, lines.ToArray(), new UTF8Encoding(false));
            }
            catch { }
        }

        private static void DeleteStaleRenamedOutput(string outputDir, string originalRelative, string normalizedRelative)
        {
            if (string.Equals(originalRelative, normalizedRelative, StringComparison.OrdinalIgnoreCase)) return;
            try
            {
                string stale = GetSafeOutputPath(outputDir, originalRelative);
                if (File.Exists(stale)) File.Delete(stale);
            }
            catch { }
        }

        // ========================================================================
        // Key detection helpers
        // ========================================================================

        public static string TryFindKeyFast(string rootPath)
        {
            if (!Directory.Exists(rootPath)) return "";
            string[] candidates =
            {
                Path.Combine(rootPath, "System.json"),
                Path.Combine(rootPath, "data", "System.json"),
                Path.Combine(rootPath, "www", "data", "System.json")
            };
            foreach (string candidate in candidates)
            {
                string key = ReadEncryptionKey(candidate);
                if (!string.IsNullOrWhiteSpace(key)) return key;
            }
            return "";
        }

        public static string ReadEncryptionKey(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return "";
            try
            {
                Match match = Regex.Match(File.ReadAllText(path), "\"encryptionKey\":\"([0-9a-fA-F]+)\"");
                return match.Success ? match.Groups[1].Value : "";
            }
            catch { return ""; }
        }

        // ========================================================================
        // Pygame DAT decoding
        // ========================================================================

        public static string DetectDecodedImageExtension(byte[] data)
        {
            if (data.Length >= 8 && data[0] == 0x89 && data[1] == 0x50 && data[2] == 0x4E && data[3] == 0x47) return ".png";
            if (data.Length >= 4 && data[0] == 0x52 && data[1] == 0x49 && data[2] == 0x46 && data[3] == 0x46) return ".webp";
            if (data.Length >= 3 && data[0] == 0xFF && data[1] == 0xD8 && data[2] == 0xFF) return ".jpg";
            if (data.Length >= 4 && data[0] == 0x47 && data[1] == 0x49 && data[2] == 0x46 && data[3] == 0x38) return ".gif";
            return null;
        }

        // ========================================================================
        // Loose resource filtering
        // ========================================================================

        public static List<string> FilterLooseCollectionFiles(IEnumerable<string> files, string mode)
        {
            if (string.Equals(mode, "all", StringComparison.OrdinalIgnoreCase))
                return files.ToList();

            bool imagesOnly = string.Equals(mode, "images", StringComparison.OrdinalIgnoreCase);
            bool textOnly = string.Equals(mode, "text", StringComparison.OrdinalIgnoreCase);
            bool imagesText = string.Equals(mode, "images-text", StringComparison.OrdinalIgnoreCase);
            return files.Where(delegate(string path)
            {
                string extension = Path.GetExtension(path);
                if (textOnly) return MediaTypeRegistry.IsText(extension);
                if (imagesText) return MediaTypeRegistry.IsImageLike(extension) || MediaTypeRegistry.IsText(extension);
                if (MediaTypeRegistry.IsImageLike(extension)) return true;
                return !imagesOnly && MediaTypeRegistry.IsVideo(extension);
            }).ToList();
        }

        // ========================================================================
        // Pygame DAT image decoding
        // ========================================================================

        internal static CollectorResult DecodePygameDatImages(string rootPath, string outputDir)
        {
            int extracted = 0, renamed = 0, skipped = 0;
            long bytes = 0;
            foreach (string file in Directory.EnumerateFiles(rootPath, "*.dat", SearchOption.AllDirectories))
            {
                if (file.IndexOf(Path.DirectorySeparatorChar + "extracted" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) >= 0) continue;
                byte[] data;
                try { data = File.ReadAllBytes(file); } catch { skipped++; continue; }
                if (data.Length < 8) { skipped++; continue; }
                for (int i = 0; i < data.Length; i++) data[i] ^= 0x6A;
                string ext = DetectDecodedImageExtension(data);
                if (ext == null) { skipped++; continue; }
                string relative = MakeRelativePathLocal(rootPath, file);
                relative = Path.ChangeExtension(relative, ext);
                string destination = Path.Combine(outputDir, relative);
                destination = UniqueOutputPathLocal(destination, ref renamed);
                Directory.CreateDirectory(Path.GetDirectoryName(destination));
                File.WriteAllBytes(destination, data);
                extracted++;
                bytes += data.Length;
            }
            return new CollectorResult(extracted, bytes, renamed, skipped);
        }
    }
}
