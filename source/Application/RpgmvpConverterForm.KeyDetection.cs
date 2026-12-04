using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace RpgmvpConverterWinForms
{
    public sealed partial class RpgmvpConverterForm
    {
        /// <summary>
        /// Automatically detects the RPG Maker encryption key from the selected folder.
        /// </summary>
        private void TryAutoDetectKey(string path)
        {
            if (!string.IsNullOrWhiteSpace(keyBox.Text)) return;
            string detected = TryFindKeyFast(path);
            if (!string.IsNullOrWhiteSpace(detected)) keyBox.Text = detected;
        }

        private static string TryFindKey(string rootPath)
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

        private static string TryFindKeyFast(string rootPath)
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

        private static string ReadEncryptionKey(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return "";
            try
            {
                Match match = Regex.Match(File.ReadAllText(path), "\"encryptionKey\":\"([0-9a-fA-F]+)\"");
                return match.Success ? match.Groups[1].Value : "";
            }
            catch { return ""; }
        }

        private string TryReconstructKey(string rootPath)
        {
            try
            {
                List<string> candidates = new List<string>();
                foreach (string file in GetFilesToConvert(rootPath))
                {
                    if (candidates.Count >= 25) break;
                    if (SafeFileLength(file) <= 32) continue;
                    candidates.Add(file);
                }
                // PNG templates recover all 16 key bytes exactly: prefer them.
                foreach (string file in candidates)
                {
                    byte[] bytes;
                    try { bytes = File.ReadAllBytes(file); }
                    catch { continue; }
                    if (!CryptoService.HasEncryptedHeader(bytes)) continue;
                    byte[] key;
                    if (CryptoService.TryReconstructPngKey(bytes, out key))
                    {
                        string value = BitConverter.ToString(key).Replace("-", "").ToLowerInvariant();
                        WriteLog("RPGM key reconstructed: " + value);
                        return value;
                    }
                }
                // JPEG templates cover fewer certain bytes: accept such a key
                // only when it also decrypts other files (a wrong key corrupts
                // non-structural bytes while keeping segment layout intact).
                foreach (string file in candidates)
                {
                    byte[] bytes;
                    try { bytes = File.ReadAllBytes(file); }
                    catch { continue; }
                    if (!CryptoService.HasEncryptedHeader(bytes)) continue;
                    byte[] key;
                    if (!CryptoService.TryReconstructKey(bytes, out key)) continue;
                    if (CrossValidatesKey(candidates, file, key))
                    {
                        string value = BitConverter.ToString(key).Replace("-", "").ToLowerInvariant();
                        WriteLog("RPGM key reconstructed from JPEG headers (approximate, density bytes may differ): " + value);
                        return value;
                    }
                }
            }
            catch { }
            return "";
        }

        private static bool CrossValidatesKey(List<string> candidates, string self, byte[] key)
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

        private static byte[] ParseKey(string input)
        {
            return CryptoService.ParseKey(input);
        }
    }
}
