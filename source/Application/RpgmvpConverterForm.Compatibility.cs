using System.Collections.Generic;

namespace RpgmvpConverterWinForms
{
    /// <summary>
    /// Entry points that tests/RealGameSmoke.cs and tests/ReleaseInspector.cs look up
    /// on the form by reflection. The implementations live in the scanning and service classes.
    /// </summary>
    public sealed partial class RpgmvpConverterForm
    {
        private static ScanSummary BuildScanSummary(string inputPath)
        {
            return ScanSummaryBuilder.BuildScanSummary(inputPath);
        }

        private static string TryFindGameRoot(string path)
        {
            return GameRootLocator.TryFindGameRoot(path);
        }

        private static List<string> GetFilesToConvert(string rootPath)
        {
            return GameFileLocator.GetFilesToConvert(rootPath);
        }

        private static List<string> FindWolfArchiveFiles(string rootPath)
        {
            return GameFileLocator.FindWolfArchiveFiles(rootPath);
        }

        private static string TryFindKey(string rootPath)
        {
            return RpgmKeyFinder.TryFindKey(rootPath);
        }

        private static byte[] ParseKey(string input)
        {
            return RpgmKeyFinder.ParseKey(input);
        }
    }
}
