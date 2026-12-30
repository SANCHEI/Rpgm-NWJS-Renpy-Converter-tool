using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace RpgmvpConverterWinForms
{
    /// <summary>Outcome of one headless extraction (CLI, batch mode, tests).</summary>
    internal sealed class HeadlessRunResult
    {
        public string Input { get; set; }
        public string Output { get; set; }
        public GameEngine Engine { get; set; }
        public string ExtractorId { get; set; }
        public CollectorResult Result { get; set; }
        public TimeSpan Duration { get; set; }
        /// <summary>Set when nothing could be run (unsupported engine, missing input, fatal error).</summary>
        public string Error { get; set; }
        public bool Cancelled { get; set; }
        /// <summary>Problem lines (warnings, skipped or failed files) captured from the extractor log.</summary>
        public List<string> Problems { get; private set; }

        public HeadlessRunResult()
        {
            Problems = new List<string>();
            Result = new CollectorResult(0, 0, 0, 0, 0);
        }

        public bool Succeeded
        {
            get { return Error == null && !Cancelled && Result.Errors == 0; }
        }
    }

    /// <summary>
    /// Runs the same extractors as the main window without any UI: engine detection, extractor lookup,
    /// cancellation, problem capture. Used by the command line mode and batch runs.
    /// </summary>
    internal static class HeadlessExtraction
    {
        private const int MaxProblems = 500;

        /// <summary>Extractor id for an engine, or null when the engine has no registered extractor (loose-file engines, RPG Maker MV/MZ).</summary>
        public static string ExtractorIdFor(GameEngine engine)
        {
            switch (engine)
            {
                case GameEngine.Renpy: return "renpy";
                case GameEngine.Unity: return "unity";
                case GameEngine.Godot: return "godot";
                case GameEngine.Kirikiri: return "kirikiri-xp3";
                case GameEngine.WolfRpg: return "wolf";
                case GameEngine.TyranoScript: return "tyrano";
                case GameEngine.JavaJar: return "java";
                case GameEngine.Flash: return "flash-swf";
                case GameEngine.AndroidApk: return "android-apk";
                case GameEngine.SpakDat: return "spak-dat";
                case GameEngine.Electron: return "electron-asar";
                case GameEngine.Nwjs: return "nwjs";
                case GameEngine.LegacyRpgMaker: return "legacy-rpgmaker";
                case GameEngine.GameMaker: return "gamemaker";
                case GameEngine.Unreal: return "unreal";
                case GameEngine.Hsp: return "hsp-dpm";
                case GameEngine.DataArc: return "data-arc";
                case GameEngine.AliceSact: return "alice-sact";
                default: return null;
            }
        }

        public static string DefaultOutputDir(string input, string label)
        {
            string root = GameFileLocator.InputDirectory(input);
            return Path.Combine(root, "extracted", label);
        }

        public static HeadlessRunResult Run(
            string input,
            string outputDir,
            string engineId,
            IDictionary<string, string> options,
            Func<bool> isCancelled,
            Action<string> log,
            Action<ExtractionProgressEvent> progress)
        {
            HeadlessRunResult run = new HeadlessRunResult();
            run.Input = input;
            Stopwatch clock = Stopwatch.StartNew();
            try
            {
                if (string.IsNullOrWhiteSpace(input) || (!File.Exists(input) && !Directory.Exists(input)))
                {
                    run.Error = "Input not found: " + input;
                    return run;
                }

                string extractorId = engineId;
                if (string.IsNullOrWhiteSpace(extractorId))
                {
                    run.Engine = EngineDetector.DetectEngine(input);
                    if (run.Engine == GameEngine.RpgMaker)
                        extractorId = "rpgmaker-mvmz";
                    else
                        extractorId = ExtractorIdFor(run.Engine);
                    if (extractorId == null)
                    {
                        run.Error = run.Engine == GameEngine.Unknown
                            ? "Could not detect the game engine. Use --engine <id> (see the list command)."
                            : "Engine " + run.Engine + " has no command-line extractor yet; use the main window.";
                        return run;
                    }
                }
                run.ExtractorId = extractorId;

                run.Output = string.IsNullOrWhiteSpace(outputDir) ? DefaultOutputDir(input, extractorId) : outputDir;
                Func<bool> cancelled = isCancelled ?? delegate { return false; };
                Action<string> sink = delegate(string line)
                {
                    if (line == null) return;
                    if (IsProblemLine(line) && run.Problems.Count < MaxProblems) run.Problems.Add(line);
                    if (log != null) log(line);
                };

                if (extractorId == "rpgmaker-mvmz")
                {
                    run.Result = RunRpgmMvMz(input, run.Output, options, cancelled, sink, progress);
                    return run;
                }

                run.Result = Execute(
                    extractorId,
                    input,
                    run.Output,
                    BuildOptions(extractorId, options),
                    delegate { if (cancelled()) throw new OperationCanceledException(); },
                    progress,
                    sink,
                    null,
                    null);
            }
            catch (OperationCanceledException)
            {
                run.Cancelled = true;
            }
            catch (Exception ex)
            {
                run.Error = ex.GetType().Name + ": " + ex.Message;
            }
            finally
            {
                clock.Stop();
                run.Duration = clock.Elapsed;
            }
            return run;
        }

        /// <summary>
        /// The one place that turns "extractor id + input + output" into a run: it builds the request, wires
        /// cancellation, progress, log, phases and the process runner, and times the call. The main window and the
        /// command line both go through here, so they behave the same.
        /// </summary>
        public static CollectorResult Execute(
            string extractorId,
            string input,
            string outputDir,
            IDictionary<string, string> options,
            Action throwIfCancelled,
            Action<ExtractionProgressEvent> progress,
            Action<string> log,
            Action<string> phase,
            ExternalProcessRunner processRunner)
        {
            return Execute(AssetExtractorRegistry.Find(extractorId), input, outputDir, options, throwIfCancelled, progress, log, phase, processRunner);
        }

        public static CollectorResult Execute(
            IAssetExtractor extractor,
            string input,
            string outputDir,
            IDictionary<string, string> options,
            Action throwIfCancelled,
            Action<ExtractionProgressEvent> progress,
            Action<string> log,
            Action<string> phase,
            ExternalProcessRunner processRunner)
        {
            ExtractionRequest request = new ExtractionRequest(input, outputDir, throwIfCancelled, progress, log, options);
            if (processRunner != null) request.ProcessRunner = processRunner;
            if (phase != null) request.PhaseChanged = phase;
            return extractor.Run(request);
        }

        /// <summary>Same as <see cref="Execute(string,string,string,IDictionary{string,string},Action,Action{ExtractionProgressEvent},Action{string},Action{string},ExternalProcessRunner)"/> but returns the summary used by the UI and reports.</summary>
        public static OperationResult ExecuteTimed(
            string extractorId,
            string engineName,
            string input,
            string outputDir,
            IDictionary<string, string> options,
            Action throwIfCancelled,
            Action<ExtractionProgressEvent> progress,
            Action<string> log,
            Action<string> phase,
            ExternalProcessRunner processRunner)
        {
            return ExecuteTimed(AssetExtractorRegistry.Find(extractorId), engineName, input, outputDir, options, throwIfCancelled, progress, log, phase, processRunner);
        }

        public static OperationResult ExecuteTimed(
            IAssetExtractor extractor,
            string engineName,
            string input,
            string outputDir,
            IDictionary<string, string> options,
            Action throwIfCancelled,
            Action<ExtractionProgressEvent> progress,
            Action<string> log,
            Action<string> phase,
            ExternalProcessRunner processRunner)
        {
            DateTime start = DateTime.UtcNow;
            CollectorResult result = Execute(extractor, input, outputDir, options, throwIfCancelled, progress, log, phase, processRunner);
            return OperationResult.From(engineName, outputDir, result, DateTime.UtcNow - start);
        }

        private static IDictionary<string, string> BuildOptions(string extractorId, IDictionary<string, string> user)
        {
            Dictionary<string, string> options = new Dictionary<string, string>();
            ExtractionProfileModes modes = ExtractionProfileResolver.Resolve(0, "Auto", 0, 0);
            if (extractorId == "unity")
            {
                options["mode"] = modes.UnityMode;
                options["bundles"] = "0";
            }
            else if (extractorId == "java")
            {
                options["mode"] = modes.JavaMode;
            }
            if (user != null)
                foreach (KeyValuePair<string, string> pair in user) options[pair.Key] = pair.Value;
            return options;
        }

        internal static bool IsProblemLine(string line)
        {
            return line.StartsWith("WARN:", StringComparison.OrdinalIgnoreCase)
                || line.IndexOf("skipped", StringComparison.OrdinalIgnoreCase) >= 0
                || line.IndexOf("failed", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static CollectorResult RunRpgmMvMz(
            string input,
            string outputDir,
            IDictionary<string, string> options,
            Func<bool> cancelled,
            Action<string> log,
            Action<ExtractionProgressEvent> progress)
        {
            string root = GameFileLocator.InputDirectory(input);
            string keyText;
            if (options == null || !options.TryGetValue("key", out keyText) || string.IsNullOrWhiteSpace(keyText))
                keyText = RpgmKeyFinder.TryFindKey(root);
            if (string.IsNullOrWhiteSpace(keyText))
                throw new InvalidOperationException("Could not determine the RPG Maker encryption key. Pass --key <hex>.");
            byte[] keyBytes = RpgmKeyFinder.ParseKey(keyText);

            List<string> files = GameFileLocator.GetFilesToConvert(root);
            if (files.Count == 0)
            {
                log("No .rpgmvp/.png_ files found.");
                return new CollectorResult(0, 0, 0, 0, 0);
            }

            // ConversionRun writes below <root>/extracted/rpgm; the CLI output folder is honoured by copying the result.
            ConversionRun run = new ConversionRun(root, files, keyBytes, false);
            run.Start();
            while (!run.Completion.IsCompleted)
            {
                if (cancelled()) { run.Cancel(); break; }
                if (progress != null) progress(new ExtractionProgressEvent("RPG Maker", run.ProcessedCount, run.TotalCount, run.TotalBytes));
                System.Threading.Thread.Sleep(100);
            }
            try { run.Completion.Wait(); } catch (AggregateException) { }
            if (cancelled()) throw new OperationCanceledException();
            if (progress != null) progress(new ExtractionProgressEvent("RPG Maker", run.ProcessedCount, run.TotalCount, run.TotalBytes));
            if (run.ErrorCount > 0) log("WARN:" + run.ErrorCount + " file(s) failed to decrypt (wrong key?)");

            string produced = run.OutputDir;
            if (!string.Equals(Path.GetFullPath(produced), Path.GetFullPath(outputDir), StringComparison.OrdinalIgnoreCase))
                CopyTree(produced, outputDir);
            return new CollectorResult(run.ProcessedCount - run.ErrorCount, run.TotalBytes, run.RenamedCount, 0, run.ErrorCount);
        }

        private static void CopyTree(string from, string to)
        {
            foreach (string file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
            {
                string relative = file.Substring(from.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                string destination = Path.Combine(to, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(destination));
                File.Copy(file, destination, true);
            }
        }
    }
}
