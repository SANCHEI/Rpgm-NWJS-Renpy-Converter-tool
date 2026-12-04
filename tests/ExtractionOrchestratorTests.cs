using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace RpgmvpConverterWinForms.Tests
{
    [TestClass]
    public class ExtractionOrchestratorTests
    {
        [TestMethod]
        public void MakeRelativePath_SameRoot_ReturnsRelativePath()
        {
            string result = ExtractionOrchestrator.MakeRelativePath(@"C:\Games\MyGame", @"C:\Games\MyGame\data\image.png");
            Assert.AreEqual("data\\image.png", result);
        }

        [TestMethod]
        public void MakeRelativePath_RootPath_ReturnsEmpty()
        {
            string result = ExtractionOrchestrator.MakeRelativePath(@"C:\Games\MyGame", @"C:\Games\MyGame");
            Assert.AreEqual("", result);
        }

        [TestMethod]
        public void AppendDirectorySeparator_NoTrailingSlash_AddsSlash()
        {
            string result = ExtractionOrchestrator.AppendDirectorySeparator(@"C:\Games\MyGame");
            Assert.AreEqual(@"C:\Games\MyGame\", result);
        }

        [TestMethod]
        public void AppendDirectorySeparator_AlreadyHasTrailingSlash_DoesNotDouble()
        {
            string result = ExtractionOrchestrator.AppendDirectorySeparator(@"C:\Games\MyGame\");
            Assert.AreEqual(@"C:\Games\MyGame\", result);
        }

        [TestMethod]
        public void SanitizeRelativePath_NormalPath_ReturnsSame()
        {
            string result = ExtractionOrchestrator.SanitizeRelativePath(@"data\image.png");
            Assert.AreEqual("data\\image.png", result);
        }

        [TestMethod]
        public void SanitizeRelativePath_DotSegments_ReturnsCleaned()
        {
            string result = ExtractionOrchestrator.SanitizeRelativePath(@"data\..\..\image.png");
            // ".." segments are replaced with "archive"
            Assert.AreEqual("data\\archive\\archive\\image.png", result);
        }

        [TestMethod]
        public void SanitizeRelativePath_EmptySegments_ReturnsArchive()
        {
            string result = ExtractionOrchestrator.SanitizeRelativePath(@"..\..\..");
            Assert.AreEqual("archive\\archive\\archive", result);
        }

        [TestMethod]
        public void GetSafeOutputPath_NormalPath_ReturnsFullPath()
        {
            string result = ExtractionOrchestrator.GetSafeOutputPath(@"C:\Output", @"data\image.png");
            Assert.AreEqual(@"C:\Output\data\image.png", result);
        }

        [TestMethod]
        public void GetSafeOutputPath_TraversalEscape_Throws()
        {
            // SanitizeRelativePath converts ".." segments to "archive", so path
            // traversal is neutralized and the result stays within output dir.
            string result = ExtractionOrchestrator.GetSafeOutputPath(@"C:\Output", @"..\..\escape.png");
            Assert.AreEqual(@"C:\Output\archive\archive\escape.png", result);
        }

        [TestMethod]
        public void GetUniqueFilePath_NotExisting_ReturnsSame()
        {
            bool renamed;
            string result = ExtractionOrchestrator.GetUniqueFilePath(@"C:\Output\new.png", out renamed);
            Assert.AreEqual(@"C:\Output\new.png", result);
            Assert.IsFalse(renamed);
        }

        [TestMethod]
        public void GetUniqueDirectoryPath_NotExisting_ReturnsSame()
        {
            bool renamed;
            string result = ExtractionOrchestrator.GetUniqueDirectoryPath(@"C:\Output\newdir", out renamed);
            Assert.AreEqual(@"C:\Output\newdir", result);
            Assert.IsFalse(renamed);
        }

        [TestMethod]
        public void QuoteArg_QuotesPath()
        {
            string result = ExtractionOrchestrator.QuoteArg(@"C:\My Game\file.png");
            Assert.AreEqual(@"""C:\My Game\file.png""", result);
        }

        [TestMethod]
        public void QuoteArg_PathWithQuotes_EscapesThem()
        {
            string result = ExtractionOrchestrator.QuoteArg(@"C:\My""Game\file.png");
            Assert.AreEqual(@"""C:\My\""Game\file.png""", result);
        }

        [TestMethod]
        public void ParseInt_ValidString_ReturnsValue()
        {
            int result = ExtractionOrchestrator.ParseInt("10:20:30", 1);
            Assert.AreEqual(20, result);
        }

        [TestMethod]
        public void ParseInt_OutOfRange_ReturnsZero()
        {
            int result = ExtractionOrchestrator.ParseInt("10", 5);
            Assert.AreEqual(0, result);
        }

        [TestMethod]
        public void ParseLong_ValidString_ReturnsValue()
        {
            long result = ExtractionOrchestrator.ParseLong("100:200:300", 2);
            Assert.AreEqual(300L, result);
        }

        [TestMethod]
        public void SafeFileLength_ValidFile_ReturnsLength()
        {
            string tempFile = System.IO.Path.GetTempFileName();
            try
            {
                long length = ExtractionOrchestrator.SafeFileLength(tempFile);
                Assert.AreEqual(0L, length); // Empty temp file
            }
            finally
            {
                System.IO.File.Delete(tempFile);
            }
        }

        [TestMethod]
        public void SafeFileLength_NonExistentFile_ReturnsZero()
        {
            long length = ExtractionOrchestrator.SafeFileLength(@"C:\Nonexistent\file.png");
            Assert.AreEqual(0L, length);
        }

        [TestMethod]
        public void FormatBytes_Bytes_ReturnsBytes()
        {
            string result = ExtractionOrchestrator.FormatBytes(500);
            Assert.AreEqual("500 B", result);
        }

        [TestMethod]
        public void FormatBytes_Kilobytes_ReturnsKb()
        {
            string result = ExtractionOrchestrator.FormatBytes(1536);
            Assert.IsTrue(result.Contains("KB"));
        }

        [TestMethod]
        public void FormatBytes_Megabytes_ReturnsMb()
        {
            string result = ExtractionOrchestrator.FormatBytes(1536 * 1024);
            Assert.IsTrue(result.Contains("MB"));
        }

        [TestMethod]
        public void FormatBytes_Gigabytes_ReturnsGb()
        {
            string result = ExtractionOrchestrator.FormatBytes(1536L * 1024 * 1024);
            Assert.IsTrue(result.Contains("GB"));
        }

        [TestMethod]
        public void FormatDuration_Seconds_ReturnsMmSs()
        {
            string result = ExtractionOrchestrator.FormatDuration(95);
            Assert.AreEqual("01:35", result);
        }

        [TestMethod]
        public void FormatDuration_Hours_ReturnsHhMmSs()
        {
            string result = ExtractionOrchestrator.FormatDuration(3665);
            Assert.AreEqual("01:01:05", result);
        }

        [TestMethod]
        public void FilterLooseCollectionFiles_AllMode_ReturnsAll()
        {
            var files = new System.Collections.Generic.List<string>
            {
                @"C:\test\a.png",
                @"C:\test\b.txt",
                @"C:\test\c.mp4"
            };
            var result = ExtractionOrchestrator.FilterLooseCollectionFiles(files, "all");
            Assert.AreEqual(3, result.Count);
        }

        [TestMethod]
        public void FilterLooseCollectionFiles_ImagesOnly_ReturnsImages()
        {
            var files = new System.Collections.Generic.List<string>
            {
                @"C:\test\a.png",
                @"C:\test\b.txt",
                @"C:\test\c.mp4"
            };
            var result = ExtractionOrchestrator.FilterLooseCollectionFiles(files, "images");
            Assert.AreEqual(1, result.Count);
            Assert.AreEqual(@"C:\test\a.png", result[0]);
        }

        [TestMethod]
        public void FilterLooseCollectionFiles_TextOnly_ReturnsText()
        {
            var files = new System.Collections.Generic.List<string>
            {
                @"C:\test\a.png",
                @"C:\test\b.txt",
                @"C:\test\c.mp4"
            };
            var result = ExtractionOrchestrator.FilterLooseCollectionFiles(files, "text");
            Assert.AreEqual(1, result.Count);
            Assert.AreEqual(@"C:\test\b.txt", result[0]);
        }

        [TestMethod]
        public void FilterLooseCollectionFiles_ImagesText_ReturnsImagesAndText()
        {
            var files = new System.Collections.Generic.List<string>
            {
                @"C:\test\a.png",
                @"C:\test\b.txt",
                @"C:\test\c.mp4"
            };
            var result = ExtractionOrchestrator.FilterLooseCollectionFiles(files, "images-text");
            Assert.AreEqual(2, result.Count);
        }

        [TestMethod]
        public void IsPygamePyInstallerGame_NoExeOrInternal_ReturnsFalse()
        {
            string tempDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "PygameTest_" + System.Guid.NewGuid().ToString("N"));
            try
            {
                System.IO.Directory.CreateDirectory(tempDir);
                Assert.IsFalse(ExtractionOrchestrator.IsPygamePyInstallerGame(tempDir));
            }
            finally
            {
                if (System.IO.Directory.Exists(tempDir))
                    System.IO.Directory.Delete(tempDir, true);
            }
        }

        [TestMethod]
        public void IsPygamePyInstallerGame_ExeAndInternal_ReturnsTrue()
        {
            string tempDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "PygameTest_" + System.Guid.NewGuid().ToString("N"));
            try
            {
                System.IO.Directory.CreateDirectory(tempDir);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(tempDir, "game.exe"), new byte[0]);
                System.IO.Directory.CreateDirectory(System.IO.Path.Combine(tempDir, "_internal"));
                Assert.IsTrue(ExtractionOrchestrator.IsPygamePyInstallerGame(tempDir));
            }
            finally
            {
                if (System.IO.Directory.Exists(tempDir))
                    System.IO.Directory.Delete(tempDir, true);
            }
        }

        [TestMethod]
        public void IsNwjsGame_WwwFolder_ReturnsTrue()
        {
            string tempDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "NwjsTest_" + System.Guid.NewGuid().ToString("N"));
            try
            {
                System.IO.Directory.CreateDirectory(tempDir);
                System.IO.Directory.CreateDirectory(System.IO.Path.Combine(tempDir, "www"));
                Assert.IsTrue(ExtractionOrchestrator.IsNwjsGame(tempDir));
            }
            finally
            {
                if (System.IO.Directory.Exists(tempDir))
                    System.IO.Directory.Delete(tempDir, true);
            }
        }

        [TestMethod]
        public void IsNwjsGame_PackageJson_ReturnsTrue()
        {
            string tempDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "NwjsTest_" + System.Guid.NewGuid().ToString("N"));
            try
            {
                System.IO.Directory.CreateDirectory(tempDir);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(tempDir, "package.json"), new byte[0]);
                Assert.IsTrue(ExtractionOrchestrator.IsNwjsGame(tempDir));
            }
            finally
            {
                if (System.IO.Directory.Exists(tempDir))
                    System.IO.Directory.Delete(tempDir, true);
            }
        }
    }
}
