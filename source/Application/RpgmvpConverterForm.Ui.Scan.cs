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
    // Game path handling, drag and drop, engine override and the dry scan.
    public sealed partial class RpgmvpConverterForm
    {
        private void BrowseFolder()
        {
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = T("Select game folder", "Выберите папку игры");
                dialog.SelectedPath = Directory.Exists(pathBox.Text) ? pathBox.Text : "";
                if (dialog.ShowDialog(this) == DialogResult.OK)
                    ApplyGamePath(dialog.SelectedPath, true);
            }
        }

        private void OnDragEnter(object sender, DragEventArgs e)
        {
            if (e.Data != null && e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effect = DragDropEffects.Copy;
                SetDragHighlight(true);
            }
            else
            {
                SetDragHighlight(false);
            }
        }

        private void OnDragLeave(object sender, EventArgs e)
        {
            SetDragHighlight(false);
        }

        private void OnDragDrop(object sender, DragEventArgs e)
        {
            SetDragHighlight(false);
            string[] paths = e.Data == null ? null : e.Data.GetData(DataFormats.FileDrop) as string[];
            if (paths == null || paths.Length == 0) return;
            string path = paths[0];
            if (!string.IsNullOrWhiteSpace(path))
                ApplyGamePath(path, true);
            if (paths.Length > 1)
            {
                WriteLog("Multiple dropped items detected; using the first path only.");
                scanSummaryLabel.Text = T(
                    "Multiple items dropped. Using the first path only.",
                    "Перетащено несколько элементов. Используется только первый путь.");
            }
        }

        private void ApplyGamePath(string path, bool scan)
        {
            string detectedRoot = GameFileLocator.IsExistingInput(path) ? null : GameRootLocator.TryFindGameRoot(path);
            pathBox.Text = string.IsNullOrWhiteSpace(detectedRoot) ? path : detectedRoot;
            TryAutoDetectKey(GameFileLocator.InputDirectory(pathBox.Text));
            if (scan && IsHandleCreated && Visible)
            {
                Task ignored = RunDryScanAsync(false);
            }
        }

        private void OnProfileChanged()
        {
            string path = pathBox.Text.Trim();
            GameEngine engine = GameFileLocator.IsExistingInput(path) ? DetectEngineFast(path) : GameEngine.Unknown;
            UpdateEngineContext(EffectiveEngine(engine));
        }

        private GameEngine EffectiveEngine(GameEngine detected)
        {
            if (CurrentExtractionProfile().IsRecovery) return GameEngine.Unknown;
            GameEngine forced = SelectedForcedEngine();
            return forced == GameEngine.Unknown ? detected : forced;
        }

        private void BuildEngineOverrideItems()
        {
            if (engineOverrideBox == null) return;
            int selected = engineOverrideBox.SelectedIndex;
            updatingEngineOverrideItems = true;
            try
            {
                engineOverrideBox.Items.Clear();
                engineOverrideBox.Items.Add(T("Auto engine", "Авто движок"));
                for (int i = 1; i < EngineInfoRegistry.All.Length; i++)
                    engineOverrideBox.Items.Add(EngineInfoRegistry.All[i].OverrideLabel);
                engineOverrideBox.SelectedIndex = selected >= 0 && selected < engineOverrideBox.Items.Count ? selected : 0;
            }
            finally
            {
                updatingEngineOverrideItems = false;
            }
        }

        private void OnEngineOverrideChanged()
        {
            string path = pathBox == null ? "" : pathBox.Text.Trim();
            if (GameFileLocator.IsExistingInput(path))
                UpdateEngineContext(EffectiveEngine(DetectEngineFast(path)));
            else
                UpdateEngineContext(GameEngine.Unknown);
            UpdateDetectedEngineLabel();
            UpdateActionTooltips();
        }

        private GameEngine SelectedForcedEngine()
        {
            // Override box index 0 is Auto; engine rows follow enum order,
            // matching EngineInfoRegistry.All (whose index 0 is the Unknown row).
            if (engineOverrideBox == null || engineOverrideBox.SelectedIndex <= 0) return GameEngine.Unknown;
            int tableIndex = engineOverrideBox.SelectedIndex;
            if (tableIndex < 0 || tableIndex >= EngineInfoRegistry.All.Length) return GameEngine.Unknown;
            return EngineInfoRegistry.All[tableIndex].Engine;
        }

        private string BuildEngineLabel(GameEngine engine)
        {
            string suffix = SelectedForcedEngine() == GameEngine.Unknown ? "" : T(" (forced)", " (вручную)");
            return T("Engine: ", "Движок: ") + EngineName(engine) + suffix;
        }

        private void UpdateDetectedEngineLabel()
        {
            if (detectedEngineLabel == null) return;
            string path = pathBox == null ? "" : pathBox.Text.Trim();
            GameEngine engine = GameFileLocator.IsExistingInput(path) ? EffectiveEngine(DetectEngineFast(path)) : GameEngine.Unknown;
            detectedEngineLabel.Text = engine == GameEngine.Unknown && SelectedForcedEngine() == GameEngine.Unknown
                ? T("Engine: not detected", "Движок: не определён")
                : BuildEngineLabel(engine);
            detectedEngineLabel.ForeColor = engine == GameEngine.Unknown ? mutedColor : EngineColor(engine);
        }

        private void TryApplyStartupGamePath()
        {
            if (closing || IsDisposed) return;
            bool hasStartupArgument = !string.IsNullOrWhiteSpace(startupGamePath);
            string requestedPath = hasStartupArgument
                ? startupGamePath
                : GetStartupExecutableDirectory();
            // Filesystem probing is fast enough for the startup path; run
            // synchronously so callers (including tests) can inspect pathBox
            // immediately after this method returns.
            string initialRoot;
            try
            {
                initialRoot = GameRootLocator.TryFindGameRoot(requestedPath);
                if (string.IsNullOrWhiteSpace(initialRoot) && hasStartupArgument && GameFileLocator.IsExistingInput(requestedPath))
                    initialRoot = requestedPath;
            }
            catch
            {
                return;
            }
            if (string.IsNullOrWhiteSpace(initialRoot)) return;
            if (closing || IsDisposed) return;
            ApplyGamePath(hasStartupArgument ? requestedPath : initialRoot, false);
        }

        private static string GetStartupExecutableDirectory()
        {
            try
            {
                string executableDirectory = Path.GetDirectoryName(Application.ExecutablePath);
                if (!string.IsNullOrWhiteSpace(executableDirectory) && Directory.Exists(executableDirectory))
                    return executableDirectory;
            }
            catch
            {
            }
            return AppDomain.CurrentDomain.BaseDirectory;
        }

        private void OnPathChanged()
        {
            string path = pathBox.Text.Trim();
            if (!GameFileLocator.IsExistingInput(path))
            {
                detectedEngineLabel.Text = T("Engine: not detected", "Движок: не определён");
                detectedEngineLabel.ForeColor = mutedColor;
                scanSummaryLabel.Text = T("Select a folder or file, or drop it into this window.", "Выберите папку или файл либо перетащите в это окно.");
                UpdateEngineContext(GameEngine.Unknown);
                return;
            }

            TryAutoDetectKey(GameFileLocator.InputDirectory(path));
            GameEngine engine = EffectiveEngine(DetectEngineFast(path));
            detectedEngineLabel.Text = BuildEngineLabel(engine);
            detectedEngineLabel.ForeColor = EngineColor(engine);
            scanSummaryLabel.Text = T(
                "Ready to scan. Click Dry Run / Scan to inspect files before extraction.",
                "Готово к проверке. Нажмите «Проверить», чтобы просмотреть файлы перед извлечением.");
            UpdateEngineContext(engine);
        }

        private async Task RunDryScanAsync(bool showLog)
        {
            if (dryScanRunning)
            {
                CancelDryScan();
                return;
            }

            string inputPath = pathBox.Text.Trim();
            if (!GameFileLocator.IsExistingInput(inputPath))
            {
                WriteLog("Invalid path");
                return;
            }

            Cursor previous = Cursor;
            dryScanCancellation = new CancellationTokenSource();
            CancellationToken token = dryScanCancellation.Token;
            SetDryScanRunningState(true);
            Cursor = Cursors.WaitCursor;
            try
            {
                scanSummaryLabel.Text = T("Scanning in background. Click Cancel Scan to stop.", "Проверка в фоне. Нажмите «Отмена», чтобы остановить.");
                statusLabel.Text = T("Dry Run: scanning", "Проверка: сканирование");
                statsLabel.Text = T("Reading folders and archive lists...", "Чтение папок и списка архивов...");
                ScanSummary summary;
                string cacheKey = inputPath + "|engine=" + SelectedForcedEngine().ToString() + "|unity=" + UnityModeValue();
                GameEngine forcedEngine = SelectedForcedEngine();
                string unityMode = UnityModeValue();
                bool usedCache = false;
                // Cache fingerprint walk does I/O - keep it off the UI thread.
                summary = await Task.Run(delegate
                {
                    ScanSummary cached;
                    if (dryScanCache.TryGet(cacheKey, out cached))
                    {
                        usedCache = true;
                        return cached;
                    }
                    ScanSummary fresh = ScanSummaryBuilder.BuildScanSummaryCore(inputPath, token, forcedEngine, unityMode);
                    dryScanCache.Store(cacheKey, fresh);
                    return fresh;
                }, token);
                if (usedCache && showLog) WriteLog("Dry run: using cached scan summary.");
                token.ThrowIfCancellationRequested();
                if (!string.Equals(pathBox.Text.Trim(), inputPath, StringComparison.OrdinalIgnoreCase))
                    return;
                GameEngine engine = EffectiveEngine(summary.Engine);
                detectedEngineLabel.Text = BuildEngineLabel(engine);
                detectedEngineLabel.ForeColor = EngineColor(engine);
                UpdateEngineOverrideVisual(summary.DetectionConfidence, summary.CollectionWarning);
                string scanSummary = string.Format(
                    T(
                        "{0} archive(s), {1} candidate file(s), input size {2} (not estimated output)",
                        "{0} архив(а), {1} подходящих файлов, входной размер {2} (не оценка результата)"),
                    summary.ArchiveCount,
                    summary.FileCount,
                    PathAndFormatUtils.FormatBytes(summary.TotalBytes));
                if (!string.IsNullOrWhiteSpace(summary.UnknownExtensions))
                    scanSummary += T(" | Unknown: ", " | Неизвестные: ") + summary.UnknownExtensions;
                if (!string.IsNullOrWhiteSpace(summary.TopExtensions))
                    scanSummary += T(" | Top: ", " | Топ: ") + summary.TopExtensions;
                if (!string.IsNullOrWhiteSpace(summary.DetectionConfidence))
                    scanSummary += " | Confidence: " + summary.DetectionConfidence;
                if (!string.IsNullOrWhiteSpace(summary.CollectionWarning))
                    scanSummary += T(" | Warning: collection folder?", " | Внимание: папка-коллекция?");
                if (!string.IsNullOrWhiteSpace(summary.RouteHints))
                    scanSummary += T(" | Route: ", " | Маршрут: ") + ShortUiText(summary.RouteHints, 140);
                if (!string.IsNullOrWhiteSpace(summary.UnityPrediction))
                    scanSummary += T(" | Unity forecast: ", " | Unity прогноз: ") + ShortUiText(summary.UnityPrediction, 140);
                scanSummaryLabel.Text = scanSummary;
                string preflight = BuildPreflightSummary(inputPath, engine, summary);
                statsLabel.Text = ShortUiText(preflight.Replace(Environment.NewLine, " | "), 150);
                UpdateEngineContext(engine);
                if (showLog)
                {
                    WriteLog("Dry run: " + EngineName(summary.Engine) + (SelectedForcedEngine() == GameEngine.Unknown ? "" : " (forced)"));
                    WriteLog("Found: " + summary.ArchiveCount + " archive(s), " + summary.FileCount + " candidate file(s), input size " + PathAndFormatUtils.FormatBytes(summary.TotalBytes));
                    foreach (string line in preflight.Split(new[] { Environment.NewLine }, StringSplitOptions.RemoveEmptyEntries))
                        WriteLog(line);
                    if (!string.IsNullOrWhiteSpace(summary.UnknownExtensions))
                        WriteLog("Unknown extensions: " + summary.UnknownExtensions);
                    if (!string.IsNullOrWhiteSpace(summary.TopExtensions))
                        WriteLog("Top extensions: " + summary.TopExtensions);
                    if (!string.IsNullOrWhiteSpace(summary.LargestFiles))
                        WriteLog("Largest inputs: " + summary.LargestFiles);
                    if (!string.IsNullOrWhiteSpace(summary.DetectionConfidence))
                        WriteLog("Detection confidence: " + summary.DetectionConfidence + (string.IsNullOrWhiteSpace(summary.DetectionNotes) ? "" : " | " + summary.DetectionNotes));
                    if (!string.IsNullOrWhiteSpace(summary.CollectionWarning))
                        WriteLog("Warning: " + summary.CollectionWarning);
                    if (!string.IsNullOrWhiteSpace(summary.RouteHints))
                        WriteLog("Route hints: " + summary.RouteHints);
                }
            }
            catch (OperationCanceledException)
            {
                scanSummaryLabel.Text = T("Dry Run cancelled.", "Проверка отменена.");
                statusLabel.Text = T("Scan cancelled", "Проверка отменена");
                if (showLog) WriteLog("Dry run cancelled.");
            }
            catch (Exception ex)
            {
                scanSummaryLabel.Text = T("Dry Run failed. See log.", "Проверка не удалась. Смотрите лог.");
                WriteLog("Dry run failed: " + ex.Message);
            }
            finally
            {
                SetDryScanRunningState(false);
                if (dryScanCancellation != null)
                {
                    dryScanCancellation.Dispose();
                    dryScanCancellation = null;
                }
                Cursor = previous;
            }
        }

        private string BuildPreflightSummary(string inputPath, GameEngine engine, ScanSummary summary)
        {
            string rootPath = GameFileLocator.InputDirectory(inputPath);
            return PreflightBuilder.Build(new PreflightInfo
            {
                EngineName = EngineName(engine),
                ProfileName = ExtractionProfileName(),
                OutputDir = GetDefaultOutputFolder(rootPath, engine),
                FileCount = summary.FileCount,
                ArchiveCount = summary.ArchiveCount,
                TotalSize = PathAndFormatUtils.FormatBytes(summary.TotalBytes),
                ExistingOutputPolicy = Directory.Exists(GetDefaultOutputFolder(rootPath, engine)) ? "ask-delete" : "new",
                OutputExists = Directory.Exists(GetDefaultOutputFolder(rootPath, engine)),
                DiagnosticsOnly = IsDiagnosticsOnlyProfile(),
                UsesPortableRuntime = EngineInfoRegistry.For(engine).UsesRuntime,
                IsRpgMaker = engine == GameEngine.RpgMaker,
                HasManualKey = keyBox != null && !string.IsNullOrWhiteSpace(keyBox.Text),
                IsUnreal = engine == GameEngine.Unreal,
                IsUnity = engine == GameEngine.Unity,
                UnityMode = UnityModeValue(),
                UnknownExtensions = summary.UnknownExtensions,
                TopExtensions = summary.TopExtensions,
                LargestInputs = summary.LargestFiles,
                RouteHints = summary.RouteHints,
                UnityPrediction = summary.UnityPrediction,
                UnityArchivePreview = engine == GameEngine.Unity ? UnityArchiveDiscovery.BuildArchiveSummary(rootPath, 4) : "",
                ExcludedFolders = engine == GameEngine.Unity ? UnityArchiveDiscovery.BuildSkippedFolderSummary(rootPath) : "",
                DetectionConfidence = summary.DetectionConfidence,
                DetectionNotes = summary.DetectionNotes,
                CollectionWarning = summary.CollectionWarning
            });
        }

        private static string GetDefaultOutputFolder(string rootPath, GameEngine engine)
        {
            return Path.Combine(rootPath, "extracted", EngineInfoRegistry.For(engine).OutputFolder);
        }

        private void CancelDryScan()
        {
            if (dryScanCancellation != null)
                dryScanCancellation.Cancel();
        }
    }
}
