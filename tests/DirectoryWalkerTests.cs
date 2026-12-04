using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace RpgmvpConverterWinForms.Tests
{
    [TestClass]
    public class DirectoryWalkerTests
    {
        private string _tempRoot;

        [TestInitialize]
        public void Setup()
        {
            _tempRoot = Path.Combine(Path.GetTempPath(), "GalleryIndexerTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempRoot);
        }

        [TestCleanup]
        public void Cleanup()
        {
            if (Directory.Exists(_tempRoot))
                Directory.Delete(_tempRoot, true);
        }

        [TestMethod]
        public void Walk_EmptyDirectory_ReturnsNoFiles()
        {
            var files = new List<ScannedFileInfo>(DirectoryWalker.Walk(_tempRoot, System.Threading.CancellationToken.None));
            Assert.AreEqual(0, files.Count);
        }

        [TestMethod]
        public void Walk_SingleFile_ReturnsFileInfo()
        {
            string filePath = Path.Combine(_tempRoot, "test.png");
            File.WriteAllBytes(filePath, new byte[] { 0x89, 0x50, 0x4e, 0x47 });
            
            var files = new List<ScannedFileInfo>(DirectoryWalker.Walk(_tempRoot, System.Threading.CancellationToken.None));
            Assert.AreEqual(1, files.Count);
            Assert.AreEqual(filePath, files[0].FullPath);
            Assert.AreEqual(".png", files[0].ExtensionLower);
            Assert.AreEqual(4L, files[0].Length);
        }

        [TestMethod]
        public void Walk_NestedDirectory_ReturnsAllFiles()
        {
            string subDir = Path.Combine(_tempRoot, "sub");
            Directory.CreateDirectory(subDir);
            File.WriteAllBytes(Path.Combine(_tempRoot, "a.png"), new byte[1]);
            File.WriteAllBytes(Path.Combine(subDir, "b.jpg"), new byte[2]);
            
            var files = new List<ScannedFileInfo>(DirectoryWalker.Walk(_tempRoot, System.Threading.CancellationToken.None));
            Assert.AreEqual(2, files.Count);
        }

        [TestMethod]
        public void Walk_SkipsExtractedFolder()
        {
            string extractedDir = Path.Combine(_tempRoot, "extracted");
            Directory.CreateDirectory(extractedDir);
            File.WriteAllBytes(Path.Combine(extractedDir, "should_skip.png"), new byte[1]);
            File.WriteAllBytes(Path.Combine(_tempRoot, "should_keep.png"), new byte[1]);
            
            var files = new List<ScannedFileInfo>(DirectoryWalker.Walk(_tempRoot, System.Threading.CancellationToken.None));
            Assert.AreEqual(1, files.Count);
            Assert.AreEqual("should_keep.png", Path.GetFileName(files[0].FullPath));
        }

        [TestMethod]
        public void Walk_SkipsGitFolder()
        {
            string gitDir = Path.Combine(_tempRoot, ".git");
            Directory.CreateDirectory(gitDir);
            File.WriteAllBytes(Path.Combine(gitDir, "config"), new byte[1]);
            File.WriteAllBytes(Path.Combine(_tempRoot, "keep.png"), new byte[1]);
            
            var files = new List<ScannedFileInfo>(DirectoryWalker.Walk(_tempRoot, System.Threading.CancellationToken.None));
            Assert.AreEqual(1, files.Count);
            Assert.AreEqual("keep.png", Path.GetFileName(files[0].FullPath));
        }

        [TestMethod]
        public void ScanFiles_EmptyDirectory_ReturnsEmptyResult()
        {
            var result = GalleryIndexer.ScanFiles(_tempRoot, System.Threading.CancellationToken.None);
            Assert.IsNotNull(result);
            Assert.AreEqual(0, result.Files.Count);
            Assert.AreEqual(0, result.SkippedCount);
        }

        [TestMethod]
        public void ScanFiles_PngFile_ReturnsPreviewableFile()
        {
            File.WriteAllBytes(Path.Combine(_tempRoot, "test.png"), new byte[100]);
            
            var result = GalleryIndexer.ScanFiles(_tempRoot, System.Threading.CancellationToken.None);
            Assert.AreEqual(1, result.Files.Count);
            Assert.AreEqual(0, result.SkippedCount);
            Assert.AreEqual(".png", result.Files[0].Extension);
            Assert.AreEqual(FileKind.Image, result.Files[0].Kind);
        }

        [TestMethod]
        public void ScanFiles_TxtFile_ReturnsSkippedCount()
        {
            File.WriteAllText(Path.Combine(_tempRoot, "readme.txt"), "hello");
            
            var result = GalleryIndexer.ScanFiles(_tempRoot, System.Threading.CancellationToken.None);
            Assert.AreEqual(0, result.Files.Count);
            Assert.AreEqual(1, result.SkippedCount);
            Assert.IsTrue(result.SkippedExtensions.ContainsKey(".txt"));
        }

        [TestMethod]
        public void CreateGalleryFile_NonImageReturnsNull()
        {
            var file = GalleryIndexer.CreateGalleryFile(Path.Combine(_tempRoot, "test.txt"));
            Assert.IsNull(file);
        }

        [TestMethod]
        public void CreateGalleryFile_ImageFile_ReturnsGalleryFile()
        {
            string filePath = Path.Combine(_tempRoot, "test.png");
            File.WriteAllBytes(filePath, new byte[100]);
            
            var file = GalleryIndexer.CreateGalleryFile(filePath);
            Assert.IsNotNull(file);
            Assert.AreEqual(filePath, file.Path);
            Assert.AreEqual("test.png", file.Name);
            Assert.AreEqual(".png", file.Extension);
            Assert.AreEqual(FileKind.Image, file.Kind);
            Assert.AreEqual(100L, file.Size);
        }

        [TestMethod]
        public void IsClassicBitmap_Png_ReturnsTrue()
        {
            Assert.IsTrue(GalleryIndexer.IsClassicBitmap(".png"));
        }

        [TestMethod]
        public void IsClassicBitmap_Jpg_ReturnsTrue()
        {
            Assert.IsTrue(GalleryIndexer.IsClassicBitmap(".jpg"));
        }

        [TestMethod]
        public void IsClassicBitmap_Svg_ReturnsFalse()
        {
            Assert.IsFalse(GalleryIndexer.IsClassicBitmap(".svg"));
        }

        [TestMethod]
        public void TryReadImageDimensions_NonExistentFile_ReturnsEmpty()
        {
            var dims = GalleryIndexer.TryReadImageDimensions(Path.Combine(_tempRoot, "nonexistent.png"));
            Assert.AreEqual(0, dims.Width);
            Assert.AreEqual(0, dims.Height);
        }
    }
}
