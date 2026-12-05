using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace RpgmvpConverterWinForms
{
    /// <summary>
    /// Per-session cache of folder scan results, stored as JSON files in a temporary directory.
    /// </summary>
    internal sealed class GalleryManifestStore
    {
        private readonly string directory;

        public GalleryManifestStore(string directory)
        {
            this.directory = directory;
        }

        public void Delete()
        {
            ExtractionPathUtils.TryDeleteDirectory(directory);
        }

        public bool TryLoad(string folder, out GalleryScanResult result)
        {
            result = null;
            try
            {
                string path = ManifestPath(folder);
                if (!File.Exists(path)) return false;
                GalleryManifest manifest = new JavaScriptSerializer().Deserialize<GalleryManifest>(File.ReadAllText(path, Encoding.UTF8));
                if (manifest == null || !string.Equals(manifest.Root, folder, StringComparison.OrdinalIgnoreCase) || manifest.Files == null)
                    return false;

                GalleryScanResult loaded = new GalleryScanResult();
                foreach (GalleryManifestFile item in manifest.Files)
                {
                    if (item == null || string.IsNullOrEmpty(item.Path) || !File.Exists(item.Path)) continue;
                    GalleryFile file = new GalleryFile();
                    file.Path = item.Path;
                    file.Name = item.Name;
                    file.Extension = item.Extension;
                    file.Kind = item.Kind;
                    file.Size = item.Size;
                    file.Modified = item.Modified;
                    file.Width = item.Width;
                    file.Height = item.Height;
                    loaded.Files.Add(file);
                }
                loaded.SkippedCount = manifest.SkippedCount;
                if (manifest.SkippedExtensions != null)
                    loaded.SkippedExtensions = new Dictionary<string, int>(manifest.SkippedExtensions, StringComparer.OrdinalIgnoreCase);
                if (manifest.ModelFiles != null)
                    loaded.ModelFiles = manifest.ModelFiles.Where(File.Exists).ToList();
                result = loaded;
                return true;
            }
            catch
            {
                result = null;
                return false;
            }
        }

        public void Save(string folder, GalleryScanResult result)
        {
            if (result == null) return;
            try
            {
                Directory.CreateDirectory(directory);
                GalleryManifest manifest = new GalleryManifest();
                manifest.Root = folder;
                manifest.SkippedCount = result.SkippedCount;
                manifest.SkippedExtensions = new Dictionary<string, int>(result.SkippedExtensions, StringComparer.OrdinalIgnoreCase);
                manifest.ModelFiles = new List<string>(result.ModelFiles);
                manifest.Files = result.Files.Select(delegate(GalleryFile file)
                {
                    return new GalleryManifestFile
                    {
                        Path = file.Path,
                        Name = file.Name,
                        Extension = file.Extension,
                        Kind = file.Kind,
                        Size = file.Size,
                        Modified = file.Modified,
                        Width = file.Width,
                        Height = file.Height
                    };
                }).ToList();
                File.WriteAllText(ManifestPath(folder), new JavaScriptSerializer().Serialize(manifest), Encoding.UTF8);
            }
            catch
            {
            }
        }

        private string ManifestPath(string folder)
        {
            string key = folder == null ? "root" : folder.ToLowerInvariant();
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(key));
                return Path.Combine(directory, BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant() + ".json");
            }
        }

        private sealed class GalleryManifest
        {
            public string Root { get; set; }
            public List<GalleryManifestFile> Files { get; set; }
            public Dictionary<string, int> SkippedExtensions { get; set; }
            public List<string> ModelFiles { get; set; }
            public int SkippedCount { get; set; }
        }

        private sealed class GalleryManifestFile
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
    }
}
