using System;
using System.Drawing;

namespace RpgmvpConverterWinForms
{
    public sealed partial class RpgmvpConverterForm
    {
        private string UnityModeValue()
        {
            return CurrentProfileModes().UnityMode;
        }

        private string JavaModeValue()
        {
            return CurrentProfileModes().JavaMode;
        }

        private bool IsImagesOnlyProfile()
        {
            return CurrentExtractionProfile().IsImagesOnly;
        }

        private bool IsImagesVideoProfile()
        {
            return CurrentExtractionProfile().IsImagesVideo;
        }

        private bool IsEverythingProfile()
        {
            return CurrentExtractionProfile().IsEverything;
        }

        private bool IsDiagnosticsOnlyProfile()
        {
            return CurrentExtractionProfile().IsDiagnosticsOnly;
        }

        private bool IsRecoveryProfile()
        {
            return CurrentExtractionProfile().IsRecovery;
        }

        private string ExtractionProfileName()
        {
            return CurrentExtractionProfile().DisplayName;
        }

        private ExtractionProfile CurrentExtractionProfile()
        {
            return CurrentProfileModes().Profile;
        }

        private ExtractionProfileModes CurrentProfileModes()
        {
            int javaModeIndex = javaExtractModeBox == null ? 1 : javaExtractModeBox.SelectedIndex;
            return ExtractionProfileResolver.Resolve(selectedExtractionProfileIndex, ExtractionProfileDisplayName(selectedExtractionProfileIndex), javaModeIndex, selectedLooseModeIndex);
        }

        private static string EngineName(GameEngine engine)
        {
            return EngineInfoRegistry.For(engine).Name;
        }

        private Color EngineColor(GameEngine engine)
        {
            return Color.FromArgb(EngineInfoRegistry.For(engine).Argb);
        }
    }
}
