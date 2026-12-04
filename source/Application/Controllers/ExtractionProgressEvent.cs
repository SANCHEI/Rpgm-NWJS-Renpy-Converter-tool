using System;

namespace RpgmvpConverterWinForms
{
    /// <summary>
    /// Progress event reported during a local extraction operation.
    /// </summary>
    internal sealed class ExtractionProgressEvent
    {
        /// <summary>
        /// Creates a new progress event.
        /// </summary>
        /// <param name="operation">Name of the operation (e.g. "Unity", "NWJS").</param>
        /// <param name="processed">Number of items processed so far.</param>
        /// <param name="total">Total number of items to process.</param>
        /// <param name="bytes">Total bytes processed so far.</param>
        public ExtractionProgressEvent(string operation, int processed, int total, long bytes)
        {
            Operation = operation ?? "";
            Processed = processed;
            Total = total;
            Bytes = bytes;
            CreatedUtc = DateTime.UtcNow;
        }

        /// <summary>Name of the operation.</summary>
        public string Operation { get; private set; }
        /// <summary>Number of items processed so far.</summary>
        public int Processed { get; private set; }
        /// <summary>Total number of items to process.</summary>
        public int Total { get; private set; }
        /// <summary>Total bytes processed so far.</summary>
        public long Bytes { get; private set; }
        /// <summary>When the event was created.</summary>
        public DateTime CreatedUtc { get; private set; }
    }
}
