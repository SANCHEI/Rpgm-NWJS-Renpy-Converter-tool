using System;
using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace RpgmvpConverterWinForms.Tests
{
    /// <summary>The shared run core used by both the main window and the command line.</summary>
    [TestClass]
    public class HeadlessExecuteTests
    {
        private sealed class RecordingExtractor : AssetExtractorBase
        {
            public ExtractionRequest Seen;
            public override string Id { get { return "recording"; } }
            public override string DisplayName { get { return "Recording"; } }
            public override bool CanExtract(string inputPath) { return true; }

            public override CollectorResult Run(ExtractionRequest request)
            {
                Seen = request;
                request.ReportPhase("scan");
                request.ReportProgress("Op", 1, 2, 10);
                request.Log("hello");
                request.ThrowIfCancellationRequested();
                return new CollectorResult(3, 30, 1, 0, 0);
            }
        }

        [TestMethod]
        public void Execute_PassesEverythingToTheExtractor()
        {
            RecordingExtractor extractor = new RecordingExtractor();
            ExternalProcessRunner runner = new ExternalProcessRunner();
            List<string> phases = new List<string>();
            List<string> logs = new List<string>();
            List<int> progress = new List<int>();
            Dictionary<string, string> options = new Dictionary<string, string>();
            options["key"] = "abc";

            CollectorResult result = HeadlessExtraction.Execute(extractor, "in", "out", options,
                delegate { }, delegate(ExtractionProgressEvent e) { progress.Add(e.Processed); }, logs.Add, phases.Add, runner);

            Assert.AreEqual(3, result.Extracted);
            Assert.AreEqual("in", extractor.Seen.InputPath);
            Assert.AreEqual("out", extractor.Seen.OutputDir);
            Assert.AreEqual("abc", extractor.Seen.GetOption("key", ""));
            Assert.AreEqual("scan", phases[0]);
            Assert.AreEqual("hello", logs[0]);
            Assert.AreEqual(1, progress[0]);
            Assert.IsTrue(object.ReferenceEquals(runner, extractor.Seen.ProcessRunner));
        }

        [TestMethod]
        public void Execute_CancellationPropagates()
        {
            bool cancelled = false;
            try
            {
                HeadlessExtraction.Execute(new RecordingExtractor(), "in", "out", null,
                    delegate { throw new OperationCanceledException(); }, null, null, null, null);
            }
            catch (OperationCanceledException) { cancelled = true; }
            Assert.IsTrue(cancelled);
        }

        [TestMethod]
        public void ExecuteTimed_BuildsOperationResult()
        {
            OperationResult result = HeadlessExtraction.ExecuteTimed(new RecordingExtractor(), "Demo", "in", "out", null,
                null, null, null, null, null);
            Assert.AreEqual("Demo", result.Engine);
            Assert.AreEqual("out", result.OutputDir);
            Assert.AreEqual(3, result.Extracted);
        }

        [TestMethod]
        public void Execute_UnknownId_Throws()
        {
            bool thrown = false;
            try { HeadlessExtraction.Execute("no-such-engine", "in", "out", null, null, null, null, null, null); }
            catch (InvalidOperationException) { thrown = true; }
            Assert.IsTrue(thrown);
        }
    }
}
