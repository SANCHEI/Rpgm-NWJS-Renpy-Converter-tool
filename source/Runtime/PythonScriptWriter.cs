using System;
using System.IO;
using System.Text;

namespace RpgmvpConverterWinForms
{
    /// <summary>
    /// Writes an embedded Python script to disk together with the modules it imports.
    /// </summary>
    internal static class PythonScriptWriter
    {
        private const string ResourcePrefix = "RpgmvpConverterWinForms.scripts.";

        public static void Write(string scriptPath, string resourceName)
        {
            string directory = Path.GetDirectoryName(scriptPath);
            Directory.CreateDirectory(directory);
            WriteFile(scriptPath, resourceName);
            WriteModule(directory, "gat_common.py");
            if (string.Equals(resourceName, ResourcePrefix + "extract_unity.py", StringComparison.Ordinal))
                WriteModule(directory, "unity_diagnostics.py");
        }

        private static void WriteModule(string directory, string fileName)
        {
            WriteFile(Path.Combine(directory, fileName), ResourcePrefix + fileName);
        }

        private static void WriteFile(string path, string resourceName)
        {
            File.WriteAllText(path, EmbeddedScripts.ReadText(resourceName), new UTF8Encoding(false));
        }
    }
}
