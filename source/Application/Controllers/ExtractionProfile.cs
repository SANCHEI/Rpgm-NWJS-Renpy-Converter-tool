using System;

namespace RpgmvpConverterWinForms
{
    internal enum ExtractionProfileKind
    {
        AutoImagesVideo,
        ImagesOnly,
        ImagesVideo,
        ImagesVideoAudio,
        TextOnly,
        ImagesText,
        Everything,
        DiagnosticsOnly,
        Recovery
    }

    /// <summary>
    /// Extraction profile definition. Maps a profile kind to display names and
    /// mode strings for Unity, Java, and loose-resource extraction.
    /// </summary>
    internal sealed class ExtractionProfile
    {
        /// <summary>
        /// Creates a new extraction profile.
        /// </summary>
        /// <param name="kind">Profile kind.</param>
        /// <param name="displayName">Human-readable display name.</param>
        private ExtractionProfile(ExtractionProfileKind kind, string displayName)
        {
            Kind = kind;
            DisplayName = displayName;
        }

        /// <summary>Profile kind.</summary>
        public ExtractionProfileKind Kind { get; private set; }
        /// <summary>Human-readable display name.</summary>
        public string DisplayName { get; private set; }

        /// <summary>Whether this is the Images-only profile.</summary>
        public bool IsImagesOnly { get { return Kind == ExtractionProfileKind.ImagesOnly; } }
        /// <summary>Whether this is an Images+Video profile.</summary>
        public bool IsImagesVideo { get { return Kind == ExtractionProfileKind.AutoImagesVideo || Kind == ExtractionProfileKind.ImagesVideo; } }
        /// <summary>Whether this is Images+Video+Audio profile.</summary>
        public bool IsImagesVideoAudio { get { return Kind == ExtractionProfileKind.ImagesVideoAudio; } }
        /// <summary>Whether this is Text-only profile.</summary>
        public bool IsTextOnly { get { return Kind == ExtractionProfileKind.TextOnly; } }
        /// <summary>Whether this is Images+Text profile.</summary>
        public bool IsImagesText { get { return Kind == ExtractionProfileKind.ImagesText; } }
        /// <summary>Whether this is Everything profile.</summary>
        public bool IsEverything { get { return Kind == ExtractionProfileKind.Everything; } }
        /// <summary>Whether this is Diagnostics-only profile.</summary>
        public bool IsDiagnosticsOnly { get { return Kind == ExtractionProfileKind.DiagnosticsOnly; } }
        /// <summary>Whether this is Recovery profile.</summary>
        public bool IsRecovery { get { return Kind == ExtractionProfileKind.Recovery; } }

        /// <summary>
        /// Resolves the Unity extraction mode string for this profile.
        /// </summary>
        /// <param name="unityComboIndex">Selected Unity combo index.</param>
        public string UnityMode(int unityComboIndex)
        {
            if (IsEverything) return "all";
            if (IsImagesOnly) return "textures";
            if (IsImagesVideo) return "media";
            if (IsImagesVideoAudio) return "media-audio";
            if (IsTextOnly) return "text";
            if (IsImagesText) return "textures-text";
            switch (unityComboIndex)
            {
                case 0: return "media";
                case 1: return "textures";
                case 2: return "videos";
                case 3: return "audios";
                case 4: return "meshes";
                default: return "all";
            }
        }

        /// <summary>
        /// Resolves the Java extraction mode string for this profile.
        /// </summary>
        /// <param name="javaComboIndex">Selected Java combo index.</param>
        public string JavaMode(int javaComboIndex)
        {
            if (IsEverything) return "all";
            if (IsImagesOnly) return "images";
            if (IsImagesVideo) return "images-svg";
            if (IsImagesVideoAudio) return "media";
            if (IsTextOnly) return "text";
            if (IsImagesText) return "images-text";
            switch (javaComboIndex)
            {
                case 0: return "images";
                case 2: return "all";
                default: return "images-svg";
            }
        }

        /// <summary>
        /// Resolves the loose-resource collection mode string for this profile.
        /// </summary>
        /// <param name="looseComboIndex">Selected loose-mode combo index.</param>
        public string LooseMode(int looseComboIndex)
        {
            if (IsEverything) return "all";
            if (IsImagesOnly) return "images";
            if (IsImagesVideo) return "media";
            if (IsImagesVideoAudio) return "media-audio";
            if (IsTextOnly) return "text";
            if (IsImagesText) return "images-text";
            switch (looseComboIndex)
            {
                case 1: return "images";
                case 2: return "all";
                default: return "media";
            }
        }

        /// <summary>
        /// Creates an <see cref="ExtractionProfile"/> from a UI combo index.
        /// </summary>
        /// <param name="selectedIndex">Selected profile index.</param>
        /// <param name="displayName">Display name (auto-generated if null/empty).</param>
        public static ExtractionProfile FromIndex(int selectedIndex, string displayName)
        {
            ExtractionProfileKind kind;
            switch (selectedIndex)
            {
                case 1: kind = ExtractionProfileKind.ImagesOnly; break;
                case 2: kind = ExtractionProfileKind.ImagesVideo; break;
                case 3: kind = ExtractionProfileKind.ImagesVideoAudio; break;
                case 4: kind = ExtractionProfileKind.TextOnly; break;
                case 5: kind = ExtractionProfileKind.ImagesText; break;
                case 6: kind = ExtractionProfileKind.Everything; break;
                case 7: kind = ExtractionProfileKind.DiagnosticsOnly; break;
                case 8: kind = ExtractionProfileKind.Recovery; break;
                default: kind = ExtractionProfileKind.AutoImagesVideo; break;
            }

            if (string.IsNullOrWhiteSpace(displayName))
                displayName = DefaultDisplayName(kind);
            return new ExtractionProfile(kind, displayName);
        }

        private static string DefaultDisplayName(ExtractionProfileKind kind)
        {
            switch (kind)
            {
                case ExtractionProfileKind.ImagesOnly: return "Images only";
                case ExtractionProfileKind.ImagesVideo: return "Images + Video";
                case ExtractionProfileKind.ImagesVideoAudio: return "Images + Video + Audio";
                case ExtractionProfileKind.TextOnly: return "Text only";
                case ExtractionProfileKind.ImagesText: return "Images + Text";
                case ExtractionProfileKind.Everything: return "Everything";
                case ExtractionProfileKind.DiagnosticsOnly: return "Diagnostics only";
                case ExtractionProfileKind.Recovery: return "Recovery mode";
                default: return "Auto: Images + Video";
            }
        }
    }
}
