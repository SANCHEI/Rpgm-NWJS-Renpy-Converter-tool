using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace RpgmvpConverterWinForms.Tests
{
    [TestClass]
    public class ZipPasswordRecoveryTests
    {
        private const string Password = "MyGamePass42";
        private static readonly byte[] PlainText = Encoding.UTF8.GetBytes("hello encrypted game asset payload\r\n");

        // ------------------------------------------------------------------
        // Synthetic traditional-ZipCrypto ZIP writer (no external libraries).
        // ------------------------------------------------------------------

        private sealed class ZipEntrySpec
        {
            public string Name;
            public byte[] Plain;
            public bool Deflate;
            public bool Encrypt;
        }

        private static uint Crc32(byte[] data)
        {
            uint crc = 0xFFFFFFFF;
            for (int i = 0; i < data.Length; i++)
            {
                crc ^= data[i];
                for (int bit = 0; bit < 8; bit++)
                    crc = ((crc & 1) != 0) ? (0xEDB88320 ^ (crc >> 1)) : (crc >> 1);
            }
            return crc ^ 0xFFFFFFFF;
        }

        private static byte[] DeflateCompress(byte[] plain)
        {
            using (MemoryStream output = new MemoryStream())
            {
                using (DeflateStream compressor = new DeflateStream(output, CompressionMode.Compress))
                    compressor.Write(plain, 0, plain.Length);
                return output.ToArray();
            }
        }

        // Deterministic 8-bit LCG so the encrypted bytes are stable per run.
        private static byte NextRandom(ref uint state)
        {
            state = unchecked(state * 1664525 + 1013904223);
            return (byte)(state >> 24);
        }

        private static void InitKeys(string password, out uint key0, out uint key1, out uint key2)
        {
            key0 = 0x12345678;
            key1 = 0x23456789;
            key2 = 0x34567890;
            byte[] bytes = Encoding.UTF8.GetBytes(password);
            for (int i = 0; i < bytes.Length; i++)
                UpdateKeys(bytes[i], ref key0, ref key1, ref key2);
        }

        private static void UpdateKeys(byte plain, ref uint key0, ref uint key1, ref uint key2)
        {
            key0 = Crc32Byte(key0, plain);
            key1 = unchecked(key1 + (key0 & 0xFF));
            key1 = unchecked(key1 * 134775813 + 1);
            key2 = Crc32Byte(key2, (byte)(key1 >> 24));
        }

        private static uint Crc32Byte(uint crc, byte value)
        {
            crc ^= value;
            for (int bit = 0; bit < 8; bit++)
                crc = ((crc & 1) != 0) ? (0xEDB88320 ^ (crc >> 1)) : (crc >> 1);
            return crc;
        }

        private static byte EncryptByte(byte plain, ref uint key0, ref uint key1, ref uint key2)
        {
            uint temp = (key2 | 2) & 0xFFFF;
            byte cipher = (byte)(plain ^ (byte)(((temp * (temp ^ 1)) >> 8) & 0xFF));
            UpdateKeys(plain, ref key0, ref key1, ref key2);
            return cipher;
        }

        /// <summary>
        /// Produces the traditional ZipCrypto stream: 12-byte encryption
        /// header (11 random bytes + CRC high check byte) plus the encrypted
        /// payload.  Mirrors what Info-ZIP / PKZIP write for bit-0 entries.
        /// </summary>
        private static byte[] ZipCryptoEncrypt(byte[] payload, uint crc, string password)
        {
            uint key0, key1, key2;
            InitKeys(password, out key0, out key1, out key2);
            uint state = 0x9E3779B9;
            byte[] result = new byte[12 + payload.Length];
            byte[] header = new byte[12];
            for (int i = 0; i < 11; i++)
                header[i] = NextRandom(ref state);
            header[11] = (byte)((crc >> 24) & 0xFF);
            for (int i = 0; i < 12; i++)
                result[i] = EncryptByte(header[i], ref key0, ref key1, ref key2);
            for (int i = 0; i < payload.Length; i++)
                result[12 + i] = EncryptByte(payload[i], ref key0, ref key1, ref key2);
            return result;
        }

        private static byte[] BuildZip(params ZipEntrySpec[] specs)
        {
            MemoryStream output = new MemoryStream();
            List<long> localOffsets = new List<long>();
            List<uint> crcs = new List<uint>();
            List<ushort> methods = new List<ushort>();
            List<ushort> flags = new List<ushort>();
            List<byte[]> compressedData = new List<byte[]>();

            foreach (ZipEntrySpec spec in specs)
            {
                localOffsets.Add(output.Length);
                uint crc = Crc32(spec.Plain);
                crcs.Add(crc);
                ushort method;
                ushort flag = 0;
                byte[] compressed;
                if (spec.Deflate)
                {
                    method = 8;
                    compressed = DeflateCompress(spec.Plain);
                }
                else
                {
                    method = 0;
                    compressed = spec.Plain;
                }
                if (spec.Encrypt)
                {
                    flag = 0x0001;
                    compressed = ZipCryptoEncrypt(compressed, crc, Password);
                }
                methods.Add(method);
                flags.Add(flag);
                compressedData.Add(compressed);

                byte[] nameBytes = Encoding.UTF8.GetBytes(spec.Name);
                WriteUInt32(output, 0x04034b50);
                WriteUInt16(output, 20);              // version needed
                WriteUInt16(output, flag);
                WriteUInt16(output, method);
                WriteUInt16(output, 0);               // time
                WriteUInt16(output, 0);               // date
                WriteUInt32(output, crc);
                WriteUInt32(output, (uint)compressed.Length);
                WriteUInt32(output, (uint)spec.Plain.Length);
                WriteUInt16(output, (ushort)nameBytes.Length);
                WriteUInt16(output, 0);               // extra length
                output.Write(nameBytes, 0, nameBytes.Length);
                output.Write(compressed, 0, compressed.Length);
            }

            long centralOffset = output.Length;
            for (int i = 0; i < specs.Length; i++)
            {
                byte[] nameBytes = Encoding.UTF8.GetBytes(specs[i].Name);
                WriteUInt32(output, 0x02014b50);
                WriteUInt16(output, 20);              // version made by
                WriteUInt16(output, 20);              // version needed
                WriteUInt16(output, flags[i]);
                WriteUInt16(output, methods[i]);
                WriteUInt16(output, 0);               // time
                WriteUInt16(output, 0);               // date
                WriteUInt32(output, crcs[i]);
                WriteUInt32(output, (uint)compressedData[i].Length);
                WriteUInt32(output, (uint)specs[i].Plain.Length);
                WriteUInt16(output, (ushort)nameBytes.Length);
                WriteUInt16(output, 0);               // extra
                WriteUInt16(output, 0);               // comment
                WriteUInt16(output, 0);               // disk
                WriteUInt16(output, 0);               // internal attrs
                WriteUInt32(output, 0);               // external attrs
                WriteUInt32(output, (uint)localOffsets[i]);
                output.Write(nameBytes, 0, nameBytes.Length);
            }
            long centralSize = output.Length - centralOffset;
            WriteUInt32(output, 0x06054b50);
            WriteUInt16(output, 0);                   // disk
            WriteUInt16(output, 0);                   // cd disk
            WriteUInt16(output, (ushort)specs.Length);
            WriteUInt16(output, (ushort)specs.Length);
            WriteUInt32(output, (uint)centralSize);
            WriteUInt32(output, (uint)centralOffset);
            WriteUInt16(output, 0);                   // comment length
            return output.ToArray();
        }

        private static void WriteUInt16(Stream stream, ushort value)
        {
            stream.WriteByte((byte)(value & 0xFF));
            stream.WriteByte((byte)((value >> 8) & 0xFF));
        }

        private static void WriteUInt32(Stream stream, uint value)
        {
            stream.WriteByte((byte)(value & 0xFF));
            stream.WriteByte((byte)((value >> 8) & 0xFF));
            stream.WriteByte((byte)((value >> 16) & 0xFF));
            stream.WriteByte((byte)((value >> 24) & 0xFF));
        }

        private static string WriteTempFile(string content)
        {
            string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".bin");
            File.WriteAllText(path, content, new UTF8Encoding(false));
            return path;
        }

        private static string NewTempDir()
        {
            string dir = Path.Combine(Path.GetTempPath(), "ZipRecoveryTest-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            return dir;
        }

        private static void DeleteDir(string dir)
        {
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { }
        }


        private static void IsTrue(bool condition, string message)
        {
            if (!condition) throw new AssertFailedException(message);
        }

        private static void IsFalse(bool condition, string message)
        {
            if (condition) throw new AssertFailedException(message);
        }

        private static bool BytesMatch(byte[] expected, byte[] actual)
        {
            if (expected == null || actual == null || expected.Length != actual.Length)
                return false;
            for (int i = 0; i < expected.Length; i++)
                if (expected[i] != actual[i])
                    return false;
            return true;
        }

        private static void AreEqualBytes(byte[] expected, byte[] actual)
        {
            if (expected == null || actual == null || expected.Length != actual.Length)
                throw new AssertFailedException("byte arrays differ (null or length "
                    + (expected == null ? -1 : expected.Length) + " vs "
                    + (actual == null ? -1 : actual.Length) + ")");
            for (int i = 0; i < expected.Length; i++)
                if (expected[i] != actual[i])
                    throw new AssertFailedException("byte arrays differ at " + i + ": expected "
                        + expected[i] + " but was " + actual[i]);
        }

        // ------------------------------------------------------------------
        // Tests
        // ------------------------------------------------------------------

        [TestMethod]
        public void TryDecrypt_StoredEntry_CorrectPassword_RoundTrips()
        {
            // Verifies the synthetic writer: the same password must decrypt it.
            uint crc = Crc32(PlainText);
            byte[] cipher = ZipCryptoEncrypt(PlainText, crc, Password);
            Assert.AreEqual(PlainText.Length + 12, cipher.Length);
            byte[] plain;
            IsTrue(ZipPasswordRecovery.TryDecrypt(cipher, 0, crc, PlainText.Length, Password, out plain), "writer/decryptor round trip failed");
            AreEqualBytes(PlainText, plain);
        }

        [TestMethod]
        public void TryDecrypt_WrongPassword_ReturnsFalse()
        {
            uint crc = Crc32(PlainText);
            byte[] cipher = ZipCryptoEncrypt(PlainText, crc, Password);
            byte[] plain;
            IsFalse(ZipPasswordRecovery.TryDecrypt(cipher, 0, crc, PlainText.Length, "wrongpass", out plain),
                "a wrong password must not decrypt");
            Assert.IsNull(plain);
        }

        [TestMethod]
        public void TryDecrypt_DeflateEntry_CorrectPassword_RoundTrips()
        {
            uint crc = Crc32(PlainText);
            byte[] cipher = ZipCryptoEncrypt(DeflateCompress(PlainText), crc, Password);
            byte[] plain;
            IsTrue(ZipPasswordRecovery.TryDecrypt(cipher, 8, crc, PlainText.Length, Password, out plain),
                "deflate entry round trip failed");
            AreEqualBytes(PlainText, plain);
        }

        [TestMethod]
        public void ZipArchive_FrameworkCannotExtractEncryptedEntry()
        {
            // Documents the integration premise: the framework ZipArchive
            // reader does not refuse ZipCrypto entries on Open() and must
            // never be allowed to read them - it returns ciphertext or a
            // corrupt deflate stream instead of the plaintext. That is why
            // ExtractZipArchive intercepts encrypted entries BEFORE Open().
            string zipPath = Path.Combine(NewTempDir(), "game.zip");
            try
            {
                File.WriteAllBytes(zipPath, BuildZip(new ZipEntrySpec
                {
                    Name = "assets/data.txt",
                    Plain = PlainText,
                    Encrypt = true,
                }));
                using (FileStream stream = File.OpenRead(zipPath))
                using (ZipArchive archive = new ZipArchive(stream, ZipArchiveMode.Read))
                {
                    ZipArchiveEntry entry = archive.Entries[0];
                    byte[] frameworkOutput = null;
                    string frameworkError = null;
                    try
                    {
                        using (MemoryStream sink = new MemoryStream())
                        using (Stream opened = entry.Open())
                        {
                            opened.CopyTo(sink);
                            frameworkOutput = sink.ToArray();
                        }
                    }
                    catch (Exception ex)
                    {
                        frameworkError = ex.GetType().Name;
                    }
                    IsTrue(frameworkOutput == null || !BytesMatch(PlainText, frameworkOutput),
                        "framework output must not be the plaintext (got " + frameworkError + ")");
                }
            }
            finally
            {
                DeleteDir(Path.GetDirectoryName(zipPath));
            }
        }

        [TestMethod]
        public void IsZipCryptoEncrypted_FlagsAreDetected()
        {
            string zipPath = Path.Combine(NewTempDir(), "game.zip");
            try
            {
                File.WriteAllBytes(zipPath, BuildZip(
                    new ZipEntrySpec { Name = "encrypted.bin", Plain = PlainText, Encrypt = true },
                    new ZipEntrySpec { Name = "plain.bin", Plain = PlainText, Encrypt = false }));
                IsTrue(ZipPasswordRecovery.IsZipCryptoEncrypted(zipPath, "encrypted.bin"),
                    "encrypted flag must be detected");
                IsFalse(ZipPasswordRecovery.IsZipCryptoEncrypted(zipPath, "plain.bin"),
                    "plain entries must not be flagged");
                IsFalse(ZipPasswordRecovery.IsZipCryptoEncrypted(zipPath, "missing.bin"),
                    "unknown entries must not be flagged");
            }
            finally
            {
                DeleteDir(Path.GetDirectoryName(zipPath));
            }
        }

        [TestMethod]
        public void FindZipCryptoEntryNames_ReturnsOnlyEncryptedEntries()
        {
            string zipPath = Path.Combine(NewTempDir(), "game.zip");
            try
            {
                File.WriteAllBytes(zipPath, BuildZip(
                    new ZipEntrySpec { Name = "encrypted.bin", Plain = PlainText, Encrypt = true },
                    new ZipEntrySpec { Name = "plain.bin", Plain = PlainText, Encrypt = false }));
                HashSet<string> names = ZipPasswordRecovery.FindZipCryptoEntryNames(zipPath);
                IsTrue(names.Contains("encrypted.bin"), "encrypted entry must be listed");
                IsFalse(names.Contains("plain.bin"), "plain entries must not be listed");
                Assert.AreEqual(1, names.Count);
            }
            finally
            {
                DeleteDir(Path.GetDirectoryName(zipPath));
            }
        }

        [TestMethod]
        public void TryRecoverEntry_StoredEntry_RecoversPasswordFromPackageJson()
        {
            string gameRoot = NewTempDir();
            try
            {
                string packagePath = WriteTempFile("{\"name\": \"" + Password + "\", \"version\": \"1.0\"}");
                string destination = Path.Combine(gameRoot, "moved", "assets", "data.txt");
                try
                {
                    string zipPath = Path.Combine(gameRoot, "game.zip");
                    File.WriteAllBytes(zipPath, BuildZip(new ZipEntrySpec
                    {
                        Name = "assets/data.txt",
                        Plain = PlainText,
                        Encrypt = true,
                    }));
                    File.Move(packagePath, Path.Combine(gameRoot, "package.json"));
                    packagePath = null;

                    string password;
                    IsTrue(ZipPasswordRecovery.TryRecoverEntry(zipPath, "assets/data.txt", destination, out password), "recovery must find the password quoted in package.json");
                    Assert.AreEqual(Password, password);
                    AreEqualBytes(PlainText, File.ReadAllBytes(destination));
                }
                finally
                {
                    if (packagePath != null) File.Delete(packagePath);
                }
            }
            finally
            {
                DeleteDir(gameRoot);
            }
        }

        [TestMethod]
        public void TryRecoverEntry_DeflateEntry_RecoversPasswordFromSystemJson()
        {
            string gameRoot = NewTempDir();
            try
            {
                string zipPath = Path.Combine(gameRoot, "www", "package.nw");
                Directory.CreateDirectory(Path.GetDirectoryName(zipPath));
                File.WriteAllBytes(zipPath, BuildZip(new ZipEntrySpec
                {
                    Name = "data/save.json",
                    Plain = PlainText,
                    Deflate = true,
                    Encrypt = true,
                }));
                Directory.CreateDirectory(Path.Combine(gameRoot, "www", "data"));
                File.WriteAllText(
                    Path.Combine(gameRoot, "www", "data", "System.json"),
                    "{\"encryptionKey\": \"" + Password + "\"}",
                    new UTF8Encoding(false));

                string destination = Path.Combine(gameRoot, "extracted", "save.json");
                string password;
                IsTrue(ZipPasswordRecovery.TryRecoverEntry(zipPath, "data/save.json", destination, out password), "recovery must find the encryptionKey quoted in System.json");
                Assert.AreEqual(Password, password);
                AreEqualBytes(PlainText, File.ReadAllBytes(destination));
            }
            finally
            {
                DeleteDir(gameRoot);
            }
        }

        [TestMethod]
        public void TryRecoverEntry_NoCandidates_KeepsFailure()
        {
            string gameRoot = NewTempDir();
            try
            {
                string zipPath = Path.Combine(gameRoot, "game.zip");
                File.WriteAllBytes(zipPath, BuildZip(new ZipEntrySpec
                {
                    Name = "assets/data.txt",
                    Plain = PlainText,
                    Encrypt = true,
                }));
                string destination = Path.Combine(gameRoot, "out", "data.txt");
                string password;
                IsFalse(ZipPasswordRecovery.TryRecoverEntry(zipPath, "assets/data.txt", destination, out password), "without any candidate the recovery must fail cleanly");
                Assert.IsNull(password);
                IsFalse(File.Exists(destination), "nothing must be written on failure");
            }
            finally
            {
                DeleteDir(gameRoot);
            }
        }

        [TestMethod]
        public void TryRecoverEntry_PlainEntry_IsSkippedCheaply()
        {
            string gameRoot = NewTempDir();
            try
            {
                string zipPath = Path.Combine(gameRoot, "game.zip");
                File.WriteAllBytes(zipPath, BuildZip(new ZipEntrySpec
                {
                    Name = "assets/data.txt",
                    Plain = PlainText,
                    Encrypt = false,
                }));
                string destination = Path.Combine(gameRoot, "out", "data.txt");
                string password;
                IsFalse(ZipPasswordRecovery.TryRecoverEntry(zipPath, "assets/data.txt", destination, out password), "non-encrypted entries must not trigger recovery");
                Assert.IsNull(password);
            }
            finally
            {
                DeleteDir(gameRoot);
            }
        }

        [TestMethod]
        public void CollectCandidatePasswords_FindsEngineKeyAndFileNames()
        {
            string gameRoot = NewTempDir();
            try
            {
                Directory.CreateDirectory(Path.Combine(gameRoot, "www", "data"));
                File.WriteAllText(
                    Path.Combine(gameRoot, "www", "data", "System.json"),
                    "{\"encryptionKey\": \"d4f2a1b3c5e6f7089a1b2c3d4e5f6071\"}",
                    new UTF8Encoding(false));
                File.WriteAllText(Path.Combine(gameRoot, "Game.exe"), "MZ");
                List<string> candidates = ZipPasswordRecovery.CollectCandidatePasswords(gameRoot);
                IsTrue(candidates.Contains("d4f2a1b3c5e6f7089a1b2c3d4e5f6071"), "RPG Maker encryptionKey must become a candidate");
                IsTrue(candidates.Contains("Game.exe"), "game-root file names become candidates");
                IsTrue(candidates.Contains("Game"), "file names without extension become candidates");
            }
            finally
            {
                DeleteDir(gameRoot);
            }
        }
    }
}
