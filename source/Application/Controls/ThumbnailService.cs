using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;

namespace RpgmvpConverterWinForms
{
    /// <summary>
    /// Thumbnail creation, disk caching, Windows Shell thumbnails and placeholder tiles for the results gallery.
    /// </summary>
    internal static class ThumbnailService
    {
        internal const int DefaultThumbnailSize = 112;
        internal const int PlaceholderImageIndex = 0;
        internal const int ImageFallbackIndex = 1;
        internal const int SvgFallbackIndex = 2;
        internal const int VideoFallbackIndex = 3;
        internal const int AudioFallbackIndex = 4;
        internal const int FileFallbackIndex = 5;

        internal static void SeedImageList(ImageList thumbnails, int thumbnailSize)
        {
            thumbnails.Images.Add(CreateTypeTile("...", Color.FromArgb(80, 90, 104), thumbnailSize));
            thumbnails.Images.Add(CreateTypeTile("IMG", Color.FromArgb(34, 199, 255), thumbnailSize));
            thumbnails.Images.Add(CreateTypeTile("SVG", Color.FromArgb(79, 210, 143), thumbnailSize));
            thumbnails.Images.Add(CreateTypeTile("VID", Color.FromArgb(155, 103, 255), thumbnailSize));
            thumbnails.Images.Add(CreateTypeTile("AUD", Color.FromArgb(255, 112, 168), thumbnailSize));
            thumbnails.Images.Add(CreateTypeTile("FILE", Color.FromArgb(160, 170, 184), thumbnailSize));
        }

        internal static Bitmap CreateCachedThumbnail(GalleryFile file, int size, bool allowUpscale)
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

        private static bool ShouldCacheThumbnail(GalleryFile file)
        {
            return GalleryIndexer.IsPreviewable(file);
        }

        internal static string GetThumbnailCachePath(GalleryFile file, int size, bool allowUpscale)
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

        private static Bitmap TryLoadCachedThumbnail(string cachePath)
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

        private static void TrySaveCachedThumbnail(string cachePath, Bitmap bitmap)
        {
            try
            {
                string directory = Path.GetDirectoryName(cachePath);
                if (!string.IsNullOrWhiteSpace(directory)) Directory.CreateDirectory(directory);
                bitmap.Save(cachePath, ImageFormat.Png);
            }
            catch
            {
            }
        }

        private static Bitmap CreateThumbnail(GalleryFile file, int size, bool allowUpscale)
        {
            if (file.Kind == FileKind.Image && MediaTypeRegistry.IsClassicBitmap(file.Extension))
            {
                Bitmap decoded = TryDecodeImage(file.Path, size, allowUpscale);
                if (decoded != null)
                {
                    return decoded;
                }
            }

            Bitmap shell = TryCreateShellThumbnail(file.Path, size, allowUpscale);
            if (shell != null)
            {
                return shell;
            }

            if (file.Kind == FileKind.Vector)
            {
                return CreateTypeTile("SVG", Color.FromArgb(79, 210, 143));
            }

            if (file.Kind == FileKind.Video)
            {
                return CreateTypeTile("VID", Color.FromArgb(155, 103, 255));
            }

            if (file.Kind == FileKind.Audio)
            {
                return CreateTypeTile("AUD", Color.FromArgb(255, 112, 168));
            }

            return CreateTypeTile("IMG", Color.FromArgb(34, 199, 255));
        }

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
                {
                    scale = Math.Min(1F, scale);
                }
                int width = Math.Max(1, (int)(image.Width * scale));
                int height = Math.Max(1, (int)(image.Height * scale));
                int x = (size - width) / 2;
                int y = (size - height) / 2;
                graphics.DrawImage(image, new Rectangle(x, y, width, height));
            }

            return bitmap;
        }

        internal static Bitmap CreateTypeTile(string label, Color accent, int tileSize = DefaultThumbnailSize)
        {
            Bitmap bitmap = new Bitmap(tileSize, tileSize);
            using (Graphics graphics = Graphics.FromImage(bitmap))
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.Clear(Color.FromArgb(10, 14, 20));

                using (SolidBrush cardBrush = new SolidBrush(Color.FromArgb(22, 28, 38)))
                using (Pen borderPen = new Pen(Color.FromArgb(70, accent), 2F))
                {
                    int padding = Math.Max(6, tileSize / 18);
                    Rectangle rect = new Rectangle(padding, padding, tileSize - padding * 2, tileSize - padding * 2);
                    graphics.FillRectangle(cardBrush, rect);
                    graphics.DrawRectangle(borderPen, rect);
                }

                using (SolidBrush accentBrush = new SolidBrush(accent))
                using (Font font = new Font("Segoe UI", GetTileFontSize(label, tileSize), FontStyle.Bold, GraphicsUnit.Point))
                {
                    SizeF size = graphics.MeasureString(label, font);
                    float x = (tileSize - size.Width) / 2F;
                    float y = (tileSize - size.Height) / 2F;
                    graphics.DrawString(label, font, accentBrush, x, y);
                }
            }

            return bitmap;
        }

        private static float GetTileFontSize(string label, int tileSize)
        {
            float baseSize = tileSize / 6F;
            if (label.Length > 4)
            {
                baseSize = tileSize / 8F;
            }

            return Math.Max(12F, Math.Min(42F, baseSize));
        }

        internal static int GetFallbackImageIndex(FileKind kind)
        {
            if (kind == FileKind.Image)
            {
                return ImageFallbackIndex;
            }

            if (kind == FileKind.Vector)
            {
                return SvgFallbackIndex;
            }

            if (kind == FileKind.Video)
            {
                return VideoFallbackIndex;
            }

            if (kind == FileKind.Audio)
            {
                return AudioFallbackIndex;
            }

            return FileFallbackIndex;
        }

        internal static Bitmap TryCreateShellThumbnail(string path, int size, bool allowUpscale)
        {
            WindowsShellInterop.IShellItemImageFactory factory = null;
            IntPtr hBitmap = IntPtr.Zero;
            try
            {
                Guid iid = typeof(WindowsShellInterop.IShellItemImageFactory).GUID;
                WindowsShellInterop.SHCreateItemFromParsingName(path, IntPtr.Zero, ref iid, out factory);
                int hr = factory.GetImage(new WindowsShellInterop.SIZE(size, size), WindowsShellInterop.SIIGBF.SIIGBF_BIGGERSIZEOK, out hBitmap);
                if (hr != 0 || hBitmap == IntPtr.Zero)
                {
                    return null;
                }

                using (Bitmap shellBitmap = Image.FromHbitmap(hBitmap))
                {
                    return FitImage(shellBitmap, size, allowUpscale);
                }
            }
            catch
            {
                return null;
            }
            finally
            {
                if (hBitmap != IntPtr.Zero)
                {
                    WindowsShellInterop.DeleteObject(hBitmap);
                }

                if (factory != null)
                {
                    Marshal.ReleaseComObject(factory);
                }
            }
        }
    }
}
