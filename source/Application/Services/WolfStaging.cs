using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace RpgmvpConverterWinForms
{
    /// <summary>
    /// File staging and diagnostics for the WOLF RPG route.
    /// </summary>
    internal static class WolfStaging
    {
        internal static void WriteWolfDiagnostics(string rootPath, string outputDir, List<string> archives, List<string> looseFiles, int errors, int skipped)
        {
            try
            {
                StringBuilder report = new StringBuilder();
                report.AppendLine("Game Asset Tool WOLF RPG diagnostics");
                report.AppendLine("Root: " + rootPath);
                report.AppendLine("Archives: " + archives.Count);
                report.AppendLine("Loose Data files: " + looseFiles.Count);
                report.AppendLine("Errors: " + errors);
                report.AppendLine("Skipped: " + skipped);
                report.AppendLine();
                report.AppendLine("Archive candidates:");
                foreach (string archive in archives.Take(80))
                    report.AppendLine("- " + ExtractionPathUtils.MakeRelativePath(rootPath, archive) + " | " + PathAndFormatUtils.FormatBytes(ExtractionPathUtils.SafeFileLength(archive)));
                if (archives.Count > 80) report.AppendLine("- ...");
                report.AppendLine();
                report.AppendLine("Notes:");
                report.AppendLine("- Embedded UberWolf CLI is used for supported DxLib/WOLF archives.");
                report.AppendLine("- If an archive stays protected, try signature recovery or provide a sample for format-specific support.");
                File.WriteAllText(Path.Combine(outputDir, "GameAssetTool-wolf-diagnostics.txt"), report.ToString(), new UTF8Encoding(false));
            }
            catch { }
        }

        internal static List<string> StageWolfFiles(string rootPath, IEnumerable<string> archives, string staging)
        {
            List<string> result = new List<string>();
            foreach (string archive in archives)
            {
                string relative = ExtractionPathUtils.MakeRelativePath(rootPath, archive);
                string destination = ExtractionPathUtils.GetSafeChildPath(staging, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(destination));
                File.Copy(archive, destination, true);
                result.Add(destination);
            }

            foreach (string name in new[] { "GamePro.exe", "Game.exe" })
            {
                string source = Path.Combine(rootPath, name);
                if (File.Exists(source))
                    File.Copy(source, ExtractionPathUtils.GetSafeChildPath(staging, name), true);
            }
            return result;
        }

        internal static string FindWolfGameExecutable(string rootPath)
        {
            foreach (string name in new[] { "GamePro.exe", "Game.exe" })
            {
                string path = Path.Combine(rootPath, name);
                if (File.Exists(path)) return path;
            }
            return "";
        }
    }
}
