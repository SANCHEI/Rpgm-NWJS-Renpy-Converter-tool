using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace RpgmvpConverterWinForms
{
    /// <summary>
    /// Shared directory-walking logic used by both <see cref="DirectorySnapshot"/>
    /// and <see cref="DryScanCache{T}"/>. Centralizes the folder traversal rules:
    /// <list type="bullet">
    ///   <item>Skips the <c>extracted</c> output tree.</item>
    ///   <item>Skips version-control metadata (.git, .svn, .hg).</item>
    ///   <item>Skips the tool's own binaries (GameAssetTool.exe).</item>
    /// </list>
    /// </summary>
    internal static class DirectoryWalker
    {
        /// <summary>
        /// Walks a directory tree and yields information about each file.
        /// </summary>
        /// <param name="rootPath">Root directory to walk.</param>
        /// <param name="cancellationToken">Cancellation token.</param>
        /// <returns>Enumerable of <see cref="ScannedFileInfo"/> for each file found.</returns>
        public static IEnumerable<ScannedFileInfo> Walk(string rootPath, CancellationToken cancellationToken)
        {
            string root = Path.GetFullPath(rootPath);
            string rootWithSep = root.EndsWith(Path.DirectorySeparatorChar.ToString())
                ? root : root + Path.DirectorySeparatorChar;

            Stack<string> pending = new Stack<string>();
            pending.Push(root);

            while (pending.Count > 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
                string directory = pending.Pop();

                string[] filePaths;
                try { filePaths = Directory.GetFiles(directory); }
                catch { continue; }

                for (int i = 0; i < filePaths.Length; i++)
                {
                    if ((i & 511) == 0) cancellationToken.ThrowIfCancellationRequested();
                    string fullPath;
                    try { fullPath = Path.GetFullPath(filePaths[i]); }
                    catch { continue; }

                    // Skip previous extraction output to keep scan focused on inputs.
                    if (fullPath.StartsWith(rootWithSep + "extracted" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                        continue;
                    // Never count the tool's own binaries as game content.
                    if (ExtractionPathUtils.IsOwnToolFile(fullPath))
                        continue;

                    string ext;
                    try { ext = Path.GetExtension(fullPath).ToLowerInvariant(); }
                    catch { ext = ""; }
                    long length = 0;
                    long ticks = 0;
                    try
                    {
                        FileInfo info = new FileInfo(fullPath);
                        if (info.Exists)
                        {
                            length = info.Length;
                            ticks = info.LastWriteTimeUtc.Ticks;
                        }
                    }
                    catch { }

                    yield return new ScannedFileInfo(fullPath, ext, length, ticks);
                }

                string[] subdirs;
                try { subdirs = Directory.GetDirectories(directory); }
                catch { continue; }
                for (int i = 0; i < subdirs.Length; i++)
                {
                    try
                    {
                        string full = Path.GetFullPath(subdirs[i]);
                        if (string.Equals(full, rootWithSep + "extracted", StringComparison.OrdinalIgnoreCase) ||
                            full.StartsWith(rootWithSep + "extracted" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                            continue;
                    }
                    catch { }
                    try
                    {
                        string folderName = Path.GetFileName(subdirs[i]);
                        if (string.Equals(folderName, ".git", StringComparison.OrdinalIgnoreCase)
                            || string.Equals(folderName, ".svn", StringComparison.OrdinalIgnoreCase)
                            || string.Equals(folderName, ".hg", StringComparison.OrdinalIgnoreCase))
                            continue;
                    }
                    catch { }
                    pending.Push(subdirs[i]);
                }
            }
        }
    }

    /// <summary>
    /// Lightweight file info produced by <see cref="DirectoryWalker.Walk"/>.
    /// </summary>
    internal struct ScannedFileInfo
    {
        public ScannedFileInfo(string fullPath, string extensionLower, long length, long lastWriteTicks)
        {
            FullPath = fullPath;
            ExtensionLower = extensionLower;
            Length = length;
            LastWriteTicks = lastWriteTicks;
        }

        public string FullPath { get; }
        public string ExtensionLower { get; }
        public long Length { get; }
        public long LastWriteTicks { get; }
    }
}
