using System;
using System.IO;

namespace RpgmvpConverterWinForms
{
    /// <summary>
    /// Centralized cryptographic service for RPG Maker MV/MZ encrypted assets.
    ///
    /// Wraps <see cref="RpgmCrypt"/> so all decryption, key reconstruction and validation
    /// flows through a single entry point. This makes it easier to audit, test and
    /// eventually replace the implementation without touching call sites in
    /// <see cref="RpgmvpConverterForm"/>, <see cref="ConversionRun"/> or Python extractor scripts.
    /// </summary>
    internal static class CryptoService
    {
        /// <summary>
        /// Checks whether a file starts with the RPG Maker MV/MZ encrypted header magic ("RPGMV").
        /// </summary>
        public static bool HasEncryptedHeader(byte[] fileBytes)
        {
            return RpgmCrypt.HasEncryptedHeader(fileBytes);
        }

        /// <summary>
        /// Detects the image extension of decrypted data (.png or .jpg), or null if unknown.
        /// </summary>
        public static string DetectImageExtension(byte[] data)
        {
            return RpgmCrypt.DetectImageExtension(data);
        }

        /// <summary>
        /// Decrypts an RPGMV-encrypted file using the supplied 16-byte key.
        /// </summary>
        public static byte[] Decrypt(byte[] fileBytes, byte[] keyBytes)
        {
            return RpgmCrypt.Decrypt(fileBytes, keyBytes);
        }

        /// <summary>
        /// Attempts to reconstruct the encryption key from known plaintext templates
        /// (PNG IHDR, JPEG JFIF, JPEG Exif).
        /// </summary>
        public static bool TryReconstructKey(byte[] fileBytes, out byte[] keyBytes)
        {
            return RpgmCrypt.TryReconstructKey(fileBytes, out keyBytes);
        }

        /// <summary>
        /// Attempts to reconstruct the key specifically from the PNG IHDR template.
        /// </summary>
        public static bool TryReconstructPngKey(byte[] fileBytes, out byte[] keyBytes)
        {
            return RpgmCrypt.TryReconstructPngKey(fileBytes, out keyBytes);
        }

        /// <summary>
        /// Validates that a key correctly decrypts a file to a recognizable image.
        /// </summary>
        public static bool ValidateKey(byte[] fileBytes, byte[] keyBytes)
        {
            return RpgmCrypt.ValidateKey(fileBytes, keyBytes);
        }

        /// <summary>
        /// Parses a hexadecimal key string into a byte array.
        /// </summary>
        public static byte[] ParseKey(string input)
        {
            string key = input.Trim();
            if (key.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                key = key.Substring(2);
            if (key.Length < 32 || key.Length % 2 != 0)
                throw new InvalidOperationException("Invalid HEX key.");
            byte[] bytes = new byte[key.Length / 2];
            for (int i = 0; i < key.Length; i += 2)
                bytes[i / 2] = Convert.ToByte(key.Substring(i, 2), 16);
            return bytes;
        }
    }
}
