using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RpgmvpConverterWinForms
{
    public sealed partial class RpgmvpConverterForm : Form
    {
        private readonly Color formBack = Color.FromArgb(17, 19, 24);
        private readonly Color panelBack = Color.FromArgb(25, 29, 36);
        private readonly Color border = Color.FromArgb(50, 58, 70);
        private readonly Color textColor = Color.FromArgb(239, 243, 248);
        private readonly Color mutedColor = Color.FromArgb(155, 167, 181);
        private readonly Color accentColor = Color.FromArgb(68, 197, 255);
        private readonly Color successColor = Color.FromArgb(70, 204, 120);
        private readonly Color warningColor = Color.FromArgb(255, 183, 77);
        private readonly Color dangerColor = Color.FromArgb(255, 107, 107);
        private readonly Color inputBack = Color.FromArgb(13, 16, 21);
        private readonly Color logBack = Color.FromArgb(10, 12, 16);
        private readonly Color pinkColor = Color.FromArgb(255, 105, 180);

        private TextBox pathBox;
        private TextBox keyBox;
        private CheckBox jpgCopiesBox;
        private ComboBox languageBox;
        private ComboBox unlockerModeBox;
        private ComboBox javaExtractModeBox;
        private ComboBox engineOverrideBox;
        private CheckBox skipGalleryIndexCheckBox;
        private Label subtitleLabel;
        private Label folderSectionLabel;
        private Label extractSectionLabel;
        private Label logSectionLabel;
        private Label keyLabel;
        private Label javaModeLabel;
        private Label extractionHintLabel;
        private Label detectedEngineLabel;
        private Label scanSummaryLabel;
        private Label statusLabel;
        private Label statsLabel;
        private Label runtimeStatusLabel;
        private Label unlockerSectionLabel;
        private TextBox logBox;
        private Panel logPanel;
        private ProgressBar progressBar;
        private Button browseButton;
        private Button dryRunButton;
        private Button startButton;
        private Button extractModeButton;
        private Button collectLooseButton;
        private Button looseModeButton;
        private Button unityDecensorButton;
        private Button unlockerButton;
        private Button removeUnlockerButton;
        private Button pauseButton;
        private Button cancelButton;
        private Button openOutputButton;
        private Button lastResultButton;
        private Button toggleLogButton;
        private Button clearLogButton;
        private Button healthCheckButton;
        private ToolTip actionToolTip;
        private ContextMenuStrip extractModeMenu;
        private ContextMenuStrip looseModeMenu;
        private int selectedExtractionProfileIndex;
        private int selectedLooseModeIndex;
        private bool updatingEngineOverrideItems;

        private readonly ExternalProcessRunner processRunner = new ExternalProcessRunner();
        private readonly FileExporter fileExporter;
        private readonly object externalOutputSync = new object();
        private readonly Dictionary<string, long> externalOutputFileSizes = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        private readonly List<Panel> dragHighlightPanels = new List<Panel>();
        private readonly DryScanCache<ScanSummary> dryScanCache = new DryScanCache<ScanSummary>();
        private readonly JavaSvgPreviewRenderer svgPreviewRenderer;
        private System.Windows.Forms.Timer uiTimer;
        private ConversionRun currentRun;
        private FileSystemWatcher externalOutputWatcher;
        private bool externalRunning;
        private bool dryScanRunning;
        private bool closing;
        private bool logExpanded;
        private bool unlockerLayoutVisible = true;
        private bool localCopyCancellationRequested;
        private bool russianUi;
        private CancellationTokenSource dryScanCancellation;
        private ExtractionRunContext localExtractionContext;
        private string lastOutputDir = "";
        private OperationResult lastOperationResult;
        private string lastReportPath = "";
        private string lastReportText = "";
        private string externalOperationName = "";
        private string externalLastFile = "";
        private DateTime externalStartUtc;
        private int externalOutputFiles;
        private long externalOutputBytes;
        private readonly string startupGamePath;
        private GameEngine selectedEngine;

        private const int CompactClientHeight = 570;
        private const int ExpandedClientHeight = 872;
        private const int UnlockerSectionHeight = 64;

        public RpgmvpConverterForm() : this(null)
        {
        }

        public RpgmvpConverterForm(string startupPath)
        {
            startupGamePath = startupPath;
            svgPreviewRenderer = new JavaSvgPreviewRenderer(
                delegate { return localCopyCancellationRequested; },
                ThrowIfLocalCopyCancelled,
                SafeLog,
                UpdateLocalProgress);
            fileExporter = new FileExporter(ThrowIfLocalCopyCancelled, SafeLog);
            BackgroundErrors.SetSink(SafeLog);
            BuildUi();

            ApplicationIcon.Apply(this);

            Shown += delegate { BeginInvoke((MethodInvoker)TryApplyStartupGamePath); };
        }
    }
}
