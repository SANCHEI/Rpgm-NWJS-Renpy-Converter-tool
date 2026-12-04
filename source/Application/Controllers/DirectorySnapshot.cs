using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace RpgmvpConverterWinForms
{
    /// <summary>
    /// Metadata for a single file discovered during directory scanning.
    /// Properties are intentionally isolated (no outgoing edges in the dependency graph)
    /// as this is a pure data-transfer object.
    /// </summary>
    internal sealed class DirectorySnapshotFile
    {
        /// <summary>
        /// Creates a new file entry.
        /// </summary>
        /// <param name="fullPath">Absolute path to the file.</param>
        /// <param name="extensionLower">Lowercased file extension (e.g. ".png").</param>
        /// <param name="length">File size in bytes.</param>
        /// <param name="lastWriteTicks">Last write time as file ticks.</param>
        /// <param name="isTopLevel">Whether the file is in the top-level directory.</param>
        public DirectorySnapshotFile(string fullPath, string extensionLower, long length, long lastWriteTicks, bool isTopLevel)
        {
            FullPath = fullPath;
            ExtensionLower = extensionLower;
            Length = length;
            LastWriteTicks = lastWriteTicks;
            IsTopLevel = isTopLevel;
        }

        /// <summary>Absolute path to the file.</summary>
        public string FullPath { get; private set; }
        /// <summary>Lowercased file extension (e.g. ".png").</summary>
        public string ExtensionLower { get; private set; }
        /// <summary>File size in bytes.</summary>
        public long Length { get; private set; }
        /// <summary>Last write time as file ticks.</summary>
        public long LastWriteTicks { get; private set; }
        /// <summary>Whether the file is in the top-level directory.</summary>
        public bool IsTopLevel { get; private set; }
    }

    internal sealed class DirectorySnapshot
    {
        private readonly List<DirectorySnapshotFile> files = new List<DirectorySnapshotFile>();
        private readonly Dictionary<string, List<DirectorySnapshotFile>> byExtension =
            new Dictionary<string, List<DirectorySnapshotFile>>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, DirectorySnapshotFile> byPath =
            new Dictionary<string, DirectorySnapshotFile>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> topLevelFileNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public string RootPath { get; private set; }
        public long TotalBytes { get; private set; }
        public long NewestTicks { get; private set; }

        public IList<DirectorySnapshotFile> Files { get { return files; } }
        public int Count { get { return files.Count; } }

        public string Fingerprint { get { return "d:" + Count + ":" + TotalBytes + ":" + NewestTicks; } }

        private DirectorySnapshot(string rootPath)
        {
            RootPath = rootPath;
        }

        public bool HasExtension(string extensionLower)
        {
            if (string.IsNullOrEmpty(extensionLower)) return false;
            return byExtension.ContainsKey(extensionLower);
        }

        public bool HasTopLevelExtension(string extensionLower)
        {
            List<DirectorySnapshotFile> list;
            if (!byExtension.TryGetValue(extensionLower, out list)) return false;
            for (int i = 0; i < list.Count; i++)
                if (list[i].IsTopLevel) return true;
            return false;
        }

        public bool HasExtensionInDirectory(string directoryPrefix, string extensionLower)
        {
            List<DirectorySnapshotFile> list;
            if (!byExtension.TryGetValue(extensionLower, out list)) return false;
            for (int i = 0; i < list.Count; i++)
                if (list[i].FullPath.StartsWith(directoryPrefix, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        public bool HasAnyExtensionInDirectory(string directoryPrefix, params string[] extensions)
        {
            for (int i = 0; i < extensions.Length; i++)
                if (HasExtensionInDirectory(directoryPrefix, extensions[i])) return true;
            return false;
        }

        public List<string> GetFilesWithExtension(string extensionLower)
        {
            List<DirectorySnapshotFile> list;
            if (!byExtension.TryGetValue(extensionLower, out list)) return new List<string>();
            List<string> result = new List<string>(list.Count);
            for (int i = 0; i < list.Count; i++) result.Add(list[i].FullPath);
            return result;
        }

        public List<string> GetTopLevelFilesWithExtension(string extensionLower)
        {
            List<DirectorySnapshotFile> list;
            if (!byExtension.TryGetValue(extensionLower, out list)) return new List<string>();
            List<string> result = new List<string>();
            for (int i = 0; i < list.Count; i++)
                if (list[i].IsTopLevel) result.Add(list[i].FullPath);
            return result;
        }

        public List<string> GetFilesWithExtensionInDirectory(string directoryPrefix, string extensionLower)
        {
            List<DirectorySnapshotFile> list;
            if (!byExtension.TryGetValue(extensionLower, out list)) return new List<string>();
            List<string> result = new List<string>();
            for (int i = 0; i < list.Count; i++)
                if (list[i].FullPath.StartsWith(directoryPrefix, StringComparison.OrdinalIgnoreCase))
                    result.Add(list[i].FullPath);
            return result;
        }

        public bool HasTopLevelFile(string fileName)
        {
            return topLevelFileNames.Contains(fileName);
        }

        public long GetLength(string fullPath)
        {
            DirectorySnapshotFile entry;
            if (byPath.TryGetValue(fullPath, out entry)) return entry.Length;
            try { return new FileInfo(fullPath).Length; }
            catch { return 0; }
        }

        public Dictionary<string, long> BuildLengthMap(IEnumerable<string> paths)
        {
            Dictionary<string, long> map = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            foreach (string path in paths)
            {
                DirectorySnapshotFile entry;
                if (byPath.TryGetValue(path, out entry))
                    map[path] = entry.Length;
                else
                {
                    try { map[path] = new FileInfo(path).Length; }
                    catch { map[path] = 0; }
                }
            }
            return map;
        }

        public static DirectorySnapshot Create(string rootPath, CancellationToken cancellationToken)
        {
            string root = Path.GetFullPath(rootPath);
            DirectorySnapshot snapshot = new DirectorySnapshot(root);
            string rootWithSep = root.EndsWith(Path.DirectorySeparatorChar.ToString())
                ? root : root + Path.DirectorySeparatorChar;
            try
            {
                snapshot.NewestTicks = Directory.GetLastWriteTimeUtc(root).Ticks;
            }
            catch { }

            foreach (ScannedFileInfo file in DirectoryWalker.Walk(root, cancellationToken))
            {
                DirectorySnapshotFile entry = new DirectorySnapshotFile(
                    file.FullPath, file.ExtensionLower, file.Length, file.LastWriteTicks, false);
                snapshot.files.Add(entry);
                snapshot.byPath[file.FullPath] = entry;
                List<DirectorySnapshotFile> list;
                if (!snapshot.byExtension.TryGetValue(file.ExtensionLower, out list))
                {
                    list = new List<DirectorySnapshotFile>();
                    snapshot.byExtension[file.ExtensionLower] = list;
                }
                list.Add(entry);
                snapshot.TotalBytes += file.Length;
                if (file.LastWriteTicks > snapshot.NewestTicks) snapshot.NewestTicks = file.LastWriteTicks;
            }
            return snapshot;
        }
    }
}
