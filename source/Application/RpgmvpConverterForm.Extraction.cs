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
    public sealed partial class RpgmvpConverterForm
    {
        private async Task StartDetectedExtractionAsync()
        {
            if (IsDiagnosticsOnlyProfile())
            {
                await RunDryScanAsync(true);
                return;
            }

            string inputPath = pathBox.Text.Trim();
            string rootPath = GameFileLocator.InputDirectory(inputPath);
            if (!Directory.Exists(rootPath))
            {
                WriteLog("Invalid path");
                return;
            }

            GameEngine detectedEngine = DetectEngine(inputPath);
            GameEngine engine = EffectiveEngine(detectedEngine);
            if (SelectedForcedEngine() == GameEngine.Unknown)
            {
                string warning = ScanSummaryBuilder.BuildCollectionFolderWarning(inputPath, rootPath);
                if (!string.IsNullOrWhiteSpace(warning))
                {
                    DialogResult choice = MessageBox.Show(
                        warning + Environment.NewLine + Environment.NewLine +
                        T("Continue extraction from this folder?", "Продолжить извлечение из этой папки?"),
                        T("Possible collection folder", "Возможно выбрана папка-коллекция"),
                        MessageBoxButtons.YesNo,
                        MessageBoxIcon.Warning);
                    if (choice != DialogResult.Yes) return;
                }
            }
            if (engine == GameEngine.Unity)
            {
                await StartUnityExtractionAsync();
                return;
            }
            if (engine == GameEngine.Renpy)
            {
                await StartRenpyExtractionAsync();
                return;
            }
            if (engine == GameEngine.Godot)
            {
                await StartGodotExtractionAsync();
                return;
            }
            if (engine == GameEngine.Kirikiri)
            {
                string kirikiriRoot = GameFileLocator.InputDirectory(pathBox.Text.Trim());
                if (KirikiriXp3Extractor.HasStandardArchives(kirikiriRoot, Path.Combine(kirikiriRoot, "extracted", "kirikiri")))
                    await StartLocalExtractionAsync("KiriKiri XP3", "kirikiri", RunKirikiriNativeExtraction);
                else
                    await StartPortableScriptExtractionAsync("KiriKiri XP3", "kirikiri", "extract_xp3.py", "RpgmvpConverterWinForms.scripts.extract_xp3.py", new string[0]);
                return;
            }
            if (engine == GameEngine.Unreal)
            {
                var unrealExtractor = new PythonUnrealPakExtractor();
                if (!unrealExtractor.CanExtract(rootPath) && !GameFileLocator.HasIoStoreArchives(rootPath))
                {
                    WriteLog("No Unreal PAK archives found.");
                    return;
                }
                string outputDir = Path.Combine(rootPath, "extracted", "unreal");
                lastOutputDir = outputDir;
                if (!await TryResetExtractionRootForOutputAsync(outputDir)) return;
                SetExternalRunningState(true, "Unreal experimental");
                WriteLog("Unreal PAK extraction started");
                string optionalKey = keyBox.Text.Trim();

                OperationResult result;
                try
                {
                    result = await Task.Run(delegate
                    {
                        return RunUnrealExtraction(rootPath, outputDir, unrealExtractor, optionalKey);
                    });
                }
                catch (Exception ex)
                {
                    result = OperationResult.Failed("Unreal experimental", outputDir, ex.Message);
                }
                SetExternalRunningState(false, "Unreal experimental");
                CompleteExternalOperation(result);
                return;
            }
            if (engine == GameEngine.Nwjs)
            {
                await StartNwjsExtractionAsync();
                return;
            }
            if (engine == GameEngine.WolfRpg)
            {
                await StartWolfExtractionAsync();
                return;
            }
            if (engine == GameEngine.TyranoScript)
            {
                await StartTyranoExtractionAsync();
                return;
            }
            if (engine == GameEngine.JavaJar)
            {
                await StartJavaExtractionAsync();
                return;
            }
            if (engine == GameEngine.AndroidApk)
            {
                await StartAndroidApkExtractionAsync();
                return;
            }
            if (engine == GameEngine.SrpgStudio)
            {
                await StartSrpgStudioExtractionAsync();
                return;
            }
            if (engine == GameEngine.PixelGameMaker)
            {
                await StartPixelGameMakerExtractionAsync();
                return;
            }
            if (engine == GameEngine.Flash)
            {
                await StartFlashExtractionAsync();
                return;
            }
            if (engine == GameEngine.Electron)
            {
                await StartElectronExtractionAsync();
                return;
            }
            if (engine == GameEngine.Html)
            {
                await StartHtmlExtractionAsync();
                return;
            }
            if (engine == GameEngine.Qsp)
            {
                await StartQspExtractionAsync();
                return;
            }
            if (engine == GameEngine.Rags)
            {
                await StartRagsExtractionAsync();
                return;
            }
            if (engine == GameEngine.LegacyRpgMaker)
            {
                await StartLegacyRpgMakerExtractionAsync();
                return;
            }
            if (engine == GameEngine.GameMaker)
            {
                await StartGameMakerExtractionAsync();
                return;
            }
            if (engine == GameEngine.SpakDat)
            {
                await StartSpakDatExtractionAsync();
                return;
            }
            if (engine == GameEngine.PygamePyInstaller)
            {
                await StartPygamePyInstallerExtractionAsync();
                return;
            }
            if (engine == GameEngine.DataArc)
            {
                await StartDataArcExtractionAsync();
                return;
            }
            if (engine == GameEngine.Hsp)
            {
                await StartHspExtractionAsync();
                return;
            }
            if (engine == GameEngine.AliceSact)
            {
                await StartAliceSactExtractionAsync();
                return;
            }
            if (engine != GameEngine.RpgMaker)
            {
                await StartSignatureRecoveryAsync();
                return;
            }

            await StartRpgmExtractionAsync(rootPath);
        }

        private async Task StartRpgmExtractionAsync(string rootPath)
        {
            if (currentRun != null || externalRunning) return;

            byte[] keyBytes;
            if (string.IsNullOrWhiteSpace(keyBox.Text))
            {
                string detectedKey = RpgmKeyFinder.TryFindKey(rootPath);
                if (string.IsNullOrWhiteSpace(detectedKey))
                    detectedKey = TryReconstructKey(rootPath);
                if (string.IsNullOrWhiteSpace(detectedKey))
                {
                    WriteLog("Could not determine RPGM encryption key.");
                    return;
                }
                keyBox.Text = detectedKey;
            }

            try { keyBytes = RpgmKeyFinder.ParseKey(keyBox.Text); }
            catch
            {
                WriteLog("Invalid HEX key format.");
                return;
            }

            if (!ValidateRpgmKey(rootPath, keyBytes)) return;

            string outputDir = Path.Combine(rootPath, "extracted", "rpgm");
            if (!await TryResetExtractionRootForOutputAsync(outputDir)) return;

            List<string> files = GameFileLocator.GetFilesToConvert(rootPath);
            if (files.Count == 0)
            {
                WriteLog("No .rpgmvp/.png_ files found.");
                return;
            }

            currentRun = new ConversionRun(rootPath, files, keyBytes, jpgCopiesBox != null && jpgCopiesBox.Checked);
            lastOutputDir = currentRun.OutputDir;
            SetRpgmRunningState(true);
            progressBar.Maximum = Math.Max(files.Count, 1);
            progressBar.Value = 0;
            statusLabel.Text = "RPGM: preparing...";
            statsLabel.Text = "Processed: 0 / " + files.Count + " | Size: -- | ETA: --:--";
            WriteLog("RPGM extraction started: " + files.Count + " file(s)");
            uiTimer.Start();
            currentRun.Start();

            ConversionRun finished = currentRun;
            try
            {
                await finished.Completion;
            }
            catch (OperationCanceledException) { }
            finally
            {
                FinishRpgmExtraction(finished);
            }
        }

        private enum RpgmKeyCheck { Valid, Invalid, Unverifiable }

        private bool ValidateRpgmKey(string rootPath, byte[] keyBytes)
        {
            string failure = null;
            RpgmKeyCheck check = CheckRpgmKey(rootPath, keyBytes, out failure);
            if (check == RpgmKeyCheck.Valid) return true;
            if (check == RpgmKeyCheck.Invalid) return false;

            WriteLog("RPGM key could not be verified: " + failure);
            DialogResult answer = MessageBox.Show(
                this,
                T("The key could not be verified against any encrypted file:\n" + failure + "\n\nContinue anyway? A wrong key produces unusable images.",
                  "Не удалось проверить ключ ни на одном зашифрованном файле:\n" + failure + "\n\nПродолжить? Неверный ключ даст неработающие картинки."),
                T("RPGM key check", "Проверка ключа RPGM"),
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);
            return answer == DialogResult.Yes;
        }

        private RpgmKeyCheck CheckRpgmKey(string rootPath, byte[] keyBytes, out string failure)
        {
            failure = null;
            int unreadable = 0;
            string firstUnreadable = null;
            try
            {
                foreach (string file in GameFileLocator.GetFilesToConvert(rootPath))
                {
                    if (ExtractionPathUtils.SafeFileLength(file) <= 32) continue;
                    byte[] bytes;
                    try { bytes = File.ReadAllBytes(file); }
                    catch (Exception ex)
                    {
                        unreadable++;
                        if (firstUnreadable == null) firstUnreadable = Path.GetFileName(file) + ": " + ex.Message;
                        continue;
                    }
                    if (!RpgmCrypt.HasEncryptedHeader(bytes)) continue;
                    if (RpgmCrypt.ValidateKey(bytes, keyBytes)) return RpgmKeyCheck.Valid;
                    WriteLog("RPGM key does not fit " + Path.GetFileName(file) + ": files would decrypt to garbage. Check the key or the file origins (PNG and JPG assets share one key).");
                    return RpgmKeyCheck.Invalid;
                }
            }
            catch (Exception ex)
            {
                failure = ex.Message;
                return RpgmKeyCheck.Unverifiable;
            }
            if (unreadable > 0)
            {
                failure = unreadable + " file(s) could not be read (first: " + firstUnreadable + ")";
                return RpgmKeyCheck.Unverifiable;
            }
            return RpgmKeyCheck.Valid;
        }

        private async Task StartRenpyExtractionAsync()
        {
            if (currentRun != null || externalRunning) return;

            string inputPath = pathBox.Text.Trim();
            string rootPath = GameFileLocator.InputDirectory(inputPath);
            string gameFolder = GameFileLocator.GetRenpyGameFolder(inputPath);
            List<string> archives = GameFileLocator.FindRenpyArchives(inputPath);
            if (archives.Count == 0)
            {
                await StartRenpyLooseExtractionAsync(rootPath, gameFolder);
                return;
            }

            string outputDir = Path.Combine(rootPath, "extracted", "renpy");
            lastOutputDir = outputDir;
            if (!await TryResetExtractionRootForOutputAsync(outputDir)) return;
            SetExternalRunningState(true, "Ren'Py");
            progressBar.Maximum = Math.Max(archives.Count, 1);
            progressBar.Value = 0;
            List<bool> nativeSupport = new List<bool>(archives.Count);
            bool needPython = false;
            foreach (string archive in archives)
            {
                bool supported = RpaExtractor.HasNativeSupport(archive);
                nativeSupport.Add(supported);
                if (!supported) needPython = true;
            }
            if (needPython && !EnsurePortableRuntimeAvailable(GameEngine.Renpy)) return;
            WriteLog("Ren'Py extraction started" + (needPython ? " with unrpa 2.3.0" : " (native, no runtime needed)") + ": " + archives.Count + " archive(s)");

            OperationResult result;
            try
            {
                result = await Task.Run(delegate { return RunRenpyExtraction(gameFolder, archives, nativeSupport, outputDir); });
            }
            catch (Exception ex)
            {
                result = OperationResult.Failed("Ren'Py", outputDir, ex.Message);
            }
            SetExternalRunningState(false, "Ren'Py");
            CompleteExternalOperation(result);
        }

        private OperationResult RunRenpyExtraction(string gameFolder, List<string> archives, List<bool> nativeSupport, string outputDir)
        {
            DateTime start = DateTime.UtcNow;
            int errors = 0;
            int renamed = 0;
            Directory.CreateDirectory(outputDir);
            for (int i = 0; i < archives.Count; i++)
            {
                string archive = archives[i];
                string relative = ExtractionPathUtils.MakeRelativePath(gameFolder, archive);
                string subfolder = Path.ChangeExtension(relative, null);
                string archiveOutput = Path.Combine(outputDir, ExtractionPathUtils.SanitizeRelativePath(subfolder));
                bool pathRenamed;
                archiveOutput = ExtractionPathUtils.GetUniqueDirectoryPath(archiveOutput, out pathRenamed);
                if (pathRenamed) renamed++;
                Directory.CreateDirectory(archiveOutput);

                BeginUi(delegate
                {
                    statusLabel.Text = "Ren'Py: " + Path.GetFileName(archive);
                    progressBar.Value = Math.Min(i, progressBar.Maximum);
                    statsLabel.Text = "Archives: " + i + " / " + archives.Count;
                });
                SafeLog("Processing RPA: " + relative);

                if (i < nativeSupport.Count && nativeSupport[i])
                {
                    try
                    {
                        RpaExtractionResult native = RpaExtractor.ExtractArchive(archive, archiveOutput, delegate(string line) { SafeLog(line); });
                        SafeLog("Ren'Py native: " + native.Extracted + " file(s), " + PathAndFormatUtils.FormatBytes(native.Bytes));
                    }
                    catch (Exception ex)
                    {
                        errors++;
                        SafeLog("WARN:" + Path.GetFileName(archive) + ": " + ex.Message);
                    }
                    continue;
                }

                ProcessStartInfo psi = CreatePythonProcessInfo();
                psi.Arguments = "-m unrpa -m -p " + ExtractionPathUtils.QuoteArg(archiveOutput) + " " + ExtractionPathUtils.QuoteArg(archive);
                int exitCode = processRunner.Run(psi, delegate(string line) { SafeLog(line); });
                if (exitCode != 0) errors++;
            }

            FileStats stats = PathAndFormatUtils.GetFileStats(outputDir);
            return new OperationResult("Ren'Py", outputDir, stats.Count, stats.Bytes, errors, renamed, DateTime.UtcNow - start);
        }

        private async Task StartRenpyLooseExtractionAsync(string rootPath, string gameFolder)
        {
            string outputDir = Path.Combine(rootPath, "extracted", "renpy", "loose");
            lastOutputDir = outputDir;
            if (!await TryResetExtractionRootForOutputAsync(outputDir)) return;
            SetExternalRunningState(true, "Ren'Py loose files");
            WriteLog("Ren'Py resources are already open. Collecting loose files.");
            OperationResult result;
            try
            {
                result = await Task.Run(delegate
                {
                    DateTime start = DateTime.UtcNow;
                    string mode = LooseModeValue();
                    List<string> files = AssetCollectors.GetLooseResourceFiles(gameFolder, outputDir);
                    files = GameFileLocator.FilterLooseCollectionFiles(files, mode);
                    CollectorResult copied = AssetCollectors.CopyFiles(gameFolder, files, outputDir, "");
                    return new OperationResult("Ren'Py loose resources (" + mode + ")", outputDir, copied.Extracted, copied.Bytes, 0, copied.Renamed, copied.Skipped, DateTime.UtcNow - start);
                });
            }
            catch (Exception ex)
            {
                result = OperationResult.Failed("Ren'Py loose resources", outputDir, ex.Message);
            }
            SetExternalRunningState(false, "Ren'Py loose files");
            CompleteExternalOperation(result);
        }

        private async Task StartUnityExtractionAsync()
        {
            if (currentRun != null || externalRunning) return;

            string rootPath = GameFileLocator.InputDirectory(pathBox.Text.Trim());
            if (!Directory.Exists(rootPath) || !GameProbes.IsUnityGame(rootPath))
            {
                MessageBox.Show("No Unity game found. Select a folder containing *_Data or UnityPlayer.dll.", "Unity Extractor", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (!EnsurePortableRuntimeAvailable(GameEngine.Unity)) return;

            List<string> bundles = UnityArchiveDiscovery.FindBundleLikeArchives(rootPath);
            bool includeBundles = true;
            if (bundles.Count > 0)
            {
                long bytes = bundles.Sum(delegate(string file) { return ExtractionPathUtils.SafeFileLength(file); });
                includeBundles = MessageBox.Show(
                    "Found " + bundles.Count + " Unity bundle-like file(s), " + PathAndFormatUtils.FormatBytes(bytes) + ".\n\nExtract .bundle/.unity3d and Addressables UnityFS archives too?",
                    "Unity Bundles",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question) == DialogResult.Yes;
            }

            string mode = UnityModeValue();
            UnityExtractionConfig config = UnityExtractionConfig.Create(mode, includeBundles);
            string outputDir = Path.Combine(rootPath, "extracted", "unity");
            lastOutputDir = outputDir;
            if (!await TryResetExtractionRootForOutputAsync(outputDir)) return;
            SetExternalRunningState(true, "Unity");
            WriteLog("Unity extraction started: " + mode + (includeBundles ? " with bundles" : " without bundles"));

            OperationResult result;
            try
            {
                result = await Task.Run(delegate { return RunUnityExtraction(rootPath, outputDir, config); });
            }
            catch (Exception ex)
            {
                result = OperationResult.Failed("Unity", outputDir, ex.Message);
            }
            SetExternalRunningState(false, "Unity");
            CompleteExternalOperation(result);
        }

        private OperationResult RunUnityExtraction(string rootPath, string outputDir, UnityExtractionConfig config)
        {
            DateTime start = DateTime.UtcNow;
            Directory.CreateDirectory(outputDir);
            string scriptPath = PortableRuntime.CreateSessionFilePath("extract_unity.py");
            PythonScriptWriter.Write(scriptPath, "RpgmvpConverterWinForms.scripts.extract_unity.py");

            int extracted = 0;
            long bytes = 0;
            int errors = 0;
            int renamed = 0;
            int skipped = 0;
            string unityPhase = "scan";

            ProcessStartInfo psi = CreatePythonProcessInfo();
            psi.Arguments = ExtractionPathUtils.QuoteArg(scriptPath);
            config.ApplyTo(psi, rootPath, outputDir);

            int exitCode = processRunner.Run(psi, delegate(string line)
            {
                if (line.StartsWith("TOTAL:", StringComparison.Ordinal))
                {
                    int total = PathAndFormatUtils.ParseInt(line, 1);
                    BeginUi(delegate
                    {
                        progressBar.Maximum = Math.Max(total, 1);
                        progressBar.Value = 0;
                        statusLabel.Text = T("Unity: scan complete", "Unity: проверка завершена");
                        statsLabel.Text = T("Archives found: ", "Архивов найдено: ") + total;
                    });
                }
                else if (line.StartsWith("PHASE:", StringComparison.Ordinal))
                {
                    unityPhase = line.Substring("PHASE:".Length).Trim();
                    BeginUi(delegate
                    {
                        if (unityPhase == "scan")
                        {
                            progressBar.Value = 0;
                            statusLabel.Text = T("Unity: scanning files", "Unity: поиск файлов");
                            statsLabel.Text = T("Looking for .assets, .bundle, .unity3d and direct media files...", "Поиск .assets, .bundle, .unity3d и открытых медиа...");
                        }
                        else if (unityPhase == "direct")
                        {
                            progressBar.Value = 0;
                            statusLabel.Text = T("Unity: copying direct media", "Unity: копирование открытых медиа");
                            statsLabel.Text = T("Copying files already present outside Unity archives...", "Копирование файлов, которые уже лежат вне Unity-архивов...");
                        }
                        else if (unityPhase == "archives")
                        {
                            progressBar.Value = 0;
                            statusLabel.Text = T("Unity: extracting archives", "Unity: извлечение архивов");
                            statsLabel.Text = T("Exporting textures/videos from Unity archives...", "Экспорт текстур/видео из Unity-архивов...");
                        }
                    });
                }
                else if (line.StartsWith("DIRECT_PROGRESS:", StringComparison.Ordinal))
                {
                    int processed = PathAndFormatUtils.ParseInt(line, 1);
                    int total = PathAndFormatUtils.ParseInt(line, 2);
                    long currentBytes = PathAndFormatUtils.ParseLong(line, 3);
                    BeginUi(delegate
                    {
                        progressBar.Maximum = Math.Max(total, 1);
                        progressBar.Value = Math.Min(processed, progressBar.Maximum);
                        statusLabel.Text = T("Unity direct media: ", "Unity открытые медиа: ") + processed + " / " + total;
                        statsLabel.Text = T("Copied direct files: ", "Скопировано открытых файлов: ") + processed + " / " + total + T(" | Size: ", " | Размер: ") + PathAndFormatUtils.FormatBytes(currentBytes);
                    });
                }
                else if (line.StartsWith("PROGRESS:", StringComparison.Ordinal))
                {
                    int processed = PathAndFormatUtils.ParseInt(line, 1);
                    int total = PathAndFormatUtils.ParseInt(line, 2);
                    long currentBytes = PathAndFormatUtils.ParseLong(line, 3);
                    BeginUi(delegate
                    {
                        progressBar.Maximum = Math.Max(total, 1);
                        progressBar.Value = Math.Min(processed, progressBar.Maximum);
                        statusLabel.Text = T("Unity archives: ", "Unity архивы: ") + processed + " / " + total;
                        statsLabel.Text = T("Archives: ", "Архивы: ") + processed + " / " + total + T(" | Extracted size: ", " | Извлечено: ") + PathAndFormatUtils.FormatBytes(currentBytes);
                    });
                }
                else if (line.StartsWith("RESULT:", StringComparison.Ordinal))
                {
                    extracted = PathAndFormatUtils.ParseInt(line, 1);
                    bytes = PathAndFormatUtils.ParseLong(line, 2);
                    errors = PathAndFormatUtils.ParseInt(line, 3);
                    renamed = PathAndFormatUtils.ParseInt(line, 4);
                    skipped = PathAndFormatUtils.ParseInt(line, 5);
                }
                else
                {
                    SafeLog(line);
                }
            });

            if (exitCode != 0 && errors == 0) errors = 1;
            return new OperationResult("Unity", outputDir, extracted, bytes, errors, renamed, skipped, DateTime.UtcNow - start);
        }

        private async Task StartNwjsExtractionAsync()
        {
            if (currentRun != null || externalRunning) return;

            string rootPath = GameFileLocator.InputDirectory(pathBox.Text.Trim());
            if (!Directory.Exists(rootPath) || !GameProbes.IsNwjsGame(rootPath))
            {
                MessageBox.Show("No NWJS game found. Select a folder containing www, package.json, package.nw or app.nw.", "NWJS Extractor", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string outputDir = Path.Combine(rootPath, "extracted", "nwjs");
            lastOutputDir = outputDir;
            if (!await TryResetExtractionRootForOutputAsync(outputDir)) return;
            localCopyCancellationRequested = false;
            SetExternalRunningState(true, "NWJS");
            WriteLog("NWJS file extraction started");

            OperationResult result;
            try
            {
                result = await Task.Run(delegate { return RunNwjsExtraction(rootPath, outputDir); });
            }
            catch (OperationCanceledException)
            {
                result = OperationResult.Failed("NWJS", outputDir, "cancelled");
            }
            catch (Exception ex)
            {
                result = OperationResult.Failed("NWJS", outputDir, ex.Message);
            }
            SetExternalRunningState(false, "NWJS");
            CompleteExternalOperation(result);
        }

        private OperationResult RunNwjsExtraction(string rootPath, string outputDir)
        {
            DateTime start = DateTime.UtcNow;
            Directory.CreateDirectory(outputDir);
            List<string> looseFiles = GameFileLocator.GetNwjsLooseFiles(rootPath, outputDir);
            List<string> archives = GameFileLocator.FindNwjsPackageArchives(rootPath);
            int total = looseFiles.Count + archives.Count;
            int processed = 0;
            int extracted = 0;
            long bytes = 0;
            int errors = 0;
            int renamed = 0;
            int skipped = 0;

            BeginUi(delegate
            {
                progressBar.Maximum = Math.Max(total, 1);
                progressBar.Value = 0;
                statusLabel.Text = "NWJS: found " + looseFiles.Count + " loose file(s), " + archives.Count + " archive(s)";
            });

            foreach (string source in looseFiles)
            {
                ThrowIfLocalCopyCancelled();
                try
                {
                    string originalRelative = ExtractionPathUtils.MakeRelativePath(rootPath, source);
                    string relative = HiddenMediaExtensions.NormalizeRelativePath(originalRelative, source);
                    FileExporter.DeleteStaleRenamedOutput(outputDir, Path.Combine("loose", originalRelative), Path.Combine("loose", relative));
                    string destination = ExtractionPathUtils.GetSafeOutputPath(outputDir, Path.Combine("loose", relative));
                    Directory.CreateDirectory(Path.GetDirectoryName(destination));
                    File.Copy(source, destination, true);
                    extracted++;
                    bytes += ExtractionPathUtils.SafeFileLength(destination);
                }
                catch (Exception ex)
                {
                    errors++;
                    SafeLog("WARN:" + source + ":" + ex.Message);
                }
                processed++;
                UpdateNwjsProgress(processed, total, bytes);
            }

            foreach (string archive in archives)
            {
                ThrowIfLocalCopyCancelled();
                try
                {
                    NwjsCopyStats stats = ExtractNwjsZipArchive(archive, outputDir);
                    extracted += stats.Extracted;
                    bytes += stats.Bytes;
                    renamed += stats.Renamed;
                    skipped += stats.Skipped;
                }
                catch (InvalidDataException ex)
                {
                    skipped++;
                    SafeLog("NWJS package skipped: " + archive + ": " + ex.Message);
                }
                catch (Exception ex)
                {
                    errors++;
                    SafeLog("WARN:" + archive + ":" + ex.Message);
                }
                processed++;
                UpdateNwjsProgress(processed, total, bytes);
            }

            return new OperationResult("NWJS", outputDir, extracted, bytes, errors, renamed, skipped, DateTime.UtcNow - start);
        }

        private void UpdateNwjsProgress(int processed, int total, long bytes)
        {
            UpdateLocalProgress("NWJS", processed, total, bytes);
        }

        private void UpdateLocalProgress(string operation, int processed, int total, long bytes)
        {
            ExtractionProgressEvent progress = new ExtractionProgressEvent(operation, processed, total, bytes);
            OnExtractionProgress(progress);
        }

        private void OnExtractionProgress(ExtractionProgressEvent progress)
        {
            BeginUi(delegate
            {
                progressBar.Maximum = Math.Max(progress.Total, 1);
                progressBar.Value = Math.Min(progress.Processed, progressBar.Maximum);
                statusLabel.Text = progress.Operation + ": " + progress.Processed + " / " + progress.Total;
                statsLabel.Text = T("Sources: ", "Источники: ") + progress.Processed + " / " + progress.Total + T(" | Size: ", " | Размер: ") + PathAndFormatUtils.FormatBytes(progress.Bytes);
            });
        }

        private void ThrowIfLocalCopyCancelled()
        {
            if (localCopyCancellationRequested)
                throw new OperationCanceledException();
            if (localExtractionContext != null)
                localExtractionContext.ThrowIfCancellationRequested();
        }

        private bool IsLocalCopyCancelled()
        {
            return localCopyCancellationRequested
                || (localExtractionContext != null && localExtractionContext.IsCancellationRequested);
        }

        private NwjsCopyStats ExtractNwjsZipArchive(string archivePath, string outputDir)
        {
            return fileExporter.ExtractZipArchive(archivePath, outputDir, Path.Combine("archives", Path.GetFileNameWithoutExtension(archivePath)), null, null, true);
        }

        private async Task StartTyranoExtractionAsync()
        {
            await StartLocalExtractionAsync("TyranoScript", "tyrano", delegate(string rootPath, string outputDir)
            {
                return RunTyranoExtraction(rootPath, outputDir);
            });
        }

        private async Task StartJavaExtractionAsync()
        {
            string mode = JavaModeValue();
            await StartLocalExtractionAsync("Java game / JAR", "java", delegate(string rootPath, string outputDir)
            {
                return RunJavaExtractionWithMode(rootPath, outputDir, mode);
            });
        }

        private async Task StartFlashExtractionAsync()
        {
            await StartLocalExtractionAsync("Flash SWF experimental", "flash", delegate(string rootPath, string outputDir)
            {
                return RunFlashExtraction(rootPath, outputDir);
            });
        }

        private async Task StartElectronExtractionAsync()
        {
            await StartLocalExtractionAsync("Electron ASAR", "electron", delegate(string rootPath, string outputDir)
            {
                return RunElectronExtraction(rootPath, outputDir);
            });
        }

        private async Task StartWolfExtractionAsync()
        {
            await StartLocalExtractionAsync("WOLF RPG", "wolf", delegate(string rootPath, string outputDir)
            {
                return RunWolfExtraction(rootPath, outputDir);
            });
        }

        private async Task StartHtmlExtractionAsync()
        {
            await StartLocalExtractionAsync("HTML game", "html", delegate(string inputPath, string outputDir)
            {
                return RunCollectorExtraction("HTML game", inputPath, outputDir, AssetCollectors.GetHtmlFiles(inputPath, outputDir));
            });
        }

        private async Task StartQspExtractionAsync()
        {
            await StartLocalExtractionAsync("QSP", "qsp", delegate(string inputPath, string outputDir)
            {
                return RunCollectorExtraction("QSP", inputPath, outputDir, AssetCollectors.GetQspFiles(inputPath, outputDir));
            });
        }

        private async Task StartRagsExtractionAsync()
        {
            await StartLocalExtractionAsync("RAGS experimental", "rags", delegate(string inputPath, string outputDir)
            {
                DateTime start = DateTime.UtcNow;
                CollectorResult extracted = AssetCollectors.ExtractRags(inputPath, outputDir);
                AssetCollectors.WriteDiagnostics(inputPath, outputDir);
                return new OperationResult("RAGS experimental media recovery", outputDir, extracted.Extracted, extracted.Bytes, 0, extracted.Renamed, extracted.Skipped, DateTime.UtcNow - start);
            });
        }

        private async Task StartLegacyRpgMakerExtractionAsync()
        {
            await StartLocalExtractionAsync("RPG Maker XP/VX/VX Ace", "rgss", delegate(string inputPath, string outputDir)
            {
                return RunLegacyRpgMakerExtraction(inputPath, outputDir);
            });
        }

        private OperationResult RunKirikiriNativeExtraction(string inputPath, string outputDir)
        {
            DateTime start = DateTime.UtcNow;
            string rootPath = GameFileLocator.InputDirectory(inputPath);
            Directory.CreateDirectory(outputDir);
            int archiveCount = KirikiriXp3Extractor.FindArchives(rootPath, outputDir).Count;
            BeginUi(delegate
            {
                progressBar.Maximum = Math.Max(archiveCount, 1);
                progressBar.Value = 0;
            });
            int processed = 0;
            Xp3ExtractionResult total = KirikiriXp3Extractor.ExtractAll(
                rootPath,
                outputDir,
                delegate(string line)
                {
                    SafeLog(line);
                    BeginUi(delegate
                    {
                        processed++;
                        progressBar.Value = Math.Min(processed, progressBar.Maximum);
                        statusLabel.Text = "KiriKiri XP3: " + processed;
                    });
                },
                delegate { return localCopyCancellationRequested; });
            return new OperationResult("KiriKiri XP3", outputDir, total.Extracted, total.Bytes, total.Errors, total.Renamed, 0, DateTime.UtcNow - start);
        }

        private async Task StartDataArcExtractionAsync()
        {
            await StartLocalExtractionAsync("Data ARC", "arc", RunDataArcNativeExtraction);
        }

        private OperationResult RunDataArcNativeExtraction(string inputPath, string outputDir)
        {
            DateTime start = DateTime.UtcNow;
            string rootPath = GameFileLocator.InputDirectory(inputPath);
            Directory.CreateDirectory(outputDir);
            int processed = 0;
            ArcExtractionResult total = ArcExtractor.ExtractAll(
                rootPath,
                outputDir,
                delegate(string line)
                {
                    SafeLog(line);
                    BeginUi(delegate
                    {
                        processed++;
                        progressBar.Value = Math.Min(processed, progressBar.Maximum);
                        statusLabel.Text = "Data ARC: " + processed;
                    });
                },
                delegate { return localCopyCancellationRequested; });
            return new OperationResult("Data ARC", outputDir, total.Extracted, total.Bytes, total.Errors, total.Renamed, total.Skipped, DateTime.UtcNow - start);
        }

        private async Task StartGameMakerExtractionAsync()
        {
            string gameMakerRoot = GameFileLocator.InputDirectory(pathBox.Text.Trim());
            if (GameMakerExtractor.HasNativeSupport(gameMakerRoot, Path.Combine(gameMakerRoot, "extracted", "gamemaker")))
                await StartLocalExtractionAsync("GameMaker", "gamemaker", RunGameMakerNativeExtraction);
            else
                await StartPortableScriptExtractionAsync(
                    "GameMaker experimental",
                    "gamemaker",
                    "extract_gamemaker.py",
                    "RpgmvpConverterWinForms.scripts.extract_gamemaker.py",
                    new string[0]);
        }

        private OperationResult RunGameMakerNativeExtraction(string inputPath, string outputDir)
        {
            DateTime start = DateTime.UtcNow;
            string rootPath = GameFileLocator.InputDirectory(inputPath);
            Directory.CreateDirectory(outputDir);
            int processed = 0;
            GameMakerResult total = GameMakerExtractor.ExtractAll(
                rootPath,
                outputDir,
                delegate(string line)
                {
                    SafeLog(line);
                    BeginUi(delegate
                    {
                        processed++;
                        progressBar.Value = Math.Min(processed, progressBar.Maximum);
                        statusLabel.Text = "GameMaker: " + processed;
                    });
                },
                delegate { return localCopyCancellationRequested; });
            return new OperationResult("GameMaker", outputDir, total.Extracted, total.Bytes, total.Errors, total.Renamed, total.Skipped, DateTime.UtcNow - start);
        }

        private async Task StartAndroidApkExtractionAsync()
        {
            await StartLocalExtractionAsync("Android APK recovery", "android-apk", RunAndroidApkExtraction);
        }

        private async Task StartSrpgStudioExtractionAsync()
        {
            await StartLocalExtractionAsync("SRPG Studio recovery", "srpg-studio", delegate(string inputPath, string outputDir)
            {
                return RunLooseAndSignatureRecovery("SRPG Studio recovery", inputPath, outputDir, GameFileLocator.GetSrpgStudioFiles(inputPath, outputDir));
            });
        }

        private async Task StartPixelGameMakerExtractionAsync()
        {
            await StartLocalExtractionAsync("Pixel Game Maker MV recovery", "pixel-game-maker", delegate(string inputPath, string outputDir)
            {
                return RunLooseAndSignatureRecovery("Pixel Game Maker MV recovery", inputPath, outputDir, GameFileLocator.GetPixelGameMakerFiles(inputPath, outputDir));
            });
        }


        private async Task StartHspExtractionAsync()
        {
            await StartLocalExtractionAsync("HSP DPM", "hsp", RunHspExtraction);
        }

        private async Task StartAliceSactExtractionAsync()
        {
            await StartLocalExtractionAsync("AliceSoft SACT", "alice-sact", RunAliceSactExtraction);
        }

        private OperationResult RunAliceSactExtraction(string inputPath, string outputDir)
        {
            DateTime start = DateTime.UtcNow;
            string rootPath = GameFileLocator.InputDirectory(inputPath);
            Directory.CreateDirectory(outputDir);
            AliceSactResult archives = AliceSactExtractor.ExtractAll(
                rootPath,
                outputDir,
                delegate(string line) { SafeLog(line); },
                delegate { return localCopyCancellationRequested; });
            List<string> loose = AssetCollectors.GetLooseResourceFiles(rootPath, outputDir);
            CollectorResult copied = AssetCollectors.CopyFiles(rootPath, loose, outputDir, "loose");
            SafeLog("AliceSoft SACT: " + archives.Archives + " archive(s), " + archives.Files
                + " entries listed, " + archives.OpaqueEntries + " opaque CG entries kept inside archives");
            return new OperationResult("AliceSoft SACT", outputDir,
                copied.Extracted + archives.Files, copied.Bytes + archives.Bytes,
                archives.Errors, copied.Renamed + archives.Renamed, copied.Skipped,
                DateTime.UtcNow - start);
        }

        private OperationResult RunUnrealExtraction(string rootPath, string outputDir, PythonUnrealPakExtractor extractor, string optionalKey)
        {
            DateTime start = DateTime.UtcNow;
            Directory.CreateDirectory(outputDir);
            UnrealPakExtractionResult total = extractor.ExtractArchive(rootPath, outputDir, delegate(string line) { SafeLog(line); });
            OperationResult result = new OperationResult("Unreal experimental", outputDir,
                total.Extracted, total.Bytes, total.Errors, 0, total.Skipped,
                DateTime.UtcNow - start);
            if (!GameFileLocator.HasIoStoreArchives(rootPath)) return result;
            OperationResult ioStore = RunIoStoreExtraction(rootPath, outputDir, optionalKey);
            return new OperationResult("Unreal experimental", outputDir,
                result.Extracted + ioStore.Extracted, result.Bytes + ioStore.Bytes,
                result.Errors + ioStore.Errors, result.Renamed + ioStore.Renamed,
                result.Skipped + ioStore.Skipped,
                DateTime.UtcNow - start);
        }

        private OperationResult RunIoStoreExtraction(string rootPath, string outputDir, string optionalKey)
        {
            DateTime start = DateTime.UtcNow;
            Directory.CreateDirectory(outputDir);
            string scriptPath = PortableRuntime.CreateSessionFilePath("extract_iostore.py");
            PythonScriptWriter.Write(scriptPath, "RpgmvpConverterWinForms.scripts.extract_iostore.py");

            int extracted = 0;
            long bytes = 0;
            int errors = 0;
            int renamed = 0;
            int skipped = 0;

            ProcessStartInfo psi = CreatePythonProcessInfo();
            psi.Arguments = ExtractionPathUtils.QuoteArg(scriptPath);
            psi.EnvironmentVariables["GAME_PATH"] = rootPath;
            psi.EnvironmentVariables["OUTPUT_PATH"] = outputDir;
            psi.EnvironmentVariables["OPTIONAL_KEY"] = optionalKey;

            int exitCode = processRunner.Run(psi, delegate(string line)
            {
                if (line.StartsWith("TOTAL:", StringComparison.Ordinal))
                {
                    int total = PathAndFormatUtils.ParseInt(line, 1);
                    BeginUi(delegate
                    {
                        progressBar.Maximum = Math.Max(total, 1);
                        progressBar.Value = 0;
                        statusLabel.Text = "Unreal IoStore: found " + total + " container(s)";
                    });
                }
                else if (line.StartsWith("PROGRESS:", StringComparison.Ordinal))
                {
                    int processed = PathAndFormatUtils.ParseInt(line, 1);
                    int total = PathAndFormatUtils.ParseInt(line, 2);
                    long currentBytes = PathAndFormatUtils.ParseLong(line, 3);
                    BeginUi(delegate
                    {
                        progressBar.Maximum = Math.Max(total, 1);
                        progressBar.Value = Math.Min(processed, progressBar.Maximum);
                        statusLabel.Text = "Unreal IoStore: " + processed + " / " + total;
                        statsLabel.Text = "Containers: " + processed + " / " + total + " | Size: " + PathAndFormatUtils.FormatBytes(currentBytes);
                    });
                }
                else if (line.StartsWith("RESULT:", StringComparison.Ordinal))
                {
                    extracted = PathAndFormatUtils.ParseInt(line, 1);
                    bytes = PathAndFormatUtils.ParseLong(line, 2);
                    errors = PathAndFormatUtils.ParseInt(line, 3);
                    renamed = PathAndFormatUtils.ParseInt(line, 4);
                    skipped = PathAndFormatUtils.ParseInt(line, 5);
                }
                else
                {
                    SafeLog(line);
                }
            });

            if (exitCode != 0 && errors == 0) errors = 1;
            return new OperationResult("Unreal IoStore", outputDir, extracted, bytes, errors, renamed, skipped, DateTime.UtcNow - start);
        }

        private OperationResult RunHspExtraction(string inputPath, string outputDir)
        {
            DateTime start = DateTime.UtcNow;
            string rootPath = GameFileLocator.InputDirectory(inputPath);
            Directory.CreateDirectory(outputDir);
            DpmManifestResult manifests = HspDpmExtractor.WriteManifests(
                rootPath,
                outputDir,
                delegate(string line) { SafeLog(line); },
                delegate { return localCopyCancellationRequested; });
            List<string> loose = AssetCollectors.GetLooseResourceFiles(rootPath, outputDir);
            CollectorResult copied = AssetCollectors.CopyFiles(rootPath, loose, outputDir, "loose");
            string summary = "HSP DPM: " + manifests.Archives + " archive(s), " + manifests.Files + " file(s) listed (encrypted, kept inside archives)";
            SafeLog(summary);
            return new OperationResult("HSP DPM", outputDir,
                copied.Extracted, copied.Bytes, manifests.Errors, copied.Renamed, copied.Skipped,
                DateTime.UtcNow - start);
        }

        private async Task StartPygamePyInstallerExtractionAsync()
        {
            if (currentRun != null || externalRunning) return;

            string rootPath = GameFileLocator.GetPygamePyInstallerRoot(pathBox.Text.Trim());
            if (!Directory.Exists(rootPath) || !GameProbes.IsPygamePyInstallerGame(rootPath))
            {
                WriteLog("Invalid Pygame / PyInstaller path");
                return;
            }

            string outputDir = Path.Combine(rootPath, "extracted", "pygame");
            lastOutputDir = outputDir;
            if (!await TryResetExtractionRootForOutputAsync(outputDir)) return;
            SetExternalRunningState(true, "Pygame / PyInstaller");
            WriteLog("Pygame / PyInstaller extraction started");

            OperationResult result;
            try
            {
                result = await Task.Run(delegate { return RunPygamePyInstallerExtraction(rootPath, outputDir); });
            }
            catch (Exception ex)
            {
                result = OperationResult.Failed("Pygame / PyInstaller", outputDir, ex.Message);
            }
            SetExternalRunningState(false, "Pygame / PyInstaller");
            CompleteExternalOperation(result);
        }

        private OperationResult RunPygamePyInstallerExtraction(string inputPath, string outputDir)
        {
            DateTime start = DateTime.UtcNow;
            string root = GameFileLocator.GetPygamePyInstallerRoot(inputPath);
            List<string> loose = AssetCollectors.GetLooseResourceFiles(root, outputDir);
            CollectorResult copied = AssetCollectors.CopyFiles(root, loose, outputDir, "loose");
            CollectorResult decoded = PygameDatDecoder.DecodePygameDatImages(root, Path.Combine(outputDir, "decoded-dat"));
            return new OperationResult("Pygame / PyInstaller", outputDir, copied.Extracted + decoded.Extracted, copied.Bytes + decoded.Bytes, 0, copied.Renamed + decoded.Renamed, copied.Skipped + decoded.Skipped, DateTime.UtcNow - start);
        }

        private async Task StartSpakDatExtractionAsync()
        {
            await StartPortableScriptExtractionAsync(
                "SPAK DAT / SPITE experimental",
                "spak-dat",
                "extract_spite.py",
                "RpgmvpConverterWinForms.scripts.extract_spite.py",
                new string[] { PortableRuntime.PackSpite });
        }

        private async Task StartLooseResourceCollectionAsync()
        {
            await StartLocalExtractionAsync("Loose resources", "loose-assets", delegate(string inputPath, string outputDir)
            {
                List<string> files = AssetCollectors.GetLooseResourceFiles(inputPath, outputDir);
                files = GameFileLocator.FilterLooseCollectionFiles(files, LooseModeValue());
                return RunCollectorExtraction("Loose resources (" + LooseModeValue() + ")", inputPath, outputDir, files);
            });
        }

        private string LooseModeValue()
        {
            return CurrentProfileModes().LooseMode;
        }
        private async Task StartSignatureRecoveryAsync()
        {
            await StartLocalExtractionAsync("Signature recovery", "signature-recovery", delegate(string inputPath, string outputDir)
            {
                DateTime start = DateTime.UtcNow;
                CollectorResult extracted = SignatureAssetExtractor.Extract(inputPath, outputDir, IsLocalCopyCancelled);
                GpuTextureConversionResult gpu = GpuTextureConverter.ConvertDirectory(outputDir, SafeLog);
                string report = AssetCollectors.WriteDiagnostics(inputPath, outputDir);
                SafeLog("Unknown-engine diagnostics: " + report);
                return new OperationResult("Unknown format signature recovery", outputDir, extracted.Extracted + gpu.Converted, extracted.Bytes + gpu.Bytes, gpu.Errors, extracted.Renamed, extracted.Skipped + gpu.Skipped, DateTime.UtcNow - start);
            });
        }

        private OperationResult RunCollectorExtraction(string engineName, string inputPath, string outputDir, List<string> files)
        {
            DateTime start = DateTime.UtcNow;
            string rootPath = GameFileLocator.InputDirectory(inputPath);
            NwjsCopyStats copied = fileExporter.CopyLooseFiles(rootPath, files, outputDir, "");
            return new OperationResult(engineName, outputDir, copied.Extracted, copied.Bytes, 0, copied.Renamed, copied.Skipped, DateTime.UtcNow - start);
        }

        private OperationResult RunRegisteredExtractor(string extractorId, string engineName, string inputPath, string outputDir)
        {
            DateTime start = DateTime.UtcNow;
            ExtractionRequest request = new ExtractionRequest(inputPath, outputDir, ThrowIfLocalCopyCancelled, OnExtractionProgress, SafeLog);
            CollectorResult result = AssetExtractorRegistry.Find(extractorId).Run(request);
            return new OperationResult(engineName, outputDir, result.Extracted, result.Bytes, result.Errors, result.Renamed, result.Skipped, DateTime.UtcNow - start);
        }

        private OperationResult RunLegacyRpgMakerExtraction(string inputPath, string outputDir)
        {
            return RunRegisteredExtractor("legacy-rpgmaker", "RPG Maker XP/VX/VX Ace", inputPath, outputDir);
        }

        private async Task StartLocalExtractionAsync(string engineName, string outputFolder, Func<string, string, OperationResult> extract)
        {
            if (currentRun != null || externalRunning) return;

            string inputPath = pathBox.Text.Trim();
            string rootPath = GameFileLocator.InputDirectory(inputPath);
            if (!Directory.Exists(rootPath))
            {
                WriteLog("Invalid path");
                return;
            }

            string outputDir = Path.Combine(rootPath, "extracted", outputFolder);
            lastOutputDir = outputDir;
            if (!await TryResetExtractionRootForOutputAsync(outputDir)) return;
            localCopyCancellationRequested = false;
            if (localExtractionContext != null)
            {
                localExtractionContext.Dispose();
                localExtractionContext = null;
            }
            localExtractionContext = new ExtractionRunContext(engineName);
            SetExternalRunningState(true, engineName);
            WriteLog(engineName + " extraction started");

            OperationResult result;
            try
            {
                result = await Task.Run(delegate { return extract(inputPath, outputDir); });
            }
            catch (OperationCanceledException)
            {
                result = OperationResult.Failed(engineName, outputDir, "cancelled");
            }
            catch (Exception ex)
            {
                result = OperationResult.Failed(engineName, outputDir, ex.Message);
            }
            SetExternalRunningState(false, engineName);
            CompleteExternalOperation(result);
            if (localExtractionContext != null)
            {
                localExtractionContext.Dispose();
                localExtractionContext = null;
            }
        }

        private OperationResult RunTyranoExtraction(string rootPath, string outputDir)
        {
            rootPath = GameFileLocator.InputDirectory(rootPath);
            DateTime start = DateTime.UtcNow;
            Directory.CreateDirectory(outputDir);
            List<string> files = GameFileLocator.GetTyranoFiles(rootPath, outputDir);
            NwjsCopyStats stats = fileExporter.CopyLooseFiles(rootPath, files, outputDir, "");
            return new OperationResult("TyranoScript", outputDir, stats.Extracted, stats.Bytes, 0, stats.Renamed, stats.Skipped, DateTime.UtcNow - start);
        }

        private OperationResult RunJavaExtraction(string rootPath, string outputDir)
        {
            return RunJavaExtractionWithMode(rootPath, outputDir, "images-svg");
        }

        private OperationResult RunJavaExtractionWithMode(string rootPath, string outputDir, string mode)
        {
            string inputPath = rootPath;
            rootPath = GameFileLocator.InputDirectory(rootPath);
            DateTime start = DateTime.UtcNow;
            Directory.CreateDirectory(outputDir);
            List<string> archives = GameFileLocator.FindJavaArchives(inputPath);
            bool allResources = string.Equals(mode, "all", StringComparison.OrdinalIgnoreCase);
            bool textOnly = string.Equals(mode, "text", StringComparison.OrdinalIgnoreCase);
            bool imagesText = string.Equals(mode, "images-text", StringComparison.OrdinalIgnoreCase);
            bool renderPreviews = string.Equals(mode, "images-svg", StringComparison.OrdinalIgnoreCase);
            List<string> looseFiles = GameFileLocator.GetJavaLooseFiles(rootPath, outputDir, mode);
            List<string> extractedPaths = new List<string>();
            NwjsCopyStats loose = fileExporter.CopyLooseFiles(rootPath, looseFiles, outputDir, "loose", extractedPaths, true);
            int extracted = loose.Extracted;
            long bytes = loose.Bytes;
            int errors = 0;
            int renamed = loose.Renamed;
            int skipped = loose.Skipped;
            int total = looseFiles.Count + archives.Count;

            if (looseFiles.Count > 0)
                UpdateLocalProgress("Java", looseFiles.Count, total, bytes);

            for (int i = 0; i < archives.Count; i++)
            {
                ThrowIfLocalCopyCancelled();
                string archive = archives[i];
                try
                {
                    NwjsCopyStats stats = fileExporter.ExtractZipArchive(
                        archive,
                        outputDir,
                        Path.Combine("archives", Path.GetFileNameWithoutExtension(archive)),
                        allResources ? null : (textOnly ? (Func<string, bool>)GameFileLocator.IsJavaTextFile : (imagesText ? (Func<string, bool>)GameFileLocator.IsJavaImageOrTextFile : (Func<string, bool>)GameFileLocator.IsJavaImageFile)),
                        extractedPaths,
                        true);
                    extracted += stats.Extracted;
                    bytes += stats.Bytes;
                    renamed += stats.Renamed;
                    skipped += stats.Skipped;
                }
                catch (InvalidDataException ex)
                {
                    skipped++;
                    SafeLog("Java JAR skipped: " + archive + ": " + ex.Message);
                }
                catch (Exception ex)
                {
                    errors++;
                    SafeLog("WARN:" + archive + ":" + ex.Message);
                }
                UpdateLocalProgress("Java", looseFiles.Count + i + 1, total, bytes);
            }

            if (renderPreviews)
            {
                SvgPreviewResult previews = svgPreviewRenderer.Render(extractedPaths, outputDir);
                extracted += previews.Converted;
                bytes += previews.Bytes;
                errors += previews.Errors;
                renamed += previews.Renamed;
                skipped += previews.Skipped;
            }

            return new OperationResult("Java game / JAR (" + mode + ")", outputDir, extracted, bytes, errors, renamed, skipped, DateTime.UtcNow - start);
        }

        private OperationResult RunAndroidApkExtraction(string inputPath, string outputDir)
        {
            AndroidApkExtractorService service = new AndroidApkExtractorService(
                IsLocalCopyCancelled,
                SafeLog,
                delegate(int processed, int total, long bytes)
                {
                    UpdateLocalProgress("Android APK", processed, total, bytes);
                });
            ApkExtractionResult result = service.Extract(inputPath, outputDir);
            return new OperationResult(
                "Android APK recovery",
                outputDir,
                result.Extracted,
                result.Bytes,
                result.Errors,
                result.Renamed,
                result.Skipped,
                result.Duration);
        }

        private OperationResult RunLooseAndSignatureRecovery(string engineName, string inputPath, string outputDir, List<string> files)
        {
            DateTime start = DateTime.UtcNow;
            string rootPath = GameFileLocator.InputDirectory(inputPath);
            Directory.CreateDirectory(outputDir);
            NwjsCopyStats loose = fileExporter.CopyLooseFiles(rootPath, files, outputDir, "loose", null, true);
            CollectorResult carved = SignatureAssetExtractor.Extract(inputPath, Path.Combine(outputDir, "signature-recovery"), IsLocalCopyCancelled);
            GpuTextureConversionResult gpu = GpuTextureConverter.ConvertDirectory(outputDir, SafeLog);
            return new OperationResult(
                engineName,
                outputDir,
                loose.Extracted + carved.Extracted + gpu.Converted,
                loose.Bytes + carved.Bytes + gpu.Bytes,
                gpu.Errors,
                loose.Renamed + carved.Renamed,
                loose.Skipped + carved.Skipped + gpu.Skipped,
                DateTime.UtcNow - start);
        }

        private OperationResult RunFlashExtraction(string rootPath, string outputDir)
        {
            return RunRegisteredExtractor("flash-swf", "Flash SWF experimental", rootPath, outputDir);
        }

        private OperationResult RunElectronExtraction(string rootPath, string outputDir)
        {
            return RunRegisteredExtractor("electron-asar", "Electron ASAR", rootPath, outputDir);
        }

        private OperationResult RunWolfExtraction(string rootPath, string outputDir)
        {
            rootPath = GameFileLocator.InputDirectory(rootPath);
            DateTime start = DateTime.UtcNow;
            Directory.CreateDirectory(outputDir);
            List<string> looseFiles = GameFileLocator.GetWolfLooseFiles(rootPath, outputDir);
            List<string> archives = GameFileLocator.FindWolfArchiveFiles(rootPath);
            NwjsCopyStats loose = fileExporter.CopyLooseFiles(rootPath, looseFiles, outputDir, "loose");
            int extracted = loose.Extracted;
            long bytes = loose.Bytes;
            int errors = 0;
            int renamed = loose.Renamed;
            int skipped = loose.Skipped;

            if (archives.Count > 0)
            {
                string staging = ToolRuntime.CreateSessionDirectory("wolf-run-" + Guid.NewGuid().ToString("N"));
                try
                {
                    List<string> stagedArchives = WolfStaging.StageWolfFiles(rootPath, archives, staging);
                    string cliPath = ToolRuntime.EnsureWolfCliExtracted();
                    string gameExe = WolfStaging.FindWolfGameExecutable(staging);
                    ProcessStartInfo psi = new ProcessStartInfo
                    {
                        FileName = cliPath,
                        WorkingDirectory = staging,
                        Arguments = !string.IsNullOrWhiteSpace(gameExe)
                            ? ExtractionPathUtils.QuoteArg(gameExe)
                            : string.Join(" ", stagedArchives.Select(ExtractionPathUtils.QuoteArg)),
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        CreateNoWindow = true,
                        StandardOutputEncoding = Encoding.UTF8,
                        StandardErrorEncoding = Encoding.UTF8
                    };
                    int exitCode = processRunner.Run(psi, delegate(string line) { SafeLog(line); });
                    if (exitCode != 0) errors++;

                    foreach (string stagedArchive in stagedArchives)
                    {
                        string unpacked = Path.Combine(Path.GetDirectoryName(stagedArchive), Path.GetFileNameWithoutExtension(stagedArchive));
                        if (!Directory.Exists(unpacked))
                        {
                            skipped++;
                            continue;
                        }

                        string relative = Path.ChangeExtension(ExtractionPathUtils.MakeRelativePath(staging, stagedArchive), null);
                        NwjsCopyStats copied = fileExporter.CopyLooseFiles(unpacked, GameFileLocator.EnumerateFilesSafe(unpacked, "*.*").ToList(), outputDir, Path.Combine("archives", relative));
                        extracted += copied.Extracted;
                        bytes += copied.Bytes;
                        renamed += copied.Renamed;
                        skipped += copied.Skipped;
                    }
                }
                finally
                {
                    ToolRuntime.DeleteSessionDirectory(staging);
                }
            }

            WolfStaging.WriteWolfDiagnostics(rootPath, outputDir, archives, looseFiles, errors, skipped);
            return new OperationResult("WOLF RPG", outputDir, extracted, bytes, errors, renamed, skipped, DateTime.UtcNow - start);
        }

        private async Task StartGodotExtractionAsync()
        {
            if (currentRun != null || externalRunning) return;

            string inputPath = pathBox.Text.Trim();
            string outputRoot = GameFileLocator.InputDirectory(inputPath);
            if (!Directory.Exists(outputRoot))
            {
                WriteLog("Invalid path");
                return;
            }
            string extractionInput = File.Exists(inputPath) ? Path.GetFullPath(inputPath) : outputRoot;
            string outputName = File.Exists(inputPath) ? ExtractionPathUtils.SanitizeRelativePath(Path.GetFileNameWithoutExtension(inputPath)) : "godot";
            string outputDir = Path.Combine(outputRoot, "extracted", outputName);
            lastOutputDir = outputDir;
            if (!await TryResetExtractionRootForOutputAsync(outputDir)) return;
            SetExternalRunningState(true, "Godot");
            WriteLog("Godot extraction started: " + extractionInput);

            List<string> nativeArchives = GodotExtractor.FindArchives(extractionInput, outputDir);
            bool native = nativeArchives.Count > 0;
            foreach (string archive in nativeArchives)
            {
                if (!GodotExtractor.HasNativeSupport(archive)) { native = false; break; }
            }
            if (!native && !EnsurePortableRuntimeAvailable(GameEngine.Godot)) return;
            if (native) WriteLog("Godot extraction runs native (no runtime needed).");

            OperationResult result;
            try
            {
                string optionalKey = keyBox.Text.Trim();
                result = await Task.Run(delegate
                {
                    if (native)
                        return RunGodotNativeExtraction(extractionInput, outputDir, optionalKey);
                    return RunPortableScriptExtraction(extractionInput, outputDir, "Godot", "extract_godot.py", "RpgmvpConverterWinForms.scripts.extract_godot.py", optionalKey);
                });
            }
            catch (Exception ex)
            {
                result = OperationResult.Failed("Godot", outputDir, ex.Message);
            }
            SetExternalRunningState(false, "Godot");
            CompleteExternalOperation(result);
        }

        private OperationResult RunGodotNativeExtraction(string inputPath, string outputDir, string optionalKey)
        {
            DateTime start = DateTime.UtcNow;
            string rootPath = GameFileLocator.InputDirectory(inputPath);
            string gamePath = File.Exists(inputPath) ? inputPath : rootPath;
            GodotExtractionResult total = GodotExtractor.ExtractAll(
                gamePath,
                outputDir,
                optionalKey,
                delegate(string line) { SafeLog(line); },
                delegate { return localCopyCancellationRequested; });
            return new OperationResult("Godot", outputDir, total.Extracted, total.Bytes, total.Errors, total.Renamed, total.Skipped, DateTime.UtcNow - start);
        }

        private async Task StartPortableScriptExtractionAsync(string engineName, string outputFolder, string scriptFile, string resourceName, string[] packs)
        {
            if (currentRun != null || externalRunning) return;

            string rootPath = GameFileLocator.InputDirectory(pathBox.Text.Trim());
            if (!Directory.Exists(rootPath))
            {
                WriteLog("Invalid path");
                return;
            }
            if (!EnsurePortableRuntimeAvailable(packs)) return;

            string outputDir = Path.Combine(rootPath, "extracted", outputFolder);
            lastOutputDir = outputDir;
            if (!await TryResetExtractionRootForOutputAsync(outputDir)) return;
            SetExternalRunningState(true, engineName);
            WriteLog(engineName + " extraction started");

            OperationResult result;
            try
            {
                string optionalKey = keyBox.Text.Trim();
                result = await Task.Run(delegate
                {
                    return RunPortableScriptExtraction(rootPath, outputDir, engineName, scriptFile, resourceName, optionalKey);
                });
            }
            catch (Exception ex)
            {
                result = OperationResult.Failed(engineName, outputDir, ex.Message);
            }
            SetExternalRunningState(false, engineName);
            CompleteExternalOperation(result);
        }

        private OperationResult RunPortableScriptExtraction(string rootPath, string outputDir, string engineName, string scriptFile, string resourceName, string optionalKey)
        {
            DateTime start = DateTime.UtcNow;
            Directory.CreateDirectory(outputDir);
            string scriptPath = PortableRuntime.CreateSessionFilePath(scriptFile);
            PythonScriptWriter.Write(scriptPath, resourceName);

            int extracted = 0;
            long bytes = 0;
            int errors = 0;
            int renamed = 0;
            int skipped = 0;

            ProcessStartInfo psi = CreatePythonProcessInfo();
            psi.Arguments = ExtractionPathUtils.QuoteArg(scriptPath);
            psi.EnvironmentVariables["GAME_PATH"] = rootPath;
            psi.EnvironmentVariables["OUTPUT_PATH"] = outputDir;
            psi.EnvironmentVariables["OPTIONAL_KEY"] = optionalKey;

            int exitCode = processRunner.Run(psi, delegate(string line)
            {
                if (line.StartsWith("TOTAL:", StringComparison.Ordinal))
                {
                    int total = PathAndFormatUtils.ParseInt(line, 1);
                    BeginUi(delegate
                    {
                        progressBar.Maximum = Math.Max(total, 1);
                        progressBar.Value = 0;
                        statusLabel.Text = engineName + ": found " + total + " archive(s)";
                    });
                }
                else if (line.StartsWith("PROGRESS:", StringComparison.Ordinal))
                {
                    int processed = PathAndFormatUtils.ParseInt(line, 1);
                    int total = PathAndFormatUtils.ParseInt(line, 2);
                    long currentBytes = PathAndFormatUtils.ParseLong(line, 3);
                    BeginUi(delegate
                    {
                        progressBar.Maximum = Math.Max(total, 1);
                        progressBar.Value = Math.Min(processed, progressBar.Maximum);
                        statusLabel.Text = engineName + ": " + processed + " / " + total;
                        statsLabel.Text = "Archives: " + processed + " / " + total + " | Size: " + PathAndFormatUtils.FormatBytes(currentBytes);
                    });
                }
                else if (line.StartsWith("RESULT:", StringComparison.Ordinal))
                {
                    extracted = PathAndFormatUtils.ParseInt(line, 1);
                    bytes = PathAndFormatUtils.ParseLong(line, 2);
                    errors = PathAndFormatUtils.ParseInt(line, 3);
                    renamed = PathAndFormatUtils.ParseInt(line, 4);
                    skipped = PathAndFormatUtils.ParseInt(line, 5);
                }
                else
                {
                    SafeLog(line);
                }
            });

            if (exitCode != 0 && errors == 0) errors = 1;
            return new OperationResult(engineName, outputDir, extracted, bytes, errors, renamed, skipped, DateTime.UtcNow - start);
        }

        private void TogglePause()
        {
            if (currentRun == null) return;
            if (currentRun.IsPaused)
            {
                currentRun.Resume();
                pauseButton.Text = T("Pause", "Пауза");
                WriteLog("RPGM extraction resumed.");
            }
            else
            {
                currentRun.Pause();
                pauseButton.Text = T("Resume", "Продолжить");
                statusLabel.Text = T("Paused", "Приостановлено");
                WriteLog("RPGM extraction paused.");
            }
        }

        private void CancelOperation()
        {
            localCopyCancellationRequested = true;
            if (localExtractionContext != null) localExtractionContext.Cancel();
            if (currentRun != null) currentRun.Cancel();
            processRunner.KillActive();
            svgPreviewRenderer.Cancel();
            cancelButton.Enabled = false;
            statusLabel.Text = T("Stopping...", "Остановка...");
            WriteLog("Stop requested.");
        }

        private void UpdateUiFromRun()
        {
            if (currentRun == null)
            {
                if (externalRunning) UpdateExternalOperationUi();
                return;
            }
            int processed = Math.Min(currentRun.ProcessedCount, currentRun.TotalCount);
            progressBar.Maximum = Math.Max(currentRun.TotalCount, 1);
            progressBar.Value = Math.Min(processed, progressBar.Maximum);
            double elapsed = Math.Max((DateTime.UtcNow - currentRun.StartUtc).TotalSeconds, 0.1);
            double speed = processed / elapsed;
            string eta = speed > 0 && !currentRun.IsPaused ? PathAndFormatUtils.FormatDuration((currentRun.TotalCount - processed) / speed) : "--:--";
            statusLabel.Text = currentRun.IsPaused ? T("Paused", "Приостановлено") : "RPGM: " + processed + " / " + currentRun.TotalCount;
            statsLabel.Text = T("Processed: ", "Обработано: ") + processed + " / " + currentRun.TotalCount
                + T(" | Size: ", " | Размер: ") + PathAndFormatUtils.FormatBytes(currentRun.TotalBytes)
                + T(" | ETA: ", " | Осталось: ") + eta;
        }

        private void UpdateExternalOperationUi()
        {
            if (!externalRunning) return;

            DateTime now = DateTime.UtcNow;
            int outputFiles;
            long outputBytes;
            string lastFile;
            lock (externalOutputSync)
            {
                outputFiles = externalOutputFiles;
                outputBytes = externalOutputBytes;
                lastFile = externalLastFile;
            }
            double elapsedSeconds = Math.Max((now - externalStartUtc).TotalSeconds, 0);
            string progressText = progressBar.Maximum > 1
                ? progressBar.Value + " / " + progressBar.Maximum
                : T("working", "работает");
            statusLabel.Text = externalOperationName + ": " + progressText
                + T(" | Elapsed: ", " | Время: ") + PathAndFormatUtils.FormatDuration(elapsedSeconds);

            string outputText = T("Output: ", "Результат: ")
                + outputFiles + T(" file(s), ", " файл(ов), ")
                + PathAndFormatUtils.FormatBytes(outputBytes);
            if (!string.IsNullOrWhiteSpace(lastFile))
                outputText += T(" | Last: ", " | Последний: ") + lastFile;
            statsLabel.Text = outputText;
        }

        private void StartExternalOutputWatcher()
        {
            StopExternalOutputWatcher();
            lock (externalOutputSync)
            {
                externalOutputFileSizes.Clear();
                externalOutputFiles = 0;
                externalOutputBytes = 0;
                externalLastFile = "";
            }

            if (string.IsNullOrWhiteSpace(lastOutputDir)) return;
            try
            {
                Directory.CreateDirectory(lastOutputDir);
                FileSystemWatcher watcher = new FileSystemWatcher(lastOutputDir)
                {
                    IncludeSubdirectories = true,
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.Size | NotifyFilters.LastWrite
                };
                watcher.Created += delegate(object sender, FileSystemEventArgs e) { TrackExternalOutputFile(e.FullPath); };
                watcher.Changed += delegate(object sender, FileSystemEventArgs e) { TrackExternalOutputFile(e.FullPath); };
                watcher.Renamed += delegate(object sender, RenamedEventArgs e) { TrackExternalOutputFile(e.FullPath); };
                watcher.EnableRaisingEvents = true;
                externalOutputWatcher = watcher;
            }
            catch { }
        }

        private void StopExternalOutputWatcher()
        {
            FileSystemWatcher watcher = externalOutputWatcher;
            externalOutputWatcher = null;
            if (watcher == null) return;
            try { watcher.EnableRaisingEvents = false; }
            catch { }
            watcher.Dispose();
        }

        private void TrackExternalOutputFile(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || Directory.Exists(path)) return;
            try
            {
                FileInfo info = new FileInfo(path);
                if (!info.Exists) return;
                lock (externalOutputSync)
                {
                    long previous;
                    if (externalOutputFileSizes.TryGetValue(path, out previous))
                    {
                        externalOutputBytes += info.Length - previous;
                        externalOutputFileSizes[path] = info.Length;
                    }
                    else
                    {
                        externalOutputFileSizes[path] = info.Length;
                        externalOutputFiles++;
                        externalOutputBytes += info.Length;
                    }
                    externalLastFile = info.Name;
                }
            }
            catch { }
        }

        private void FinishRpgmExtraction(ConversionRun finished)
        {
            if (!ReferenceEquals(currentRun, finished)) return;
            currentRun = null;
            uiTimer.Stop();
            SetRpgmRunningState(false);
            OperationResult result = new OperationResult(
                "RPG Maker",
                finished.OutputDir,
                finished.ProcessedCount,
                finished.TotalBytes,
                finished.ErrorCount,
                finished.RenamedCount,
                DateTime.UtcNow - finished.StartUtc);
            CompleteExternalOperation(result);
        }

        private async Task<bool> TryResetExtractionRootForOutputAsync(string outputDir)
        {
            try
            {
                string fullOutput = Path.GetFullPath(outputDir);
                if (Directory.Exists(fullOutput))
                {
                    DialogResult answer = MessageBox.Show(
                        "Existing output folder will be deleted before extraction:\n\n"
                        + fullOutput
                        + "\n\nContinue?",
                        "Clean output",
                        MessageBoxButtons.YesNo,
                        MessageBoxIcon.Warning,
                        MessageBoxDefaultButton.Button2);
                    if (answer != DialogResult.Yes)
                    {
                        WriteLog("Extraction cancelled before clearing output folder.");
                        return false;
                    }

                    WriteLog("Clearing previous output folder: " + fullOutput);
                    string previousStatus = statusLabel.Text;
                    string previousStats = statsLabel.Text;
                    Cursor previousCursor = Cursor;
                    statusLabel.Text = T("Preparing output", "Подготовка результата");
                    statsLabel.Text = T("Deleting previous extracted folder in background...", "Удаление предыдущей папки extracted в фоне...");
                    Cursor = Cursors.WaitCursor;
                    try
                    {
                        await Task.Run(delegate { DeleteDirectoryRobust(fullOutput); });
                    }
                    catch (Exception deleteError)
                    {
                        List<string> lockedFiles = FindLockedFiles(fullOutput, 8);
                        string details = lockedFiles.Count > 0
                            ? "\n\nPossible locked files:\n" + string.Join("\n", lockedFiles.ToArray()) + (lockedFiles.Count >= 8 ? "\n..." : "")
                            : "";
                        MessageBox.Show(
                            "Could not clear existing output folder:\n"
                            + deleteError.Message
                            + details,
                            "Extraction",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Warning);
                        WriteLog("Could not clear output folder: " + deleteError.Message);
                        return false;
                    }
                    finally
                    {
                        Cursor = previousCursor;
                        statusLabel.Text = previousStatus;
                        statsLabel.Text = previousStats;
                    }
                }

                Directory.CreateDirectory(fullOutput);
                return true;
            }
            catch (Exception ex)
            {
                WriteLog("Could not prepare output folder: " + ex.Message);
                MessageBox.Show(
                    "Could not prepare output folder:\n" + ex.Message,
                    "Extraction",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return false;
            }
        }

        private static void DeleteDirectoryRobust(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path)) return;
            foreach (string entry in Directory.EnumerateFileSystemEntries(path, "*", SearchOption.AllDirectories))
            {
                try { File.SetAttributes(entry, FileAttributes.Normal); } catch { }
            }
            Directory.Delete(ToLongPath(path), true);
        }

        private static string ToLongPath(string path)
        {
            string full = Path.GetFullPath(path);
            if (full.StartsWith(@"\\?\", StringComparison.Ordinal)) return full;
            if (full.StartsWith(@"\\", StringComparison.Ordinal)) return @"\\?\UNC\" + full.Substring(2);
            return @"\\?\" + full;
        }
        private static List<string> FindLockedFiles(string folder, int limit)
        {
            List<string> locked = new List<string>();
            if (!Directory.Exists(folder)) return locked;
            IEnumerable<string> files;
            try { files = Directory.EnumerateFiles(folder, "*.*", SearchOption.AllDirectories); }
            catch { return locked; }

            foreach (string file in files)
            {
                if (locked.Count >= limit) break;
                try
                {
                    using (FileStream stream = new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                    {
                    }
                }
                catch (UnauthorizedAccessException)
                {
                    locked.Add(file);
                }
                catch (IOException)
                {
                    locked.Add(file);
                }
            }
            return locked;
        }

        private void CompleteExternalOperation(OperationResult result)
        {
            lastOutputDir = result.OutputDir;
            openOutputButton.Enabled = Directory.Exists(lastOutputDir);
            progressBar.Value = progressBar.Maximum;
            statusLabel.Text = result.Errors == 0 ? T("Complete", "Завершено") : T("Complete with warnings", "Завершено с предупреждениями");
            statsLabel.Text = T("Extracted: ", "Извлечено: ") + result.Extracted
                + T(" | Size: ", " | Размер: ") + PathAndFormatUtils.FormatBytes(result.Bytes)
                + T(" | Errors: ", " | Ошибки: ") + result.Errors
                + (result.Skipped > 0 ? T(" | Skipped: ", " | Пропущено: ") + result.Skipped : "");
            UpdateActionTooltips();
            string reportText = result.ToReport();
            string htmlReportPath = SaveHtmlReport(result, reportText);
            lastOperationResult = result;
            lastReportText = reportText;
            lastReportPath = htmlReportPath;
            lastResultButton.Enabled = File.Exists(lastReportPath);
            UpdateActionTooltips();
            if (!string.IsNullOrWhiteSpace(htmlReportPath))
                WriteLog("HTML report: " + htmlReportPath);
            if (skipGalleryIndexCheckBox != null && skipGalleryIndexCheckBox.Checked)
            {
                WriteLog("Gallery index skipped by user option.");
            }
            else
            {
                StartBackgroundGalleryIndex(result.OutputDir);
            }
            using (ResultsDialog dialog = new ResultsDialog(result, htmlReportPath, reportText, russianUi, RunApkFollowup))
                dialog.ShowDialog(this);
        }

        private void RunApkFollowup(ApkFollowupAction action)
        {
            if (action == null || string.IsNullOrWhiteSpace(action.TargetPath))
                return;
            if (!Directory.Exists(action.TargetPath) && !File.Exists(action.TargetPath))
            {
                MessageBox.Show(
                    "Suggested APK follow-up path was not found:\n" + action.TargetPath,
                    "APK follow-up",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            selectedExtractionProfileIndex = 0;
            BuildModeMenus();
            UpdateModeButtonTexts();

            pathBox.Text = action.TargetPath;
            WriteLog("APK follow-up: " + action.EngineKey + " -> " + action.TargetPath);
            BeginInvoke((MethodInvoker)async delegate { await StartDetectedExtractionAsync(); });
        }

        private static void DeleteTextReport(string outputDir)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(outputDir)) return;
                string path = Path.Combine(outputDir, "GameAssetTool-report.txt");
                if (File.Exists(path)) File.Delete(path);
            }
            catch
            {
            }
        }

        private static void DeleteUnityDiagnosticsText(string outputDir)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(outputDir)) return;
                string path = Path.Combine(outputDir, "GameAssetTool-unity-diagnostics.txt");
                if (File.Exists(path)) File.Delete(path);
            }
            catch
            {
            }
        }
        private static string SaveHtmlReport(OperationResult result, string reportText)
        {
            try
            {
                Directory.CreateDirectory(result.OutputDir);
                string htmlPath = Path.Combine(result.OutputDir, "GameAssetTool-report.html");
                string text = string.IsNullOrWhiteSpace(reportText) ? result.ToReport() : reportText;
                File.WriteAllText(htmlPath, ExtractionReportBuilder.BuildHtml(text, result.OutputDir), new UTF8Encoding(false));
                DeleteTextReport(result.OutputDir);
                DeleteUnityDiagnosticsText(result.OutputDir);
                return htmlPath;
            }
            catch
            {
                return "";
            }
        }

    }
}
