using System;
using System.Collections.Generic;

namespace RpgmvpConverterWinForms
{
    /// <summary>
    /// Everything an extractor needs for one run: paths plus optional cancellation,
    /// progress and logging hooks. Omitted hooks do nothing.
    /// </summary>
    internal sealed class ExtractionRequest
    {
        private readonly Action throwIfCancelled;
        private readonly Action<ExtractionProgressEvent> progress;
        private readonly Action<string> log;
        private readonly IDictionary<string, string> options;

        public ExtractionRequest(string inputPath, string outputDir, Action throwIfCancelled = null,
            Action<ExtractionProgressEvent> progress = null, Action<string> log = null,
            IDictionary<string, string> options = null)
        {
            this.options = options;
            InputPath = inputPath;
            OutputDir = outputDir;
            this.throwIfCancelled = throwIfCancelled;
            this.progress = progress;
            this.log = log;
        }

        /// <summary>An engine-specific setting (for example "key"), or the fallback when it was not supplied.</summary>
        public string GetOption(string name, string fallback)
        {
            string value;
            if (options != null && options.TryGetValue(name, out value) && value != null) return value;
            return fallback;
        }

        /// <summary>Runner for external processes; set by the caller so that "Stop" can kill them. Extractors fall back to their own runner.</summary>
        public ExternalProcessRunner ProcessRunner { get; set; }

        /// <summary>Optional callback for engines that report named phases (for example Unity: scan, direct, archives).</summary>
        public Action<string> PhaseChanged { get; set; }

        public void ReportPhase(string phase)
        {
            Action<string> callback = PhaseChanged;
            if (callback != null) callback(phase);
        }

        public string InputPath { get; private set; }
        public string OutputDir { get; private set; }

        public void ThrowIfCancellationRequested()
        {
            if (throwIfCancelled != null) throwIfCancelled();
        }

        /// <summary>True once the caller has asked to stop; for extractors that take a polling callback.</summary>
        public bool IsCancellationRequested
        {
            get
            {
                if (throwIfCancelled == null) return false;
                try
                {
                    throwIfCancelled();
                    return false;
                }
                catch (OperationCanceledException)
                {
                    return true;
                }
            }
        }

        public void ReportProgress(string operation, int processed, int total, long bytes)
        {
            if (progress != null) progress(new ExtractionProgressEvent(operation, processed, total, bytes));
        }

        public void Log(string message)
        {
            if (log != null) log(message);
        }
    }
}
