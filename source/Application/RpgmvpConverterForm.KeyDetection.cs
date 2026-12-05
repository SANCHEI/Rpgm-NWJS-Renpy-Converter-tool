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
            string detected = RpgmKeyFinder.TryFindKeyFast(path);
            if (!string.IsNullOrWhiteSpace(detected)) keyBox.Text = detected;
        }

        private string TryReconstructKey(string rootPath)
        {
            try
            {
                List<string> candidates = new List<string>();
                foreach (string file in GameFileLocator.GetFilesToConvert(rootPath))
                {
                    if (candidates.Count >= 25) break;
                    if (ExtractionPathUtils.SafeFileLength(file) <= 32) continue;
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
                    if (RpgmKeyFinder.CrossValidatesKey(candidates, file, key))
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
    }
}
