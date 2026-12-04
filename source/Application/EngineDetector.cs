using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace RpgmvpConverterWinForms
{
    /// <summary>
    /// Static engine-detection logic extracted from <see cref="RpgmvpConverterForm"/>.
    ///
    /// Provides the central <see cref="DetectEngine(string)"/> entry point and all
    /// <c>Is*Game</c> helper methods. Previously these were private static methods
    /// on the WinForms form; they are now a standalone class so detection can be
    /// reasoned about and tested independently of the UI.
    /// </summary>
    public static class EngineDetector
    {
        /// <summary>
        /// Detects the game engine for a folder or file path.
        /// </summary>
        public static GameEngine DetectEngine(string inputPath)
        {
            GameEngine direct = DetectDirectFileEngine(inputPath);
            if (direct != GameEngine.Unknown) return direct;
            string rootPath = InputDirectory(inputPath);
            if (!Directory.Exists(rootPath)) return GameEngine.Unknown;
            string pygameRoot = GetPygamePyInstallerRoot(inputPath);
            if (!string.Equals(pygameRoot, rootPath, StringComparison.OrdinalIgnoreCase)
                && Directory.Exists(pygameRoot)
                && IsPygamePyInstallerGame(pygameRoot))
                return GameEngine.PygamePyInstaller;
            try
            {
                DirectorySnapshot snapshot = DirectorySnapshot.Create(rootPath, CancellationToken.None);
                return DetectEngineFromSnapshot(snapshot, rootPath, inputPath);
            }
            catch
            {
                return DetectEngineLegacyFallback(rootPath, inputPath);
            }
        }

        /// <summary>
        /// Fast detection without building a full directory snapshot.
        /// </summary>
        public static GameEngine DetectEngineFast(string inputPath)
        {
            GameEngine direct = DetectDirectFileEngine(inputPath);
            if (direct != GameEngine.Unknown) return direct;
            string rootPath = InputDirectory(inputPath);
            if (!Directory.Exists(rootPath)) return GameEngine.Unknown;
            string pygameRoot = GetPygamePyInstallerRoot(inputPath);
            if (!string.Equals(pygameRoot, rootPath, StringComparison.OrdinalIgnoreCase)
                && Directory.Exists(pygameRoot)
                && IsPygamePyInstallerGame(pygameRoot))
                return GameEngine.PygamePyInstaller;
            if (AssetCollectors.IsGameMakerInput(rootPath)) return GameEngine.GameMaker;
            if (IsUnityGame(rootPath)) return GameEngine.Unity;
            if (IsRenpyGameFast(rootPath)) return GameEngine.Renpy;
            if (IsLegacyRpgMakerGame(rootPath)) return GameEngine.LegacyRpgMaker;
            if (HasRpgmFilesFast(rootPath)) return GameEngine.RpgMaker;
            if (IsGodotGameFast(rootPath)) return GameEngine.Godot;
            if (IsKirikiriGameFast(rootPath)) return GameEngine.Kirikiri;
            if (IsElectronGame(rootPath)) return GameEngine.Electron;
            if (IsNwjsGame(rootPath)) return GameEngine.Nwjs;
            if (IsWolfRpgGame(rootPath)) return GameEngine.WolfRpg;
            if (IsTyranoScriptGame(rootPath)) return GameEngine.TyranoScript;
            if (IsUnrealGameFast(rootPath)) return GameEngine.Unreal;
            if (IsSrpgStudioGame(rootPath)) return GameEngine.SrpgStudio;
            if (IsPixelGameMakerGameFast(rootPath)) return GameEngine.PixelGameMaker;
            if (IsJavaJarGame(rootPath)) return GameEngine.JavaJar;
            if (IsFlashGame(rootPath)) return GameEngine.Flash;
            if (IsSpakDatGame(rootPath)) return GameEngine.SpakDat;
            if (IsPygamePyInstallerGame(rootPath)) return GameEngine.PygamePyInstaller;
            if (IsDataArcGameFast(rootPath)) return GameEngine.DataArc;
            if (IsHspGame(rootPath)) return GameEngine.Hsp;
            if (IsAliceSactGame(rootPath)) return GameEngine.AliceSact;
            if (AssetCollectors.IsHtmlGame(rootPath)) return GameEngine.Html;
            if (AssetCollectors.IsQspGame(rootPath)) return GameEngine.Qsp;
            if (AssetCollectors.IsRagsInput(rootPath)) return GameEngine.Rags;
            return GameEngine.Unknown;
        }

        /// <summary>
        /// Detects the engine from a single file extension.
        /// </summary>
        public static GameEngine DetectDirectFileEngine(string path)
        {
            if (!File.Exists(path)) return GameEngine.Unknown;
            string extension = Path.GetExtension(path).ToLowerInvariant();
            switch (extension)
            {
                case ".rpa": return GameEngine.Renpy;
                case ".apk": return GameEngine.AndroidApk;
                case ".pck": return GameEngine.Godot;
                case ".xp3": return GameEngine.Kirikiri;
                case ".pak":
                case ".utoc": return GameEngine.Unreal;
                case ".jar": return GameEngine.JavaJar;
                case ".swf": return GameEngine.Flash;
                case ".asar": return GameEngine.Electron;
                case ".qsp": return GameEngine.Qsp;
                case ".rag": return GameEngine.Rags;
                case ".rts":
                case ".dts":
                case ".srk":
                case ".srpgs": return GameEngine.SrpgStudio;
                case ".pgmproject":
                case ".pgmexport": return GameEngine.PixelGameMaker;
                case ".rgssad":
                case ".rgss2a":
                case ".rgss3a": return GameEngine.LegacyRpgMaker;
                case ".dat": return SpakDatExtractor.IsSpakArchive(path) ? GameEngine.SpakDat : GameEngine.Unknown;
                case ".arc": return ArcExtractor.HasNativeSupport(path) ? GameEngine.DataArc : GameEngine.Unknown;
                case ".dpm": return HspDpmExtractor.HasNativeSupport(path) ? GameEngine.Hsp : GameEngine.Unknown;
                case ".ald": return AliceSactExtractor.HasNativeSupport(path) ? GameEngine.AliceSact : GameEngine.Unknown;
                case ".exe": return IsGodotEmbeddedPckFile(path) ? GameEngine.Godot : GameEngine.Unknown;
                default: return GameEngine.Unknown;
            }
        }

        private static GameEngine DetectEngineFromSnapshot(DirectorySnapshot snapshot, string rootPath, string inputPath)
        {
            if (AssetCollectors.IsGameMakerInput(rootPath)) return GameEngine.GameMaker;
            if (IsUnityGame(rootPath)) return GameEngine.Unity;
            if (IsRenpyGameSnapshot(snapshot, rootPath)) return GameEngine.Renpy;
            if (IsLegacyRpgMakerGameSnapshot(snapshot, inputPath)) return GameEngine.LegacyRpgMaker;
            if (HasRpgmFilesSnapshot(snapshot)) return GameEngine.RpgMaker;
            if (IsGodotGameSnapshot(snapshot, rootPath)) return GameEngine.Godot;
            if (IsKirikiriGameSnapshot(snapshot)) return GameEngine.Kirikiri;
            if (IsElectronGame(rootPath)) return GameEngine.Electron;
            if (IsNwjsGame(rootPath)) return GameEngine.Nwjs;
            if (IsWolfRpgGame(rootPath)) return GameEngine.WolfRpg;
            if (IsTyranoScriptGame(rootPath)) return GameEngine.TyranoScript;
            if (IsSrpgStudioGame(rootPath)) return GameEngine.SrpgStudio;
            if (IsPixelGameMakerGameSnapshot(snapshot, rootPath)) return GameEngine.PixelGameMaker;
            if (IsJavaJarGame(rootPath)) return GameEngine.JavaJar;
            if (IsFlashGame(rootPath)) return GameEngine.Flash;
            if (IsSpakDatGame(rootPath)) return GameEngine.SpakDat;
            if (IsUnrealGame(rootPath)) return GameEngine.Unreal;
            if (IsPygamePyInstallerGame(rootPath)) return GameEngine.PygamePyInstaller;
            if (IsDataArcGame(rootPath)) return GameEngine.DataArc;
            if (IsHspGame(rootPath)) return GameEngine.Hsp;
            if (IsAliceSactGame(rootPath)) return GameEngine.AliceSact;
            if (AssetCollectors.IsHtmlGame(rootPath)) return GameEngine.Html;
            if (AssetCollectors.IsQspGame(rootPath)) return GameEngine.Qsp;
            if (AssetCollectors.IsRagsInput(rootPath)) return GameEngine.Rags;
            return GameEngine.Unknown;
        }

        private static GameEngine DetectEngineLegacyFallback(string rootPath, string inputPath)
        {
            if (AssetCollectors.IsGameMakerInput(rootPath)) return GameEngine.GameMaker;
            if (IsUnityGame(rootPath)) return GameEngine.Unity;
            if (IsRenpyGame(rootPath)) return GameEngine.Renpy;
            if (IsLegacyRpgMakerGame(rootPath)) return GameEngine.LegacyRpgMaker;
            if (HasRpgmFiles(rootPath)) return GameEngine.RpgMaker;
            if (IsGodotGame(rootPath)) return GameEngine.Godot;
            if (IsKirikiriGame(rootPath)) return GameEngine.Kirikiri;
            if (IsElectronGame(rootPath)) return GameEngine.Electron;
            if (IsNwjsGame(rootPath)) return GameEngine.Nwjs;
            if (IsWolfRpgGame(rootPath)) return GameEngine.WolfRpg;
            if (IsTyranoScriptGame(rootPath)) return GameEngine.TyranoScript;
            if (IsUnrealGame(rootPath)) return GameEngine.Unreal;
            if (IsSrpgStudioGame(rootPath)) return GameEngine.SrpgStudio;
            if (IsPixelGameMakerGame(rootPath)) return GameEngine.PixelGameMaker;
            if (IsJavaJarGame(rootPath)) return GameEngine.JavaJar;
            if (IsFlashGame(rootPath)) return GameEngine.Flash;
            if (IsSpakDatGame(rootPath)) return GameEngine.SpakDat;
            if (IsPygamePyInstallerGame(rootPath)) return GameEngine.PygamePyInstaller;
            if (IsDataArcGame(rootPath)) return GameEngine.DataArc;
            if (IsHspGame(rootPath)) return GameEngine.Hsp;
            if (IsAliceSactGame(rootPath)) return GameEngine.AliceSact;
            if (AssetCollectors.IsHtmlGame(rootPath)) return GameEngine.Html;
            if (AssetCollectors.IsQspGame(rootPath)) return GameEngine.Qsp;
            if (AssetCollectors.IsRagsInput(rootPath)) return GameEngine.Rags;
            return GameEngine.Unknown;
        }

        #region Individual engine detectors

        private static bool IsDataArcGame(string rootPath)
        {
            try
            {
                foreach (string archive in EnumerateFilesSafe(rootPath, "*.arc"))
                    if (ArcExtractor.HasNativeSupport(archive)) return true;
            }
            catch { }
            return false;
        }

        private static bool IsDataArcGameFast(string rootPath)
        {
            try
            {
                foreach (string archive in EnumerateFilesTopLevelSafe(rootPath, "*.arc"))
                    if (ArcExtractor.HasNativeSupport(archive)) return true;
            }
            catch { }
            return false;
        }

        private static bool IsHspGame(string rootPath)
        {
            try
            {
                foreach (string archive in EnumerateFilesSafe(rootPath, "*.dpm"))
                    if (HspDpmExtractor.HasNativeSupport(archive)) return true;
            }
            catch { }
            return false;
        }

        private static bool IsAliceSactGame(string rootPath)
        {
            try
            {
                foreach (string archive in EnumerateFilesSafe(rootPath, "*.ald"))
                    if (AliceSactExtractor.HasNativeSupport(archive)) return true;
            }
            catch { }
            return false;
        }

        private static bool IsPygamePyInstallerGame(string rootPath)
        {
            return Directory.GetFiles(rootPath, "*.exe", SearchOption.TopDirectoryOnly).Length > 0
                && Directory.GetFiles(rootPath, "_internal", SearchOption.TopDirectoryOnly).Length > 0;
        }

        private static bool IsUnityGame(string rootPath)
        {
            return Directory.GetDirectories(rootPath, "*_Data", SearchOption.TopDirectoryOnly).Length > 0
                || Directory.GetFiles(rootPath, "UnityPlayer.dll", SearchOption.TopDirectoryOnly).Length > 0
                || Directory.GetFiles(rootPath, "UnityPlayer.exe", SearchOption.TopDirectoryOnly).Length > 0;
        }

        private static bool IsRenpyGame(string rootPath)
        {
            return Directory.Exists(Path.Combine(rootPath, "game"))
                || Directory.GetFiles(rootPath, "*.rpa", SearchOption.TopDirectoryOnly).Length > 0
                || Directory.GetFiles(rootPath, "renpy.exe", SearchOption.TopDirectoryOnly).Length > 0;
        }

        private static bool IsRenpyGameFast(string rootPath)
        {
            return Directory.Exists(Path.Combine(rootPath, "game"))
                || Directory.GetFiles(rootPath, "*.rpa", SearchOption.TopDirectoryOnly).Length > 0;
        }

        private static bool IsNwjsGame(string rootPath)
        {
            return Directory.Exists(Path.Combine(rootPath, "www"))
                || File.Exists(Path.Combine(rootPath, "package.json"))
                || Directory.GetFiles(rootPath, "package.nw", SearchOption.TopDirectoryOnly).Length > 0
                || Directory.GetFiles(rootPath, "app.nw", SearchOption.TopDirectoryOnly).Length > 0;
        }

        private static bool IsWolfRpgGame(string rootPath)
        {
            return Directory.Exists(Path.Combine(rootPath, "Data"))
                || Directory.GetFiles(rootPath, "Game.exe", SearchOption.TopDirectoryOnly).Length > 0
                || Directory.GetFiles(rootPath, "GamePro.exe", SearchOption.TopDirectoryOnly).Length > 0;
        }

        private static bool IsTyranoScriptGame(string rootPath)
        {
            return Directory.Exists(Path.Combine(rootPath, "data"))
                && (Directory.GetFiles(Path.Combine(rootPath, "data"), "*.ks", SearchOption.AllDirectories).Length > 0
                    || Directory.GetFiles(Path.Combine(rootPath, "data"), "*.tjs", SearchOption.AllDirectories).Length > 0);
        }

        private static bool IsJavaJarGame(string rootPath)
        {
            return Directory.GetFiles(rootPath, "*.jar", SearchOption.TopDirectoryOnly).Length > 0
                || Directory.Exists(Path.Combine(rootPath, "res"));
        }

        private static bool IsSrpgStudioGame(string rootPath)
        {
            return Directory.GetFiles(rootPath, "*.rts", SearchOption.TopDirectoryOnly).Length > 0
                || Directory.GetFiles(rootPath, "*.dts", SearchOption.TopDirectoryOnly).Length > 0
                || Directory.GetFiles(rootPath, "*.srk", SearchOption.TopDirectoryOnly).Length > 0
                || Directory.GetFiles(rootPath, "*.srpgs", SearchOption.TopDirectoryOnly).Length > 0;
        }

        private static bool IsPixelGameMakerGame(string rootPath)
        {
            return Directory.GetFiles(rootPath, "*.pgmproject", SearchOption.TopDirectoryOnly).Length > 0
                || Directory.GetFiles(rootPath, "*.pgmexport", SearchOption.TopDirectoryOnly).Length > 0
                || Directory.Exists(Path.Combine(rootPath, "player"));
        }

        private static bool IsPixelGameMakerGameFast(string rootPath)
        {
            return Directory.GetFiles(rootPath, "*.pgmproject", SearchOption.TopDirectoryOnly).Length > 0
                || Directory.GetFiles(rootPath, "*.pgmexport", SearchOption.TopDirectoryOnly).Length > 0;
        }

        private static bool IsRenpyGameSnapshot(DirectorySnapshot snapshot, string rootPath)
        {
            return snapshot.HasTopLevelExtension(".rpa")
                || snapshot.HasTopLevelFile("renpy.exe")
                || Directory.Exists(Path.Combine(rootPath, "game"));
        }

        private static bool HasRpgmFilesSnapshot(DirectorySnapshot snapshot)
        {
            return snapshot.HasExtension(".rpgmvp")
                || snapshot.HasExtension(".png_")
                || snapshot.HasExtension(".jpg_");
        }

        private static bool IsGodotGameSnapshot(DirectorySnapshot snapshot, string rootPath)
        {
            return snapshot.HasExtension(".pck")
                || snapshot.HasTopLevelFile("project.godot")
                || HasGodotEmbeddedPck(rootPath);
        }

        private static bool IsKirikiriGameSnapshot(DirectorySnapshot snapshot)
        {
            return snapshot.HasExtension(".xp3");
        }

        private static bool IsUnrealGameSnapshot(DirectorySnapshot snapshot)
        {
            return snapshot.HasExtension(".pak")
                || snapshot.HasExtension(".utoc")
                || snapshot.HasExtension(".ucas");
        }

        private static bool IsLegacyRpgMakerGameSnapshot(DirectorySnapshot snapshot, string inputPath)
        {
            return snapshot.HasExtension(".rgssad")
                || snapshot.HasExtension(".rgss2a")
                || snapshot.HasExtension(".rgss3a");
        }

        private static bool IsPixelGameMakerGameSnapshot(DirectorySnapshot snapshot, string rootPath)
        {
            return snapshot.HasExtension(".pgmproject")
                || snapshot.HasExtension(".pgmexport")
                || Directory.Exists(Path.Combine(rootPath, "player"));
        }

        private static bool IsFlashGame(string rootPath)
        {
            return Directory.GetFiles(rootPath, "*.swf", SearchOption.TopDirectoryOnly).Length > 0;
        }

        private static bool IsLegacyRpgMakerGame(string rootPath)
        {
            return Directory.GetFiles(rootPath, "*.rgssad", SearchOption.TopDirectoryOnly).Length > 0
                || Directory.GetFiles(rootPath, "*.rgss2a", SearchOption.TopDirectoryOnly).Length > 0
                || Directory.GetFiles(rootPath, "*.rgss3a", SearchOption.TopDirectoryOnly).Length > 0;
        }

        private static bool IsElectronGame(string rootPath)
        {
            return File.Exists(Path.Combine(rootPath, "app.asar"))
                || File.Exists(Path.Combine(rootPath, "resources", "app.asar"));
        }

        private static bool IsSpakDatGame(string rootPath)
        {
            return Directory.GetFiles(rootPath, "*.dat", SearchOption.TopDirectoryOnly).Length > 0;
        }

        private static bool HasRpgmFiles(string rootPath)
        {
            return Directory.GetFiles(rootPath, "*.rpgmvp", SearchOption.TopDirectoryOnly).Length > 0
                || Directory.GetFiles(rootPath, "*.png_", SearchOption.TopDirectoryOnly).Length > 0
                || Directory.GetFiles(rootPath, "*.jpg_", SearchOption.TopDirectoryOnly).Length > 0;
        }

        private static bool HasRpgmFilesFast(string rootPath)
        {
            return Directory.GetFiles(rootPath, "*.rpgmvp", SearchOption.TopDirectoryOnly).Length > 0
                || Directory.GetFiles(rootPath, "*.png_", SearchOption.TopDirectoryOnly).Length > 0;
        }

        private static bool IsGodotGame(string rootPath)
        {
            return Directory.GetFiles(rootPath, "*.pck", SearchOption.TopDirectoryOnly).Length > 0
                || File.Exists(Path.Combine(rootPath, "project.godot"))
                || HasGodotEmbeddedPck(rootPath);
        }

        private static bool IsGodotGameFast(string rootPath)
        {
            return Directory.GetFiles(rootPath, "*.pck", SearchOption.TopDirectoryOnly).Length > 0
                || File.Exists(Path.Combine(rootPath, "project.godot"));
        }

        private static bool HasGodotEmbeddedPck(string rootPath)
        {
            foreach (string exe in Directory.GetFiles(rootPath, "*.exe", SearchOption.TopDirectoryOnly))
            {
                if (IsGodotEmbeddedPckFile(exe)) return true;
            }
            return false;
        }

        private static bool IsGodotEmbeddedPckFile(string executable)
        {
            try
            {
                using (var stream = File.OpenRead(executable))
                {
                    stream.Seek(-4, SeekOrigin.End);
                    byte[] trailer = new byte[4];
                    stream.Read(trailer, 0, 4);
                    return trailer[0] == 0x50 && trailer[1] == 0x43
                        && trailer[2] == 0x4b && trailer[3] == 0x47; // "PCKG"
                }
            }
            catch { return false; }
        }

        private static bool IsKirikiriGame(string rootPath)
        {
            return Directory.GetFiles(rootPath, "*.xp3", SearchOption.TopDirectoryOnly).Length > 0;
        }

        private static bool IsKirikiriGameFast(string rootPath)
        {
            return Directory.GetFiles(rootPath, "*.xp3", SearchOption.TopDirectoryOnly).Length > 0;
        }

        private static bool IsUnrealGame(string rootPath)
        {
            return EnumerateFilesSafe(rootPath, "*.pak").Any()
                || EnumerateFilesSafe(rootPath, "*.utoc").Any();
        }

        private static bool IsUnrealGameFast(string rootPath)
        {
            return EnumerateFilesTopLevelSafe(rootPath, "*.pak").Any()
                || EnumerateFilesTopLevelSafe(rootPath, "*.utoc").Any();
        }

        private static IEnumerable<string> GetUnrealPakFolders(string rootPath)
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

        #endregion

        #region Shared helpers

        private static string InputDirectory(string path)
        {
            if (File.Exists(path)) return Path.GetDirectoryName(path);
            if (Directory.Exists(path)) return path;
            return path;
        }

        private static IEnumerable<string> EnumerateFilesSafe(string rootPath, string pattern)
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

        private static IEnumerable<string> EnumerateFilesTopLevelSafe(string rootPath, string pattern)
        {
            if (string.IsNullOrWhiteSpace(rootPath) || !Directory.Exists(rootPath))
                return Enumerable.Empty<string>();
            try
            {
                return Directory.EnumerateFiles(rootPath, pattern, SearchOption.TopDirectoryOnly);
            }
            catch
            {
                return Enumerable.Empty<string>();
            }
        }

        private static string GetPygamePyInstallerRoot(string inputPath)
        {
            if (Directory.Exists(inputPath))
            {
                string inner = Path.Combine(inputPath, "_internal");
                if (Directory.Exists(inner)) return inner;
                return inputPath;
            }
            if (File.Exists(inputPath))
            {
                string dir = Path.GetDirectoryName(inputPath);
                if (dir != null)
                {
                    string inner = Path.Combine(dir, "_internal");
                    if (Directory.Exists(inner)) return inner;
                }
                return Path.GetDirectoryName(inputPath);
            }
            return inputPath;
        }

        #endregion
    }
}
