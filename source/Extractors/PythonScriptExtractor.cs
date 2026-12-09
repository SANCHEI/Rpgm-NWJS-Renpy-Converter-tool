using System;
using System.Diagnostics;
using System.IO;

namespace RpgmvpConverterWinForms
{
    /// <summary>
    /// Reads the line protocol shared by the portable Python extraction scripts:
    /// TOTAL:n, PROGRESS:done:total:bytes, RESULT:extracted:bytes:errors:renamed:skipped; anything else is a log line.
    /// </summary>
    internal sealed class ScriptProtocolReader
    {
        private readonly string operation;
        private readonly Action<ExtractionProgressEvent> progress;
        private readonly Action<string> log;
        private readonly Action<string> phase;
        private readonly string directOperation;

        public ScriptProtocolReader(string operation, Action<ExtractionProgressEvent> progress, Action<string> log)
            : this(operation, progress, log, null, null)
        {
        }

        /// <param name="phase">Receives PHASE:name lines (null ignores them).</param>
        /// <param name="directOperation">Operation name for DIRECT_PROGRESS lines (null ignores them).</param>
        public ScriptProtocolReader(string operation, Action<ExtractionProgressEvent> progress, Action<string> log, Action<string> phase, string directOperation)
        {
            this.operation = operation;
            this.progress = progress;
            this.log = log;
            this.phase = phase;
            this.directOperation = directOperation;
        }

        public int Extracted { get; private set; }
        public long Bytes { get; private set; }
        public int Errors { get; private set; }
        public int Renamed { get; private set; }
        public int Skipped { get; private set; }
        public bool HasResult { get; private set; }

        public void Handle(string line)
        {
            if (line.StartsWith("TOTAL:", StringComparison.Ordinal))
            {
                if (progress != null) progress(new ExtractionProgressEvent(operation, 0, PathAndFormatUtils.ParseInt(line, 1), 0));
            }
            else if (line.StartsWith("PROGRESS:", StringComparison.Ordinal))
            {
                if (progress != null)
                    progress(new ExtractionProgressEvent(operation, PathAndFormatUtils.ParseInt(line, 1), PathAndFormatUtils.ParseInt(line, 2), PathAndFormatUtils.ParseLong(line, 3)));
            }
            else if (phase != null && line.StartsWith("PHASE:", StringComparison.Ordinal))
            {
                phase(line.Substring("PHASE:".Length).Trim());
            }
            else if (directOperation != null && line.StartsWith("DIRECT_PROGRESS:", StringComparison.Ordinal))
            {
                if (progress != null)
                    progress(new ExtractionProgressEvent(directOperation, PathAndFormatUtils.ParseInt(line, 1), PathAndFormatUtils.ParseInt(line, 2), PathAndFormatUtils.ParseLong(line, 3)));
            }
            else if (line.StartsWith("RESULT:", StringComparison.Ordinal))
            {
                Extracted = PathAndFormatUtils.ParseInt(line, 1);
                Bytes = PathAndFormatUtils.ParseLong(line, 2);
                Errors = PathAndFormatUtils.ParseInt(line, 3);
                Renamed = PathAndFormatUtils.ParseInt(line, 4);
                Skipped = PathAndFormatUtils.ParseInt(line, 5);
                HasResult = true;
            }
            else if (log != null)
            {
                log(line);
            }
        }
    }

    /// <summary>
    /// Runs one of the embedded Python engine scripts in the portable runtime. Inputs reach the script through the
    /// GAME_PATH, OUTPUT_PATH and OPTIONAL_KEY environment variables (option "key" is the optional key).
    /// Not registered in <see cref="AssetExtractorRegistry"/> because every engine needs its own script.
    /// </summary>
    internal class PythonScriptExtractor : AssetExtractorBase
    {
        private readonly string displayName;
        private readonly string scriptFile;
        private readonly string resourceName;

        public PythonScriptExtractor(string displayName, string scriptFile, string resourceName)
        {
            this.displayName = displayName;
            this.scriptFile = scriptFile;
            this.resourceName = resourceName;
        }

        public override string Id { get { return "python-script:" + scriptFile; } }
        public override string DisplayName { get { return displayName; } }

        public override bool CanExtract(string inputPath)
        {
            return Directory.Exists(NativeExtractorHelpers.Root(inputPath));
        }

        public override CollectorResult Run(ExtractionRequest request)
        {
            Directory.CreateDirectory(request.OutputDir);
            string scriptPath = PortableRuntime.CreateSessionFilePath(scriptFile);
            PythonScriptWriter.Write(scriptPath, resourceName);

            ProcessStartInfo psi = PortableRuntime.CreatePythonProcessInfo();
            psi.Arguments = ExtractionPathUtils.QuoteArg(scriptPath);
            ConfigureProcess(psi, request);

            ScriptProtocolReader reader = CreateReader(request);
            ExternalProcessRunner runner = request.ProcessRunner ?? new ExternalProcessRunner();
            int exitCode = runner.Run(psi, reader.Handle);

            int errors = reader.Errors;
            if (exitCode != 0 && errors == 0) errors = 1;
            return new CollectorResult(reader.Extracted, reader.Bytes, reader.Renamed, reader.Skipped, errors);
        }

        protected virtual void ConfigureProcess(ProcessStartInfo psi, ExtractionRequest request)
        {
            psi.EnvironmentVariables["GAME_PATH"] = request.InputPath;
            psi.EnvironmentVariables["OUTPUT_PATH"] = request.OutputDir;
            psi.EnvironmentVariables["OPTIONAL_KEY"] = request.GetOption("key", "");
        }

        protected virtual ScriptProtocolReader CreateReader(ExtractionRequest request)
        {
            return new ScriptProtocolReader(displayName,
                delegate(ExtractionProgressEvent e) { request.ReportProgress(e.Operation, e.Processed, e.Total, e.Bytes); },
                request.Log);
        }
    }

    /// <summary>
    /// Unity: runs extract_unity.py. Options: "mode" (default media) and "bundles" ("1" includes asset bundles).
    /// Reports phases scan/direct/archives through <see cref="ExtractionRequest.PhaseChanged"/>.
    /// </summary>
    internal sealed class UnityExtractor : PythonScriptExtractor
    {
        public UnityExtractor() : base("Unity", "extract_unity.py", "RpgmvpConverterWinForms.scripts.extract_unity.py") { }

        public override string Id { get { return "unity"; } }

        protected override void ConfigureProcess(ProcessStartInfo psi, ExtractionRequest request)
        {
            bool bundles = request.GetOption("bundles", "0") == "1";
            UnityExtractionConfig.Create(request.GetOption("mode", "media"), bundles).ApplyTo(psi, request.InputPath, request.OutputDir);
        }

        protected override ScriptProtocolReader CreateReader(ExtractionRequest request)
        {
            return new ScriptProtocolReader("Unity archives",
                delegate(ExtractionProgressEvent e) { request.ReportProgress(e.Operation, e.Processed, e.Total, e.Bytes); },
                request.Log,
                request.ReportPhase,
                "Unity direct media");
        }
    }
}
