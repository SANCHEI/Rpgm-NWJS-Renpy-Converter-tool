using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace RpgmvpConverterWinForms
{
    /// <summary>
    /// Unreal PAK extractor that delegates to the embedded Python
    /// <c>extract_unreal.py</c> script through the built-in portable runtime.
    ///
    /// This implements <see cref="IUnrealPakExtractor"/> so the Unreal backend
    /// can be selected, tested or replaced independently of the WinForms form.
    /// The Python script discovers AES keys (from <c>keys.txt</c>, EXE scans and
    /// the optional key field), locates <c>.pak</c> / <c>.utoc</c> archives and
    /// extracts them using pyuepak with Zlib/Gzip/LZ4/Zstd/Oodle decoding.
    /// </summary>
    internal sealed class PythonUnrealPakExtractor : IUnrealPakExtractor
    {
        public string Name { get { return "PythonUnrealPakExtractor"; } }

        /// <summary>
        /// Returns true when <paramref name="path"/> is a <c>.pak</c> file or a
        /// folder that contains at least one <c>.pak</c> archive.
        /// </summary>
        public bool CanExtract(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return false;
            try
            {
                if (File.Exists(path) && path.EndsWith(".pak", StringComparison.OrdinalIgnoreCase))
                    return true;
                if (Directory.Exists(path))
                    return Directory.EnumerateFiles(path, "*.pak", SearchOption.AllDirectories).Any();
            }
            catch { }
            return false;
        }

        /// <summary>
        /// Extracts Unreal PAK archive(s) into <paramref name="outputDir"/>.
        ///
        /// If <paramref name="archivePath"/> is a folder, all <c>.pak</c> files
        /// inside it are processed. If it is a single <c>.pak</c> file, only that
        /// archive is extracted.
        /// </summary>
        public UnrealPakExtractionResult ExtractArchive(string archivePath, string outputDir, Action<string> log)
        {
            var result = new UnrealPakExtractionResult();

            if (string.IsNullOrWhiteSpace(archivePath))
            {
                log("PythonUnrealPakExtractor: no archive path supplied.");
                return result;
            }

            string gameRoot;
            List<string> archives;
            try
            {
                if (File.Exists(archivePath) && archivePath.EndsWith(".pak", StringComparison.OrdinalIgnoreCase))
                {
                    gameRoot = Path.GetDirectoryName(Path.GetFullPath(archivePath));
                    archives = new List<string> { Path.GetFullPath(archivePath) };
                }
                else if (Directory.Exists(archivePath))
                {
                    gameRoot = Path.GetFullPath(archivePath);
                    archives = Directory.EnumerateFiles(gameRoot, "*.pak", SearchOption.AllDirectories)
                        .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
                        .ToList();
                }
                else
                {
                    log("PythonUnrealPakExtractor: path is not a .pak file or folder: " + archivePath);
                    return result;
                }
            }
            catch (Exception ex)
            {
                log("PythonUnrealPakExtractor: failed to resolve archives: " + ex.Message);
                return result;
            }

            if (archives.Count == 0)
            {
                log("PythonUnrealPakExtractor: no .pak archives found.");
                return result;
            }

            string optionalKey = Environment.GetEnvironmentVariable("OPTIONAL_KEY") ?? "";

            string outputRoot = Path.GetFullPath(outputDir);
            Directory.CreateDirectory(outputRoot);

            int totalExtracted = 0;
            long totalBytes = 0;
            int totalSkipped = 0;
            int totalErrors = 0;

            foreach (string archive in archives)
            {
                try
                {
                    UnrealPakExtractionResult archiveResult = ExtractSingleArchive(
                        archive, gameRoot, outputRoot, optionalKey, log);
                    totalExtracted += archiveResult.Extracted;
                    totalBytes += archiveResult.Bytes;
                    totalSkipped += archiveResult.Skipped;
                    totalErrors += archiveResult.Errors;
                }
                catch (Exception ex)
                {
                    totalErrors++;
                    log("WARN:" + Path.GetFileName(archive) + ": " + ex.Message);
                }
            }

            result.Extracted = totalExtracted;
            result.Bytes = totalBytes;
            result.Skipped = totalSkipped;
            result.Errors = totalErrors;
            return result;
        }

        private UnrealPakExtractionResult ExtractSingleArchive(
            string archivePath, string gameRoot, string outputRoot, string optionalKey, Action<string> log)
        {
            var result = new UnrealPakExtractionResult();

            string scriptPath = PortableRuntime.CreateSessionFilePath("extract_unreal.py");
            File.WriteAllText(scriptPath, EmbeddedScripts.ReadText("RpgmvpConverterWinForms.scripts.extract_unreal.py"));

            // Ensure the Oodle patch and AES shim are applied so the bundled
            // pyuepak works without the cryptography package.
            ApplyPyuepakPatches(Path.GetDirectoryName(scriptPath));

            var psi = PortableRuntime.CreatePythonProcessInfo();
            psi.Arguments = QuoteArg(scriptPath);
            psi.EnvironmentVariables["GAME_PATH"] = gameRoot;
            psi.EnvironmentVariables["OUTPUT_PATH"] = outputRoot;
            psi.EnvironmentVariables["OPTIONAL_KEY"] = optionalKey;

            int exitCode = RunPythonProcess(psi, delegate(string line)
            {
                if (line.StartsWith("TOTAL:", StringComparison.Ordinal))
                {
                    // Total archive count reported by the Python script.
                }
                else if (line.StartsWith("PROGRESS:", StringComparison.Ordinal))
                {
                    log(line);
                }
                else if (line.StartsWith("RESULT:", StringComparison.Ordinal))
                {
                    string[] parts = line.Substring("RESULT:".Length).Split(':');
                    if (parts.Length >= 5)
                    {
                        result.Extracted = ParseInt(parts, 0);
                        result.Bytes = ParseLong(parts, 1);
                        result.Errors = ParseInt(parts, 2);
                        // parts[3] = renamed, parts[4] = skipped
                        if (parts.Length >= 5) result.Skipped = ParseInt(parts, 4);
                    }
                }
                else if (line.StartsWith("WARN:", StringComparison.Ordinal) ||
                         line.StartsWith("Discovered", StringComparison.Ordinal) ||
                         line.StartsWith("Oodle decoder", StringComparison.Ordinal))
                {
                    log(line);
                }
                else
                {
                    log(line);
                }
            });

            if (exitCode != 0 && result.Errors == 0 && result.Extracted == 0)
                result.Errors = 1;

            return result;
        }

        private void ApplyPyuepakPatches(string pythonSessionDir)
        {
            // The embedded runtime already includes a patched pyuepak via
            // patch_pyuepak_offline.py during build. No runtime patching needed
            // here — the scripts are embedded as resources. This method is kept
            // for future extensibility if runtime patching becomes necessary.
        }

        private int RunPythonProcess(ProcessStartInfo psi, Action<string> onLine)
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

                process.Start();
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
                process.WaitForExit();
                return process.ExitCode;
            }
        }

        private static int ParseInt(string[] parts, int index)
        {
            if (index >= parts.Length) return 0;
            int result;
            return int.TryParse(parts[index], out result) ? result : 0;
        }

        private static long ParseLong(string[] parts, int index)
        {
            if (index >= parts.Length) return 0;
            long result;
            return long.TryParse(parts[index], out result) ? result : 0;
        }

        private static string QuoteArg(string value)
        {
            return "\"" + value.Replace("\"", "\\\"") + "\"";
        }
    }
}
