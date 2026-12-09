using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace RpgmvpConverterWinForms
{
    /// <summary>
    /// Command line front end: "GameAssetTool.exe --cli extract|batch|detect|list ...".
    /// Exit codes: 0 ok, 1 finished with errors or failed items, 2 usage error, 3 input/engine problem, 130 cancelled.
    /// </summary>
    internal static class CliRunner
    {
        public const string Flag = "--cli";

        public static bool IsCliInvocation(string[] args)
        {
            return args != null && args.Length > 0 && string.Equals(args[0], Flag, StringComparison.OrdinalIgnoreCase);
        }

        public const string Usage =
            "Game Asset Tool command line\n" +
            "  GameAssetTool.exe --cli extract <input> [-o <dir>] [--engine <id>] [--key <hex>] [--json <file>]\n" +
            "  GameAssetTool.exe --cli batch <folder|list.txt> [-o <dir>] [--engine <id>] [--key <hex>] [--json <file>]\n" +
            "  GameAssetTool.exe --cli detect <input>\n" +
            "  GameAssetTool.exe --cli list\n" +
            "<input> is a game folder, an executable or an archive. batch treats every subfolder (and every .apk) of a folder,\n" +
            "or every line of a text file, as one game and writes <dir>/<game name>.\n" +
            "Exit codes: 0 ok, 1 errors, 2 usage, 3 input or engine problem, 130 cancelled.";

        public static int Run(string[] args, TextWriter output, TextWriter error, Func<bool> isCancelled)
        {
            List<string> rest = args.Skip(1).ToList();
            if (rest.Count == 0 || rest[0] == "help" || rest[0] == "--help" || rest[0] == "-h")
            {
                output.WriteLine(Usage);
                return rest.Count == 0 ? 2 : 0;
            }

            string command = rest[0].ToLowerInvariant();
            rest.RemoveAt(0);
            string outDir = TakeValue(rest, "-o", "--output");
            string engine = TakeValue(rest, "--engine", "-e");
            string key = TakeValue(rest, "--key", "-k");
            string jsonPath = TakeValue(rest, "--json", "-j");
            Dictionary<string, string> options = new Dictionary<string, string>();
            if (!string.IsNullOrWhiteSpace(key)) options["key"] = key;
            Func<bool> cancelled = isCancelled ?? delegate { return false; };

            switch (command)
            {
                case "list":
                    foreach (string line in ListEngines()) output.WriteLine(line);
                    return 0;
                case "detect":
                    if (rest.Count != 1) { error.WriteLine(Usage); return 2; }
                    return Detect(rest[0], output, error);
                case "extract":
                    if (rest.Count != 1) { error.WriteLine(Usage); return 2; }
                    return Extract(new List<string> { rest[0] }, outDir, engine, options, jsonPath, output, error, cancelled, false);
                case "batch":
                    if (rest.Count != 1) { error.WriteLine(Usage); return 2; }
                    List<string> games = CollectBatchInputs(rest[0]);
                    if (games.Count == 0) { error.WriteLine("No games found in: " + rest[0]); return 3; }
                    return Extract(games, outDir, engine, options, jsonPath, output, error, cancelled, true);
                default:
                    error.WriteLine("Unknown command: " + command);
                    error.WriteLine(Usage);
                    return 2;
            }
        }

        public static IEnumerable<string> ListEngines()
        {
            yield return "rpgmaker-mvmz\tRPG Maker MV/MZ (.rpgmvp/.png_ decryption; key from System.json or --key)";
            foreach (GameEngine engine in Enum.GetValues(typeof(GameEngine)))
            {
                string id = HeadlessExtraction.ExtractorIdFor(engine);
                if (id != null) yield return id + "\t" + engine;
            }
        }

        internal static List<string> CollectBatchInputs(string source)
        {
            List<string> games = new List<string>();
            if (File.Exists(source) && !source.EndsWith(".apk", StringComparison.OrdinalIgnoreCase))
            {
                foreach (string line in File.ReadAllLines(source))
                {
                    string path = line.Trim().Trim('"');
                    if (path.Length > 0 && !path.StartsWith("#")) games.Add(path);
                }
                return games;
            }
            if (Directory.Exists(source))
            {
                games.AddRange(Directory.GetDirectories(source).Where(delegate(string dir)
                {
                    return !string.Equals(Path.GetFileName(dir), "extracted", StringComparison.OrdinalIgnoreCase);
                }).OrderBy(delegate(string dir) { return dir; }, StringComparer.OrdinalIgnoreCase));
                games.AddRange(Directory.GetFiles(source, "*.apk").OrderBy(delegate(string f) { return f; }, StringComparer.OrdinalIgnoreCase));
            }
            return games;
        }

        private static int Detect(string input, TextWriter output, TextWriter error)
        {
            if (!File.Exists(input) && !Directory.Exists(input)) { error.WriteLine("Input not found: " + input); return 3; }
            GameEngine engine = EngineDetector.DetectEngine(input);
            string id = engine == GameEngine.RpgMaker ? "rpgmaker-mvmz" : HeadlessExtraction.ExtractorIdFor(engine);
            output.WriteLine(engine + "\t" + (id ?? "(no command-line extractor)"));
            return engine == GameEngine.Unknown ? 3 : 0;
        }

        private static int Extract(
            List<string> inputs, string outDir, string engine, Dictionary<string, string> options,
            string jsonPath, TextWriter output, TextWriter error, Func<bool> cancelled, bool batch)
        {
            List<HeadlessRunResult> runs = new List<HeadlessRunResult>();
            foreach (string input in inputs)
            {
                if (cancelled()) break;
                string target = outDir;
                if (batch && !string.IsNullOrWhiteSpace(outDir))
                {
                    string name = Path.GetFileName(input.TrimEnd('\\', '/'));
                    if (name.EndsWith(".apk", StringComparison.OrdinalIgnoreCase)) name = Path.GetFileNameWithoutExtension(name);
                    if (string.IsNullOrWhiteSpace(name)) name = "game";
                    target = Path.Combine(outDir, ExtractionPathUtils.SanitizeRelativePath(name));
                }
                if (batch) output.WriteLine("== " + input);
                int lastPercent = -1;
                HeadlessRunResult run = HeadlessExtraction.Run(input, target, engine, options, cancelled,
                    delegate(string line) { error.WriteLine(line); },
                    delegate(ExtractionProgressEvent e)
                    {
                        if (e.Total <= 0) return;
                        int percent = (int)(100L * e.Processed / e.Total);
                        if (percent / 10 != lastPercent / 10) { lastPercent = percent; output.WriteLine("  " + e.Operation + ": " + percent + "%"); }
                    });
                runs.Add(run);
                output.Write(HeadlessReport.ToText(run));
                if (run.Output != null && run.Error == null && Directory.Exists(run.Output))
                    TryWrite(Path.Combine(run.Output, "cli_report.json"), HeadlessReport.ToJson(new[] { run }));
            }

            if (batch)
            {
                output.WriteLine();
                output.WriteLine("Batch summary: " + runs.Count + " game(s), "
                    + runs.Count(delegate(HeadlessRunResult r) { return r.Succeeded; }) + " ok, "
                    + runs.Count(delegate(HeadlessRunResult r) { return !r.Succeeded; }) + " with problems");
            }
            if (!string.IsNullOrWhiteSpace(jsonPath)) TryWrite(jsonPath, HeadlessReport.ToJson(runs));

            if (runs.Any(delegate(HeadlessRunResult r) { return r.Cancelled; }) || (cancelled() && runs.Count < inputs.Count)) return 130;
            if (runs.Any(delegate(HeadlessRunResult r) { return r.Error != null && r.Result.Extracted == 0; })
                && runs.All(delegate(HeadlessRunResult r) { return r.Error != null; })) return 3;
            return runs.All(delegate(HeadlessRunResult r) { return r.Succeeded; }) ? 0 : 1;
        }

        private static void TryWrite(string path, string text)
        {
            try
            {
                string dir = Path.GetDirectoryName(Path.GetFullPath(path));
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(path, text);
            }
            catch (Exception ex)
            {
                BackgroundErrors.Report("cli report " + path, ex);
            }
        }

        private static string TakeValue(List<string> args, string shortName, string longName)
        {
            for (int i = 0; i < args.Count - 1; i++)
            {
                if (args[i] == shortName || args[i] == longName)
                {
                    string value = args[i + 1];
                    args.RemoveRange(i, 2);
                    return value;
                }
            }
            return null;
        }
    }
}
