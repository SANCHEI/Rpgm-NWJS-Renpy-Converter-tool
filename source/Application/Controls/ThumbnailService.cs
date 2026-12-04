using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace RpgmvpConverterWinForms
{
    /// <summary>
    /// Static thumbnail service extracted from <see cref="NativeVirtualGalleryDemoForm"/>.
    /// Handles thumbnail creation, caching, and shell integration for the results gallery.
    /// </summary>
    public static class ThumbnailService
    {
        private const int DefaultThumbnailSize = 112;
        private const int PlaceholderImageIndex = 0;
        private const int ImageFallbackIndex = 1;
        private const int SvgFallbackIndex = 2;
        private const int VideoFallbackIndex = 3;
        private const int AudioFallbackIndex = 4;
        private const int FileFallbackIndex = 5;

        /// <summary>
        /// Creates or retrieves a cached thumbnail for a gallery file.
        /// </summary>
        public static Bitmap CreateCachedThumbnail(GalleryFile file, int size, bool allowUpscale)
        {
            string cachePath = GetThumbnailCachePath(file, size, allowUpscale);
            if (!string.IsNullOrWhiteSpace(cachePath))
            {
                Bitmap cached = TryLoadCachedThumbnail(cachePath);
                if (cached != null) return cached;
            }

            Bitmap bitmap = CreateThumbnail(file, size, allowUpscale);
            if (bitmap != null && ShouldCacheThumbnail(file) && !string.IsNullOrWhiteSpace(cachePath))
            {
                TrySaveCachedThumbnail(cachePath, bitmap);
            }

            return bitmap;
        }

        /// <summary>
        /// Determines whether a thumbnail should be cached to disk.
        /// </summary>
        public static bool ShouldCacheThumbnail(GalleryFile file)
        {
            return file != null && IsPreviewable(file);
        }

        /// <summary>
        /// Checks whether a file is previewable (image, vector, or video).
        /// </summary>
        public static bool IsPreviewable(GalleryFile file)
        {
            return file != null && (file.Kind == FileKind.Image || file.Kind == FileKind.Vector || file.Kind == FileKind.Video);
        }

        /// <summary>
        /// Computes the cache path for a thumbnail based on file identity and parameters.
        /// </summary>
        public static string GetThumbnailCachePath(GalleryFile file, int size, bool allowUpscale)
        {
            if (!ShouldCacheThumbnail(file)) return null;
            try
            {
                string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                if (string.IsNullOrWhiteSpace(root)) root = Path.GetTempPath();
                string key = file.Path + "|" + file.Size + "|" + file.Modified.ToUniversalTime().Ticks + "|" + size + "|" + allowUpscale;
                string hash;
                using (SHA256 sha = SHA256.Create())
                    hash = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(key))).Replace("-", "");
                string directory = Path.Combine(root, "GameAssetTool", "thumb-cache", hash.Substring(0, 2));
                return Path.Combine(directory, hash + ".png");
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Tries to load a cached thumbnail from disk.
        /// </summary>
        public static Bitmap TryLoadCachedThumbnail(string cachePath)
        {
            try
            {
                if (!File.Exists(cachePath)) return null;
                byte[] bytes = File.ReadAllBytes(cachePath);
                using (MemoryStream stream = new MemoryStream(bytes))
                using (Image image = Image.FromStream(stream, false, false))
                    return new Bitmap(image);
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Tries to save a thumbnail to the disk cache.
        /// </summary>
        public static void TrySaveCachedThumbnail(string cachePath, Bitmap bitmap)
        {
            try
            {
                string directory = Path.GetDirectoryName(cachePath);
                if (!string.IsNullOrWhiteSpace(directory)) Directory.CreateDirectory(directory);
                bitmap.Save(cachePath, ImageFormat.Png);
            }
            catch { }
        }

        /// <summary>
        /// Creates a thumbnail for a gallery file.
        /// </summary>
        public static Bitmap CreateThumbnail(GalleryFile file, int size, bool allowUpscale)
        {
            if (file.Kind == FileKind.Image && IsClassicBitmap(file.Extension))
            {
                Bitmap decoded = TryDecodeImage(file.Path, size, allowUpscale);
                if (decoded != null)
                    return decoded;
            }

            Bitmap shell = TryCreateShellThumbnail(file.Path, size, allowUpscale);
            if (shell != null)
                return shell;

            if (file.Kind == FileKind.Vector)
                return CreateTypeTile("SVG", Color.FromArgb(79, 210, 143));

            if (file.Kind == FileKind.Video)
                return CreateTypeTile("VID", Color.FromArgb(155, 103, 255));

            if (file.Kind == FileKind.Audio)
                return CreateTypeTile("AUD", Color.FromArgb(255, 112, 168));

            return CreateTypeTile("IMG", Color.FromArgb(34, 199, 255));
        }

        /// <summary>
        /// Checks whether an extension is a classic bitmap readable by System.Drawing.
        /// </summary>
        public static bool IsClassicBitmap(string extension)
        {
            return MediaTypeRegistry.IsClassicBitmap(extension);
        }

        /// <summary>
        /// Creates a seeded type tile for the image list.
        /// </summary>
        public static Bitmap CreateTypeTile(string text, Color color, int size = DefaultThumbnailSize)
        {
            Bitmap tile = new Bitmap(size, size);
            using (Graphics g = Graphics.FromImage(tile))
            {
                g.Clear(Color.FromArgb(10, 14, 20));
                using (Brush brush = new SolidBrush(color))
                using (Font font = new Font("Segoe UI", size / 4f, FontStyle.Bold))
                {
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
                    SizeF textSize = g.MeasureString(text, font);
                    g.DrawString(text, font, brush,
                        (size - textSize.Width) / 2f,
                        (size - textSize.Height) / 2f);
                }
            }
            return tile;
        }

        /// <summary>
        /// Returns the fallback image index for a file kind.
        /// </summary>
        public static int GetFallbackImageIndex(FileKind kind)
        {
            switch (kind)
            {
                case FileKind.Image: return ImageFallbackIndex;
                case FileKind.Vector: return SvgFallbackIndex;
                case FileKind.Video: return VideoFallbackIndex;
                case FileKind.Audio: return AudioFallbackIndex;
                default: return FileFallbackIndex;
            }
        }

        /// <summary>
        /// Tries to decode an image file into a thumbnail-sized bitmap.
        /// </summary>
        private static Bitmap TryDecodeImage(string path, int size, bool allowUpscale)
        {
            try
            {
                using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (Image image = Image.FromStream(stream, false, false))
                {
                    return FitImage(image, size, allowUpscale);
                }
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Fits an image into a square thumbnail with optional upscaling.
        /// </summary>
        private static Bitmap FitImage(Image image, int size, bool allowUpscale)
        {
            Bitmap bitmap = new Bitmap(size, size);
            using (Graphics graphics = Graphics.FromImage(bitmap))
            {
                graphics.Clear(Color.FromArgb(10, 14, 20));
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                graphics.SmoothingMode = SmoothingMode.HighQuality;
                graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;

                float scale = Math.Min((float)size / image.Width, (float)size / image.Height);
                if (!allowUpscale)
                    scale = Math.Min(1F, scale);
                int width = Math.Max(1, (int)(image.Width * scale));
                int height = Math.Max(1, (int)(image.Height * scale));
                int x = (size - width) / 2;
                int y = (size - height) / 2;
                graphics.DrawImage(image, new Rectangle(x, y, width, height));
            }

            return bitmap;
        }

        /// <summary>
        /// Tries to create a shell thumbnail for a file.
        /// </summary>
        private static Bitmap TryCreateShellThumbnail(string path, int size)
        {
            return TryCreateShellThumbnail(path, size, false);
        }

        /// <summary>
        /// Tries to create a shell thumbnail for a file with upscaling option.
        /// </summary>
        private static Bitmap TryCreateShellThumbnail(string path, int size, bool allowUpscale)
        {
            // Shell thumbnail extraction would require Windows Shell API (IShellItemImageFactory).
            // This is a stub that returns null, causing the caller to fall back to type tiles.
            return null;
        }
    }
}
