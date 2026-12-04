using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RpgmvpConverterWinForms
{
    public sealed partial class RpgmvpConverterForm
    {
        /// <summary>
        /// Ensures the portable Python runtime is extracted for the given engine.
        /// </summary>
        private bool EnsurePortableRuntimeAvailable(GameEngine engine)
        {
            return EnsurePortableRuntimeAvailable(GetRuntimePacks(engine));
        }

        private bool EnsurePortableRuntimeAvailable(string[] packs)
        {
            try
            {
                statusLabel.Text = T("Preparing built-in runtime...", "Подготовка встроенного runtime...");
                SetRuntimeStatus(T("Runtime: preparing silently...", "Runtime: подготовка в фоне..."), warningColor);
                PortableRuntime.EnsureExtracted();
                PortableRuntime.EnsurePacks(packs);
                SetRuntimeStatus(T("Runtime: ready", "Runtime: готов"), successColor);
                return true;
            }
            catch (Exception ex)
            {
                SetRuntimeStatus(T("Runtime: unavailable", "Runtime: недоступен"), dangerColor);
                WriteLog("Built-in runtime failed: " + ex.Message);
                MessageBox.Show(
                    "Could not prepare the Python extraction runtime.\n\n" + ex.Message
                    + "\n\nNative extractors (RPG Maker MV/MZ files, NWJS, Electron, HTML, RGSS archives) work without it.",
                    "Built-in Runtime",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                return false;
            }
        }

        private static ProcessStartInfo CreatePythonProcessInfo()
        {
            return PortableRuntime.CreatePythonProcessInfo();
        }

        private int RunExternalProcess(ProcessStartInfo psi, Action<string> onLine)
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

        private bool UsesPortableRuntime(GameEngine engine)
        {
            return EngineInfoRegistry.For(engine).UsesRuntime;
        }

        private static string[] GetRuntimePacks(GameEngine engine)
        {
            return EngineInfoRegistry.For(engine).RuntimePacks;
        }
    }
}
