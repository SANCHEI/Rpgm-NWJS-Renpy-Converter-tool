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
    /// Resolves a user-supplied path to the actual game root.
    /// </summary>
    internal static class GameRootLocator
    {
        internal static string TryFindGameRoot(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return null;
            DirectoryInfo current = Directory.Exists(path) ? new DirectoryInfo(path) : new FileInfo(path).Directory;
            if (current != null && current.Name.Equals("_internal", StringComparison.OrdinalIgnoreCase)) current = current.Parent;
            int remainingParents = 6;
            while (current != null && remainingParents-- > 0)
            {
                string root = current.FullName;
                bool known = GameProbes.IsUnityGame(root)
                    || GameProbes.IsGodotGameFast(root)
                    || GameProbes.IsKirikiriGameFast(root)
                    || GameProbes.IsWolfRpgGame(root)
                    || GameProbes.IsTyranoScriptGame(root)
                    || GameProbes.IsUnrealGameFast(root)
                    || GameProbes.IsJavaJarGame(root)
                    || GameProbes.IsFlashGame(root)
                    || GameProbes.IsElectronGame(root)
                    || GameProbes.IsSpakDatGame(root)
                    || GameProbes.IsPygamePyInstallerGame(root)
                    || GameProbes.IsDataArcGameFast(root)
                    || GameProbes.IsHspGame(root)
                    || GameProbes.IsLegacyRpgMakerGame(root)
                    || AssetCollectors.IsHtmlGame(root)
                    || AssetCollectors.IsQspGame(root)
                    || AssetCollectors.IsRagsInput(root)
                    || AssetCollectors.IsGameMakerInput(root)
                    || Directory.Exists(Path.Combine(root, "www"))
                    || Directory.Exists(Path.Combine(root, "game"))
                    || File.Exists(Path.Combine(root, "package.json"))
                    || File.Exists(Path.Combine(root, "package.nw"))
                    || Directory.Exists(Path.Combine(root, "package.nw"))
                    || File.Exists(Path.Combine(root, "app.nw"))
                    || Directory.Exists(Path.Combine(root, "app.nw"));
                if (known) return root;
                // A dev checkout or the tool's own folder is never a game:
                // stop climbing instead of scanning gigabytes of sources.
                if (LooksLikeDevFolder(root)) return null;
                current = current.Parent;
            }
            return null;
        }

        internal static bool LooksLikeDevFolder(string root)
        {
            try
            {
                if (Directory.Exists(Path.Combine(root, ".git"))
                    || Directory.Exists(Path.Combine(root, ".svn"))
                    || Directory.Exists(Path.Combine(root, ".hg")))
                    return true;
                if (Directory.EnumerateFiles(root, "GameAssetTool*.exe", SearchOption.TopDirectoryOnly).Any())
                    return true;
                if (Directory.EnumerateFiles(root, "*.sln", SearchOption.TopDirectoryOnly).Any())
                    return true;
                if (Directory.EnumerateFiles(root, "*.csproj", SearchOption.TopDirectoryOnly).Any())
                    return true;
            }
            catch { }
            return false;
        }
    }
}
