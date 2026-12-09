using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace RpgmvpConverterWinForms
{
    /// <summary>
    /// Copies loose game files and unpacks ZIP based archives into the output folder.
    /// Cancellation and logging are supplied by the caller, so no UI types are needed.
    /// </summary>
    internal sealed class FileExporter
    {
        private readonly Action throwIfCancelled;
        private readonly Action<string> log;

        public FileExporter(Action throwIfCancelled, Action<string> log)
        {
            this.throwIfCancelled = throwIfCancelled;
            this.log = log;
        }

        internal NwjsCopyStats CopyLooseFiles(string relativeRoot, IEnumerable<string> files, string outputDir, string prefix)
        {
            return CopyLooseFiles(relativeRoot, files, outputDir, prefix, null, false);
        }

        internal NwjsCopyStats CopyLooseFiles(string relativeRoot, IEnumerable<string> files, string outputDir, string prefix, List<string> extractedPaths)
        {
            return CopyLooseFiles(relativeRoot, files, outputDir, prefix, extractedPaths, false);
        }

        internal NwjsCopyStats CopyLooseFiles(string relativeRoot, IEnumerable<string> files, string outputDir, string prefix, List<string> extractedPaths, bool overwriteExisting)
        {
            int extracted = 0;
            long bytes = 0;
            int renamed = 0;
            int skipped = 0;
            foreach (string source in files)
            {
                throwIfCancelled();
                try
                {
                    string originalRelative = ExtractionPathUtils.MakeRelativePath(relativeRoot, source);
                    string relative = HiddenMediaExtensions.NormalizeRelativePath(originalRelative, source);
                    string originalOutputRelative = string.IsNullOrWhiteSpace(prefix) ? originalRelative : Path.Combine(prefix, originalRelative);
                    string outputRelative = string.IsNullOrWhiteSpace(prefix) ? relative : Path.Combine(prefix, relative);
                    DeleteStaleRenamedOutput(outputDir, originalOutputRelative, outputRelative);
                    string destination = ExtractionPathUtils.GetSafeOutputPath(outputDir, outputRelative);
                    bool collision = false;
                    if (!overwriteExisting)
                        destination = ExtractionPathUtils.GetUniqueFilePath(destination, out collision);
                    Directory.CreateDirectory(Path.GetDirectoryName(destination));
                    File.Copy(source, destination, overwriteExisting);
                    extracted++;
                    bytes += ExtractionPathUtils.SafeFileLength(destination);
                    if (collision) renamed++;
                    if (extractedPaths != null) extractedPaths.Add(destination);
                }
                catch (Exception ex)
                {
                    skipped++;
                    log("WARN:" + source + ":" + ex.Message);
                }
            }
            return new NwjsCopyStats(extracted, bytes, renamed, skipped);
        }

        internal NwjsCopyStats ExtractZipArchive(string archivePath, string outputDir, string prefix)
        {
            return ExtractZipArchive(archivePath, outputDir, prefix, null, null, false);
        }

        internal NwjsCopyStats ExtractZipArchive(string archivePath, string outputDir, string prefix, Func<string, bool> includeFile, List<string> extractedPaths)
        {
            return ExtractZipArchive(archivePath, outputDir, prefix, includeFile, extractedPaths, false);
        }

        internal NwjsCopyStats ExtractZipArchive(string archivePath, string outputDir, string prefix, Func<string, bool> includeFile, List<string> extractedPaths, bool overwriteExisting)
        {
            int extracted = 0;
            long bytes = 0;
            int renamed = 0;
            int skipped = 0;
            List<string> diagnostics = new List<string>();
            HashSet<string> zipCryptoEntries = ZipPasswordRecovery.FindZipCryptoEntryNames(archivePath);
            using (FileStream stream = File.OpenRead(archivePath))
            using (ZipArchive archive = new ZipArchive(stream, ZipArchiveMode.Read))
            {
                ArchiveSafetyPolicy.ValidateZipArchive(archive);
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    throwIfCancelled();
                    if (string.IsNullOrEmpty(entry.Name))
                    {
                        skipped++;
                        diagnostics.Add(DiagnosticZipLine(archivePath, entry.FullName, "directory entry skipped"));
                        continue;
                    }
                    if (includeFile != null && !includeFile(entry.FullName))
                        continue;

                    string normalized;
                    try
                    {
                        normalized = ArchiveSafetyPolicy.NormalizeEntryPath(entry.FullName);
                    }
                    catch (InvalidDataException ex)
                    {
                        skipped++;
                        log("Archive entry skipped: " + entry.FullName + ": " + ex.Message);
                        diagnostics.Add(DiagnosticZipLine(archivePath, entry.FullName, ex.Message));
                        continue;
                    }
                    string outputRelative = HiddenMediaExtensions.NormalizeRelativePath(normalized, entry);
                    DeleteStaleRenamedOutput(outputDir, Path.Combine(prefix, normalized), Path.Combine(prefix, outputRelative));
                    string destination = ExtractionPathUtils.GetSafeOutputPath(outputDir, Path.Combine(prefix, outputRelative));
                    bool collision = false;
                    if (!overwriteExisting)
                        destination = ExtractionPathUtils.GetUniqueFilePath(destination, out collision);
                    Directory.CreateDirectory(Path.GetDirectoryName(destination));
                    // ZipCrypto interception happens before entry.Open(): the
                    // framework ZipArchive reader does not refuse encrypted
                    // entries, it hands back ciphertext or a corrupt deflate
                    // stream, which would silently extract garbage. Passwords
                    // are recovered from the game's own config files (same
                    // discovery pattern as the RPGM key scan); without a
                    // found password the protected-entry diagnostic stays.
                    if (zipCryptoEntries.Contains(entry.FullName))
                    {
                        string recoveredPassword;
                        if (ZipPasswordRecovery.TryRecoverEntry(archivePath, entry.FullName, destination, out recoveredPassword))
                        {
                            extracted++;
                            bytes += ExtractionPathUtils.SafeFileLength(destination);
                            if (collision) renamed++;
                            if (extractedPaths != null) extractedPaths.Add(destination);
                            log("Archive entry recovered with ZipCrypto password: " + entry.FullName);
                            continue;
                        }
                        skipped++;
                        diagnostics.Add(DiagnosticZipLine(archivePath, entry.FullName,
                            "Encrypted entry (ZipCrypto or WinZip AES): password recovery failed (protected)"));
                        log("Archive entry skipped (encrypted): " + entry.FullName);
                        continue;
                    }
                    try
                    {
                        using (Stream input = entry.Open())
                        using (FileStream output = File.Create(destination))
                            ArchiveSafetyPolicy.CopyLimited(input, output, entry.Length);
                        extracted++;
                        bytes += ExtractionPathUtils.SafeFileLength(destination);
                        if (collision) renamed++;
                        if (extractedPaths != null) extractedPaths.Add(destination);
                    }
                    catch (Exception ex)
                    {
                        skipped++;
                        diagnostics.Add(DiagnosticZipLine(archivePath, entry.FullName, ex.Message));
                        log("Archive entry skipped: " + entry.FullName + ": " + ex.Message);
                        try { if (File.Exists(destination)) File.Delete(destination); } catch { }
                    }
                }
            }
            WriteZipDiagnostics(outputDir, diagnostics);
            return new NwjsCopyStats(extracted, bytes, renamed, skipped);
        }

        private static string DiagnosticZipLine(string archivePath, string entry, string message)
        {
            return archivePath + "\t" + entry + "\t" + (message ?? "").Replace("\r", " ").Replace("\n", " ");
        }

        private static void WriteZipDiagnostics(string outputDir, List<string> diagnostics)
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
            catch (Exception ex) { BackgroundErrors.Report("ZIP diagnostics file was not written", ex); }
        }

        internal static void DeleteStaleRenamedOutput(string outputDir, string originalRelative, string normalizedRelative)
        {
            if (string.Equals(originalRelative, normalizedRelative, StringComparison.OrdinalIgnoreCase)) return;
            try
            {
                string stale = ExtractionPathUtils.GetSafeOutputPath(outputDir, originalRelative);
                if (File.Exists(stale)) File.Delete(stale);
            }
            catch (Exception ex) { BackgroundErrors.Report("Stale output file was not removed", ex); }
        }
    }
}
