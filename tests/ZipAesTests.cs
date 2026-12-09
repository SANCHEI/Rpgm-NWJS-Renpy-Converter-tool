using System;
using System.IO;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace RpgmvpConverterWinForms.Tests
{
    /// <summary>WinZip AES entries. The fixtures were written by the independent Python library pyzipper 0.4.0 (password MyGamePass42).</summary>
    [TestClass]
    public class ZipAesTests
    {
        private const string Password = "MyGamePass42";

        private const string AES256_DEFLATED =
            "UEsDBBQAAQBjAI8Bil0AAAAAQgAAAEQCAAAPAAsAYXNzZXRzL2RhdGEudHh0AZkHAAIAQUUDCAAhZBdiV9+W3OaZeM39s3uw8uNTqscawQOszt0u97C0lz2fqhuYq0GDQtM0nsCNl+EtXJGqVRV2q3mD0cUvLgGsc2ZQSwECFAMUAAEAYwCPAYpdAAAAAEIAAABEAgAADwALAAAAAAAAAAAAgAEAAAAAYXNzZXRzL2RhdGEudHh0AZkHAAIAQUUDCABQSwUGAAAAAAEAAQBIAAAAegAAAAAA";
        private const string AES128_STORED =
            "UEsDBBQAAQBjAI8Bil0AAAAAOQAAACUAAAAPAAsAYXNzZXRzL2RhdGEudHh0AZkHAAIAQUUBAACBLOuARYM4dFtuYWITiw5gs0m8BUkxxkDkqNBG7yQuEdDz95AHp/m8VWezIebbZ/WSp83GLZbHW/NQSwECFAMUAAEAYwCPAYpdAAAAADkAAAAlAAAADwALAAAAAAAAAAAAgAEAAAAAYXNzZXRzL2RhdGEudHh0AZkHAAIAQUUBAABQSwUGAAAAAAEAAQBIAAAAcQAAAAAA";
        private const string AES192_DEFLATED =
            "UEsDBBQAAQBjAI8Bil0AAAAAPgAAAEQCAAAPAAsAYXNzZXRzL2RhdGEudHh0AZkHAAIAQUUCCABQBGEi54I9cGws6ikJdXU9o8lMIcmcgHXfV77QQrapbBmvroI1v8Dlcn2MW0R5DjPi7ztfGjaolzaMxFrBMFBLAQIUAxQAAQBjAI8Bil0AAAAAPgAAAEQCAAAPAAsAAAAAAAAAAACAAQAAAABhc3NldHMvZGF0YS50eHQBmQcAAgBBRQIIAFBLBQYAAAAAAQABAEgAAAB2AAAAAAA=";

        private static byte[] Repeat(string text, int times)
        {
            StringBuilder b = new StringBuilder();
            for (int i = 0; i < times; i++) b.Append(text);
            return Encoding.UTF8.GetBytes(b.ToString());
        }

        private static string TempDir()
        {
            string dir = Path.Combine(Path.GetTempPath(), "GameAssetToolTests", "aes-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            return dir;
        }

        private static void AssertRecovers(string base64, byte[] expected)
        {
            string root = TempDir();
            try
            {
                string zip = Path.Combine(root, "game.zip");
                File.WriteAllBytes(zip, Convert.FromBase64String(base64));
                File.WriteAllText(Path.Combine(root, "package.json"), "{\"name\": \"" + Password + "\"}");
                string destination = Path.Combine(root, "out", "data.txt");
                string password;
                Assert.IsTrue(ZipPasswordRecovery.TryRecoverEntry(zip, "assets/data.txt", destination, out password));
                Assert.AreEqual(Password, password);
                byte[] actual = File.ReadAllBytes(destination);
                Assert.AreEqual(expected.Length, actual.Length);
                for (int i = 0; i < expected.Length; i++) Assert.AreEqual(expected[i], actual[i]);
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        [TestMethod]
        public void Aes256Deflated_IsRecoveredWithPasswordFromGameFolder()
        {
            AssertRecovers(AES256_DEFLATED, Repeat("hello aes game asset payload ", 20));
        }

        [TestMethod]
        public void Aes192Deflated_IsRecovered()
        {
            AssertRecovers(AES192_DEFLATED, Repeat("hello aes game asset payload ", 20));
        }

        [TestMethod]
        public void Aes128Stored_IsRecovered()
        {
            byte[] full = Repeat("hello aes game asset payload ", 20);
            byte[] expected = new byte[37];
            Array.Copy(full, expected, 37);
            AssertRecovers(AES128_STORED, expected);
        }

        [TestMethod]
        public void WrongPassword_IsRejected()
        {
            string root = TempDir();
            try
            {
                string zip = Path.Combine(root, "game.zip");
                File.WriteAllBytes(zip, Convert.FromBase64String(AES256_DEFLATED));
                File.WriteAllText(Path.Combine(root, "package.json"), "{\"name\": \"NotThePassword\"}");
                string password;
                Assert.IsFalse(ZipPasswordRecovery.TryRecoverEntry(zip, "assets/data.txt", Path.Combine(root, "x.txt"), out password));
                Assert.IsFalse(File.Exists(Path.Combine(root, "x.txt")));
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        [TestMethod]
        public void TamperedPayload_FailsAuthentication()
        {
            string root = TempDir();
            try
            {
                byte[] bytes = Convert.FromBase64String(AES256_DEFLATED);
                bytes[60] ^= 0xFF; // inside the encrypted payload of the first entry
                string zip = Path.Combine(root, "game.zip");
                File.WriteAllBytes(zip, bytes);
                File.WriteAllText(Path.Combine(root, "package.json"), "{\"name\": \"" + Password + "\"}");
                string password;
                Assert.IsFalse(ZipPasswordRecovery.TryRecoverEntry(zip, "assets/data.txt", Path.Combine(root, "x.txt"), out password));
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        [TestMethod]
        public void TryParseExtra_ReadsStrengthAndMethod()
        {
            byte[] extra = new byte[] { 0x01, 0x99, 0x07, 0x00, 0x02, 0x00, 0x41, 0x45, 0x03, 0x08, 0x00 };
            int strength;
            ushort method;
            Assert.IsTrue(ZipAesDecryptor.TryParseExtra(extra, out strength, out method));
            Assert.AreEqual(3, strength);
            Assert.AreEqual(8, (int)method);
            Assert.IsFalse(ZipAesDecryptor.TryParseExtra(new byte[] { 1, 2, 3 }, out strength, out method));
        }
    }
}
