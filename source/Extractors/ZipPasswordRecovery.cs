using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace RpgmvpConverterWinForms
{
    /// <summary>
    /// Traditional PKWARE ZipCrypto recovery for password-protected ZIP
    /// entries (.zip, .nw, encrypted APK-style archives).
    ///
    /// Game folders often ship password-protected archives whose password
    /// lives in the game's own files.  This helper mirrors the RPG Maker
    /// encryption-key discovery pattern (scan System.json / package.json /
    /// small config files plus the game-root file names) and decrypts
    /// entries with the classic PKWARE stream cipher (12-byte encryption
    /// header, CRC check byte).  Encrypted ZIP password/key recovery for
    /// AES (WinZip AE-1/AE-2, method 99) entries are recovered too, through
    /// <see cref="ZipAesDecryptor"/>, with the same candidate passwords.
    /// </summary>
    internal static class ZipPasswordRecovery
    {
        private const int MaxCandidateFiles = 40;
        private const long MaxCandidateFileBytes = 512 * 1024;
        private const int MaxCandidatesPerRoot = 400;
        private const int MaxCandidateNames = 200;
        private const long MaxRecoveryBytesPerEntry = 256L * 1024L * 1024L;

        private static readonly uint[] CrcTable = BuildCrcTable();

        /// <summary>
        /// Attempts to extract one ZipCrypto-encrypted entry with a password
        /// recovered from the game folder.  Returns false (touching nothing)
        /// when the entry is not traditionally encrypted or no candidate
        /// decrypts it, so callers keep their existing failure diagnostics.
        /// </summary>
        public static bool TryRecoverEntry(string archivePath, string entryName, string destinationPath, out string password)
        {
            password = null;
            if (string.IsNullOrWhiteSpace(archivePath) || string.IsNullOrWhiteSpace(entryName)
                || string.IsNullOrWhiteSpace(destinationPath))
                return false;
            try
            {
                using (FileStream stream = File.OpenRead(archivePath))
                {
                    RawZipEntry entry = FindCentralDirectoryEntry(stream, entryName);
                    if (entry == null || (entry.GeneralFlags & 0x0001) == 0)
                        return false; // not a ZipCrypto entry - keep the normal diagnostic path

                    // Archive safety limits before spending any candidate work.
                    if (entry.UncompressedSize < 0 || entry.UncompressedSize > ArchiveSafetyPolicy.MaxEntryBytes)
                        return false;
                    if (entry.CompressedSize < 12 || entry.CompressedSize > ArchiveSafetyPolicy.MaxEntryBytes)
                        return false;
                    if (entry.CompressedSize > MaxRecoveryBytesPerEntry)
                        return false;

                    byte[] compressed = ReadLocalEntryData(stream, entry);
                    List<string> candidates = new List<string>();
                    AddCandidates(CollectCandidatePasswords(GameRootFor(archivePath)), candidates);
                    string parentRoot = Path.GetDirectoryName(GameRootFor(archivePath));
                    if (!string.IsNullOrEmpty(parentRoot))
                        AddCandidates(CollectCandidatePasswords(parentRoot), candidates);

                    int aesStrength = 0;
                    ushort aesMethod = 0;
                    bool isAes = entry.Method == ZipAesDecryptor.AesMethod
                        && ZipAesDecryptor.TryParseExtra(ReadLocalExtra(stream, entry), out aesStrength, out aesMethod);
                    if (entry.Method == ZipAesDecryptor.AesMethod && !isAes)
                        return false;

                    byte[] plain;
                    foreach (string candidate in candidates)
                    {
                        bool recovered = isAes
                            ? ZipAesDecryptor.TryDecrypt(compressed, aesStrength, aesMethod, entry.UncompressedSize, candidate, out plain)
                            : TryDecrypt(compressed, entry.Method, entry.Crc, entry.UncompressedSize, candidate, out plain);
                        if (recovered)
                        {
                            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destinationPath)));
                            File.WriteAllBytes(destinationPath, plain);
                            password = candidate;
                            return true;
                        }
                    }
                }
            }
            catch
            {
                // Recovery is best effort; the caller keeps its diagnostic.
            }
            return false;
        }

        /// <summary>
        /// One central-directory pass returning the names of all entries that
        /// carry the traditional-encryption flag (general purpose bit 0).
        /// Call once per archive: the framework ZipArchive reader does NOT
        /// refuse encrypted entries on Open(), it hands back ciphertext (or
        /// a corrupt deflate stream), so encrypted entries must be
        /// intercepted before entry.Open() runs.
        /// </summary>
        public static HashSet<string> FindZipCryptoEntryNames(string archivePath)
        {
            HashSet<string> encrypted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                using (FileStream stream = File.OpenRead(archivePath))
                {
                    long cdOffset, cdSize;
                    if (!LocateCentralDirectory(stream, out cdOffset, out cdSize))
                        return encrypted;
                    stream.Position = cdOffset;
                    using (BinaryReader reader = new BinaryReader(stream, Encoding.UTF8, true))
                    {
                        while (stream.Position + 46 <= cdOffset + cdSize)
                        {
                            if (reader.ReadUInt32() != CentralDirectorySignature)
                                break;
                            reader.ReadUInt16(); // version made by
                            reader.ReadUInt16(); // version needed
                            ushort flags = reader.ReadUInt16();
                            reader.ReadUInt16(); // method
                            reader.ReadUInt16(); // mod time
                            reader.ReadUInt16(); // mod date
                            reader.ReadUInt32(); // crc
                            reader.ReadUInt32(); // compressed size
                            reader.ReadUInt32(); // uncompressed size
                            ushort nameLength = reader.ReadUInt16();
                            ushort extraLength = reader.ReadUInt16();
                            ushort commentLength = reader.ReadUInt16();
                            reader.ReadUInt16(); // disk number
                            reader.ReadUInt16(); // internal attributes
                            reader.ReadUInt32(); // external attributes
                            reader.ReadUInt32(); // local header offset
                            byte[] nameBytes = reader.ReadBytes(nameLength);
                            stream.Position += extraLength + commentLength;
                            if ((flags & 0x0001) != 0)
                                encrypted.Add(Encoding.UTF8.GetString(nameBytes));
                        }
                    }
                }
            }
            catch
            {
                // Best effort: an empty set just disables recovery.
            }
            return encrypted;
        }

        /// <summary>
        /// True when the named entry is present in the central directory and
        /// carries the traditional-encryption flag (general purpose bit 0).
        /// </summary>
        public static bool IsZipCryptoEncrypted(string archivePath, string entryName)
        {
            try
            {
                using (FileStream stream = File.OpenRead(archivePath))
                {
                    RawZipEntry entry = FindCentralDirectoryEntry(stream, entryName);
                    return entry != null && (entry.GeneralFlags & 0x0001) != 0;
                }
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Collects candidate passwords from the game folder, mirroring the
        /// RPG Maker key detection: System.json / package.json first, then
        /// small config/text files, then the game-root file names.
        /// No generic hardcoded dictionary: only strings found in the game.
        /// </summary>
        public static List<string> CollectCandidatePasswords(string gameRoot)
        {
            List<string> result = new List<string>();
            if (string.IsNullOrWhiteSpace(gameRoot) || !Directory.Exists(gameRoot))
                return result;
            try
            {
                string rootName = Path.GetFileName(gameRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                AddCandidate(result, rootName);

                string[] priorityFiles =
                {
                    "System.json",
                    Path.Combine("data", "System.json"),
                    Path.Combine("www", "data", "System.json"),
                    "package.json",
                    Path.Combine("nwjs", "package.json"),
                };
                foreach (string relative in priorityFiles)
                    AddStringsFromFile(result, Path.Combine(gameRoot, relative));

                ScanConfigFiles(result, gameRoot);
                string nwjs = Path.Combine(gameRoot, "nwjs");
                if (Directory.Exists(nwjs))
                    ScanConfigFiles(result, nwjs);

                int names = 0;
                foreach (string file in Directory.EnumerateFiles(gameRoot, "*", SearchOption.TopDirectoryOnly))
                {
                    if (names >= MaxCandidateNames) break;
                    names++;
                    AddCandidate(result, Path.GetFileName(file));
                    string withoutExtension = Path.GetFileNameWithoutExtension(file);
                    if (!string.IsNullOrWhiteSpace(withoutExtension) && withoutExtension != Path.GetFileName(file))
                        AddCandidate(result, withoutExtension);
                }
            }
            catch
            {
                // Best effort: partial candidate lists are fine.
            }
            return result;
        }

        /// <summary>
        /// Decrypts one traditional ZipCrypto payload (12-byte encryption
        /// header + compressed data) with a candidate password.  The CRC
        /// check byte of the header plus the final CRC32 of the plaintext
        /// must both match.  Method 0 (stored) and 8 (deflate) supported.
        /// </summary>
        public static bool TryDecrypt(byte[] cipher, ushort method, uint crc, long uncompressedSize, string password, out byte[] plain)
        {
            plain = null;
            if (cipher == null || cipher.Length < 12 || string.IsNullOrEmpty(password))
                return false;
            if (uncompressedSize < 0 || uncompressedSize > ArchiveSafetyPolicy.MaxEntryBytes)
                return false;

            uint key0, key1, key2;
            InitKeys(password, out key0, out key1, out key2);

            byte[] header = new byte[12];
            for (int i = 0; i < 12; i++)
                header[i] = DecryptByte(cipher[i], ref key0, ref key1, ref key2);
            if (crc != 0 && header[11] != (byte)((crc >> 24) & 0xFF))
                return false;

            byte[] compressed = new byte[cipher.Length - 12];
            for (int i = 0; i < compressed.Length; i++)
                compressed[i] = DecryptByte(cipher[12 + i], ref key0, ref key1, ref key2);

            byte[] data;
            if (method == 0)
            {
                data = compressed;
            }
            else if (method == 8)
            {
                try
                {
                    using (MemoryStream source = new MemoryStream(compressed, false))
                    using (DeflateStream inflater = new DeflateStream(source, CompressionMode.Decompress))
                    {
                        data = new byte[uncompressedSize];
                        int offset = 0;
                        while (offset < data.Length)
                        {
                            int read = inflater.Read(data, offset, (int)(data.Length - offset));
                            if (read <= 0) break;
                            offset += read;
                        }
                        if (offset != uncompressedSize)
                            return false;
                    }
                }
                catch
                {
                    return false;
                }
            }
            else
            {
                return false; // bzip2/lzma/... unsupported
            }

            if (crc != 0 && ComputeCrc32(data) != crc)
                return false;
            plain = data;
            return true;
        }

        // -------------------------------------------------------------------
        // PKWARE stream cipher
        // -------------------------------------------------------------------

        private static void InitKeys(string password, out uint key0, out uint key1, out uint key2)
        {
            key0 = 0x12345678;
            key1 = 0x23456789;
            key2 = 0x34567890;
            // Game passwords are typically ASCII; UTF-8 keeps that intact.
            byte[] bytes = Encoding.UTF8.GetBytes(password);
            for (int i = 0; i < bytes.Length; i++)
                UpdateKeys(bytes[i], ref key0, ref key1, ref key2);
        }

        private static void UpdateKeys(byte plain, ref uint key0, ref uint key1, ref uint key2)
        {
            key0 = CrcUpdate(key0, plain);
            key1 = unchecked(key1 + (key0 & 0xFF));
            key1 = unchecked(key1 * 134775813 + 1);
            key2 = CrcUpdate(key2, (byte)(key1 >> 24));
        }

        private static byte NextCipherByte(uint key2)
        {
            uint temp = (key2 | 2) & 0xFFFF;
            return (byte)(((temp * (temp ^ 1)) >> 8) & 0xFF);
        }

        private static byte DecryptByte(byte cipher, ref uint key0, ref uint key1, ref uint key2)
        {
            byte plain = (byte)(cipher ^ NextCipherByte(key2));
            UpdateKeys(plain, ref key0, ref key1, ref key2);
            return plain;
        }

        private static uint CrcUpdate(uint crc, byte value)
        {
            return CrcTable[(crc ^ value) & 0xFF] ^ (crc >> 8);
        }

        private static uint ComputeCrc32(byte[] data)
        {
            uint crc = 0xFFFFFFFF;
            for (int i = 0; i < data.Length; i++)
                crc = CrcUpdate(crc, data[i]);
            return crc ^ 0xFFFFFFFF;
        }

        private static uint[] BuildCrcTable()
        {
            uint[] table = new uint[256];
            for (uint i = 0; i < 256; i++)
            {
                uint value = i;
                for (int bit = 0; bit < 8; bit++)
                    value = ((value & 1) != 0) ? (0xEDB88320 ^ (value >> 1)) : (value >> 1);
                table[i] = value;
            }
            return table;
        }

        // -------------------------------------------------------------------
        // Raw ZIP structure (central directory + local headers)
        // -------------------------------------------------------------------

        private sealed class RawZipEntry
        {
            public string FullName;
            public ushort GeneralFlags;
            public ushort Method;
            public uint Crc;
            public long CompressedSize;
            public long UncompressedSize;
            public long LocalHeaderOffset;
        }

        private const uint CentralDirectorySignature = 0x02014b50;
        private const uint EndOfCentralDirectorySignature = 0x06054b50;
        private const uint LocalHeaderSignature = 0x04034b50;

        private static RawZipEntry FindCentralDirectoryEntry(Stream stream, string entryName)
        {
            long cdOffset, cdSize;
            if (!LocateCentralDirectory(stream, out cdOffset, out cdSize))
                return null;
            stream.Position = cdOffset;
            using (BinaryReader reader = new BinaryReader(stream, Encoding.UTF8, true))
            {
                while (stream.Position + 46 <= cdOffset + cdSize)
                {
                    if (reader.ReadUInt32() != CentralDirectorySignature)
                        break;
                    reader.ReadUInt16(); // version made by
                    reader.ReadUInt16(); // version needed
                    ushort flags = reader.ReadUInt16();
                    ushort method = reader.ReadUInt16();
                    reader.ReadUInt16(); // mod time
                    reader.ReadUInt16(); // mod date
                    uint crc = reader.ReadUInt32();
                    long compressedSize = reader.ReadUInt32();
                    long uncompressedSize = reader.ReadUInt32();
                    ushort nameLength = reader.ReadUInt16();
                    ushort extraLength = reader.ReadUInt16();
                    ushort commentLength = reader.ReadUInt16();
                    reader.ReadUInt16(); // disk number
                    reader.ReadUInt16(); // internal attributes
                    reader.ReadUInt32(); // external attributes
                    long localOffset = reader.ReadUInt32();
                    byte[] nameBytes = reader.ReadBytes(nameLength);
                    stream.Position += extraLength + commentLength;
                    string name = Encoding.UTF8.GetString(nameBytes);
                    if (string.Equals(name, entryName, StringComparison.OrdinalIgnoreCase))
                    {
                        RawZipEntry entry = new RawZipEntry();
                        entry.FullName = name;
                        entry.GeneralFlags = flags;
                        entry.Method = method;
                        entry.Crc = crc;
                        entry.CompressedSize = compressedSize;
                        entry.UncompressedSize = uncompressedSize;
                        entry.LocalHeaderOffset = localOffset;
                        return entry;
                    }
                }
            }
            return null;
        }

        private static bool LocateCentralDirectory(Stream stream, out long cdOffset, out long cdSize)
        {
            cdOffset = 0;
            cdSize = 0;
            long length = stream.Length;
            long scanStart = Math.Max(0, length - (66 * 1024));
            int bufferLength = (int)(length - scanStart);
            if (bufferLength < 22) return false;
            byte[] buffer = new byte[bufferLength];
            stream.Position = scanStart;
            if (ReadExactly(stream, buffer, buffer.Length) != buffer.Length) return false;
            for (int i = bufferLength - 22; i >= 0; i--)
            {
                if (buffer[i] == 0x50 && buffer[i + 1] == 0x4b && buffer[i + 2] == 0x05 && buffer[i + 3] == 0x06)
                {
                    cdSize = ReadUInt32LE(buffer, i + 12);
                    cdOffset = ReadUInt32LE(buffer, i + 16);
                    return true;
                }
            }
            return false;
        }

        private static byte[] ReadLocalEntryData(Stream stream, RawZipEntry entry)
        {
            stream.Position = entry.LocalHeaderOffset;
            byte[] header = new byte[30];
            if (ReadExactly(stream, header, 30) != 30)
                throw new InvalidDataException("ZIP local header truncated.");
            if (ReadUInt32LE(header, 0) != LocalHeaderSignature)
                throw new InvalidDataException("ZIP local header signature mismatch.");
            ushort nameLength = ReadUInt16LE(header, 26);
            ushort extraLength = ReadUInt16LE(header, 28);
            stream.Position = entry.LocalHeaderOffset + 30 + nameLength + extraLength;
            byte[] data = new byte[entry.CompressedSize];
            if (ReadExactly(stream, data, data.Length) != data.Length)
                throw new InvalidDataException("ZIP entry data truncated.");
            return data;
        }

        private static byte[] ReadLocalExtra(Stream stream, RawZipEntry entry)
        {
            stream.Position = entry.LocalHeaderOffset;
            byte[] header = new byte[30];
            if (ReadExactly(stream, header, 30) != 30 || ReadUInt32LE(header, 0) != LocalHeaderSignature)
                return null;
            ushort nameLength = ReadUInt16LE(header, 26);
            ushort extraLength = ReadUInt16LE(header, 28);
            stream.Position = entry.LocalHeaderOffset + 30 + nameLength;
            byte[] extra = new byte[extraLength];
            return ReadExactly(stream, extra, extra.Length) == extra.Length ? extra : null;
        }

        private static int ReadExactly(Stream stream, byte[] buffer, int count)
        {
            int total = 0;
            while (total < count)
            {
                int read = stream.Read(buffer, total, count - total);
                if (read <= 0) break;
                total += read;
            }
            return total;
        }

        private static uint ReadUInt32LE(byte[] buffer, int offset)
        {
            return (uint)(buffer[offset] | (buffer[offset + 1] << 8) | (buffer[offset + 2] << 16) | (buffer[offset + 3] << 24));
        }

        private static ushort ReadUInt16LE(byte[] buffer, int offset)
        {
            return (ushort)(buffer[offset] | (buffer[offset + 1] << 8));
        }

        // -------------------------------------------------------------------
        // Candidate gathering
        // -------------------------------------------------------------------

        private static void ScanConfigFiles(List<string> result, string folder)
        {
            int scanned = 0;
            foreach (string file in Directory.EnumerateFiles(folder, "*", SearchOption.TopDirectoryOnly))
            {
                if (scanned >= MaxCandidateFiles) break;
                string extension = Path.GetExtension(file);
                if (!IsConfigExtension(extension)) continue;
                try
                {
                    FileInfo info = new FileInfo(file);
                    if (info.Length == 0 || info.Length > MaxCandidateFileBytes) continue;
                    scanned++;
                    AddStringsFromFile(result, file);
                }
                catch { }
            }
        }

        private static bool IsConfigExtension(string extension)
        {
            switch ((extension ?? "").ToLowerInvariant())
            {
                case ".json":
                case ".cfg":
                case ".ini":
                case ".txt":
                case ".xml":
                case ".htm":
                case ".html":
                case ".js":
                    return true;
                default:
                    return false;
            }
        }

        private static void AddStringsFromFile(List<string> result, string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return;
            try
            {
                FileInfo info = new FileInfo(path);
                if (info.Length == 0 || info.Length > MaxCandidateFileBytes) return;
                string text = File.ReadAllText(path);
                // Known engine key pattern first (RPG Maker MV/MZ encryptionKey).
                Match keyMatch = Regex.Match(text, "\"encryptionKey\"\\s*:\\s*\"([0-9a-fA-F]+)\"");
                if (keyMatch.Success)
                    AddCandidate(result, keyMatch.Groups[1].Value);
                // Quoted strings (JSON/HTML/JS values are common password sources).
                foreach (Match match in Regex.Matches(text, "\"([^\"\\r\\n]{1,64})\""))
                    AddCandidate(result, match.Groups[1].Value);
                // Raw trimmed lines cover INI/CFG values and short text files.
                foreach (string rawLine in text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    string line = rawLine.Trim();
                    if (line.Length >= 1 && line.Length <= 64)
                        AddCandidate(result, line);
                    // key=value / key: value settings files.
                    int separator = line.IndexOfAny(new[] { '=', ':' });
                    if (separator >= 0 && separator + 1 < line.Length)
                    {
                        string value = line.Substring(separator + 1).Trim();
                        if (value.Length >= 1 && value.Length <= 64)
                            AddCandidate(result, value);
                    }
                }
            }
            catch { }
        }

        private static void AddCandidate(List<string> result, string candidate)
        {
            if (string.IsNullOrEmpty(candidate)) return;
            candidate = candidate.Trim();
            if (candidate.Length < 1 || candidate.Length > 64) return;
            if (result.Contains(candidate)) return; // Ordinal dedupe, keeps discovery order
            if (result.Count >= MaxCandidatesPerRoot) return;
            result.Add(candidate);
        }

        private static void AddCandidates(List<string> source, List<string> target)
        {
            foreach (string candidate in source)
            {
                if (target.Count >= MaxCandidatesPerRoot * 2) return;
                target.Add(candidate);
            }
        }

        private static string GameRootFor(string archivePath)
        {
            return Path.GetDirectoryName(Path.GetFullPath(archivePath));
        }
    }
}
