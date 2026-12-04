using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;

namespace RpgmvpConverterWinForms
{
    /// <summary>
    /// Static gallery indexing, filtering and classification logic extracted from
    /// <see cref="NativeVirtualGalleryDemoForm"/>. These methods are UI-independent
    /// and can be tested separately from the gallery form.
    /// </summary>
    internal static class GalleryIndexer
    {
        /// <summary>
        /// Scans a directory tree and returns previewable files plus skip statistics.
        /// </summary>
        public static GalleryScanResult ScanFiles(string root, CancellationToken token)
        {
            GalleryScanResult result = new GalleryScanResult();
            Stack<string> pending = new Stack<string>();
            pending.Push(root);

            while (pending.Count > 0)
            {
                token.ThrowIfCancellationRequested();
                string directory = pending.Pop();

                string[] files;
                try
                {
                    files = Directory.GetFiles(directory);
                }
                catch
                {
                    files = new string[0];
                }

                for (int i = 0; i < files.Length; i++)
                {
                    token.ThrowIfCancellationRequested();
                    GalleryFile file = CreateGalleryFile(files[i]);
                    if (file != null && IsPreviewable(file))
                    {
                        result.Files.Add(file);
                    }
                    else
                    {
                        result.SkippedCount++;
                        string extension = Path.GetExtension(files[i]);
                        string key = string.IsNullOrWhiteSpace(extension) ? "<no extension>" : extension.ToLowerInvariant();
                        if (!result.SkippedExtensions.ContainsKey(key)) result.SkippedExtensions[key] = 0;
                        result.SkippedExtensions[key]++;
                        if (key.Equals(".obj", StringComparison.OrdinalIgnoreCase))
                            result.ModelFiles.Add(files[i]);
                    }
                }

                string[] directories;
                try
                {
                    directories = Directory.GetDirectories(directory);
                }
                catch
                {
                    directories = new string[0];
                }

                for (int i = 0; i < directories.Length; i++)
                {
                    pending.Push(directories[i]);
                }
            }

            return result;
        }

        /// <summary>
        /// Creates a <see cref="GalleryFile"/> from a file path, or null if the file
        /// is not previewable.
        /// </summary>
        public static GalleryFile CreateGalleryFile(string path)
        {
            string extension = Path.GetExtension(path);
            FileKind kind = GetKind(extension);
            if (kind == FileKind.Other)
            {
                return null;
            }

            FileInfo info;
            try
            {
                info = new FileInfo(path);
            }
            catch
            {
                return null;
            }

            GalleryFile item = new GalleryFile();
            item.Path = path;
            item.Name = Path.GetFileName(path);
            item.Extension = string.IsNullOrEmpty(extension) ? "" : extension.ToLowerInvariant();
            item.Kind = kind;
            item.Size = info.Exists ? info.Length : 0L;
            item.Modified = info.Exists ? info.LastWriteTime : DateTime.MinValue;
            if (kind == FileKind.Image && IsClassicBitmap(item.Extension))
            {
                Size dimensions = TryReadImageDimensions(path);
                item.Width = dimensions.Width;
                item.Height = dimensions.Height;
            }
            return item;
        }

        /// <summary>
        /// Checks whether a file is sprite-like based on name and dimensions.
        /// </summary>
        public static bool IsSpriteLike(GalleryFile file)
        {
            if (file == null || file.Kind != FileKind.Image) return false;
            if (IsBackgroundLike(file)) return false;
            string name = (file.Name ?? "").ToLowerInvariant();
            if (ContainsAny(name, "sprite", "spr_", "chara", "character", "actor", "body", "face", "stand", "pose", "walk", "idle", "attack", "motion")) return true;
            if (HasDimensions(file) && file.Width <= 1024 && file.Height <= 1024 && !IsUiLike(file)) return true;
            return IsAnimationFrameLike(file);
        }

        /// <summary>
        /// Checks whether a file is UI-like based on name and dimensions.
        /// </summary>
        public static bool IsUiLike(GalleryFile file)
        {
            if (file == null || file.Kind != FileKind.Image) return false;
            string name = (file.Name ?? "").ToLowerInvariant();
            if (ContainsAny(name, "ui", "button", "btn", "icon", "cursor", "window", "frame", "panel", "menu", "arrow", "check", "slider", "gauge")) return true;
            return HasDimensions(file) && Math.Max(file.Width, file.Height) <= 512;
        }

        /// <summary>
        /// Checks whether a file is background/CG-like based on name and dimensions.
        /// </summary>
        public static bool IsBackgroundLike(GalleryFile file)
        {
            if (file == null || file.Kind != FileKind.Image) return false;
            string name = (file.Name ?? "").ToLowerInvariant();
            if (ContainsAny(name, "background", "backdrop", "bg_", "_bg", "cg", "scene", "room", "map", "location", "stage")) return true;
            return HasDimensions(file) && file.Width >= 900 && file.Height >= 500 && file.Width >= file.Height;
        }

        /// <summary>
        /// Checks whether a file is animation-frame-like based on name and dimensions.
        /// </summary>
        public static bool IsAnimationFrameLike(GalleryFile file)
        {
            if (file == null || file.Kind != FileKind.Image) return false;
            string name = Path.GetFileNameWithoutExtension(file.Name ?? "").ToLowerInvariant();
            if (ContainsAny(name, "anim", "animation", "frame", "sequence", "seq", "walk", "idle", "run", "attack", "motion")) return true;
            int trailingDigits = CountTrailingDigits(name);
            return trailingDigits >= 2 && HasDimensions(file) && Math.Max(file.Width, file.Height) <= 2048;
        }

        /// <summary>
        /// Guesses the asset class of a file.
        /// </summary>
        public static string GuessAssetClass(GalleryFile file)
        {
            if (file == null) return "";
            if (file.Kind == FileKind.Video) return "Video";
            if (file.Kind == FileKind.Audio) return "Audio";
            if (file.Kind == FileKind.Vector) return "Vector";
            if (IsBackgroundLike(file)) return "Background/CG";
            if (IsUiLike(file)) return "UI";
            if (IsAnimationFrameLike(file)) return "Animation frame";
            if (IsSpriteLike(file)) return "Sprite";
            if (file.Kind == FileKind.Image) return "Image";
            return "";
        }

        /// <summary>
        /// Checks whether a file has dimension data.
        /// </summary>
        public static bool HasDimensions(GalleryFile file)
        {
            return file != null && file.Width > 0 && file.Height > 0;
        }

        /// <summary>
        /// Checks whether a file is previewable (image, vector, or video).
        /// </summary>
        public static bool IsPreviewable(GalleryFile file)
        {
            return file != null && (file.Kind == FileKind.Image || file.Kind == FileKind.Vector || file.Kind == FileKind.Video);
        }

        /// <summary>
        /// Checks whether an extension is a classic bitmap readable by System.Drawing.
        /// </summary>
        public static bool IsClassicBitmap(string extension)
        {
            return MediaTypeRegistry.IsClassicBitmap(extension);
        }

        /// <summary>
        /// Reads image dimensions from a file, or returns Size.Empty on failure.
        /// </summary>
        public static Size TryReadImageDimensions(string path)
        {
            try
            {
                using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (Image image = Image.FromStream(stream, false, false))
                {
                    return new Size(image.Width, image.Height);
                }
            }
            catch
            {
                return Size.Empty;
            }
        }

        /// <summary>
        /// Builds filtered and sorted file list from source files.
        /// </summary>
        public static List<GalleryFile> BuildFilteredFiles(
            List<GalleryFile> source, string query, int filter, int sort, int group, string root, CancellationToken token)
        {
            IEnumerable<GalleryFile> files = source ?? new List<GalleryFile>();
            token.ThrowIfCancellationRequested();

            if (filter == 1) files = files.Where(f => f.Kind == FileKind.Image);
            else if (filter == 2) files = files.Where(f => IsSpriteLike(f));
            else if (filter == 3) files = files.Where(f => IsUiLike(f));
            else if (filter == 4) files = files.Where(f => IsBackgroundLike(f));
            else if (filter == 5) files = files.Where(f => f.Kind == FileKind.Image && HasDimensions(f) && Math.Max(f.Width, f.Height) >= 720);
            else if (filter == 6) files = files.Where(f => f.Kind == FileKind.Image && HasDimensions(f) && Math.Max(f.Width, f.Height) >= 1920);
            else if (filter == 7) files = files.Where(f => f.Kind == FileKind.Image && HasDimensions(f) && f.Width >= f.Height * 2);
            else if (filter == 8) files = files.Where(f => f.Kind == FileKind.Image && HasDimensions(f) && f.Height > f.Width);
            else if (filter == 9) files = files.Where(f => f.Kind == FileKind.Image && HasDimensions(f) && f.Width > f.Height);
            else if (filter == 10) files = files.Where(f => IsAnimationFrameLike(f));
            else if (filter == 11) files = files.Where(f => f.Kind == FileKind.Vector);
            else if (filter == 12) files = files.Where(f => f.Kind == FileKind.Video);

            if (!string.IsNullOrEmpty(query))
            {
                files = files.Where(f => f.Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                                         f.Path.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0);
            }

            token.ThrowIfCancellationRequested();

            if (group != 0)
                files = files.OrderBy(f => GetGroupKey(f, group, root), StringComparer.OrdinalIgnoreCase);

            if (sort == 1)
                files = ThenByGroupAware(files, group, f => f.Extension).ThenBy(f => f.Name, StringComparer.OrdinalIgnoreCase);
            else if (sort == 2)
                files = ThenByGroupAwareDescending(files, group, f => f.Size).ThenBy(f => f.Name, StringComparer.OrdinalIgnoreCase);
            else if (sort == 3)
                files = ThenByGroupAwareDescending(files, group, f => f.Modified).ThenBy(f => f.Name, StringComparer.OrdinalIgnoreCase);
            else
                files = ThenByGroupAware(files, group, f => f.Name);

            token.ThrowIfCancellationRequested();
            return files.ToList();
        }

        /// <summary>
        /// Computes a grouping key for a file.
        /// </summary>
        public static string GetGroupKey(GalleryFile file, int group, string root)
        {
            if (group == 1)
            {
                string directory = Path.GetDirectoryName(file.Path) ?? "";
                if (!string.IsNullOrEmpty(root) && directory.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                    directory = directory.Substring(root.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                return string.IsNullOrEmpty(directory) ? "(root)" : directory;
            }

            if (group == 2)
                return string.IsNullOrEmpty(file.Extension) ? "(no extension)" : file.Extension;

            if (group == 3)
                return file.Kind.ToString();

            if (group == 4)
            {
                if (file.Size >= 100L * 1024L * 1024L) return "100 MB+";
                if (file.Size >= 10L * 1024L * 1024L) return "10-100 MB";
                if (file.Size >= 1024L * 1024L) return "1-10 MB";
                if (file.Size >= 100L * 1024L) return "100 KB-1 MB";
                return "0-100 KB";
            }

            if (group == 5)
            {
                string directory = Path.GetDirectoryName(file.Path) ?? "";
                if (!string.IsNullOrEmpty(root) && directory.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                    directory = directory.Substring(root.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                if (string.IsNullOrEmpty(directory)) return "(root)";
                char[] separators = { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar };
                string[] parts = directory.Split(separators, StringSplitOptions.RemoveEmptyEntries);
                return parts.Length == 0 ? "(root)" : parts[0];
            }

            return "";
        }

        /// <summary>
        /// Checks whether a string contains any of the given substrings (case-insensitive).
        /// </summary>
        public static bool ContainsAny(string value, params string[] needles)
        {
            if (string.IsNullOrEmpty(value)) return false;
            for (int i = 0; i < needles.Length; i++)
                if (value.IndexOf(needles[i], StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        /// <summary>
        /// Counts trailing digits in a string.
        /// </summary>
        public static int CountTrailingDigits(string value)
        {
            if (string.IsNullOrEmpty(value)) return 0;
            int count = 0;
            for (int i = value.Length - 1; i >= 0; i--)
            {
                if (!char.IsDigit(value[i])) break;
                count++;
            }
            return count;
        }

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

        private static IOrderedEnumerable<GalleryFile> ThenByGroupAware(
            IEnumerable<GalleryFile> files,
            int group,
            Func<GalleryFile, string> selector)
        {
            IOrderedEnumerable<GalleryFile> ordered = files as IOrderedEnumerable<GalleryFile>;
            if (group != 0 && ordered != null)
            {
                return ordered.ThenBy(selector, StringComparer.OrdinalIgnoreCase);
            }
            return files.OrderBy(selector, StringComparer.OrdinalIgnoreCase);
        }

        private static IOrderedEnumerable<GalleryFile> ThenByGroupAwareDescending<TKey>(
            IEnumerable<GalleryFile> files,
            int group,
            Func<GalleryFile, TKey> selector)
        {
            IOrderedEnumerable<GalleryFile> ordered = files as IOrderedEnumerable<GalleryFile>;
            if (group != 0 && ordered != null)
            {
                return ordered.ThenByDescending(selector);
            }
            return files.OrderByDescending(selector);
        }

        private static FileKind GetKind(string extension)
        {
            if (MediaTypeRegistry.IsImage(extension)) return FileKind.Image;
            if (MediaTypeRegistry.IsVector(extension)) return FileKind.Vector;
            if (MediaTypeRegistry.IsAudio(extension)) return FileKind.Audio;
            if (MediaTypeRegistry.IsVideo(extension)) return FileKind.Video;
            return FileKind.Other;
        }
    }
}
