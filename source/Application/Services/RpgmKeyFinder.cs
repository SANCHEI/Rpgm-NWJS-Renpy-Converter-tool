using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace RpgmvpConverterWinForms
{
    /// <summary>
    /// Finds, parses and reconstructs RPG Maker MV/MZ encryption keys.
    /// </summary>
    internal static class RpgmKeyFinder
    {
        internal static string TryFindKey(string rootPath)
        {
            try
            {
                string detected = TryFindKeyFast(rootPath);
                if (!string.IsNullOrWhiteSpace(detected)) return detected;
                string systemJson = Directory.EnumerateFiles(rootPath, "System.json", SearchOption.AllDirectories).FirstOrDefault();
                return ReadEncryptionKey(systemJson);
            }
            catch { return ""; }
        }

        internal static string TryFindKeyFast(string rootPath)
        {
            if (!Directory.Exists(rootPath)) return "";
            string[] candidates =
            {
                Path.Combine(rootPath, "System.json"),
                Path.Combine(rootPath, "data", "System.json"),
                Path.Combine(rootPath, "www", "data", "System.json")
            };
            foreach (string candidate in candidates)
            {
                string key = ReadEncryptionKey(candidate);
                if (!string.IsNullOrWhiteSpace(key)) return key;
            }
            return "";
        }

        internal static string ReadEncryptionKey(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return "";
            try
            {
                Match match = Regex.Match(File.ReadAllText(path), "\"encryptionKey\":\"([0-9a-fA-F]+)\"");
                return match.Success ? match.Groups[1].Value : "";
            }
            catch { return ""; }
        }

        internal static bool CrossValidatesKey(List<string> candidates, string self, byte[] key)
        {
            int checkedFiles = 0;
            int validFiles = 0;
            foreach (string file in candidates)
            {
                if (string.Equals(file, self, StringComparison.OrdinalIgnoreCase)) continue;
                if (checkedFiles >= 3) break;
                byte[] bytes;
                try { bytes = File.ReadAllBytes(file); }
                catch { continue; }
                if (!CryptoService.HasEncryptedHeader(bytes)) continue;
                checkedFiles++;
                if (CryptoService.ValidateKey(bytes, key)) validFiles++;
                else return false;
            }
            return checkedFiles > 0 && validFiles == checkedFiles;
        }

        internal static byte[] ParseKey(string input)
        {
            return CryptoService.ParseKey(input);
        }
    }
}
