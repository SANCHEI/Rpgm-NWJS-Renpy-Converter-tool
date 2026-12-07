using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RpgmvpConverterWinForms
{
    // Running states, engine context, layout and runtime status.
    public sealed partial class RpgmvpConverterForm
    {
        private void SetDryScanRunningState(bool running)
        {
            dryScanRunning = running;
            pathBox.Enabled = !running;
            browseButton.Enabled = !running;
            extractModeButton.Enabled = !running;
            startButton.Enabled = !running;
            collectLooseButton.Enabled = !running;
            unityDecensorButton.Enabled = !running;
            looseModeButton.Enabled = !running;
            healthCheckButton.Enabled = !running;
            dryRunButton.Enabled = true;
            dryRunButton.Text = running ? T("Cancel Scan", "Отмена") : T("Dry Run / Scan", "Проверить");
            SetOptionControlsEnabled(!running);
            progressBar.Style = running ? ProgressBarStyle.Marquee : ProgressBarStyle.Continuous;
            if (running)
            {
                progressBar.MarqueeAnimationSpeed = 25;
                cancelButton.Enabled = false;
            }
            else
            {
                progressBar.MarqueeAnimationSpeed = 0;
                progressBar.Value = Math.Min(progressBar.Value, progressBar.Maximum);
                cancelButton.Enabled = currentRun != null || externalRunning;
                UpdateEngineContext(selectedEngine);
            }
            UpdateActionTooltips();
        }

        private static string ShortUiText(string value, int maxLength)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Length <= maxLength) return value;
            return value.Substring(0, Math.Max(1, maxLength - 3)) + "...";
        }

        private void SetRpgmRunningState(bool running)
        {
            pathBox.Enabled = !running;
            browseButton.Enabled = !running;
            dryRunButton.Enabled = !running;
            extractModeButton.Enabled = !running;
            startButton.Enabled = !running;
            collectLooseButton.Enabled = !running;
            unityDecensorButton.Enabled = !running;
            looseModeButton.Enabled = !running;
            healthCheckButton.Enabled = !running;
            UpdateUnlockerControls(running);
            pauseButton.Enabled = running;
            cancelButton.Enabled = running;
            openOutputButton.Enabled = !running && Directory.Exists(lastOutputDir);
            lastResultButton.Enabled = !running && lastOperationResult != null && File.Exists(lastReportPath);
            if (!running) UpdateEngineContext(selectedEngine);
            else UpdateActionTooltips();
        }

        private void SetExternalRunningState(bool running, string operation)
        {
            externalRunning = running;
            if (running)
            {
                externalOperationName = operation;
                externalStartUtc = DateTime.UtcNow;
                externalOutputFiles = 0;
                externalOutputBytes = 0;
                externalLastFile = "";
                StartExternalOutputWatcher();
                uiTimer.Start();
            }
            else
            {
                uiTimer.Stop();
                StopExternalOutputWatcher();
            }
            BeginUi(delegate
            {
                pathBox.Enabled = !running;
                browseButton.Enabled = !running;
                dryRunButton.Enabled = !running;
                extractModeButton.Enabled = !running;
                startButton.Enabled = !running;
                collectLooseButton.Enabled = !running;
                unityDecensorButton.Enabled = !running;
                looseModeButton.Enabled = !running;
                healthCheckButton.Enabled = !running;
                UpdateUnlockerControls(running);
                pauseButton.Enabled = false;
                cancelButton.Enabled = running;
                openOutputButton.Enabled = !running && Directory.Exists(lastOutputDir);
                lastResultButton.Enabled = !running && lastOperationResult != null && File.Exists(lastReportPath);
                if (running)
                {
                    progressBar.Style = ProgressBarStyle.Continuous;
                    progressBar.Maximum = 1;
                    progressBar.Value = 0;
                    statusLabel.Text = operation + T(": starting...", ": запуск...");
                    statsLabel.Text = T("Watching output folder for new files...", "Отслеживание новых файлов в папке результата...");
                }
                else
                {
                    progressBar.Style = ProgressBarStyle.Continuous;
                    UpdateEngineContext(selectedEngine);
                }
                UpdateActionTooltips();
            });
        }

        private void ToggleLog()
        {
            logExpanded = !logExpanded;
            logPanel.Visible = logExpanded;
            toggleLogButton.Text = logExpanded ? T("Hide Log", "Скрыть лог") : T("Show Log", "Показать лог");
            UpdateWindowHeight();
            UpdateActionTooltips();
        }

        private void UpdateEngineContext(GameEngine engine)
        {
            selectedEngine = engine;
            bool busy = currentRun != null || externalRunning;
            bool showKey = engine == GameEngine.RpgMaker || engine == GameEngine.Godot || engine == GameEngine.Unreal;
            bool isUnity = engine == GameEngine.Unity;
            bool showJavaMode = engine == GameEngine.JavaJar;

            keyLabel.Visible = showKey;
            keyBox.Visible = showKey;
            jpgCopiesBox.Visible = engine == GameEngine.RpgMaker;
            if (engine == GameEngine.RpgMaker)
                jpgCopiesBox.Text = T("Also save JPG copies", "Сохранять JPG-копии");
            unityDecensorButton.Visible = isUnity;
            unityDecensorButton.Enabled = !busy && isUnity && Directory.Exists(GameFileLocator.InputDirectory(pathBox.Text.Trim()));
            javaModeLabel.Visible = showJavaMode;
            javaExtractModeBox.Visible = showJavaMode;
            extractModeButton.Enabled = !busy;
            looseModeButton.Enabled = !busy && GameFileLocator.IsExistingInput(pathBox.Text.Trim());
            startButton.Enabled = !busy && (CanExtractAssets(engine) || GameFileLocator.IsExistingInput(pathBox.Text.Trim()));
            collectLooseButton.Enabled = !busy && GameFileLocator.IsExistingInput(pathBox.Text.Trim());
            UpdateModeButtonTexts();
            UpdateUnlockerControls(busy);

            EngineInfoRegistry engineInfo = EngineInfoRegistry.For(engine);
            if (engineInfo.KeyLabelEn != null)
                keyLabel.Text = T(engineInfo.KeyLabelEn, engineInfo.KeyLabelRu);
            extractionHintLabel.Text = T(engineInfo.HintEn, engineInfo.HintRu);
            if (engine == GameEngine.Renpy)
            {
                extractionHintLabel.Text = GameFileLocator.FindRenpyArchives(pathBox.Text.Trim()).Count > 0
                    ? T("RPA archives will be extracted into separate folders.", "Архивы RPA будут извлечены в отдельные папки.")
                    : T("No RPA archives found. Open Ren'Py resources will be collected.", "Архивы RPA не найдены. Будут собраны открытые ресурсы Ren'Py.");
            }
            if (engine == GameEngine.JavaJar)
                javaModeLabel.Text = T("Java mode", "Режим Java");

            UpdateRuntimeStatusForEngine(engine);
            UpdateActionTooltips();
        }

        private void UpdateUnlockerControls(bool busy)
        {
            string rootPath = GameFileLocator.InputDirectory(pathBox.Text.Trim());
            bool installed = GetUnlockerDirectories(rootPath).Any();
            UpdateUnlockerLayout(selectedEngine == GameEngine.Renpy || installed);
            bool canInstall = !busy && selectedEngine == GameEngine.Renpy && Directory.Exists(rootPath);
            unlockerModeBox.Enabled = canInstall;
            unlockerButton.Enabled = canInstall;
            removeUnlockerButton.Enabled = !busy && installed;
        }

        private static bool CanExtractAssets(GameEngine engine)
        {
            return engine != GameEngine.Unknown;
        }

        private void UpdateUnlockerLayout(bool visible)
        {
            unlockerSectionLabel.Visible = visible;
            unlockerModeBox.Visible = visible;
            unlockerButton.Visible = visible;
            removeUnlockerButton.Visible = visible;
            if (unlockerLayoutVisible == visible)
            {
                UpdateWindowHeight();
                return;
            }

            int offset = visible ? ScaleLogicalHeight(UnlockerSectionHeight) : -ScaleLogicalHeight(UnlockerSectionHeight);
            foreach (Control control in new Control[] { pauseButton, cancelButton, openOutputButton, lastResultButton, toggleLogButton, progressBar, statusLabel, statsLabel, logPanel })
                control.Top += offset;
            unlockerLayoutVisible = visible;
            UpdateWindowHeight();
        }

        private void UpdateWindowHeight()
        {
            int logicalHeight = logExpanded ? ExpandedClientHeight : CompactClientHeight;
            if (!unlockerLayoutVisible) logicalHeight -= UnlockerSectionHeight;
            ClientSize = new Size(ClientSize.Width, ScaleLogicalHeight(logicalHeight));
        }

        private int ScaleLogicalHeight(int logicalHeight)
        {
            float currentDpi = CurrentAutoScaleDimensions.Height;
            return ScaleLogicalHeightForDpi(logicalHeight, currentDpi);
        }

        private static int ScaleLogicalHeightForDpi(int logicalHeight, float dpi)
        {
            return (int)Math.Round(logicalHeight * (dpi > 0 ? dpi / 96f : 1f));
        }

        private void UpdateEngineOverrideVisual(string confidence, string warning)
        {
            if (engineOverrideBox == null) return;
            if (SelectedForcedEngine() != GameEngine.Unknown)
            {
                engineOverrideBox.BackColor = Color.FromArgb(32, 74, 55);
                engineOverrideBox.ForeColor = Color.White;
            }
            else if (string.Equals(confidence, "low", StringComparison.OrdinalIgnoreCase) || !string.IsNullOrWhiteSpace(warning))
            {
                engineOverrideBox.BackColor = Color.FromArgb(82, 61, 28);
                engineOverrideBox.ForeColor = Color.White;
            }
            else
            {
                engineOverrideBox.BackColor = inputBack;
                engineOverrideBox.ForeColor = textColor;
            }
        }

        private void UpdateRuntimeStatusForEngine(GameEngine engine)
        {
            if (!UsesPortableRuntime(engine))
            {
                SetRuntimeStatus(
                    engine == GameEngine.Unknown
                        ? T("Runtime: waiting for a supported folder", "Runtime: выберите поддерживаемую папку")
                        : T("Runtime: not needed", "Runtime: не требуется"),
                    mutedColor);
                return;
            }
            if (PortableRuntime.IsReady)
            {
                SetRuntimeStatus(T("Runtime: ready", "Runtime: готов"), successColor);
                return;
            }

            SetRuntimeStatus(
                PortableRuntime.HasEmbeddedRuntime
                    ? T("Runtime: preparing on extraction", "Runtime: подготовится при извлечении")
                    : T("Runtime: downloads once on first extraction (~14 MB)", "Runtime: скачается один раз при извлечении (~14 МБ)"),
                warningColor);
        }

        private void SetRuntimeStatus(string text, Color color)
        {
            if (runtimeStatusLabel == null) return;
            runtimeStatusLabel.Text = text;
            runtimeStatusLabel.ForeColor = color;
        }
    }
}
