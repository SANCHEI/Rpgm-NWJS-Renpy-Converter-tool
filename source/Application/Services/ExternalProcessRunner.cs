using System;
using System.Diagnostics;

namespace RpgmvpConverterWinForms
{
    /// <summary>
    /// Runs one external tool at a time, streams its output line by line and
    /// lets the caller kill it on cancellation or shutdown.
    /// </summary>
    internal sealed class ExternalProcessRunner
    {
        private readonly object processSync = new object();
        private Process activeProcess;

        public int Run(ProcessStartInfo psi, Action<string> onLine)
        {
            using (Process process = new Process { StartInfo = psi })
            {
                process.OutputDataReceived += delegate(object sender, DataReceivedEventArgs e)
                {
                    if (!string.IsNullOrWhiteSpace(e.Data)) onLine(e.Data);
                };
                process.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e)
                {
                    if (!string.IsNullOrWhiteSpace(e.Data)) onLine("ERROR: " + e.Data);
                };

                lock (processSync) activeProcess = process;
                try
                {
                    process.Start();
                    process.BeginOutputReadLine();
                    process.BeginErrorReadLine();
                    process.WaitForExit();
                    return process.ExitCode;
                }
                catch
                {
                    if (process.HasExited) return process.ExitCode;
                    throw;
                }
                finally
                {
                    lock (processSync)
                    {
                        if (ReferenceEquals(activeProcess, process)) activeProcess = null;
                    }
                }
            }
        }

        /// <summary>
        /// Kills the running process, if any. A positive wait blocks until it exits or the wait elapses.
        /// </summary>
        public void KillActive(int waitMilliseconds = 0)
        {
            lock (processSync)
            {
                try
                {
                    if (activeProcess != null && !activeProcess.HasExited)
                    {
                        activeProcess.Kill();
                        if (waitMilliseconds > 0) activeProcess.WaitForExit(waitMilliseconds);
                    }
                }
                catch { }
            }
        }
    }
}
