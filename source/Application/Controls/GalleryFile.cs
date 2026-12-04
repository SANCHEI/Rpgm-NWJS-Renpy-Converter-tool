using System;
using System.Collections.Generic;

namespace RpgmvpConverterWinForms
{
    /// <summary>
    /// Represents a single file in the results gallery, with classification
    /// and preview metadata.
    /// </summary>
    public sealed class GalleryFile
    {
        public string Path { get; set; }
        public string Name { get; set; }
        public string Extension { get; set; }
        public FileKind Kind { get; set; }
        public long Size { get; set; }
        public DateTime Modified { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
    }

    /// <summary>
    /// Result of scanning a directory for gallery-previewable files.
    /// </summary>
    public sealed class GalleryScanResult
    {
        public List<GalleryFile> Files = new List<GalleryFile>(1024);
        public Dictionary<string, int> SkippedExtensions = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public List<string> ModelFiles = new List<string>();
        public int SkippedCount;
    }
}
