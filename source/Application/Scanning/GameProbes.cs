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
    /// Cheap checks that tell whether a folder looks like a particular engine.
    /// </summary>
    internal static class GameProbes
    {
        internal static bool IsDataArcGame(string rootPath)
        {
            try
            {
                foreach (string archive in GameFileLocator.EnumerateFilesSafe(rootPath, "*.arc"))
                    if (ArcExtractor.HasNativeSupport(archive)) return true;
            }
            catch { }
            return false;
        }

        internal static bool IsDataArcGameFast(string rootPath)
        {
            try
            {
                foreach (string archive in GameFileLocator.EnumerateFilesTopLevelSafe(rootPath, "*.arc"))
                    if (ArcExtractor.HasNativeSupport(archive)) return true;
            }
            catch { }
            return false;
        }

        internal static bool IsHspGame(string rootPath)
        {
            try
            {
                foreach (string archive in GameFileLocator.EnumerateFilesSafe(rootPath, "*.dpm"))
                    if (HspDpmExtractor.HasNativeSupport(archive)) return true;
            }
            catch { }
            return false;
        }

        internal static bool IsAliceSactGame(string rootPath)
        {
            try
            {
                foreach (string archive in GameFileLocator.EnumerateFilesSafe(rootPath, "*.ald"))
                    if (AliceSactExtractor.HasNativeSupport(archive)) return true;
                foreach (string inc in GameFileLocator.EnumerateFilesSafe(rootPath, "SACT_DLL.inc"))
                    if (File.Exists(inc)) return true;
                if (Directory.Exists(rootPath))
                {
                    foreach (string archive in GameFileLocator.EnumerateFilesTopLevelSafe(rootPath, "*.ald"))
                        if (AliceSactExtractor.HasNativeSupport(archive)) return true;
                }
            }
            catch { }
            return false;
        }

        internal static bool IsPygamePyInstallerGame(string rootPath)
        {
            string internalDir = Path.Combine(rootPath, "_internal");
            return Directory.Exists(Path.Combine(internalDir, "pygame"))
                && (Directory.Exists(Path.Combine(internalDir, "assets")) || File.Exists(Path.Combine(internalDir, "base_library.zip")));
        }

        internal static bool IsUnityGame(string rootPath)
        {
            try
            {
                if (File.Exists(Path.Combine(rootPath, "UnityPlayer.dll"))) return true;
                foreach (string exe in GameFileLocator.EnumerateFilesTopLevelSafe(rootPath, "*.exe"))
                {
                    string name = Path.GetFileNameWithoutExtension(exe);
                    if (name.StartsWith("GameAssetTool", StringComparison.OrdinalIgnoreCase)
                        || name.StartsWith("UnityCrashHandler", StringComparison.OrdinalIgnoreCase))
                        continue;
                    string dataFolder = Path.Combine(rootPath, name + "_Data");
                    if (Directory.Exists(dataFolder)) return true;
                }
                foreach (string dataFolder in Directory.EnumerateDirectories(rootPath, "*_Data", SearchOption.TopDirectoryOnly))
                {
                    if (File.Exists(Path.Combine(dataFolder, "globalgamemanagers"))
                        || Directory.Exists(Path.Combine(dataFolder, "Managed"))
                        || Directory.Exists(Path.Combine(dataFolder, "Resources")))
                        return true;
                }
                return false;
            }
            catch { return false; }
        }

        internal static bool IsRenpyGame(string rootPath)
        {
            string gameFolder = Path.Combine(rootPath, "game");
            if (!Directory.Exists(gameFolder)) return false;
            return GameFileLocator.EnumerateFilesSafe(gameFolder, "*.rpa").Any()
                || GameFileLocator.EnumerateFilesSafe(gameFolder, "*.rpy").Any()
                || GameFileLocator.EnumerateFilesSafe(gameFolder, "*.rpyc").Any()
                || GameFileLocator.EnumerateFilesSafe(gameFolder, "*.rpym").Any()
                || GameFileLocator.EnumerateFilesSafe(gameFolder, "*.rpymc").Any()
                || File.Exists(Path.Combine(rootPath, "renpy.exe"));
        }

        internal static bool IsNwjsGame(string rootPath)
        {
            bool hasWww = Directory.Exists(Path.Combine(rootPath, "www"));
            bool hasPackage = File.Exists(Path.Combine(rootPath, "package.json"));
            bool hasPackageNw = File.Exists(Path.Combine(rootPath, "package.nw")) || Directory.Exists(Path.Combine(rootPath, "package.nw"));
            bool hasAppNw = File.Exists(Path.Combine(rootPath, "app.nw")) || Directory.Exists(Path.Combine(rootPath, "app.nw"));
            return hasWww || hasPackage || hasPackageNw || hasAppNw;
        }

        internal static bool IsWolfRpgGame(string rootPath)
        {
            if (IsElectronGame(rootPath) || IsNwjsGame(rootPath)) return false;
            List<string> archives = GameFileLocator.FindWolfArchiveFiles(rootPath);
            bool hasWolfArchive = archives.Any(delegate(string path)
            {
                return path.EndsWith(".wolf", StringComparison.OrdinalIgnoreCase);
            });
            bool hasGameExe = File.Exists(Path.Combine(rootPath, "Game.exe"))
                || File.Exists(Path.Combine(rootPath, "GamePro.exe"));
            string dataFolder = Path.Combine(rootPath, "Data");
            bool hasLooseData = Directory.Exists(Path.Combine(dataFolder, "BasicData"))
                || File.Exists(Path.Combine(dataFolder, "BasicData", "Game.dat"));
            return hasWolfArchive || (hasGameExe && (archives.Count > 0 || hasLooseData));
        }

        internal static bool IsTyranoScriptGame(string rootPath)
        {
            string dataFolder = Path.Combine(rootPath, "data");
            return Directory.Exists(Path.Combine(dataFolder, "scenario"))
                && (Directory.Exists(Path.Combine(dataFolder, "system"))
                    || Directory.Exists(Path.Combine(rootPath, "tyrano"))
                    || File.Exists(Path.Combine(rootPath, "index.html")));
        }

        internal static bool IsJavaJarGame(string rootPath)
        {
            return GameFileLocator.EnumerateFilesTopLevelSafe(rootPath, "*.jar").Any() || IsJavaLooseResourceGame(rootPath);
        }

        internal static bool IsSrpgStudioGame(string rootPath)
        {
            if (!Directory.Exists(rootPath)) return false;
            return File.Exists(Path.Combine(rootPath, "runtime.rts"))
                || GameFileLocator.EnumerateFilesTopLevelSafe(rootPath, "*.rts").Any()
                || GameFileLocator.EnumerateFilesTopLevelSafe(rootPath, "*.dts").Any()
                || GameFileLocator.EnumerateFilesTopLevelSafe(rootPath, "*.srk").Any()
                || File.Exists(Path.Combine(rootPath, "Script", "base", "base-listcommand.js"));
        }

        internal static bool IsRenpyGameSnapshot(DirectorySnapshot snapshot, string rootPath)
        {
            string gameFolder = Path.Combine(rootPath, "game");
            if (!Directory.Exists(gameFolder)) return false;
            string prefix = gameFolder.EndsWith(Path.DirectorySeparatorChar.ToString())
                ? gameFolder : gameFolder + Path.DirectorySeparatorChar;
            if (snapshot.HasAnyExtensionInDirectory(prefix, ".rpa", ".rpy", ".rpyc", ".rpym", ".rpymc"))
                return true;
            return File.Exists(Path.Combine(rootPath, "renpy.exe"));
        }

        internal static bool HasRpgmFilesSnapshot(DirectorySnapshot snapshot)
        {
            return snapshot.HasExtension(".rpgmvp") || snapshot.HasExtension(".png_");
        }

        internal static bool IsGodotGameSnapshot(DirectorySnapshot snapshot, string rootPath)
        {
            if (File.Exists(Path.Combine(rootPath, "project.godot"))) return true;
            if (snapshot.HasExtension(".pck")) return true;
            return HasGodotEmbeddedPck(rootPath);
        }

        internal static bool IsKirikiriGameSnapshot(DirectorySnapshot snapshot)
        {
            return snapshot.HasExtension(".xp3");
        }

        internal static bool IsLegacyRpgMakerGameSnapshot(DirectorySnapshot snapshot, string inputPath)
        {
            if (File.Exists(inputPath))
            {
                string ext = Path.GetExtension(inputPath).ToLowerInvariant();
                if (ext == ".rgssad" || ext == ".rgss2a" || ext == ".rgss3a") return true;
            }
            return snapshot.HasExtension(".rgssad") || snapshot.HasExtension(".rgss2a") || snapshot.HasExtension(".rgss3a");
        }

        internal static bool IsPixelGameMakerGameSnapshot(DirectorySnapshot snapshot, string rootPath)
        {
            if (snapshot.HasTopLevelExtension(".pgmproject") || snapshot.HasTopLevelExtension(".pgmexport"))
                return true;
            bool hasPlayer = File.Exists(Path.Combine(rootPath, "player.exe"))
                || File.Exists(Path.Combine(rootPath, "Player.exe"));
            if (!hasPlayer) return false;
            if (Directory.Exists(Path.Combine(rootPath, "Resources"))
                || Directory.Exists(Path.Combine(rootPath, "resources"))
                || Directory.Exists(Path.Combine(rootPath, "fonts")))
                return true;
            return snapshot.HasExtension(".sspj");
        }

        internal static bool IsFlashGame(string rootPath)
        {
            return AssetExtractorRegistry.Find("flash-swf").CanExtract(rootPath);
        }

        internal static bool IsElectronGame(string rootPath)
        {
            return AssetExtractorRegistry.Find("electron-asar").CanExtract(rootPath);
        }

        internal static bool IsSpakDatGame(string rootPath)
        {
            return AssetExtractorRegistry.Find("spak-dat").CanExtract(rootPath);
        }

        internal static bool IsGodotGameFast(string rootPath)
        {
            return File.Exists(Path.Combine(rootPath, "project.godot"))
                || GameFileLocator.EnumerateFilesTopLevelSafe(rootPath, "*.pck").Any()
                || HasGodotEmbeddedPck(rootPath);
        }

        internal static bool HasGodotEmbeddedPck(string rootPath)
        {
            try
            {
                foreach (string executable in Directory.EnumerateFiles(rootPath, "*.exe", SearchOption.TopDirectoryOnly))
                {
                    if (IsGodotEmbeddedPckFile(executable)) return true;
                }
            }
            catch { }
            return false;
        }

        internal static bool IsGodotEmbeddedPckFile(string executable)
        {
            try
            {
                if (!File.Exists(executable)) return false;
                using (FileStream stream = File.OpenRead(executable))
                {
                    if (stream.Length < 4) return false;
                    stream.Seek(-4, SeekOrigin.End);
                    byte[] footer = new byte[4];
                    return stream.Read(footer, 0, footer.Length) == footer.Length
                        && Encoding.ASCII.GetString(footer) == "GDPC";
                }
            }
            catch { return false; }
        }

        internal static bool IsKirikiriGameFast(string rootPath)
        {
            return GameFileLocator.EnumerateFilesTopLevelSafe(rootPath, "*.xp3").Any();
        }

        internal static bool IsUnrealGame(string rootPath)
        {
            return GameFileLocator.EnumerateFilesSafe(rootPath, "*.pak").Any() || GameFileLocator.EnumerateFilesSafe(rootPath, "*.utoc").Any();
        }

        internal static bool IsUnrealGameFast(string rootPath)
        {
            if (GameFileLocator.EnumerateFilesTopLevelSafe(rootPath, "*.pak").Any() || GameFileLocator.EnumerateFilesTopLevelSafe(rootPath, "*.utoc").Any())
                return true;
            foreach (string folder in GetUnrealPakFolders(rootPath))
            {
                if (GameFileLocator.EnumerateFilesTopLevelSafe(folder, "*.pak").Any() || GameFileLocator.EnumerateFilesTopLevelSafe(folder, "*.utoc").Any())
                    return true;
            }
            return false;
        }

        internal static IEnumerable<string> GetUnrealPakFolders(string rootPath)
        {
            List<string> folders = new List<string>
            {
                Path.Combine(rootPath, "Content", "Paks"),
                Path.Combine(rootPath, "Engine", "Content", "Paks")
            };
            try
            {
                foreach (string folder in Directory.EnumerateDirectories(rootPath, "*", SearchOption.TopDirectoryOnly))
                    folders.Add(Path.Combine(folder, "Content", "Paks"));
            }
            catch { }
            return folders;
        }

        internal static bool IsLegacyRpgMakerGame(string rootPath)
        {
            return GameFileLocator.FindLegacyRpgMakerArchives(rootPath).Count > 0;
        }

        internal static bool IsJavaLooseResourceGame(string rootPath)
        {
            string resources = Path.Combine(rootPath, "res");
            if (!Directory.Exists(resources) || !GameFileLocator.EnumerateFilesTopLevelSafe(rootPath, "*.exe").Any())
                return false;
            try
            {
                return Directory.EnumerateDirectories(rootPath, "jre*", SearchOption.TopDirectoryOnly).Any();
            }
            catch { return false; }
        }
    }
}
