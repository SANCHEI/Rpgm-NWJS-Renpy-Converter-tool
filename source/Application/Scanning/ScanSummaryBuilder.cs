using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace RpgmvpConverterWinForms
{
    /// <summary>
    /// Builds the dry-scan (preflight) summary for a game folder.
    /// </summary>
    internal static class ScanSummaryBuilder
    {
        internal static ScanSummary BuildScanSummary(string inputPath)
        {
            return BuildScanSummaryCore(inputPath, CancellationToken.None, GameEngine.Unknown, "media");
        }

        internal static ScanSummary BuildScanSummaryCore(string inputPath, CancellationToken cancellationToken)
        {
            return BuildScanSummaryCore(inputPath, cancellationToken, GameEngine.Unknown, "media");
        }

        internal static ScanSummary BuildScanSummaryCore(string inputPath, CancellationToken cancellationToken, GameEngine forcedEngine, string unityMode)
        {
            string rootPath = GameFileLocator.InputDirectory(inputPath);
            cancellationToken.ThrowIfCancellationRequested();

            // Single-file inputs: no directory walk at all.
            if (File.Exists(inputPath))
            {
                GameEngine direct = EngineDetector.DetectDirectFileEngine(inputPath);
                if (direct != GameEngine.Unknown)
                {
                    List<string> single = new List<string> { Path.GetFullPath(inputPath) };
                    long singleBytes = PathAndFormatUtils.SafeFileLength(inputPath);
                    Dictionary<string, long> singleMap = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
                    singleMap[single[0]] = singleBytes;
                    string singleRoute = direct == GameEngine.AndroidApk
                        ? ApkDiagnosticBuilder.BuildDryRunSummary(single, 3) : "";
                    string singleWarning = BuildCollectionFolderWarning(inputPath, rootPath);
                    string singleConfidence = BuildDetectionConfidence(inputPath, direct, forcedEngine, direct, 1, 1, singleWarning);
                    string singleNotes = BuildDetectionNotes(inputPath, direct, forcedEngine, direct);
                    string singlePrediction = direct == GameEngine.Unity ? BuildUnityDryRunPrediction(rootPath, unityMode, cancellationToken) : "";
                    return new ScanSummary(
                        direct, 1, 1, singleBytes,
                        BuildUnknownExtensionSummary(single),
                        BuildFileExtensionSummaryFromLengths(single, singleMap, 6),
                        BuildLargestFileSummaryFromLengths(rootPath, single, singleMap, 3),
                        singleRoute, singleConfidence, singleNotes, singleWarning, singlePrediction);
                }
            }

            if (!Directory.Exists(rootPath))
            {
                string emptyWarning = BuildCollectionFolderWarning(inputPath, rootPath);
                string emptyConfidence = BuildDetectionConfidence(inputPath, GameEngine.Unknown, forcedEngine, GameEngine.Unknown, 0, 0, emptyWarning);
                string emptyNotes = BuildDetectionNotes(inputPath, GameEngine.Unknown, forcedEngine, GameEngine.Unknown);
                return new ScanSummary(GameEngine.Unknown, 0, 0, 0, "", "", "", "", emptyConfidence, emptyNotes, emptyWarning, "");
            }

            // Single-pass snapshot: one filesystem walk for detect + file lists + sizes.
            DirectorySnapshot snapshot = DirectorySnapshot.Create(rootPath, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            GameEngine detectedEngine = DetectEngineFromSnapshot(snapshot, rootPath, inputPath);
            GameEngine engine = forcedEngine == GameEngine.Unknown ? detectedEngine : forcedEngine;
            IEnumerable<string> files;
            int archives;
            string routeHints = "";
            if (engine == GameEngine.Unity)
            {
                List<string> unityFiles = new List<string>();
                foreach (DirectorySnapshotFile entry in snapshot.Files)
                {
                    string ext = entry.ExtensionLower;
                    if (UnityArchiveDiscovery.IsArchiveLikeExtension(ext) || UnityArchiveDiscovery.IsBundleLikeArchive(entry.FullPath) || ext == ".ress"
                        || MediaTypeRegistry.IsMedia(ext)
                        || MediaTypeRegistry.IsText(ext))
                        unityFiles.Add(entry.FullPath);
                }
                files = unityFiles;
                archives = 0;
                foreach (DirectorySnapshotFile entry in snapshot.Files)
                    if (UnityArchiveDiscovery.IsArchiveLikeExtension(entry.ExtensionLower) || UnityArchiveDiscovery.IsBundleLikeArchive(entry.FullPath)) archives++;
            }
            else if (engine == GameEngine.Renpy)
            {
                List<string> renpyArchives = GameFileLocator.FindRenpyArchivesFromSnapshot(snapshot, inputPath, rootPath);
                files = renpyArchives.Count > 0
                    ? renpyArchives
                    : AssetCollectors.GetLooseResourceFiles(GameFileLocator.GetRenpyGameFolder(inputPath), Path.Combine(rootPath, "extracted", "renpy", "loose"));
                archives = renpyArchives.Count;
            }
            else if (engine == GameEngine.Godot)
            {
                files = GameFileLocator.FindGodotArchivesFromSnapshot(snapshot, inputPath, rootPath);
                archives = ((List<string>)files).Count;
            }
            else if (engine == GameEngine.Kirikiri)
            {
                files = snapshot.GetFilesWithExtension(".xp3");
                archives = ((List<string>)files).Count;
            }
            else if (engine == GameEngine.Unreal)
            {
                List<string> pak = snapshot.GetFilesWithExtension(".pak");
                List<string> utoc = snapshot.GetFilesWithExtension(".utoc");
                pak.AddRange(utoc);
                files = pak;
                archives = pak.Count;
            }
            else if (engine == GameEngine.Nwjs)
            {
                List<string> nwjsArchives = GameFileLocator.FindNwjsPackageArchives(rootPath);
                files = GameFileLocator.GetNwjsLooseFiles(rootPath, Path.Combine(rootPath, "extracted", "nwjs"))
                    .Concat(nwjsArchives)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
                archives = nwjsArchives.Count;
            }
            else if (engine == GameEngine.WolfRpg)
            {
                List<string> wolfArchives = GameFileLocator.FindWolfArchiveFiles(rootPath);
                files = GameFileLocator.GetWolfLooseFiles(rootPath, Path.Combine(rootPath, "extracted", "wolf"))
                    .Concat(wolfArchives)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
                archives = wolfArchives.Count;
            }
            else if (engine == GameEngine.TyranoScript)
            {
                files = GameFileLocator.GetTyranoFiles(rootPath, Path.Combine(rootPath, "extracted", "tyrano")).ToList();
                archives = 0;
            }
            else if (engine == GameEngine.JavaJar)
            {
                List<string> javaArchives = GameFileLocator.FindJavaArchives(inputPath);
                files = GameFileLocator.GetJavaLooseFiles(rootPath, Path.Combine(rootPath, "extracted", "java"), "images-svg")
                    .Concat(javaArchives)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
                archives = javaArchives.Count;
            }
            else if (engine == GameEngine.AndroidApk)
            {
                List<string> apkArchives = GameFileLocator.FindApkFiles(inputPath);
                files = apkArchives;
                archives = apkArchives.Count;
                cancellationToken.ThrowIfCancellationRequested();
                routeHints = ApkDiagnosticBuilder.BuildDryRunSummary(apkArchives, 3);
            }
            else if (engine == GameEngine.SrpgStudio)
            {
                files = GameFileLocator.GetSrpgStudioFiles(inputPath, Path.Combine(rootPath, "extracted", "srpg-studio"));
                archives = files.Count(delegate(string path)
                {
                    string ext = Path.GetExtension(path);
                    return ext.Equals(".rts", StringComparison.OrdinalIgnoreCase)
                        || ext.Equals(".dts", StringComparison.OrdinalIgnoreCase)
                        || ext.Equals(".srk", StringComparison.OrdinalIgnoreCase);
                });
            }
            else if (engine == GameEngine.PixelGameMaker)
            {
                files = GameFileLocator.GetPixelGameMakerFiles(inputPath, Path.Combine(rootPath, "extracted", "pixel-game-maker"));
                archives = files.Count(delegate(string path)
                {
                    string ext = Path.GetExtension(path);
                    return ext.Equals(".pgmexport", StringComparison.OrdinalIgnoreCase)
                        || ext.Equals(".pgmproject", StringComparison.OrdinalIgnoreCase);
                });
            }
            else if (engine == GameEngine.Flash)
            {
                files = GameFileLocator.FindFlashFiles(inputPath);
                archives = files.Count();
            }
            else if (engine == GameEngine.Electron)
            {
                files = GameFileLocator.FindElectronArchives(inputPath);
                archives = files.Count();
            }
            else if (engine == GameEngine.Html)
            {
                files = AssetCollectors.GetHtmlFiles(inputPath, Path.Combine(rootPath, "extracted", "html"));
                archives = 0;
            }
            else if (engine == GameEngine.Qsp)
            {
                files = AssetCollectors.GetQspFiles(inputPath, Path.Combine(rootPath, "extracted", "qsp"));
                archives = files.Count(delegate(string path) { return path.EndsWith(".qsp", StringComparison.OrdinalIgnoreCase); });
            }
            else if (engine == GameEngine.Rags)
            {
                files = AssetCollectors.FindInputFiles(inputPath, ".rag");
                archives = files.Count();
            }
            else if (engine == GameEngine.LegacyRpgMaker)
            {
                files = GameFileLocator.FindLegacyRpgMakerArchivesFromSnapshot(snapshot, inputPath);
                archives = ((List<string>)files).Count;
            }
            else if (engine == GameEngine.GameMaker)
            {
                files = AssetCollectors.FindGameMakerFiles(inputPath);
                archives = files.Count();
            }
            else if (engine == GameEngine.SpakDat)
            {
                archives = SpakDatExtractor.FindArchives(inputPath).Count;
                files = SpakDatExtractor.FindSourceFiles(inputPath);
            }
            else if (engine == GameEngine.PygamePyInstaller)
            {
                string pygameRoot = GameFileLocator.GetPygamePyInstallerRoot(inputPath);
                files = GameFileLocator.GetPygamePyInstallerFiles(pygameRoot, Path.Combine(pygameRoot, "extracted", "pygame"));
                archives = 0;
            }
            else if (engine == GameEngine.DataArc)
            {
                files = ArcExtractor.FindArchives(rootPath, Path.Combine(rootPath, "extracted", "arc"));
                archives = ((List<string>)files).Count;
            }
            else if (engine == GameEngine.Hsp)
            {
                files = HspDpmExtractor.FindArchives(rootPath, Path.Combine(rootPath, "extracted", "hsp"));
                archives = ((List<string>)files).Count;
            }
            else if (engine == GameEngine.AliceSact)
            {
                files = AliceSactExtractor.FindArchives(rootPath, Path.Combine(rootPath, "extracted", "alice-sact"));
                archives = ((List<string>)files).Count;
            }
            else
            {
                files = GameFileLocator.GetFilesToConvertFromSnapshot(snapshot, rootPath);
                archives = 0;
            }
            cancellationToken.ThrowIfCancellationRequested();
            List<string> fileList = files.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            Dictionary<string, long> lengthMap = snapshot.BuildLengthMap(fileList);
            // Fill lengths for loose-file branches that may contain files outside the snapshot root walk.
            long bytes = 0;
            foreach (string path in fileList)
            {
                cancellationToken.ThrowIfCancellationRequested();
                long len;
                if (!lengthMap.TryGetValue(path, out len))
                {
                    len = PathAndFormatUtils.SafeFileLength(path);
                    lengthMap[path] = len;
                }
                bytes += len;
            }
            string unknownExtensions = BuildUnknownExtensionSummary(fileList);
            cancellationToken.ThrowIfCancellationRequested();
            string topExtensions = BuildFileExtensionSummaryFromLengths(fileList, lengthMap, 6);
            string largestFiles = BuildLargestFileSummaryFromLengths(rootPath, fileList, lengthMap, 3);
            string collectionWarning = BuildCollectionFolderWarning(inputPath, rootPath);
            string confidence = BuildDetectionConfidence(inputPath, detectedEngine, forcedEngine, engine, fileList.Count, archives, collectionWarning);
            string detectionNotes = BuildDetectionNotes(inputPath, detectedEngine, forcedEngine, engine);
            string unityPrediction = engine == GameEngine.Unity ? BuildUnityDryRunPrediction(rootPath, unityMode, cancellationToken) : "";
            return new ScanSummary(engine, fileList.Count, archives, bytes, unknownExtensions, topExtensions, largestFiles, routeHints, confidence, detectionNotes, collectionWarning, unityPrediction);
        }

        internal static string BuildUnityDryRunPrediction(string rootPath, string unityMode, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(rootPath) || !Directory.Exists(rootPath)) return "";
            string outputDir = null;
            try
            {
                string scriptPath = PortableRuntime.CreateSessionFilePath("extract_unity_dryrun.py");
                UnityScriptWriter.Write(scriptPath);
                outputDir = PortableRuntime.CreateSessionFilePath("unity-dryrun-output-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(outputDir);

                ProcessStartInfo psi = PortableRuntime.CreatePythonProcessInfo();
                psi.Arguments = PathAndFormatUtils.QuoteArg(scriptPath);
                psi.EnvironmentVariables["GAME_PATH"] = rootPath;
                psi.EnvironmentVariables["OUTPUT_PATH"] = outputDir;
                psi.EnvironmentVariables["EXTRACT_MODE"] = string.IsNullOrWhiteSpace(unityMode) ? "media" : unityMode;
                psi.EnvironmentVariables["INCLUDE_BUNDLES"] = "1";
                psi.EnvironmentVariables["DRY_RUN"] = "1";
                psi.EnvironmentVariables["MAX_WARNINGS"] = "0";

                List<string> lines = new List<string>();
                using (Process process = new Process())
                {
                    process.StartInfo = psi;
                    process.OutputDataReceived += delegate(object sender, DataReceivedEventArgs e) { if (e.Data != null) lines.Add(e.Data); };
                    process.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e) { };
                    process.Start();
                    process.BeginOutputReadLine();
                    process.BeginErrorReadLine();
                    using (cancellationToken.Register(delegate { try { if (!process.HasExited) process.Kill(); } catch { } }))
                    {
                        if (!process.WaitForExit(45000))
                        {
                            try { process.Kill(); } catch { }
                            return "forecast timed out; extraction can still run normally";
                        }
                    }
                    process.WaitForExit();
                }

                foreach (string line in lines)
                {
                    if (!line.StartsWith("DRYRUN_JSON:", StringComparison.OrdinalIgnoreCase)) continue;
                    string json = line.Substring("DRYRUN_JSON:".Length);
                    Dictionary<string, object> root = new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string, object>;
                    object prediction;
                    if (root != null && root.TryGetValue("prediction", out prediction) && prediction != null)
                        return Convert.ToString(prediction);
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch
            {
                return "forecast unavailable";
            }
            finally
            {
                try
                {
                    if (!string.IsNullOrWhiteSpace(outputDir) && Directory.Exists(outputDir)) Directory.Delete(outputDir, true);
                }
                catch { }
            }
            return "forecast unavailable";
        }

        internal static string BuildDetectionConfidence(string inputPath, GameEngine detectedEngine, GameEngine forcedEngine, GameEngine engine, int fileCount, int archiveCount, string collectionWarning)
        {
            if (forcedEngine != GameEngine.Unknown) return "forced";
            if (EngineDetector.DetectDirectFileEngine(inputPath) != GameEngine.Unknown) return "high";
            if (engine == GameEngine.Unknown) return "low";
            if (!string.IsNullOrWhiteSpace(collectionWarning)) return "low";
            if (archiveCount > 0) return "high";
            if (fileCount > 0) return "medium";
            return detectedEngine == GameEngine.Unknown ? "low" : "medium";
        }

        internal static string BuildDetectionNotes(string inputPath, GameEngine detectedEngine, GameEngine forcedEngine, GameEngine engine)
        {
            if (forcedEngine != GameEngine.Unknown)
                return "user selected " + EngineInfoRegistry.For(engine).Name + " in Force engine";
            if (EngineDetector.DetectDirectFileEngine(inputPath) != GameEngine.Unknown)
                return "direct supported file input";
            switch (engine)
            {
                case GameEngine.Unknown: return "no strong engine markers found";
                default: return EngineInfoRegistry.For(engine).Markers;
            }
        }

        internal static string BuildCollectionFolderWarning(string inputPath, string rootPath)
        {
            if (string.IsNullOrWhiteSpace(rootPath) || !Directory.Exists(rootPath) || File.Exists(inputPath)) return "";
            try
            {
                int detectedFolders = 0;
                foreach (string folder in Directory.EnumerateDirectories(rootPath, "*", SearchOption.TopDirectoryOnly).Take(12))
                {
                    string name = Path.GetFileName(folder);
                    if (name.Equals("extracted", StringComparison.OrdinalIgnoreCase)
                        || name.Equals("tools", StringComparison.OrdinalIgnoreCase)
                        || name.Equals("resources", StringComparison.OrdinalIgnoreCase)
                        || name.Equals("locales", StringComparison.OrdinalIgnoreCase)
                        || name.Equals("www", StringComparison.OrdinalIgnoreCase)
                        || name.Equals("data", StringComparison.OrdinalIgnoreCase)
                        || name.Equals("Data", StringComparison.OrdinalIgnoreCase)
                        || name.Equals("game", StringComparison.OrdinalIgnoreCase)
                        || name.Equals("Game", StringComparison.OrdinalIgnoreCase)
                        || name.Equals("Contents", StringComparison.OrdinalIgnoreCase)) continue;
                    if (EngineDetector.DetectEngineFast(folder) != GameEngine.Unknown) detectedFolders++;
                    if (detectedFolders >= 2) return "selected folder looks like a collection with multiple games; choose the exact game folder or force the engine before extraction.";
                }
                int executableCount = Directory.EnumerateFiles(rootPath, "*.exe", SearchOption.TopDirectoryOnly).Take(5).Count();
                if (executableCount >= 4)
                    return "selected folder contains several executables; verify this is the exact game root before extraction.";
            }
            catch { }
            return "";
        }

        internal static string BuildUnknownExtensionSummary(IEnumerable<string> files)
        {
            List<string> unknown = files
                .Select(delegate(string path)
                {
                    string extension = Path.GetExtension(path);
                    return string.IsNullOrWhiteSpace(extension) ? "<no extension>" : extension.ToLowerInvariant();
                })
                .Where(delegate(string extension)
                {
                    return extension.Equals("<no extension>", StringComparison.OrdinalIgnoreCase)
                        || !MediaTypeRegistry.IsKnownDryRunExtension(extension);
                })
                .ToList();

            if (unknown.Count == 0) return "";
            return string.Join(", ", unknown
                .GroupBy(delegate(string extension) { return extension; }, StringComparer.OrdinalIgnoreCase)
                .OrderByDescending(delegate(IGrouping<string, string> group) { return group.Count(); })
                .ThenBy(delegate(IGrouping<string, string> group) { return group.Key; }, StringComparer.OrdinalIgnoreCase)
                .Take(8)
                .Select(delegate(IGrouping<string, string> group) { return group.Key + " x" + group.Count(); })
                .ToArray());
        }

        internal static string BuildFileExtensionSummaryFromLengths(IEnumerable<string> files, Dictionary<string, long> lengthMap, int limit)
        {
            if (files == null) return "";
            List<string> list = files.ToList();
            if (list.Count == 0) return "";
            return string.Join(", ", list
                .GroupBy(delegate(string path)
                {
                    string extension = Path.GetExtension(path);
                    return string.IsNullOrWhiteSpace(extension) ? "<no extension>" : extension.ToLowerInvariant();
                }, StringComparer.OrdinalIgnoreCase)
                .Select(delegate(IGrouping<string, string> group)
                {
                    long groupBytes = 0;
                    foreach (string path in group)
                    {
                        long len;
                        if (lengthMap.TryGetValue(path, out len)) groupBytes += len;
                    }
                    return new KeyValuePair<string, long>(group.Key + " x" + group.Count() + " (" + PathAndFormatUtils.FormatBytes(groupBytes) + ")", group.Count());
                })
                .OrderByDescending(delegate(KeyValuePair<string, long> x) { return x.Value; })
                .Take(Math.Max(limit, 1))
                .Select(delegate(KeyValuePair<string, long> x) { return x.Key; })
                .ToArray());
        }

        internal static string BuildLargestFileSummaryFromLengths(string rootPath, IEnumerable<string> files, Dictionary<string, long> lengthMap, int limit)
        {
            if (files == null) return "";
            List<KeyValuePair<string, long>> ordered = files
                .Select(delegate(string path)
                {
                    long len;
                    if (!lengthMap.TryGetValue(path, out len)) len = 0;
                    return new KeyValuePair<string, long>(path, len);
                })
                .OrderByDescending(delegate(KeyValuePair<string, long> x) { return x.Value; })
                .Take(Math.Max(limit, 1))
                .ToList();
            if (ordered.Count == 0) return "";
            return string.Join("; ", ordered.Select(delegate(KeyValuePair<string, long> x)
            {
                return ShortenPathLocal(MakeRelativePathSafeLocal(rootPath, x.Key), 88) + " (" + PathAndFormatUtils.FormatBytes(x.Value) + ")";
            }).ToArray());
        }

        internal static string MakeRelativePathSafeLocal(string rootPath, string path)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(rootPath)) return path;
                string root = rootPath.EndsWith(Path.DirectorySeparatorChar.ToString()) ? rootPath : rootPath + Path.DirectorySeparatorChar;
                Uri rootUri = new Uri(Path.GetFullPath(root));
                Uri fileUri = new Uri(Path.GetFullPath(path));
                return Uri.UnescapeDataString(rootUri.MakeRelativeUri(fileUri).ToString()).Replace('/', Path.DirectorySeparatorChar);
            }
            catch
            {
                return path;
            }
        }

        internal static string ShortenPathLocal(string value, int maxLength)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Length <= maxLength) return value;
            return "..." + value.Substring(value.Length - Math.Max(1, maxLength - 3));
        }

        private static GameEngine DetectEngineFromSnapshot(DirectorySnapshot snapshot, string rootPath, string inputPath)
        {
            if (AssetCollectors.IsGameMakerInput(rootPath)) return GameEngine.GameMaker;
            if (GameProbes.IsUnityGame(rootPath)) return GameEngine.Unity;
            if (GameProbes.IsRenpyGameSnapshot(snapshot, rootPath)) return GameEngine.Renpy;
            if (GameProbes.IsLegacyRpgMakerGameSnapshot(snapshot, inputPath)) return GameEngine.LegacyRpgMaker;
            if (GameProbes.HasRpgmFilesSnapshot(snapshot)) return GameEngine.RpgMaker;
            if (GameProbes.IsGodotGameSnapshot(snapshot, rootPath)) return GameEngine.Godot;
            if (GameProbes.IsKirikiriGameSnapshot(snapshot)) return GameEngine.Kirikiri;
            if (GameProbes.IsElectronGame(rootPath)) return GameEngine.Electron;
            if (GameProbes.IsNwjsGame(rootPath)) return GameEngine.Nwjs;
            if (GameProbes.IsWolfRpgGame(rootPath)) return GameEngine.WolfRpg;
            if (GameProbes.IsTyranoScriptGame(rootPath)) return GameEngine.TyranoScript;
            if (GameProbes.IsSrpgStudioGame(rootPath)) return GameEngine.SrpgStudio;
            if (GameProbes.IsPixelGameMakerGameSnapshot(snapshot, rootPath)) return GameEngine.PixelGameMaker;
            if (GameProbes.IsJavaJarGame(rootPath)) return GameEngine.JavaJar;
            if (GameProbes.IsFlashGame(rootPath)) return GameEngine.Flash;
            if (GameProbes.IsSpakDatGame(rootPath)) return GameEngine.SpakDat;
            if (GameProbes.IsUnrealGame(rootPath)) return GameEngine.Unreal;
            if (GameProbes.IsPygamePyInstallerGame(rootPath)) return GameEngine.PygamePyInstaller;
            if (GameProbes.IsDataArcGame(rootPath)) return GameEngine.DataArc;
            if (GameProbes.IsHspGame(rootPath)) return GameEngine.Hsp;
            if (GameProbes.IsAliceSactGame(rootPath)) return GameEngine.AliceSact;
            if (AssetCollectors.IsHtmlGame(rootPath)) return GameEngine.Html;
            if (AssetCollectors.IsQspGame(rootPath)) return GameEngine.Qsp;
            if (AssetCollectors.IsRagsInput(rootPath)) return GameEngine.Rags;
            return GameEngine.Unknown;
        }
    }
}
