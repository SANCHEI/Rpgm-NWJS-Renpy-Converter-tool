using System;

namespace RpgmvpConverterWinForms
{
    /// <summary>
    /// Reports failures of best-effort operations (diagnostic files, key scans, runtime markers)
    /// that must not abort the main work but should not vanish silently either.
    /// The main form routes the messages into its log.
    /// </summary>
    internal static class BackgroundErrors
    {
        private static Action<string> sink;

        public static void SetSink(Action<string> handler)
        {
            sink = handler;
        }

        public static void Report(string context, Exception error)
        {
            Action<string> handler = sink;
            if (handler == null) return;
            try
            {
                handler("WARN:" + context + ": " + (error == null ? "unknown error" : error.Message));
            }
            catch
            {
            }
        }
    }
}
