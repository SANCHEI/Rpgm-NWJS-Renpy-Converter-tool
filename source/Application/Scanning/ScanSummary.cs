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
    internal sealed class ScanSummary
    {
        public ScanSummary(GameEngine engine, int fileCount, int archiveCount, long totalBytes, string unknownExtensions, string topExtensions, string largestFiles, string routeHints, string detectionConfidence, string detectionNotes, string collectionWarning, string unityPrediction)
        {
            Engine = engine;
            FileCount = fileCount;
            ArchiveCount = archiveCount;
            TotalBytes = totalBytes;
            UnknownExtensions = unknownExtensions ?? "";
            TopExtensions = topExtensions ?? "";
            LargestFiles = largestFiles ?? "";
            RouteHints = routeHints ?? "";
            DetectionConfidence = detectionConfidence ?? "";
            DetectionNotes = detectionNotes ?? "";
            CollectionWarning = collectionWarning ?? "";
            UnityPrediction = unityPrediction ?? "";
        }

        public GameEngine Engine { get; private set; }
        public int FileCount { get; private set; }
        public int ArchiveCount { get; private set; }
        public long TotalBytes { get; private set; }
        public string UnknownExtensions { get; private set; }
        public string TopExtensions { get; private set; }
        public string LargestFiles { get; private set; }
        public string RouteHints { get; private set; }
        public string DetectionConfidence { get; private set; }
        public string DetectionNotes { get; private set; }
        public string CollectionWarning { get; private set; }
        public string UnityPrediction { get; private set; }
    }
}
