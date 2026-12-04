using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

namespace RpgmvpConverterWinForms
{
    internal struct GpuTextureConversionResult
    {
        public int Converted;
        public long Bytes;
        public int Errors;
        public int Skipped;

        public bool HasWork
        {
            get { return Converted > 0 || Skipped > 0 || Errors > 0; }
        }
    }

    /// <summary>
    /// Converts GPU texture containers recovered as original files by the
    /// signature extractor (.dds/.ktx/.ktx2/.pvr/.pkm/.astc) into .png files
    /// by running the embedded Python <c>convert_gpu_textures.py</c> script
    /// through the portable runtime. Cheap when nothing matches.
    /// </summary>
    internal static class GpuTextureConverter
    {
        public static GpuTextureConversionResult ConvertDirectory(string directory, Action<string> log)
        {
            var result = new GpuTextureConversionResult();

            if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
                return result;
            if (!HasGpuContainers(directory))
                return result;

            if (!PortableRuntime.IsReady && !PortableRuntime.HasEmbeddedRuntime)
            {
                if (log != null) log("WARN:GPU texture conversion skipped: the portable Python runtime is not available.");
                return result;
            }

            try
            {
                result = RunConverter(directory, log);
            }
            catch (Exception ex)
            {
                if (log != null) log("WARN:GPU texture conversion failed: " + ex.Message);
            }
            return result;
        }

        private static bool HasGpuContainers(string directory)
        {
            try
            {
                return Directory.EnumerateFiles(directory, "*.*", SearchOption.AllDirectories)
                    .Any(p =>
                    {
                        string extension = Path.GetExtension(p);
                        return extension.Equals(".dds", StringComparison.OrdinalIgnoreCase)
                            || extension.Equals(".ktx", StringComparison.OrdinalIgnoreCase)
                            || extension.Equals(".ktx2", StringComparison.OrdinalIgnoreCase)
                            || extension.Equals(".pvr", StringComparison.OrdinalIgnoreCase)
                            || extension.Equals(".pkm", StringComparison.OrdinalIgnoreCase)
                            || extension.Equals(".astc", StringComparison.OrdinalIgnoreCase)
                            || extension.Equals(".crn", StringComparison.OrdinalIgnoreCase);
                    });
            }
            catch
            {
                return false;
            }
        }

        private static GpuTextureConversionResult RunConverter(string directory, Action<string> log)
        {
            var result = new GpuTextureConversionResult();

            string scriptPath = PortableRuntime.CreateSessionFilePath("convert_gpu_textures.py");
            File.WriteAllText(scriptPath, EmbeddedScripts.ReadText("RpgmvpConverterWinForms.scripts.convert_gpu_textures.py"), new UTF8Encoding(false));

            var psi = PortableRuntime.CreatePythonProcessInfo();
            psi.Arguments = QuoteArg(scriptPath);
            psi.EnvironmentVariables["INPUT_PATH"] = Path.GetFullPath(directory);

            int exitCode = RunPythonProcess(psi, delegate(string line)
            {
                if (line.StartsWith("RESULT:", StringComparison.Ordinal))
                {
                    string[] parts = line.Substring("RESULT:".Length).Split(':');
                    if (parts.Length >= 5)
                    {
                        result.Converted = ParseInt(parts, 0);
                        result.Bytes = ParseLong(parts, 1);
                        result.Errors = ParseInt(parts, 2);
                        // parts[3] = renamed (always 0 here)
                        result.Skipped = ParseInt(parts, 4);
                    }
                }
                else if (line.StartsWith("PHASE:", StringComparison.Ordinal) ||
                         line.StartsWith("TOTAL:", StringComparison.Ordinal))
                {
                    // Internal bookkeeping; not surfaced in the UI log.
                }
                else
                {
                    if (log != null) log(line);
                }
            });

            if (exitCode != 0 && result.Errors == 0 && result.Converted == 0)
                result.Errors = 1;
            return result;
        }

        private static int RunPythonProcess(ProcessStartInfo psi, Action<string> onLine)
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
            int value;
            return parts.Length > index && int.TryParse(parts[index], out value) ? value : 0;
        }

        private static long ParseLong(string[] parts, int index)
        {
            long value;
            return parts.Length > index && long.TryParse(parts[index], out value) ? value : 0;
        }

        private static string QuoteArg(string value)
        {
            return "\"" + (value ?? "").Replace("\"", "\\\"") + "\"";
        }
    }
}
