using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace RpgmvpConverterWinForms
{
    /// <summary>
    /// Static preview service extracted from <see cref="NativeVirtualGalleryDemoForm"/>.
    /// Handles preview metadata and dimension text for gallery file previews.
    /// </summary>
    public static class PreviewService
    {
        /// <summary>
        /// Builds dimension text for a gallery file tooltip.
        /// </summary>
        public static string BuildDimensionText(GalleryFile file)
        {
            if (file == null) return "";
            if (file.Width > 0 && file.Height > 0)
                return file.Width + "x" + file.Height + " | ";
            return "";
        }

        /// <summary>
        /// Builds preview metadata text for a file and its preview image.
        /// </summary>
        public static string BuildPreviewMeta(GalleryFile file, object preview)
        {
            if (file == null) return "";
            string meta = BuildDimensionText(file);
            meta += file.Size.ToString("N0") + " bytes | ";
            meta += file.Modified.ToString("yyyy-MM-dd HH:mm:ss");
            return meta;
        }
    }
}
