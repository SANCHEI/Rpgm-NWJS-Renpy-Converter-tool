using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace RpgmvpConverterWinForms.Tests
{
    [TestClass]
    public class CryptoServiceTests
    {
        [TestMethod]
        public void ParseKey_ValidHex32Bytes_Returns16ByteArray()
        {
            // Arrange
            string keyHex = "000102030405060708090a0b0c0d0e0f";

            // Act
            byte[] key = CryptoService.ParseKey(keyHex);

            // Assert
            Assert.IsNotNull(key);
            Assert.AreEqual(16, key.Length);
            Assert.AreEqual(0x00, key[0]);
            Assert.AreEqual(0x01, key[1]);
            Assert.AreEqual(0x0f, key[15]);
        }

        [TestMethod]
        public void ParseKey_ValidHexWith0xPrefix_Returns16ByteArray()
        {
            // Arrange
            string keyHex = "0x000102030405060708090a0b0c0d0e0f";

            // Act
            byte[] key = CryptoService.ParseKey(keyHex);

            // Assert
            Assert.IsNotNull(key);
            Assert.AreEqual(16, key.Length);
        }

        [TestMethod]
        [ExpectedException(typeof(InvalidOperationException))]
        public void ParseKey_TooShort_ThrowsInvalidOperationException()
        {
            CryptoService.ParseKey("00010203");
        }

        [TestMethod]
        [ExpectedException(typeof(InvalidOperationException))]
        public void ParseKey_OddLength_ThrowsInvalidOperationException()
        {
            CryptoService.ParseKey("000102030405060708090a0b0c0d0e0");
        }

        [TestMethod]
        public void ParseKey_EmptyOrWhitespace_ThrowsInvalidOperationException()
        {
            Assert.ThrowsException<InvalidOperationException>(() => CryptoService.ParseKey(""));
            Assert.ThrowsException<InvalidOperationException>(() => CryptoService.ParseKey("   "));
        }

        [TestMethod]
        public void HasEncryptedHeader_Null_ReturnsFalse()
        {
            Assert.IsFalse(CryptoService.HasEncryptedHeader(null));
        }

        [TestMethod]
        public void HasEncryptedHeader_TooShort_ReturnsFalse()
        {
            Assert.IsFalse(CryptoService.HasEncryptedHeader(new byte[] { 0x52, 0x50, 0x47 }));
        }

        [TestMethod]
        public void HasEncryptedHeader_ValidRPGMVHeader_ReturnsTrue()
        {
            byte[] data = new byte[] { 0x52, 0x50, 0x47, 0x4d, 0x56, 0x00, 0x01 };
            Assert.IsTrue(CryptoService.HasEncryptedHeader(data));
        }

        [TestMethod]
        public void HasEncryptedHeader_WrongHeader_ReturnsFalse()
        {
            byte[] data = new byte[] { 0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a };
            Assert.IsFalse(CryptoService.HasEncryptedHeader(data));
        }

        [TestMethod]
        public void DetectImageExtension_PngData_ReturnsPng()
        {
            byte[] pngData = new byte[] { 0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a };
            string ext = CryptoService.DetectImageExtension(pngData);
            Assert.AreEqual(".png", ext);
        }

        [TestMethod]
        public void DetectImageExtension_JpgData_ReturnsJpg()
        {
            byte[] jpgData = new byte[] { 0xff, 0xd8, 0xff, 0xe0 };
            string ext = CryptoService.DetectImageExtension(jpgData);
            Assert.AreEqual(".jpg", ext);
        }

        [TestMethod]
        public void DetectImageExtension_UnknownData_ReturnsNull()
        {
            byte[] unknownData = new byte[] { 0x00, 0x01, 0x02, 0x03 };
            string ext = CryptoService.DetectImageExtension(unknownData);
            Assert.IsNull(ext);
        }

        [TestMethod]
        public void Decrypt_ValidEncryptedPng_ReturnsDecryptedData()
        {
            // Arrange: Create encrypted PNG data
            byte[] pngHeader = new byte[] { 0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a,
                                            0x00, 0x00, 0x00, 0x0d, 0x49, 0x48, 0x44, 0x52 };
            byte[] key = new byte[] { 0x01, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07, 0x08,
                                      0x09, 0x0a, 0x0b, 0x0c, 0x0d, 0x0e, 0x0f, 0x10 };
            byte[] encrypted = new byte[pngHeader.Length + 16];
            Array.Copy(key, 0, encrypted, 0, 16);
            for (int i = 0; i < pngHeader.Length; i++)
                encrypted[16 + i] = (byte)(pngHeader[i] ^ key[i]);

            // Act
            byte[] decrypted = CryptoService.Decrypt(encrypted, key);

            // Assert
            Assert.IsNotNull(decrypted);
            Assert.AreEqual(pngHeader.Length, decrypted.Length);
            for (int i = 0; i < pngHeader.Length; i++)
                Assert.AreEqual(pngHeader[i], decrypted[i]);
        }

        [TestMethod]
        [ExpectedException(typeof(InvalidDataException))]
        public void Decrypt_FileTooShort_ThrowsInvalidDataException()
        {
            CryptoService.Decrypt(new byte[] { 0x01 }, new byte[16]);
        }

        [TestMethod]
        [ExpectedException(typeof(InvalidDataException))]
        public void Decrypt_KeyTooShort_ThrowsInvalidDataException()
        {
            CryptoService.Decrypt(new byte[32], new byte[8]);
        }

        [TestMethod]
        public void TryReconstructKey_Null_ReturnsFalse()
        {
            byte[] keyBytes;
            Assert.IsFalse(CryptoService.TryReconstructKey(null, out keyBytes));
            Assert.IsNull(keyBytes);
        }

        [TestMethod]
        public void ValidateKey_NullFileBytes_ReturnsFalse()
        {
            Assert.IsFalse(CryptoService.ValidateKey(null, new byte[16]));
        }

        [TestMethod]
        public void ValidateKey_NullKey_ReturnsFalse()
        {
            byte[] fileBytes = new byte[32];
            Assert.IsFalse(CryptoService.ValidateKey(fileBytes, null));
        }
    }
}
