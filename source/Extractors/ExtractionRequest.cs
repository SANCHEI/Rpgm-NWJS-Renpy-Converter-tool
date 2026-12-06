using System;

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

        public ExtractionRequest(string inputPath, string outputDir, Action throwIfCancelled = null,
            Action<ExtractionProgressEvent> progress = null, Action<string> log = null)
        {
            InputPath = inputPath;
            OutputDir = outputDir;
            this.throwIfCancelled = throwIfCancelled;
            this.progress = progress;
            this.log = log;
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
