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
        /// Opens Unity Decensor dialog for the selected Unity game folder.
        /// </summary>
        private void OpenUnityDecensor()
        {
            string rootPath = InputDirectory(pathBox.Text.Trim());
            try
            {
                using (UnityDecensorDialog dialog = new UnityDecensorDialog(rootPath))
                    dialog.ShowDialog(this);
            }
            catch (Exception ex)
            {
                WriteLog("Unity decensor failed: " + ex.Message);
                MessageBox.Show("Could not open Unity decensor tools:\n" + ex.Message, "Unity Decensor", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            UpdateEngineContext(selectedEngine);
        }

        /// <summary>
        /// Shows the last extraction result dialog.
        /// </summary>
        private void ShowLastResult()
        {
            if (lastOperationResult == null || string.IsNullOrWhiteSpace(lastReportPath) || !File.Exists(lastReportPath))
            {
                MessageBox.Show(
                    T("No saved extraction result is available yet.", "Сохранённый результат извлечения пока недоступен."),
                    T("Last Result", "Последний результат"),
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            string reportText = string.IsNullOrWhiteSpace(lastReportText) ? lastOperationResult.ToReport() : lastReportText;
            using (ResultsDialog dialog = new ResultsDialog(lastOperationResult, lastReportPath, reportText, russianUi, RunApkFollowup))
                dialog.ShowDialog(this);
        }

        /// <summary>
        /// Runs the Health Check diagnostic tool.
        /// </summary>
        private async void RunHealthCheck()
        {
            if (healthCheckButton == null || healthCheckButton.Enabled == false) return;

            healthCheckButton.Enabled = false;
            string previousStatus = statusLabel.Text;
            statusLabel.Text = T("Running Health Check...", "Выполняется Health Check...");
            try
            {
                string report = await Task.Run(delegate { return HealthCheckRunner.Run(); });
                using (DiagnosticsDialog dialog = new DiagnosticsDialog(report, russianUi))
                {
                    dialog.Text = T("Health Check", "Проверка компонентов");
                    dialog.ShowDialog(this);
                }
                WriteLog("Health Check completed.");
            }
            catch (Exception ex)
            {
                WriteLog("Health Check failed: " + ex.Message);
                MessageBox.Show(
                    T("Health Check failed:\n", "Health Check не выполнен:\n") + ex.Message,
                    "Health Check",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
            finally
            {
                statusLabel.Text = previousStatus;
                healthCheckButton.Enabled = true;
            }
        }

        /// <summary>
        /// Opens the last extracted output folder in Explorer.
        /// </summary>
        private void OpenOutputFolder()
        {
            if (!Directory.Exists(lastOutputDir)) return;
            try { Process.Start(new ProcessStartInfo { FileName = lastOutputDir, UseShellExecute = true }); }
            catch (Exception ex) { WriteLog("Could not open output folder: " + ex.Message); }
        }

        /// <summary>
        /// Cleans up resources when the form is closing.
        /// </summary>
        private void OnFormClosing(object sender, FormClosingEventArgs e)
        {
            closing = true;
            CancelDryScan();
            if (currentRun != null) currentRun.Cancel();
            if (localExtractionContext != null) localExtractionContext.Cancel();
            lock (processSync)
            {
                try
                {
                    if (activeProcess != null && !activeProcess.HasExited)
                    {
                        activeProcess.Kill();
                        activeProcess.WaitForExit(2000);
                    }
                }
                catch { }
            }
            svgPreviewRenderer.Cancel();
            StopExternalOutputWatcher();
            if (dryScanCancellation != null)
            {
                dryScanCancellation.Dispose();
                dryScanCancellation = null;
            }
            CancelGalleryIndex();
            if (localExtractionContext != null)
            {
                localExtractionContext.Dispose();
                localExtractionContext = null;
            }
            PortableRuntime.Cleanup();
            ToolRuntime.Cleanup();
        }
    }
}
