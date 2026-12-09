using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;

namespace RpgmvpConverterWinForms
{
    /// <summary>
    /// WinZip AES (AE-1 / AE-2) decryption for ZIP entries stored with compression method 99.
    /// Layout of the entry data: salt (8/12/16 bytes for AES-128/192/256), 2-byte password verifier,
    /// AES-CTR encrypted payload (little-endian counter starting at 1), 10-byte HMAC-SHA1 authentication code.
    /// Keys come from PBKDF2-HMAC-SHA1 (1000 iterations): encryption key, authentication key, verifier.
    /// </summary>
    internal static class ZipAesDecryptor
    {
        public const ushort AesMethod = 99;
        private const ushort AesExtraId = 0x9901;

        /// <summary>Reads the 0x9901 extra field: strength (1..3) and the real compression method.</summary>
        public static bool TryParseExtra(byte[] extra, out int strength, out ushort actualMethod)
        {
            strength = 0;
            actualMethod = 0;
            if (extra == null) return false;
            int offset = 0;
            while (offset + 4 <= extra.Length)
            {
                ushort id = (ushort)(extra[offset] | (extra[offset + 1] << 8));
                int size = extra[offset + 2] | (extra[offset + 3] << 8);
                int data = offset + 4;
                if (data + size > extra.Length) return false;
                if (id == AesExtraId && size >= 7)
                {
                    strength = extra[data + 4];
                    actualMethod = (ushort)(extra[data + 5] | (extra[data + 6] << 8));
                    return strength >= 1 && strength <= 3;
                }
                offset = data + size;
            }
            return false;
        }

        public static bool TryDecrypt(byte[] entryData, int strength, ushort actualMethod, long uncompressedSize, string password, out byte[] plain)
        {
            plain = null;
            if (string.IsNullOrEmpty(password) || strength < 1 || strength > 3 || entryData == null) return false;
            if (uncompressedSize < 0 || uncompressedSize > ArchiveSafetyPolicy.MaxEntryBytes) return false;

            int saltLength = 4 + 4 * strength;
            int keyLength = 8 + 8 * strength;
            int payloadLength = entryData.Length - saltLength - 2 - 10;
            if (payloadLength < 0) return false;

            byte[] salt = new byte[saltLength];
            Buffer.BlockCopy(entryData, 0, salt, 0, saltLength);
            byte[] derived;
            using (Rfc2898DeriveBytes kdf = new Rfc2898DeriveBytes(password, salt, 1000))
                derived = kdf.GetBytes(keyLength * 2 + 2);
            if (derived[keyLength * 2] != entryData[saltLength] || derived[keyLength * 2 + 1] != entryData[saltLength + 1])
                return false;

            byte[] encryptionKey = new byte[keyLength];
            byte[] authKey = new byte[keyLength];
            Buffer.BlockCopy(derived, 0, encryptionKey, 0, keyLength);
            Buffer.BlockCopy(derived, keyLength, authKey, 0, keyLength);

            int payloadOffset = saltLength + 2;
            using (HMACSHA1 hmac = new HMACSHA1(authKey))
            {
                byte[] mac = hmac.ComputeHash(entryData, payloadOffset, payloadLength);
                for (int i = 0; i < 10; i++)
                    if (mac[i] != entryData[payloadOffset + payloadLength + i]) return false;
            }

            byte[] decrypted = DecryptCtr(entryData, payloadOffset, payloadLength, encryptionKey);
            if (actualMethod == 0)
            {
                plain = decrypted;
                return decrypted.LongLength == uncompressedSize;
            }
            if (actualMethod != 8) return false;
            try
            {
                using (MemoryStream source = new MemoryStream(decrypted, false))
                using (DeflateStream inflater = new DeflateStream(source, CompressionMode.Decompress))
                {
                    byte[] data = new byte[uncompressedSize];
                    int total = 0;
                    while (total < data.Length)
                    {
                        int read = inflater.Read(data, total, data.Length - total);
                        if (read <= 0) break;
                        total += read;
                    }
                    if (total != uncompressedSize) return false;
                    plain = data;
                    return true;
                }
            }
            catch (InvalidDataException)
            {
                return false;
            }
        }

        private static byte[] DecryptCtr(byte[] source, int offset, int length, byte[] key)
        {
            byte[] result = new byte[length];
            using (Aes aes = Aes.Create())
            {
                aes.Mode = CipherMode.ECB;
                aes.Padding = PaddingMode.None;
                aes.Key = key;
                using (ICryptoTransform encryptor = aes.CreateEncryptor())
                {
                    byte[] counter = new byte[16];
                    byte[] stream = new byte[16];
                    for (int block = 0; block * 16 < length; block++)
                    {
                        ulong value = (ulong)block + 1UL;
                        for (int i = 0; i < 8; i++) counter[i] = (byte)(value >> (8 * i));
                        encryptor.TransformBlock(counter, 0, 16, stream, 0);
                        int count = Math.Min(16, length - block * 16);
                        for (int i = 0; i < count; i++)
                            result[block * 16 + i] = (byte)(source[offset + block * 16 + i] ^ stream[i]);
                    }
                }
            }
            return result;
        }
    }
}
