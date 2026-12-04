using System;
using System.Collections.Generic;

namespace RpgmvpConverterWinForms
{
    /// <summary>
    /// Information collected during the preflight/dry-run scan of a game folder.
    /// Used to display scan results and extraction warnings to the user.
    /// </summary>
    internal sealed class PreflightInfo
    {
        /// <summary>Detected engine name.</summary>
        public string EngineName { get; set; }
        /// <summary>Extraction profile display name.</summary>
        public string ProfileName { get; set; }
        /// <summary>Output directory path.</summary>
        public string OutputDir { get; set; }
        /// <summary>Number of candidate files.</summary>
        public int FileCount { get; set; }
        /// <summary>Number of archives found.</summary>
        public int ArchiveCount { get; set; }
        /// <summary>Formatted total size.</summary>
        public string TotalSize { get; set; }
        /// <summary>Policy for existing output.</summary>
        public string ExistingOutputPolicy { get; set; }
        /// <summary>Whether diagnostics-only mode is selected.</summary>
        public bool DiagnosticsOnly { get; set; }
        /// <summary>Whether the portable runtime is needed.</summary>
        public bool UsesPortableRuntime { get; set; }
        /// <summary>Whether this is an RPG Maker game.</summary>
        public bool IsRpgMaker { get; set; }
        /// <summary>Whether a manual encryption key is provided.</summary>
        public bool HasManualKey { get; set; }
        /// <summary>Whether this is an Unreal game.</summary>
        public bool IsUnreal { get; set; }
        /// <summary>Whether this is a Unity game.</summary>
        public bool IsUnity { get; set; }
        /// <summary>Unity extraction mode.</summary>
        public string UnityMode { get; set; }
        /// <summary>Unknown file extensions found.</summary>
        public string UnknownExtensions { get; set; }
        /// <summary>Whether output folder already exists.</summary>
        public bool OutputExists { get; set; }
        /// <summary>Top file extensions found.</summary>
        public string TopExtensions { get; set; }
        /// <summary>Largest input files.</summary>
        public string LargestInputs { get; set; }
        /// <summary>Route hints for APK inner engines.</summary>
        public string RouteHints { get; set; }
        /// <summary>Unity dry-run prediction.</summary>
        public string UnityPrediction { get; set; }
        /// <summary>Unity archive preview summary.</summary>
        public string UnityArchivePreview { get; set; }
        /// <summary>Excluded folder names.</summary>
        public string ExcludedFolders { get; set; }
        /// <summary>Detection confidence level.</summary>
        public string DetectionConfidence { get; set; }
        /// <summary>Detection notes.</summary>
        public string DetectionNotes { get; set; }
        /// <summary>Collection-folder warning.</summary>
        public string CollectionWarning { get; set; }
    }

    internal static class PreflightBuilder
    {
        public static string Build(PreflightInfo info)
        {
            if (info == null) return "";
            List<string> lines = new List<string>();
            lines.Add("Preflight: " + (info.EngineName ?? "Unknown"));
            lines.Add("Profile: " + (info.ProfileName ?? "Auto: Images + Video"));
            if (!string.IsNullOrWhiteSpace(info.DetectionConfidence))
                lines.Add("Detection: " + info.DetectionConfidence + (string.IsNullOrWhiteSpace(info.DetectionNotes) ? "" : " | " + info.DetectionNotes));
            if (!string.IsNullOrWhiteSpace(info.CollectionWarning))
                lines.Add("Warning: " + info.CollectionWarning);
            lines.Add("Output: " + (info.OutputDir ?? ""));
            lines.Add("Input: " + info.FileCount + " candidate file(s), " + info.ArchiveCount + " archive(s), " + (info.TotalSize ?? "--"));
            lines.Add(info.OutputExists
                ? "Existing output: will ask, then clear this exact folder before extraction."
                : "Existing output: no matching output folder yet; extraction starts without cleanup prompt.");

            if (info.DiagnosticsOnly)
                lines.Add("Action: diagnostics only; extraction will not start.");
            else if (info.UsesPortableRuntime)
                lines.Add("Runtime: built-in portable Python will be prepared silently if needed.");

            if (info.IsRpgMaker)
                lines.Add(info.HasManualKey ? "Key: current HEX field will be used." : "Key: auto-detect/reconstruct will be attempted.");
            if (info.IsUnreal)
                lines.Add("Unreal: AES may be auto-discovered; Oodle uses built-in fallback or local official DLL when available.");
            if (info.IsUnity)
            {
                lines.Add("Unity: " + (info.UnityMode ?? "media") + " profile; skipped objects are usually filtered engine metadata, scripts, shaders or unsupported/protected entries.");
                if (!string.IsNullOrWhiteSpace(info.UnityPrediction))
                    lines.Add("Unity forecast: " + info.UnityPrediction);
            }
            if (!string.IsNullOrWhiteSpace(info.UnknownExtensions))
                lines.Add("Unknown extensions: " + info.UnknownExtensions);

            return string.Join(Environment.NewLine, lines.ToArray());
        }
    }
}
