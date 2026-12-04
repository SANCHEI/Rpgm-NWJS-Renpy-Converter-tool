using System;

namespace RpgmvpConverterWinForms
{
    /// <summary>
    /// Unified interface for Unreal PAK archive extraction.
    /// Multiple backends can be registered (native C#, Python pyuepak, Oodle fallback)
    /// and selected based on archive format, compression method, and available dependencies.
    /// </summary>
    public interface IUnrealPakExtractor
    {
        /// <summary>
        /// Friendly name of the backend (shown in logs and diagnostics).
        /// </summary>
        string Name { get; }

        /// <summary>
        /// Whether this backend can extract the given archive (format + compression supported).
        /// </summary>
        bool CanExtract(string archivePath);

        /// <summary>
        /// Extracts the archive into outputDir. Returns statistics about extracted files.
        /// </summary>
        UnrealPakExtractionResult ExtractArchive(string archivePath, string outputDir, Action<string> log);
    }

    /// <summary>
    /// Result of a single Unreal PAK archive extraction.
    /// </summary>
    public sealed class UnrealPakExtractionResult
    {
        /// <summary>Number of files extracted.</summary>
        public int Extracted { get; set; }
        /// <summary>Total bytes extracted.</summary>
        public long Bytes { get; set; }
        /// <summary>Number of files skipped.</summary>
        public int Skipped { get; set; }
        /// <summary>Number of errors encountered.</summary>
        public int Errors { get; set; }
    }
}
