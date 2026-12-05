using System.IO;
using System.Text;

namespace RpgmvpConverterWinForms
{
    /// <summary>
    /// Writes the embedded Unity extraction scripts next to each other on disk.
    /// </summary>
    internal static class UnityScriptWriter
    {
        internal static void Write(string entryScriptPath)
        {
            string directory = Path.GetDirectoryName(entryScriptPath);
            if (!Directory.Exists(directory)) Directory.CreateDirectory(directory);
            File.WriteAllText(entryScriptPath, EmbeddedScripts.ReadText("RpgmvpConverterWinForms.scripts.extract_unity.py"), new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(directory, "unity_diagnostics.py"), EmbeddedScripts.ReadText("RpgmvpConverterWinForms.scripts.unity_diagnostics.py"), new UTF8Encoding(false));
        }
    }
}
