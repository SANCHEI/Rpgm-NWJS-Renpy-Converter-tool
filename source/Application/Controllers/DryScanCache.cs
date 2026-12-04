using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace RpgmvpConverterWinForms
{
    internal sealed class DryScanCache<TSummary>
    {
        private string cachedPath;
        private string cachedFingerprint;
        private TSummary cachedSummary;

        public bool TryGet(string inputPath, out TSummary summary)
        {
            // NOTE: does filesystem I/O (fingerprint walk). Call only from background thread.
            if (!string.IsNullOrWhiteSpace(cachedPath)
                && string.Equals(cachedPath, Normalize(inputPath), StringComparison.OrdinalIgnoreCase)
                && string.Equals(cachedFingerprint, GetFingerprint(inputPath), StringComparison.Ordinal))
            {
                summary = cachedSummary;
                return true;
            }

            summary = default(TSummary);
            return false;
        }

        public void Store(string inputPath, TSummary summary)
        {
            cachedPath = Normalize(inputPath);
            cachedFingerprint = GetFingerprint(inputPath);
            cachedSummary = summary;
        }

        public void StoreWithFingerprint(string inputPath, TSummary summary, string fingerprint)
        {
            cachedPath = Normalize(inputPath);
            cachedFingerprint = fingerprint ?? GetFingerprint(inputPath);
            cachedSummary = summary;
        }

        public void Clear()
        {
            cachedPath = null;
            cachedFingerprint = null;
            cachedSummary = default(TSummary);
        }

        private static string Normalize(string inputPath)
        {
            if (string.IsNullOrWhiteSpace(inputPath)) return "";
            try { return Path.GetFullPath(inputPath); }
            catch { return inputPath.Trim(); }
        }

        private static string GetFingerprint(string inputPath)
        {
            try
            {
                if (File.Exists(inputPath))
                {
                    FileInfo info = new FileInfo(inputPath);
                    return "f:" + info.Length + ":" + info.LastWriteTimeUtc.Ticks;
                }
                if (Directory.Exists(inputPath))
                {
                    long count = 0;
                    long bytes = 0;
                    long newestTicks = Directory.GetLastWriteTimeUtc(inputPath).Ticks;
                    foreach (ScannedFileInfo file in DirectoryWalker.Walk(inputPath, CancellationToken.None))
                    {
                        count++;
                        bytes += file.Length;
                        if (file.LastWriteTicks > newestTicks) newestTicks = file.LastWriteTicks;
                    }
                    return "d:" + count + ":" + bytes + ":" + newestTicks;
                }
            }
            catch { }
            return "";
        }
    }
}
