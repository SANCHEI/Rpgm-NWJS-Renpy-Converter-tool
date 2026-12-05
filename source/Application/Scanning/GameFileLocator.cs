using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace RpgmvpConverterWinForms
{
    /// <summary>
    /// Finds the archives and loose files that each extraction route works on.
    /// </summary>
    internal static class GameFileLocator
    {
        internal static List<string> FindRenpyArchivesFromSnapshot(DirectorySnapshot snapshot, string inputPath, string rootPath)
        {
            if (File.Exists(inputPath) && inputPath.EndsWith(".rpa", StringComparison.OrdinalIgnoreCase))
                return new List<string> { Path.GetFullPath(inputPath) };
            string gameFolder = GetRenpyGameFolder(inputPath);
            string prefix = gameFolder.EndsWith(Path.DirectorySeparatorChar.ToString())
                ? gameFolder : gameFolder + Path.DirectorySeparatorChar;
            List<string> result = new List<string>();
            foreach (DirectorySnapshotFile entry in snapshot.Files)
            {
                if (entry.ExtensionLower != ".rpa") continue;
                if (entry.FullPath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(gameFolder, rootPath, StringComparison.OrdinalIgnoreCase))
                    result.Add(entry.FullPath);
            }
            return result;
        }

        internal static List<string> FindGodotArchivesFromSnapshot(DirectorySnapshot snapshot, string inputPath, string rootPath)
        {
            if (File.Exists(inputPath))
                return FindGodotArchives(inputPath);
            List<string> result = snapshot.GetFilesWithExtension(".pck");
            foreach (string executable in snapshot.GetTopLevelFilesWithExtension(".exe"))
            {
                try
                {
                    if (GameProbes.IsGodotEmbeddedPckFile(executable) && !result.Contains(executable))
                        result.Add(executable);
                }
                catch { }
            }
            return result.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        internal static List<string> FindLegacyRpgMakerArchivesFromSnapshot(DirectorySnapshot snapshot, string inputPath)
        {
            if (File.Exists(inputPath))
            {
                string ext = Path.GetExtension(inputPath).ToLowerInvariant();
                if (ext == ".rgssad" || ext == ".rgss2a" || ext == ".rgss3a")
                    return new List<string> { Path.GetFullPath(inputPath) };
            }
            List<string> result = snapshot.GetFilesWithExtension(".rgssad");
            result.AddRange(snapshot.GetFilesWithExtension(".rgss2a"));
            result.AddRange(snapshot.GetFilesWithExtension(".rgss3a"));
            return result.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        internal static List<string> GetFilesToConvertFromSnapshot(DirectorySnapshot snapshot, string rootPath)
        {
            string[] skipped =
            {
                Path.Combine(rootPath, "www", "img", "tilesets") + Path.DirectorySeparatorChar,
                Path.Combine(rootPath, "www", "img", "weather") + Path.DirectorySeparatorChar,
                Path.Combine(rootPath, "img", "tilesets") + Path.DirectorySeparatorChar,
                Path.Combine(rootPath, "img", "weather") + Path.DirectorySeparatorChar
            };
            List<string> result = new List<string>();
            foreach (DirectorySnapshotFile entry in snapshot.Files)
            {
                if (entry.ExtensionLower != ".rpgmvp" && !entry.FullPath.EndsWith(".png_", StringComparison.OrdinalIgnoreCase))
                    continue;
                bool skip = false;
                for (int i = 0; i < skipped.Length; i++)
                    if (entry.FullPath.StartsWith(skipped[i], StringComparison.OrdinalIgnoreCase)) { skip = true; break; }
                if (!skip) result.Add(entry.FullPath);
            }
            return result;
        }

        internal static List<string> GetFilesToConvert(string rootPath)
        {
            string[] skipped =
            {
                Path.Combine(rootPath, "www", "img", "tilesets") + Path.DirectorySeparatorChar,
                Path.Combine(rootPath, "www", "img", "weather") + Path.DirectorySeparatorChar,
                Path.Combine(rootPath, "img", "tilesets") + Path.DirectorySeparatorChar,
                Path.Combine(rootPath, "img", "weather") + Path.DirectorySeparatorChar
            };
            return EnumerateFilesSafe(rootPath, "*.*")
                .Where(delegate(string path)
                {
                    bool supported = path.EndsWith(".rpgmvp", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".png_", StringComparison.OrdinalIgnoreCase);
                    return supported && !skipped.Any(delegate(string prefix) { return path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase); });
                })
                .ToList();
        }

        internal static IEnumerable<string> EnumerateFilesSafe(string rootPath, string pattern)
        {
            if (!Directory.Exists(rootPath)) return Enumerable.Empty<string>();
            try { return Directory.EnumerateFiles(rootPath, pattern, SearchOption.AllDirectories).Where(delegate(string path) { return !ExtractionPathUtils.IsOwnToolFile(path); }).ToList(); }
            catch { return Enumerable.Empty<string>(); }
        }

        internal static IEnumerable<string> EnumerateFilesTopLevelSafe(string rootPath, string pattern)
        {
            if (!Directory.Exists(rootPath)) return Enumerable.Empty<string>();
            try { return Directory.EnumerateFiles(rootPath, pattern, SearchOption.TopDirectoryOnly).Where(delegate(string path) { return !ExtractionPathUtils.IsOwnToolFile(path); }).ToList(); }
            catch { return Enumerable.Empty<string>(); }
        }

        internal static List<string> FindNwjsPackageArchives(string rootPath)
        {
            return new[] { "package.nw", "app.nw" }
                .Select(delegate(string name) { return Path.Combine(rootPath, name); })
                .Where(File.Exists)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        internal static string GetRenpyGameFolder(string inputPath)
        {
            if (File.Exists(inputPath)) return Path.GetDirectoryName(Path.GetFullPath(inputPath));
            string rootPath = InputDirectory(inputPath);
            string gameFolder = Path.Combine(rootPath, "game");
            return Directory.Exists(gameFolder) ? gameFolder : rootPath;
        }

        internal static List<string> FindGodotArchives(string inputPath)
        {
            if (File.Exists(inputPath))
            {
                string fullPath = Path.GetFullPath(inputPath);
                string extension = Path.GetExtension(fullPath);
                if (extension.Equals(".pck", StringComparison.OrdinalIgnoreCase)
                    || extension.Equals(".exe", StringComparison.OrdinalIgnoreCase) && GameProbes.IsGodotEmbeddedPckFile(fullPath))
                    return new List<string> { fullPath };
                return new List<string>();
            }

            string rootPath = InputDirectory(inputPath);
            return EnumerateFilesSafe(rootPath, "*.pck")
                .Concat(EnumerateFilesTopLevelSafe(rootPath, "*.exe").Where(GameProbes.IsGodotEmbeddedPckFile))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        internal static List<string> FindRenpyArchives(string inputPath)
        {
            if (File.Exists(inputPath) && inputPath.EndsWith(".rpa", StringComparison.OrdinalIgnoreCase))
                return new List<string> { Path.GetFullPath(inputPath) };
            return EnumerateFilesSafe(GetRenpyGameFolder(inputPath), "*.rpa").ToList();
        }

        internal static List<string> FindWolfArchiveFiles(string rootPath)
        {
            string[] extensions = { ".wolf", ".data", ".pak", ".bin", ".assets", ".content", ".res", ".resource" };
            IEnumerable<string> roots = new[] { rootPath, Path.Combine(rootPath, "Data") }.Where(Directory.Exists);
            return roots
                .SelectMany(delegate(string folder) { return EnumerateFilesTopLevelSafe(folder, "*.*"); })
                .Where(delegate(string path) { return extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase); })
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        internal static List<string> GetWolfLooseFiles(string rootPath, string outputDir)
        {
            string dataFolder = Path.Combine(rootPath, "Data");
            if (!Directory.Exists(dataFolder)) return new List<string>();
            HashSet<string> archives = new HashSet<string>(FindWolfArchiveFiles(rootPath), StringComparer.OrdinalIgnoreCase);
            return GetLooseFiles(dataFolder, outputDir)
                .Where(delegate(string path) { return !archives.Contains(path); })
                .ToList();
        }

        internal static List<string> GetTyranoFiles(string rootPath, string outputDir)
        {
            string dataFolder = Path.Combine(rootPath, "data");
            return Directory.Exists(dataFolder) ? GetLooseFiles(dataFolder, outputDir) : new List<string>();
        }

        internal static List<string> FindJavaArchives(string rootPath)
        {
            return AssetCollectors.FindInputFiles(rootPath, ".jar")
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        internal static List<string> FindApkFiles(string inputPath)
        {
            return AssetCollectors.FindInputFiles(inputPath, ".apk")
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        internal static List<string> GetSrpgStudioFiles(string inputPath, string outputDir)
        {
            return AssetCollectors.GetLooseResourceFiles(inputPath, outputDir)
                .Concat(AssetCollectors.FindInputFiles(inputPath, ".rts"))
                .Concat(AssetCollectors.FindInputFiles(inputPath, ".dts"))
                .Concat(AssetCollectors.FindInputFiles(inputPath, ".srk"))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        internal static List<string> GetPixelGameMakerFiles(string inputPath, string outputDir)
        {
            return AssetCollectors.GetLooseResourceFiles(inputPath, outputDir)
                .Concat(AssetCollectors.FindInputFiles(inputPath, ".pgmproject"))
                .Concat(AssetCollectors.FindInputFiles(inputPath, ".pgmexport"))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        internal static List<string> FindLegacyRpgMakerArchives(string inputPath)
        {
            return new[] { ".rgssad", ".rgss2a", ".rgss3a" }
                .SelectMany(delegate(string extension) { return AssetCollectors.FindInputFiles(inputPath, extension); })
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        internal static List<string> GetJavaLooseFiles(string rootPath, string outputDir, string mode)
        {
            string resources = Path.Combine(rootPath, "res");
            if (!GameProbes.IsJavaLooseResourceGame(rootPath)) return new List<string>();
            List<string> files = GetLooseFiles(resources, outputDir);
            if (string.Equals(mode, "all", StringComparison.OrdinalIgnoreCase)) return files;
            if (string.Equals(mode, "text", StringComparison.OrdinalIgnoreCase)) return files.Where(IsJavaTextFile).ToList();
            if (string.Equals(mode, "images-text", StringComparison.OrdinalIgnoreCase)) return files.Where(IsJavaImageOrTextFile).ToList();
            return files.Where(IsJavaImageFile).ToList();
        }

        internal static bool IsJavaImageFile(string path)
        {
            return MediaTypeRegistry.IsImageLike(Path.GetExtension(path));
        }

        internal static bool IsJavaTextFile(string path)
        {
            return MediaTypeRegistry.IsText(Path.GetExtension(path));
        }

        internal static bool IsJavaImageOrTextFile(string path)
        {
            string extension = Path.GetExtension(path);
            return MediaTypeRegistry.IsImageLike(extension) || MediaTypeRegistry.IsText(extension);
        }

        internal static List<string> FindFlashFiles(string rootPath)
        {
            return FlashSwfExtractor.FindFiles(rootPath);
        }

        internal static List<string> FindElectronArchives(string rootPath)
        {
            return ElectronAsarExtractor.FindArchives(rootPath);
        }

        internal static bool IsExistingInput(string path)
        {
            return Directory.Exists(path) || File.Exists(path);
        }

        internal static string InputDirectory(string path)
        {
            return AssetCollectors.InputDirectory(path);
        }

        internal static List<string> GetLooseFiles(string sourceRoot, string outputDir)
        {
            string outputPrefix = ExtractionPathUtils.AppendDirectorySeparator(Path.GetFullPath(outputDir));
            string extractedPrefix = ExtractionPathUtils.AppendDirectorySeparator(Path.GetFullPath(Path.Combine(sourceRoot, "extracted")));
            return EnumerateFilesSafe(sourceRoot, "*.*")
                .Where(delegate(string path)
                {
                    string fullPath = Path.GetFullPath(path);
                    return !fullPath.StartsWith(outputPrefix, StringComparison.OrdinalIgnoreCase)
                        && !fullPath.StartsWith(extractedPrefix, StringComparison.OrdinalIgnoreCase);
                })
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        internal static List<string> GetNwjsLooseFiles(string rootPath, string outputDir)
        {
            List<string> roots = new List<string>();
            foreach (string relative in new[] { "www", "package.nw", "app.nw" })
            {
                string candidate = Path.Combine(rootPath, relative);
                if (Directory.Exists(candidate)) roots.Add(candidate);
            }
            if (roots.Count == 0 && File.Exists(Path.Combine(rootPath, "package.json")))
                roots.Add(rootPath);

            string outputPrefix = ExtractionPathUtils.AppendDirectorySeparator(Path.GetFullPath(outputDir));
            string extractedPrefix = ExtractionPathUtils.AppendDirectorySeparator(Path.GetFullPath(Path.Combine(rootPath, "extracted")));
            HashSet<string> archivePaths = new HashSet<string>(FindNwjsPackageArchives(rootPath), StringComparer.OrdinalIgnoreCase);
            return roots
                .SelectMany(delegate(string root) { return EnumerateFilesSafe(root, "*.*"); })
                .Where(delegate(string path)
                {
                    string fullPath = Path.GetFullPath(path);
                    if (fullPath.StartsWith(outputPrefix, StringComparison.OrdinalIgnoreCase)
                        || fullPath.StartsWith(extractedPrefix, StringComparison.OrdinalIgnoreCase)
                        || archivePaths.Contains(fullPath))
                        return false;
                    string extension = Path.GetExtension(fullPath);
                    return !new[] { ".exe", ".dll", ".pdb", ".log" }.Contains(extension, StringComparer.OrdinalIgnoreCase);
                })
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        internal static string GetPygamePyInstallerRoot(string inputPath)
        {
            if (string.IsNullOrWhiteSpace(inputPath)) return inputPath;
            string root = InputDirectory(inputPath);
            if (Path.GetFileName(root).Equals("_internal", StringComparison.OrdinalIgnoreCase))
                root = Directory.GetParent(root) != null ? Directory.GetParent(root).FullName : root;
            return root;
        }

        internal static List<string> GetPygamePyInstallerFiles(string rootPath, string outputDir)
        {
            return GameProbes.IsPygamePyInstallerGame(rootPath)
                ? AssetCollectors.GetLooseResourceFiles(rootPath, outputDir)
                : new List<string>();
        }

        internal static bool HasIoStoreArchives(string rootPath)
        {
            try
            {
                return Directory.EnumerateFiles(rootPath, "*.utoc", SearchOption.AllDirectories).Any();
            }
            catch
            {
                return false;
            }
        }

        internal static List<string> FilterLooseCollectionFiles(IEnumerable<string> files, string mode)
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
    }
}
