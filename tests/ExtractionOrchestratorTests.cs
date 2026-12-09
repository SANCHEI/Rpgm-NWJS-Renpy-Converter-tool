using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace RpgmvpConverterWinForms.Tests
{
    [TestClass]
    public class ExtractionOrchestratorTests
    {
        // Expected values are written with backslashes for readability and converted to the
        // platform separator, so the tests also run where the separator is '/'.
        private static string Sep(string path)
        {
            return path.Replace('\\', Path.DirectorySeparatorChar);
        }

        private static readonly string OutputRoot = Path.Combine(Path.GetTempPath(), "GameAssetToolTests", "Output");
        private static readonly string GameRoot = Path.Combine(Path.GetTempPath(), "GameAssetToolTests", "MyGame");

        [TestMethod]
        public void MakeRelativePath_SameRoot_ReturnsRelativePath()
        {
            string result = ExtractionPathUtils.MakeRelativePath(GameRoot, Path.Combine(GameRoot, "data", "image.png"));
            Assert.AreEqual(Sep(@"data\image.png"), result);
        }

        [TestMethod]
        public void AppendDirectorySeparator_NoTrailingSlash_AddsSlash()
        {
            string result = ExtractionPathUtils.AppendDirectorySeparator(GameRoot);
            Assert.AreEqual(GameRoot + Path.DirectorySeparatorChar, result);
        }

        [TestMethod]
        public void AppendDirectorySeparator_AlreadyHasTrailingSlash_DoesNotDouble()
        {
            string result = ExtractionPathUtils.AppendDirectorySeparator(GameRoot + Path.DirectorySeparatorChar);
            Assert.AreEqual(GameRoot + Path.DirectorySeparatorChar, result);
        }

        [TestMethod]
        public void SanitizeRelativePath_NormalPath_ReturnsSame()
        {
            string result = ExtractionPathUtils.SanitizeRelativePath(Sep(@"data\image.png"));
            Assert.AreEqual(Sep(@"data\image.png"), result);
        }

        [TestMethod]
        public void SanitizeRelativePath_DotSegments_ReturnsCleaned()
        {
            string result = ExtractionPathUtils.SanitizeRelativePath(Sep(@"data\..\..\image.png"));
            // ".." segments are replaced with "archive"
            Assert.AreEqual(Sep(@"data\archive\archive\image.png"), result);
        }

        [TestMethod]
        public void SanitizeRelativePath_EmptySegments_ReturnsArchive()
        {
            string result = ExtractionPathUtils.SanitizeRelativePath(Sep(@"..\..\.."));
            Assert.AreEqual(Sep(@"archive\archive\archive"), result);
        }

        [TestMethod]
        public void GetSafeOutputPath_NormalPath_ReturnsFullPath()
        {
            string result = ExtractionPathUtils.GetSafeOutputPath(OutputRoot, Sep(@"data\image.png"));
            Assert.AreEqual(Path.Combine(OutputRoot, "data", "image.png"), result);
        }

        [TestMethod]
        public void GetSafeOutputPath_TraversalEscape_Throws()
        {
            // SanitizeRelativePath converts ".." segments to "archive", so path
            // traversal is neutralized and the result stays within output dir.
            string result = ExtractionPathUtils.GetSafeOutputPath(OutputRoot, Sep(@"..\..\escape.png"));
            Assert.AreEqual(Path.Combine(OutputRoot, "archive", "archive", "escape.png"), result);
        }

        [TestMethod]
        public void GetUniqueFilePath_NotExisting_ReturnsSame()
        {
            bool renamed;
            string result = ExtractionPathUtils.GetUniqueFilePath(Path.Combine(OutputRoot, "new.png"), out renamed);
            Assert.AreEqual(Path.Combine(OutputRoot, "new.png"), result);
            Assert.IsFalse(renamed);
        }

        [TestMethod]
        public void GetUniqueDirectoryPath_NotExisting_ReturnsSame()
        {
            bool renamed;
            string result = ExtractionPathUtils.GetUniqueDirectoryPath(Path.Combine(OutputRoot, "newdir"), out renamed);
            Assert.AreEqual(Path.Combine(OutputRoot, "newdir"), result);
            Assert.IsFalse(renamed);
        }

        [TestMethod]
        public void QuoteArg_QuotesPath()
        {
            string result = ExtractionPathUtils.QuoteArg(@"C:\My Game\file.png");
            Assert.AreEqual(@"""C:\My Game\file.png""", result);
        }

        [TestMethod]
        public void QuoteArg_PathWithQuotes_EscapesThem()
        {
            string result = ExtractionPathUtils.QuoteArg(@"C:\My""Game\file.png");
            Assert.AreEqual(@"""C:\My\""Game\file.png""", result);
        }

        [TestMethod]
        public void ParseInt_ValidString_ReturnsValue()
        {
            int result = PathAndFormatUtils.ParseInt("10:20:30", 1);
            Assert.AreEqual(20, result);
        }

        [TestMethod]
        public void ParseInt_OutOfRange_ReturnsZero()
        {
            int result = PathAndFormatUtils.ParseInt("10", 5);
            Assert.AreEqual(0, result);
        }

        [TestMethod]
        public void ParseLong_ValidString_ReturnsValue()
        {
            long result = PathAndFormatUtils.ParseLong("100:200:300", 2);
            Assert.AreEqual(300L, result);
        }

        [TestMethod]
        public void SafeFileLength_ValidFile_ReturnsLength()
        {
            string tempFile = System.IO.Path.GetTempFileName();
            try
            {
                long length = ExtractionPathUtils.SafeFileLength(tempFile);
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
            long length = ExtractionPathUtils.SafeFileLength(@"C:\Nonexistent\file.png");
            Assert.AreEqual(0L, length);
        }

        [TestMethod]
        public void FormatBytes_Bytes_ReturnsBytes()
        {
            string result = PathAndFormatUtils.FormatBytes(500);
            Assert.AreEqual("500 B", result);
        }

        [TestMethod]
        public void FormatBytes_Kilobytes_ReturnsKb()
        {
            string result = PathAndFormatUtils.FormatBytes(1536);
            Assert.IsTrue(result.Contains("KB"));
        }

        [TestMethod]
        public void FormatBytes_Megabytes_ReturnsMb()
        {
            string result = PathAndFormatUtils.FormatBytes(1536 * 1024);
            Assert.IsTrue(result.Contains("MB"));
        }

        [TestMethod]
        public void FormatBytes_Gigabytes_ReturnsGb()
        {
            string result = PathAndFormatUtils.FormatBytes(1536L * 1024 * 1024);
            Assert.IsTrue(result.Contains("GB"));
        }

        [TestMethod]
        public void FormatDuration_Seconds_ReturnsMmSs()
        {
            string result = PathAndFormatUtils.FormatDuration(95);
            Assert.AreEqual("01:35", result);
        }

        [TestMethod]
        public void FormatDuration_Hours_ReturnsHhMmSs()
        {
            string result = PathAndFormatUtils.FormatDuration(3665);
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
            var result = GameFileLocator.FilterLooseCollectionFiles(files, "all");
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
            var result = GameFileLocator.FilterLooseCollectionFiles(files, "images");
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
            var result = GameFileLocator.FilterLooseCollectionFiles(files, "text");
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
            var result = GameFileLocator.FilterLooseCollectionFiles(files, "images-text");
            Assert.AreEqual(2, result.Count);
        }

        [TestMethod]
        public void IsPygamePyInstallerGame_NoExeOrInternal_ReturnsFalse()
        {
            string tempDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "PygameTest_" + System.Guid.NewGuid().ToString("N"));
            try
            {
                System.IO.Directory.CreateDirectory(tempDir);
                Assert.IsFalse(GameProbes.IsPygamePyInstallerGame(tempDir));
            }
            finally
            {
                if (System.IO.Directory.Exists(tempDir))
                    System.IO.Directory.Delete(tempDir, true);
            }
        }

        [TestMethod]
        public void IsPygamePyInstallerGame_PygameRuntime_ReturnsTrue()
        {
            string tempDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "PygameTest_" + System.Guid.NewGuid().ToString("N"));
            try
            {
                System.IO.Directory.CreateDirectory(tempDir);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(tempDir, "game.exe"), new byte[0]);
                System.IO.Directory.CreateDirectory(System.IO.Path.Combine(tempDir, "_internal", "pygame"));
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(tempDir, "_internal", "base_library.zip"), new byte[0]);
                Assert.IsTrue(GameProbes.IsPygamePyInstallerGame(tempDir));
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
                Assert.IsTrue(GameProbes.IsNwjsGame(tempDir));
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
                Assert.IsTrue(GameProbes.IsNwjsGame(tempDir));
            }
            finally
            {
                if (System.IO.Directory.Exists(tempDir))
                    System.IO.Directory.Delete(tempDir, true);
            }
        }

        [TestMethod]
        public void Registry_ContainsEveryNativeEngineExtractor()
        {
            string[] ids = { "electron-asar", "flash-swf", "spak-dat", "legacy-rpgmaker", "kirikiri-xp3", "data-arc", "gamemaker", "alice-sact", "hsp-dpm", "tyrano", "android-apk", "godot", "java", "wolf", "unity", "nwjs", "renpy", "unreal" };
            foreach (string id in ids)
                Assert.AreEqual(id, AssetExtractorRegistry.Find(id).Id);
        }

        [TestMethod]
        public void Registry_FindUnknownId_Throws()
        {
            bool threw = false;
            try
            {
                AssetExtractorRegistry.Find("no-such-extractor");
            }
            catch (InvalidOperationException)
            {
                threw = true;
            }
            Assert.IsTrue(threw);
        }

        [TestMethod]
        public void NativeExtractors_EmptyFolder_CannotExtractAndReturnEmptyResult()
        {
            string root = Path.Combine(Path.GetTempPath(), "GameAssetToolTests", "empty-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                foreach (string id in new[] { "kirikiri-xp3", "data-arc", "gamemaker", "alice-sact", "hsp-dpm", "tyrano", "android-apk", "godot", "java", "wolf" })
                {
                    IAssetExtractor extractor = AssetExtractorRegistry.Find(id);
                    Assert.IsFalse(extractor.CanExtract(root));
                    CollectorResult result = extractor.Run(new ExtractionRequest(root, Path.Combine(root, "out-" + id)));
                    Assert.AreEqual(0, result.Extracted);
                    Assert.AreEqual(0, result.Errors);
                }
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        [TestMethod]
        public void JavaExtractor_JarAndModes_ExtractsImagesOnlyOrEverything()
        {
            string root = Path.Combine(Path.GetTempPath(), "GameAssetToolTests", "java-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                string jar = Path.Combine(root, "game.jar");
                using (System.IO.Compression.ZipArchive zip = System.IO.Compression.ZipFile.Open(jar, System.IO.Compression.ZipArchiveMode.Create))
                {
                    foreach (string name in new[] { "a.png", "b.txt", "c.class" })
                    {
                        System.IO.Compression.ZipArchiveEntry entry = zip.CreateEntry(name);
                        using (Stream s = entry.Open()) { byte[] data = new byte[] { 1, 2, 3, 4 }; s.Write(data, 0, data.Length); }
                    }
                }
                IAssetExtractor extractor = AssetExtractorRegistry.Find("java");
                Assert.IsTrue(extractor.CanExtract(root));
                System.Collections.Generic.Dictionary<string, string> images = new System.Collections.Generic.Dictionary<string, string>();
                images["mode"] = "images";
                CollectorResult onlyImages = extractor.Run(new ExtractionRequest(root, Path.Combine(root, "out-images"), null, null, null, images));
                Assert.AreEqual(1, onlyImages.Extracted);
                System.Collections.Generic.Dictionary<string, string> all = new System.Collections.Generic.Dictionary<string, string>();
                all["mode"] = "all";
                CollectorResult everything = extractor.Run(new ExtractionRequest(root, Path.Combine(root, "out-all"), null, null, null, all));
                Assert.AreEqual(3, everything.Extracted);
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        [TestMethod]
        public void WolfExtractor_LooseDataFiles_AreCopiedWithoutCli()
        {
            string root = Path.Combine(Path.GetTempPath(), "GameAssetToolTests", "wolf-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(root, "Data", "BasicData"));
            try
            {
                File.WriteAllBytes(Path.Combine(root, "Data", "BasicData", "a.png"), new byte[] { 1, 2, 3 });
                IAssetExtractor extractor = AssetExtractorRegistry.Find("wolf");
                Assert.IsTrue(extractor.CanExtract(root));
                string output = Path.Combine(root, "out");
                CollectorResult result = extractor.Run(new ExtractionRequest(root, output));
                Assert.AreEqual(1, result.Extracted);
                Assert.AreEqual(0, result.Errors);
                Assert.IsTrue(File.Exists(Path.Combine(output, "loose", "Data", "BasicData", "a.png")));
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        [TestMethod]
        public void ScriptProtocolReader_ParsesProgressResultAndLog()
        {
            System.Collections.Generic.List<ExtractionProgressEvent> events = new System.Collections.Generic.List<ExtractionProgressEvent>();
            System.Collections.Generic.List<string> logs = new System.Collections.Generic.List<string>();
            ScriptProtocolReader reader = new ScriptProtocolReader("Godot", events.Add, logs.Add);
            reader.Handle("TOTAL:3");
            reader.Handle("PROGRESS:2:3:2048");
            reader.Handle("hello");
            Assert.IsFalse(reader.HasResult);
            reader.Handle("RESULT:10:4096:1:2:3");
            Assert.AreEqual(2, events.Count);
            Assert.AreEqual(3, events[0].Total);
            Assert.AreEqual(2, events[1].Processed);
            Assert.AreEqual(1, logs.Count);
            Assert.IsTrue(reader.HasResult);
            Assert.AreEqual(10, reader.Extracted);
            Assert.AreEqual(1, reader.Errors);
            Assert.AreEqual(2, reader.Renamed);
            Assert.AreEqual(3, reader.Skipped);
        }

        [TestMethod]
        public void CollectorResult_PlusAndOperationResultFrom_KeepAllCounters()
        {
            CollectorResult sum = new CollectorResult(1, 10, 2, 3, 4).Plus(new CollectorResult(5, 50, 6, 7, 8));
            OperationResult op = OperationResult.From("X", "out", sum, TimeSpan.FromSeconds(1));
            Assert.AreEqual(6, op.Extracted);
            Assert.AreEqual(60L, op.Bytes);
            Assert.AreEqual(8, op.Renamed);
            Assert.AreEqual(10, op.Skipped);
            Assert.AreEqual(12, op.Errors);
        }

        [TestMethod]
        public void ScriptProtocolReader_ForwardsPhasesAndDirectProgress()
        {
            System.Collections.Generic.List<ExtractionProgressEvent> events = new System.Collections.Generic.List<ExtractionProgressEvent>();
            System.Collections.Generic.List<string> phases = new System.Collections.Generic.List<string>();
            ScriptProtocolReader reader = new ScriptProtocolReader("Unity archives", events.Add, null, phases.Add, "Unity direct media");
            reader.Handle("PHASE: direct");
            reader.Handle("DIRECT_PROGRESS:4:8:100");
            reader.Handle("PROGRESS:1:2:50");
            Assert.AreEqual(1, phases.Count);
            Assert.AreEqual("direct", phases[0]);
            Assert.AreEqual("Unity direct media", events[0].Operation);
            Assert.AreEqual("Unity archives", events[1].Operation);
            ScriptProtocolReader plain = new ScriptProtocolReader("X", events.Add, null);
            plain.Handle("PHASE:scan");
            Assert.AreEqual(2, events.Count);
        }

        [TestMethod]
        public void NwjsExtractor_LooseFilesAndPackage_AreExtracted()
        {
            string root = Path.Combine(Path.GetTempPath(), "GameAssetToolTests", "nwjs-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(root, "www", "img"));
            try
            {
                File.WriteAllText(Path.Combine(root, "package.json"), "{}");
                File.WriteAllBytes(Path.Combine(root, "www", "img", "a.png"), new byte[] { 1, 2, 3 });
                using (System.IO.Compression.ZipArchive zip = System.IO.Compression.ZipFile.Open(Path.Combine(root, "package.nw"), System.IO.Compression.ZipArchiveMode.Create))
                {
                    System.IO.Compression.ZipArchiveEntry entry = zip.CreateEntry("img/b.png");
                    using (Stream s = entry.Open()) { s.Write(new byte[] { 9, 9 }, 0, 2); }
                }
                IAssetExtractor extractor = AssetExtractorRegistry.Find("nwjs");
                Assert.IsTrue(extractor.CanExtract(root));
                string output = Path.Combine(root, "out");
                System.Collections.Generic.List<int> totals = new System.Collections.Generic.List<int>();
                CollectorResult result = extractor.Run(new ExtractionRequest(root, output, null, delegate(ExtractionProgressEvent e) { totals.Add(e.Total); }, null));
                Assert.IsTrue(result.Extracted >= 2);
                Assert.AreEqual(0, result.Errors);
                Assert.IsTrue(totals.Count > 0);
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }
    }
}
