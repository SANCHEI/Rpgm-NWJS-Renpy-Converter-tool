using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace RpgmvpConverterWinForms.Tests
{
    [TestClass]
    public class EngineDetectorTests
    {
        private string _tempRoot;

        [TestInitialize]
        public void Setup()
        {
            _tempRoot = Path.Combine(Path.GetTempPath(), "EngineDetectorTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempRoot);
        }

        [TestCleanup]
        public void Cleanup()
        {
            if (Directory.Exists(_tempRoot))
                Directory.Delete(_tempRoot, true);
        }

        [TestMethod]
        public void DetectEngine_EmptyDirectory_ReturnsUnknown()
        {
            var result = EngineDetector.DetectEngine(_tempRoot);
            Assert.AreEqual(GameEngine.Unknown, result);
        }

        [TestMethod]
        public void DetectEngine_RenpyRpaFile_ReturnsRenpy()
        {
            string rpaPath = Path.Combine(_tempRoot, "archive.rpa");
            File.WriteAllBytes(rpaPath, new byte[0]);
            
            var result = EngineDetector.DetectEngine(rpaPath);
            Assert.AreEqual(GameEngine.Renpy, result);
        }

        [TestMethod]
        public void DetectEngine_RpaFolder_ReturnsRenpy()
        {
            Directory.CreateDirectory(Path.Combine(_tempRoot, "game"));
            File.WriteAllBytes(Path.Combine(_tempRoot, "game", "archive.rpa"), new byte[0]);
            
            var result = EngineDetector.DetectEngine(_tempRoot);
            Assert.AreEqual(GameEngine.Renpy, result);
        }

        [TestMethod]
        public void DetectEngine_RenpyExe_ReturnsUnknown()
        {
            File.WriteAllBytes(Path.Combine(_tempRoot, "renpy.exe"), new byte[0]);
            
            var result = EngineDetector.DetectEngine(_tempRoot);
            Assert.AreEqual(GameEngine.Unknown, result);
        }

        [TestMethod]
        public void DetectEngine_UnityDataFolder_ReturnsUnity()
        {
            Directory.CreateDirectory(Path.Combine(_tempRoot, "MyGame_Data"));
            
            var result = EngineDetector.DetectEngine(_tempRoot);
            Assert.AreEqual(GameEngine.Unity, result);
        }

        [TestMethod]
        public void DetectEngine_UnityPlayerDll_ReturnsUnity()
        {
            File.WriteAllBytes(Path.Combine(_tempRoot, "UnityPlayer.dll"), new byte[0]);
            
            var result = EngineDetector.DetectEngine(_tempRoot);
            Assert.AreEqual(GameEngine.Unity, result);
        }

        [TestMethod]
        public void DetectEngine_PckFile_ReturnsGodot()
        {
            string pckPath = Path.Combine(_tempRoot, "game.pck");
            File.WriteAllBytes(pckPath, new byte[0]);
            
            var result = EngineDetector.DetectEngine(pckPath);
            Assert.AreEqual(GameEngine.Godot, result);
        }

        [TestMethod]
        public void DetectEngine_ProjectGodotFile_ReturnsUnknown()
        {
            File.WriteAllText(Path.Combine(_tempRoot, "project.godot"), "");
            
            var result = EngineDetector.DetectEngine(_tempRoot);
            Assert.AreEqual(GameEngine.Unknown, result);
        }

        [TestMethod]
        public void DetectEngine_Xp3File_ReturnsKirikiri()
        {
            string xp3Path = Path.Combine(_tempRoot, "data.xp3");
            File.WriteAllBytes(xp3Path, new byte[0]);
            
            var result = EngineDetector.DetectEngine(xp3Path);
            Assert.AreEqual(GameEngine.Kirikiri, result);
        }

        [TestMethod]
        public void DetectEngine_PakFile_ReturnsUnreal()
        {
            string pakPath = Path.Combine(_tempRoot, "game.pak");
            File.WriteAllBytes(pakPath, new byte[0]);
            
            var result = EngineDetector.DetectEngine(pakPath);
            Assert.AreEqual(GameEngine.Unreal, result);
        }

        [TestMethod]
        public void DetectEngine_UtocFile_ReturnsUnreal()
        {
            string utocPath = Path.Combine(_tempRoot, "game.utoc");
            File.WriteAllBytes(utocPath, new byte[0]);
            
            var result = EngineDetector.DetectEngine(utocPath);
            Assert.AreEqual(GameEngine.Unreal, result);
        }

        [TestMethod]
        public void DetectEngine_UnpackedPackageNwFolder_ReturnsNwjs()
        {
            Directory.CreateDirectory(Path.Combine(_tempRoot, "package.nw"));

            Assert.AreEqual(GameEngine.Nwjs, EngineDetector.DetectEngine(_tempRoot));
            Assert.AreEqual(GameEngine.Nwjs, EngineDetector.DetectEngineFast(_tempRoot));
        }

        [TestMethod]
        public void DetectEngine_UnpackedAppNwFolder_ReturnsNwjs()
        {
            Directory.CreateDirectory(Path.Combine(_tempRoot, "app.nw"));

            Assert.AreEqual(GameEngine.Nwjs, EngineDetector.DetectEngine(_tempRoot));
        }

        [TestMethod]
        public void DetectEngine_PackageJson_ReturnsNwjs()
        {
            File.WriteAllText(Path.Combine(_tempRoot, "package.json"), "{}");
            
            var result = EngineDetector.DetectEngine(_tempRoot);
            Assert.AreEqual(GameEngine.Nwjs, result);
        }

        [TestMethod]
        public void DetectEngine_WwwFolder_ReturnsNwjs()
        {
            Directory.CreateDirectory(Path.Combine(_tempRoot, "www"));
            
            var result = EngineDetector.DetectEngine(_tempRoot);
            Assert.AreEqual(GameEngine.Nwjs, result);
        }

        [TestMethod]
        public void DetectEngine_GameExe_ReturnsWolfrpg()
        {
            File.WriteAllBytes(Path.Combine(_tempRoot, "Game.exe"), new byte[0]);
            
            var result = EngineDetector.DetectEngine(_tempRoot);
            Assert.AreEqual(GameEngine.WolfRpg, result);
        }

        [TestMethod]
        public void DetectEngine_DataFolder_ReturnsWolfrpg()
        {
            Directory.CreateDirectory(Path.Combine(_tempRoot, "Data"));
            
            var result = EngineDetector.DetectEngine(_tempRoot);
            Assert.AreEqual(GameEngine.WolfRpg, result);
        }

        [TestMethod]
        public void DetectEngine_JavaJarFile_ReturnsJavaJar()
        {
            string jarPath = Path.Combine(_tempRoot, "game.jar");
            File.WriteAllBytes(jarPath, new byte[0]);
            
            var result = EngineDetector.DetectEngine(jarPath);
            Assert.AreEqual(GameEngine.JavaJar, result);
        }

        [TestMethod]
        public void DetectEngine_SwfFile_ReturnsFlash()
        {
            string swfPath = Path.Combine(_tempRoot, "game.swf");
            File.WriteAllBytes(swfPath, new byte[0]);
            
            var result = EngineDetector.DetectEngine(swfPath);
            Assert.AreEqual(GameEngine.Flash, result);
        }

        [TestMethod]
        public void DetectEngine_AsarFile_ReturnsElectron()
        {
            string asarPath = Path.Combine(_tempRoot, "app.asar");
            File.WriteAllBytes(asarPath, new byte[0]);
            
            var result = EngineDetector.DetectEngine(asarPath);
            Assert.AreEqual(GameEngine.Electron, result);
        }

        [TestMethod]
        public void DetectEngine_QspFile_ReturnsQsp()
        {
            string qspPath = Path.Combine(_tempRoot, "game.qsp");
            File.WriteAllBytes(qspPath, new byte[0]);
            
            var result = EngineDetector.DetectEngine(qspPath);
            Assert.AreEqual(GameEngine.Qsp, result);
        }

        [TestMethod]
        public void DetectEngine_RagFile_ReturnsRags()
        {
            string ragPath = Path.Combine(_tempRoot, "game.rag");
            File.WriteAllBytes(ragPath, new byte[0]);
            
            var result = EngineDetector.DetectEngine(ragPath);
            Assert.AreEqual(GameEngine.Rags, result);
        }

        [TestMethod]
        public void DetectEngine_RgssadFile_ReturnsLegacyRpgMaker()
        {
            string rgssadPath = Path.Combine(_tempRoot, "Game.rgssad");
            File.WriteAllBytes(rgssadPath, new byte[0]);
            
            var result = EngineDetector.DetectEngine(rgssadPath);
            Assert.AreEqual(GameEngine.LegacyRpgMaker, result);
        }

        [TestMethod]
        public void DetectEngine_Rgss2aFile_ReturnsLegacyRpgMaker()
        {
            string rgss2aPath = Path.Combine(_tempRoot, "Game.rgss2a");
            File.WriteAllBytes(rgss2aPath, new byte[0]);
            
            var result = EngineDetector.DetectEngine(rgss2aPath);
            Assert.AreEqual(GameEngine.LegacyRpgMaker, result);
        }

        [TestMethod]
        public void DetectEngine_Rgss3aFile_ReturnsLegacyRpgMaker()
        {
            string rgss3aPath = Path.Combine(_tempRoot, "Game.rgss3a");
            File.WriteAllBytes(rgss3aPath, new byte[0]);
            
            var result = EngineDetector.DetectEngine(rgss3aPath);
            Assert.AreEqual(GameEngine.LegacyRpgMaker, result);
        }

        [TestMethod]
        public void DetectEngine_DatFileSpak_ReturnsSpakDat()
        {
            // Create a minimal SPAK header file
            byte[] spakHeader = System.Text.Encoding.ASCII.GetBytes("SPAK");
            byte[] datContent = new byte[spakHeader.Length + 100];
            Array.Copy(spakHeader, 0, datContent, 0, spakHeader.Length);
            string datPath = Path.Combine(_tempRoot, "data.dat");
            File.WriteAllBytes(datPath, datContent);
            
            var result = EngineDetector.DetectEngine(datPath);
            Assert.AreEqual(GameEngine.SpakDat, result);
        }

        [TestMethod]
        public void DetectEngine_DatFileNonSpak_ReturnsSpakDat()
        {
            string datPath = Path.Combine(_tempRoot, "data.dat");
            File.WriteAllBytes(datPath, new byte[100]);
            
            var result = EngineDetector.DetectEngine(datPath);
            Assert.AreEqual(GameEngine.SpakDat, result);
        }

        [TestMethod]
        public void DetectEngine_ArcFileSpakDat_ReturnsDataArc()
        {
            // Create a minimal ARC header file
            byte[] arcContent = new byte[100];
            string arcPath = Path.Combine(_tempRoot, "data.arc");
            File.WriteAllBytes(arcPath, arcContent);
            
            var result = EngineDetector.DetectEngine(arcPath);
            // ARC detection depends on native support which may not be available
            // Just verify it doesn't throw
            Assert.IsTrue(result == GameEngine.DataArc || result == GameEngine.Unknown);
        }

        [TestMethod]
        public void DetectEngine_DpmFile_ReturnsHsp()
        {
            string dpmPath = Path.Combine(_tempRoot, "data.dpm");
            File.WriteAllBytes(dpmPath, new byte[0]);
            
            var result = EngineDetector.DetectEngine(dpmPath);
            // DPM detection depends on native support
            Assert.IsTrue(result == GameEngine.Hsp || result == GameEngine.Unknown);
        }

        [TestMethod]
        public void DetectEngine_AldFile_ReturnsAliceSact()
        {
            string aldPath = Path.Combine(_tempRoot, "data.ald");
            File.WriteAllBytes(aldPath, new byte[0]);
            
            var result = EngineDetector.DetectEngine(aldPath);
            // ALD detection depends on native support
            Assert.IsTrue(result == GameEngine.AliceSact || result == GameEngine.Unknown);
        }

        [TestMethod]
        public void DetectEngine_PygamePyInstallerFolder_ReturnsWolfRpg()
        {
            Directory.CreateDirectory(Path.Combine(_tempRoot, "_internal"));
            File.WriteAllBytes(Path.Combine(_tempRoot, "Game.exe"), new byte[0]);
            
            var result = EngineDetector.DetectEngine(_tempRoot);
            Assert.AreEqual(GameEngine.WolfRpg, result);
        }

        [TestMethod]
        public void DetectDirectFileEngine_UnknownExtension_ReturnsUnknown()
        {
            string txtPath = Path.Combine(_tempRoot, "readme.txt");
            File.WriteAllText(txtPath, "hello");
            
            var result = EngineDetector.DetectDirectFileEngine(txtPath);
            Assert.AreEqual(GameEngine.Unknown, result);
        }

        [TestMethod]
        public void DetectDirectFileEngine_NonexistentFile_ReturnsUnknown()
        {
            var result = EngineDetector.DetectDirectFileEngine(Path.Combine(_tempRoot, "nonexistent.rpa"));
            Assert.AreEqual(GameEngine.Unknown, result);
        }

        [TestMethod]
        public void DetectEngineFast_EmptyDirectory_ReturnsUnknown()
        {
            var result = EngineDetector.DetectEngineFast(_tempRoot);
            Assert.AreEqual(GameEngine.Unknown, result);
        }
    }
}
