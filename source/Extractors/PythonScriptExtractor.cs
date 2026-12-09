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

        public ScriptProtocolReader(string operation, Action<ExtractionProgressEvent> progress, Action<string> log)
        {
            this.operation = operation;
            this.progress = progress;
            this.log = log;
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
    internal sealed class PythonScriptExtractor : AssetExtractorBase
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
            psi.EnvironmentVariables["GAME_PATH"] = request.InputPath;
            psi.EnvironmentVariables["OUTPUT_PATH"] = request.OutputDir;
            psi.EnvironmentVariables["OPTIONAL_KEY"] = request.GetOption("key", "");

            ScriptProtocolReader reader = new ScriptProtocolReader(displayName,
                delegate(ExtractionProgressEvent e) { request.ReportProgress(e.Operation, e.Processed, e.Total, e.Bytes); },
                request.Log);
            ExternalProcessRunner runner = request.ProcessRunner ?? new ExternalProcessRunner();
            int exitCode = runner.Run(psi, reader.Handle);

            int errors = reader.Errors;
            if (exitCode != 0 && errors == 0) errors = 1;
            return new CollectorResult(reader.Extracted, reader.Bytes, reader.Renamed, reader.Skipped, errors);
        }
    }
}
