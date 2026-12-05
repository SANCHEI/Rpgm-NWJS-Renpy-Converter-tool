using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace RpgmvpConverterWinForms
{
    /// <summary>
    /// Decodes XOR protected image .dat files shipped by Pygame games.
    /// </summary>
    public static class PygameDatDecoder
    {
        public static string MakeRelativePathLocal(string rootPath, string filePath)
        {
            Uri root = new Uri(ExtractionPathUtils.AppendDirectorySeparator(Path.GetFullPath(rootPath)));
            Uri file = new Uri(Path.GetFullPath(filePath));
            return Uri.UnescapeDataString(root.MakeRelativeUri(file).ToString()).Replace('/', Path.DirectorySeparatorChar);
        }

        private static string UniqueOutputPathLocal(string path, ref int renamed)
        {
            if (!File.Exists(path)) return path;
            string dir = Path.GetDirectoryName(path);
            string stem = Path.GetFileNameWithoutExtension(path);
            string ext = Path.GetExtension(path);
            int suffix = 2;
            while (true)
            {
                string candidate = Path.Combine(dir, stem + " (" + suffix + ")" + ext);
                if (!File.Exists(candidate))
                {
                    renamed++;
                    return candidate;
                }
                suffix++;
            }
        }

        public static string DetectDecodedImageExtension(byte[] data)
        {
            if (data.Length >= 8 && data[0] == 0x89 && data[1] == 0x50 && data[2] == 0x4E && data[3] == 0x47) return ".png";
            if (data.Length >= 4 && data[0] == 0x52 && data[1] == 0x49 && data[2] == 0x46 && data[3] == 0x46) return ".webp";
            if (data.Length >= 3 && data[0] == 0xFF && data[1] == 0xD8 && data[2] == 0xFF) return ".jpg";
            if (data.Length >= 4 && data[0] == 0x47 && data[1] == 0x49 && data[2] == 0x46 && data[3] == 0x38) return ".gif";
            return null;
        }

        internal static CollectorResult DecodePygameDatImages(string rootPath, string outputDir)
        {
            int extracted = 0, renamed = 0, skipped = 0;
            long bytes = 0;
            foreach (string file in Directory.EnumerateFiles(rootPath, "*.dat", SearchOption.AllDirectories))
            {
                if (file.IndexOf(Path.DirectorySeparatorChar + "extracted" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) >= 0) continue;
                byte[] data;
                try { data = File.ReadAllBytes(file); } catch { skipped++; continue; }
                if (data.Length < 8) { skipped++; continue; }
                for (int i = 0; i < data.Length; i++) data[i] ^= 0x6A;
                string ext = DetectDecodedImageExtension(data);
                if (ext == null) { skipped++; continue; }
                string relative = MakeRelativePathLocal(rootPath, file);
                relative = Path.ChangeExtension(relative, ext);
                string destination = Path.Combine(outputDir, relative);
                destination = UniqueOutputPathLocal(destination, ref renamed);
                Directory.CreateDirectory(Path.GetDirectoryName(destination));
                File.WriteAllBytes(destination, data);
                extracted++;
                bytes += data.Length;
            }
            return new CollectorResult(extracted, bytes, renamed, skipped);
        }
    }
}
