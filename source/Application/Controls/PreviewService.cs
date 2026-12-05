using System;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace RpgmvpConverterWinForms
{
    /// <summary>
    /// Large-preview loading and preview/tooltip text for the results gallery.
    /// </summary>
    internal static class PreviewService
    {
        internal static string BuildPreviewMeta(GalleryFile file, PreviewImage preview)
        {
            string resolution = "";
            if (GalleryIndexer.HasDimensions(file))
            {
                resolution = " | " + file.Width + " x " + file.Height;
            }
            else if (preview != null && preview.Width > 0 && preview.Height > 0)
            {
                resolution = " | " + preview.Width + " x " + preview.Height;
            }

            return FormatBytes(file.Size) +
                   resolution +
                   " | " +
                   file.Modified.ToString("yyyy-MM-dd HH:mm:ss") +
                   Environment.NewLine +
                   file.Path;
        }

        internal static string BuildDimensionText(GalleryFile file)
        {
            if (!GalleryIndexer.HasDimensions(file))
            {
                return "";
            }

            return file.Width + " x " + file.Height + " | ";
        }

        internal static PreviewImage CreateLargePreview(GalleryFile file, int size, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if (file.Kind == FileKind.Image && MediaTypeRegistry.IsClassicBitmap(file.Extension))
            {
                PreviewImage loaded = TryLoadImagePreview(file.Path, token);
                if (loaded != null)
                {
                    return loaded;
                }
            }

            token.ThrowIfCancellationRequested();
            Bitmap shell = ThumbnailService.TryCreateShellThumbnail(file.Path, size, false);
            if (shell != null)
            {
                return new PreviewImage(shell, null);
            }

            if (file.Kind == FileKind.Vector)
            {
                return new PreviewImage(ThumbnailService.CreateTypeTile("SVG", Color.FromArgb(79, 210, 143), size), null);
            }

            if (file.Kind == FileKind.Video)
            {
                return new PreviewImage(ThumbnailService.CreateTypeTile("VIDEO", Color.FromArgb(155, 103, 255), size), null);
            }

            if (file.Kind == FileKind.Audio)
            {
                return new PreviewImage(ThumbnailService.CreateTypeTile("AUDIO", Color.FromArgb(255, 112, 168), size), null);
            }

            return new PreviewImage(ThumbnailService.CreateTypeTile("FILE", Color.FromArgb(160, 170, 184), size), null);
        }

        private static PreviewImage TryLoadImagePreview(string path, CancellationToken token)
        {
            try
            {
                token.ThrowIfCancellationRequested();
                byte[] bytes = File.ReadAllBytes(path);
                token.ThrowIfCancellationRequested();
                MemoryStream stream = new MemoryStream(bytes);
                Image image = Image.FromStream(stream, false, false);
                return new PreviewImage(image, stream);
            }
            catch
            {
                return null;
            }
        }

        internal static void DisposePreviewResult(Task<PreviewImage> task)
        {
            if (task == null || task.Status != TaskStatus.RanToCompletion || task.Result == null)
            {
                return;
            }

            if (task.Result.Image != null)
            {
                task.Result.Image.Dispose();
            }

            if (task.Result.Stream != null)
            {
                task.Result.Stream.Dispose();
            }
        }

        internal static string FormatBytes(long bytes)
        {
            string[] units = { "B", "KB", "MB", "GB", "TB" };
            double value = bytes;
            int unit = 0;
            while (value >= 1024D && unit < units.Length - 1)
            {
                value /= 1024D;
                unit++;
            }

            return string.Format("{0:0.##} {1}", value, units[unit]);
        }
    }
}
