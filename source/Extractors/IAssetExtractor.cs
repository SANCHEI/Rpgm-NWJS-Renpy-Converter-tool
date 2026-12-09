using System;
using System.Collections.Generic;
using System.Linq;

namespace RpgmvpConverterWinForms
{
    internal interface IAssetExtractor
    {
        string Id { get; }
        string DisplayName { get; }
        bool CanExtract(string inputPath);
        /// <summary>
        /// Extracts the input. Throws <see cref="OperationCanceledException"/> when the request is cancelled.
        /// </summary>
        CollectorResult Run(ExtractionRequest request);
    }

    internal abstract class AssetExtractorBase : IAssetExtractor
    {
        public abstract string Id { get; }
        public abstract string DisplayName { get; }
        public abstract bool CanExtract(string inputPath);
        public abstract CollectorResult Run(ExtractionRequest request);

        /// <summary>Runs without cancellation, progress or logging.</summary>
        public CollectorResult Extract(string inputPath, string outputDir)
        {
            return Run(new ExtractionRequest(inputPath, outputDir));
        }
    }

    internal static class AssetExtractorRegistry
    {
        private static readonly IAssetExtractor[] extractors =
        {
            new ElectronAsarExtractor(),
            new FlashSwfExtractor(),
            new SpakDatExtractor(),
            new LegacyRpgMakerExtractorAdapter(),
            new KirikiriXp3ExtractorAdapter(),
            new DataArcExtractorAdapter(),
            new GameMakerExtractorAdapter(),
            new AliceSactExtractorAdapter(),
            new HspDpmExtractorAdapter(),
            new TyranoExtractorAdapter(),
            new AndroidApkExtractorAdapter(),
            new GodotExtractorAdapter(), new JavaExtractorAdapter(), new WolfExtractorAdapter(), new UnityExtractor(), new NwjsExtractorAdapter(), new RenpyExtractorAdapter(), new UnrealExtractorAdapter()
        };

        public static IEnumerable<IAssetExtractor> All
        {
            get { return extractors; }
        }

        public static IAssetExtractor Find(string id)
        {
            IAssetExtractor extractor = extractors.FirstOrDefault(delegate(IAssetExtractor candidate)
            {
                return candidate.Id.Equals(id, StringComparison.OrdinalIgnoreCase);
            });
            if (extractor == null)
                throw new InvalidOperationException("Extractor is not registered: " + id);
            return extractor;
        }

        public static IAssetExtractor Detect(string inputPath)
        {
            return extractors.FirstOrDefault(delegate(IAssetExtractor extractor)
            {
                return extractor.CanExtract(inputPath);
            });
        }
    }
}
