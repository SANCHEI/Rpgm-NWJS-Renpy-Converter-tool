using System;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace RpgmvpConverterWinForms.Tests
{
    [TestClass]
    public class CliTests
    {
        private static string MakeNwjsGame(string root)
        {
            Directory.CreateDirectory(Path.Combine(root, "www", "img"));
            File.WriteAllText(Path.Combine(root, "package.json"), "{}");
            File.WriteAllBytes(Path.Combine(root, "www", "img", "a.png"), new byte[] { 1, 2, 3 });
            return root;
        }

        private static string Temp(string name)
        {
            return Path.Combine(Path.GetTempPath(), "GameAssetToolTests", "cli-" + name + "-" + Guid.NewGuid().ToString("N"));
        }

        private static int Run(string[] args, out string output, out string error)
        {
            StringWriter o = new StringWriter();
            StringWriter e = new StringWriter();
            int code = CliRunner.Run(new[] { CliRunner.Flag }.Concat(args).ToArray(), o, e, null);
            output = o.ToString();
            error = e.ToString();
            return code;
        }

        [TestMethod]
        public void IsCliInvocation_OnlyForFirstArgument()
        {
            Assert.IsTrue(CliRunner.IsCliInvocation(new[] { "--cli", "list" }));
            Assert.IsFalse(CliRunner.IsCliInvocation(new[] { "C:\\Game" }));
            Assert.IsFalse(CliRunner.IsCliInvocation(new string[0]));
        }

        [TestMethod]
        public void NoCommand_PrintsUsageWithExitCode2()
        {
            string o, e;
            Assert.AreEqual(2, Run(new string[0], out o, out e));
            Assert.IsTrue(o.Contains("extract"));
        }

        [TestMethod]
        public void List_ContainsRegisteredEnginesAndRpgMaker()
        {
            string o, e;
            Assert.AreEqual(0, Run(new[] { "list" }, out o, out e));
            Assert.IsTrue(o.Contains("rpgmaker-mvmz"));
            foreach (string id in new[] { "renpy", "unity", "godot", "wolf", "nwjs", "java" })
                Assert.IsTrue(o.Contains(id + "\t"));
            foreach (string line in o.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string id = line.Split('\t')[0].Trim();
                if (id != "rpgmaker-mvmz") Assert.IsNotNull(AssetExtractorRegistry.Find(id));
            }
        }

        [TestMethod]
        public void Extract_NwjsGame_WritesFilesAndJsonReport()
        {
            string root = MakeNwjsGame(Temp("extract"));
            try
            {
                string output = Path.Combine(root, "out");
                string json = Path.Combine(root, "report.json");
                string o, e;
                int code = Run(new[] { "extract", root, "-o", output, "--json", json }, out o, out e);
                Assert.AreEqual(0, code);
                Assert.IsTrue(File.Exists(Path.Combine(output, "loose", "www", "img", "a.png")));
                Assert.IsTrue(o.Contains("Status:    ok"));
                string text = File.ReadAllText(json);
                Assert.IsTrue(text.Contains("\"status\":\"ok\""));
                Assert.IsTrue(File.Exists(Path.Combine(output, "cli_report.json")));
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        [TestMethod]
        public void Extract_MissingInput_ReturnsExitCode3()
        {
            string o, e;
            Assert.AreEqual(3, Run(new[] { "extract", Path.Combine(Temp("missing"), "nope") }, out o, out e));
            Assert.IsTrue(o.Contains("Input not found"));
        }

        [TestMethod]
        public void Extract_UnknownEngineId_FailsWithMessage()
        {
            string root = MakeNwjsGame(Temp("badengine"));
            try
            {
                string o, e;
                int code = Run(new[] { "extract", root, "--engine", "does-not-exist", "-o", Path.Combine(root, "out") }, out o, out e);
                Assert.AreEqual(3, code);
                Assert.IsTrue(o.Contains("not registered"));
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        [TestMethod]
        public void Batch_ProcessesEverySubfolderAndSummarises()
        {
            string batchRoot = Temp("batch");
            try
            {
                MakeNwjsGame(Path.Combine(batchRoot, "GameA"));
                MakeNwjsGame(Path.Combine(batchRoot, "GameB"));
                string output = Path.Combine(batchRoot, "extracted-all");
                string o, e;
                int code = Run(new[] { "batch", batchRoot, "-o", output, "--engine", "nwjs" }, out o, out e);
                Assert.AreEqual(0, code);
                Assert.IsTrue(File.Exists(Path.Combine(output, "GameA", "loose", "www", "img", "a.png")));
                Assert.IsTrue(File.Exists(Path.Combine(output, "GameB", "loose", "www", "img", "a.png")));
                Assert.IsTrue(o.Contains("Batch summary: 2 game(s), 2 ok, 0 with problems"));
            }
            finally
            {
                Directory.Delete(batchRoot, true);
            }
        }

        [TestMethod]
        public void Batch_ListFile_SkipsCommentsAndReportsProblemGames()
        {
            string root = Temp("list");
            Directory.CreateDirectory(root);
            try
            {
                string game = MakeNwjsGame(Path.Combine(root, "G"));
                string list = Path.Combine(root, "games.txt");
                File.WriteAllLines(list, new[] { "# comment", game, Path.Combine(root, "missing") });
                string o, e;
                int code = Run(new[] { "batch", list, "-o", Path.Combine(root, "out"), "--engine", "nwjs" }, out o, out e);
                Assert.AreEqual(1, code);
                Assert.IsTrue(o.Contains("Batch summary: 2 game(s), 1 ok, 1 with problems"));
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        [TestMethod]
        public void Extract_Cancelled_ReturnsExitCode130()
        {
            string root = MakeNwjsGame(Temp("cancel"));
            try
            {
                StringWriter o = new StringWriter();
                StringWriter e = new StringWriter();
                int code = CliRunner.Run(new[] { "--cli", "extract", root, "-o", Path.Combine(root, "out"), "--engine", "nwjs" }, o, e, delegate { return true; });
                Assert.AreEqual(130, code);
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        [TestMethod]
        public void HeadlessExtraction_CapturesProblemLines()
        {
            Assert.IsTrue(HeadlessExtraction.IsProblemLine("WARN:a.png:oops"));
            Assert.IsTrue(HeadlessExtraction.IsProblemLine("Java JAR skipped: x.jar"));
            Assert.IsFalse(HeadlessExtraction.IsProblemLine("Processing RPA: arc.rpa"));
        }

        [TestMethod]
        public void Extract_RpgMakerMv_DecryptsWithKeyFromSystemJson()
        {
            string root = Temp("rpgm");
            string key = "00112233445566778899aabbccddeeff";
            try
            {
                Directory.CreateDirectory(Path.Combine(root, "www", "data"));
                Directory.CreateDirectory(Path.Combine(root, "www", "img", "pictures"));
                File.WriteAllText(Path.Combine(root, "www", "data", "System.json"), "{\"hasEncryptedImages\":true,\"encryptionKey\":\"" + key + "\"}");
                byte[] plain = new byte[48];
                byte[] png = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
                Array.Copy(png, plain, png.Length);
                byte[] keyBytes = new byte[16];
                for (int i = 0; i < 16; i++) keyBytes[i] = Convert.ToByte(key.Substring(i * 2, 2), 16);
                byte[] encrypted = new byte[16 + plain.Length];
                byte[] header = new byte[] { 0x52, 0x50, 0x47, 0x4D, 0x56, 0x00, 0x00, 0x00, 0x00, 0x03, 0x01, 0x00, 0x00, 0x00, 0x00, 0x00 };
                Array.Copy(header, encrypted, 16);
                Array.Copy(plain, 0, encrypted, 16, plain.Length);
                for (int i = 0; i < 16; i++) encrypted[16 + i] ^= keyBytes[i];
                File.WriteAllBytes(Path.Combine(root, "www", "img", "pictures", "a.rpgmvp"), encrypted);

                string output = Path.Combine(root, "out");
                string o, e;
                int code = Run(new[] { "extract", root, "-o", output, "--engine", "rpgmaker-mvmz" }, out o, out e);
                Assert.AreEqual(0, code);
                string decrypted = Path.Combine(output, "www", "img", "pictures", "a.png");
                Assert.IsTrue(File.Exists(decrypted));
                byte[] actual = File.ReadAllBytes(decrypted);
                Assert.AreEqual(0x89, (int)actual[0]);
                Assert.AreEqual(0x47, (int)actual[3]);
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }
    }
}
