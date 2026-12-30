using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RpgmvpConverterWinForms
{
    // Construction of the main window.
    public sealed partial class RpgmvpConverterForm
    {
        private void BuildUi()
        {
            Font uiFont = new Font("Segoe UI", 9f, FontStyle.Regular);
            Font uiBold = new Font("Segoe UI Semibold", 9f, FontStyle.Regular);
            Font titleFont = new Font("Segoe UI Semibold", 14f, FontStyle.Regular);
            Font logFont = new Font("Consolas", 9.5f, FontStyle.Regular);

            Text = "Game Asset Tool v2.6.0";
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(928, CompactClientHeight);
            BackColor = formBack;
            ForeColor = textColor;
            Font = uiFont;
            AllowDrop = true;
            DragEnter += OnDragEnter;
            DragLeave += OnDragLeave;
            DragDrop += OnDragDrop;
            FormClosing += OnFormClosing;

            Panel header = new Panel { Height = 68, BackColor = panelBack, Dock = DockStyle.Top };
            Controls.Add(header);
            header.Controls.Add(new Label
            {
                Text = "Game Asset Tool",
                Font = titleFont,
                ForeColor = textColor,
                Location = new Point(18, 10),
                Size = new Size(360, 28),
                BackColor = Color.Transparent
            });
            subtitleLabel = new Label
            {
                Text = "Drop a game folder or file here, scan it, then extract or unlock",
                ForeColor = mutedColor,
                Location = new Point(19, 39),
                Size = new Size(380, 20),
                BackColor = Color.Transparent
            };
            header.Controls.Add(subtitleLabel);
            runtimeStatusLabel = new Label
            {
                Text = "Runtime: waiting for a supported folder",
                ForeColor = mutedColor,
                Location = new Point(500, 24),
                Size = new Size(245, 20),
                TextAlign = ContentAlignment.MiddleRight,
                BackColor = Color.Transparent
            };
            header.Controls.Add(runtimeStatusLabel);
            healthCheckButton = CreateButton("Health", new Point(755, 20), new Size(82, 28), Color.FromArgb(45, 50, 60), textColor, uiBold);
            healthCheckButton.Click += delegate { RunHealthCheck(); };
            header.Controls.Add(healthCheckButton);
            languageBox = new ComboBox
            {
                Location = new Point(852, 21),
                Size = new Size(58, 26),
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = inputBack,
                ForeColor = textColor,
                FlatStyle = FlatStyle.Flat
            };
            languageBox.Items.Add("EN");
            languageBox.Items.Add("RU");
            languageBox.SelectedIndex = 0;
            languageBox.SelectedIndexChanged += delegate
            {
                russianUi = languageBox.SelectedIndex == 1;
                LocalizeUi();
            };
            header.Controls.Add(languageBox);

            int y = 88;
            folderSectionLabel = CreateSectionLabel("Game Folder", y);
            Controls.Add(folderSectionLabel);
            y += 22;

            Panel pathPanel = new Panel
            {
                Location = new Point(18, y),
                Size = new Size(892, 34),
                BackColor = inputBack,
                Padding = new Padding(4)
            };
            Controls.Add(pathPanel);
            pathBox = new TextBox
            {
                Location = new Point(8, 4),
                Size = new Size(710, 26),
                BackColor = inputBack,
                ForeColor = textColor,
                BorderStyle = BorderStyle.FixedSingle,
                Font = uiFont
            };
            pathBox.TextChanged += delegate { OnPathChanged(); };
            pathPanel.Controls.Add(pathBox);
            browseButton = CreateButton("Browse...", new Point(730, 3), new Size(154, 28), accentColor, formBack, uiBold);
            browseButton.Click += delegate { BrowseFolder(); };
            pathPanel.Controls.Add(browseButton);
            y += 42;

            Panel scanPanel = new Panel
            {
                Location = new Point(18, y),
                Size = new Size(892, 56),
                BackColor = panelBack,
                Padding = new Padding(8)
            };
            Controls.Add(scanPanel);
            detectedEngineLabel = new Label
            {
                Text = "Engine: not detected",
                Location = new Point(10, 8),
                Size = new Size(300, 20),
                ForeColor = accentColor,
                Font = uiBold
            };
            scanPanel.Controls.Add(detectedEngineLabel);
            scanSummaryLabel = new Label
            {
                Text = "Select a folder or drop it into this window.",
                Location = new Point(10, 30),
                Size = new Size(500, 20),
                ForeColor = mutedColor
            };
            scanPanel.Controls.Add(scanSummaryLabel);
            engineOverrideBox = new ComboBox
            {
                Location = new Point(530, 13),
                Size = new Size(178, 26),
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = inputBack,
                ForeColor = textColor,
                FlatStyle = FlatStyle.Flat
            };
            engineOverrideBox.SelectedIndexChanged += delegate
            {
                if (!updatingEngineOverrideItems) OnEngineOverrideChanged();
            };
            scanPanel.Controls.Add(engineOverrideBox);
            dryRunButton = CreateButton("Dry Run / Scan", new Point(718, 13), new Size(158, 30), Color.FromArgb(45, 50, 60), textColor, uiBold);
            dryRunButton.Click += async delegate { await RunDryScanAsync(true); };
            scanPanel.Controls.Add(dryRunButton);
            y += 66;

            extractSectionLabel = CreateSectionLabel("Extract Assets", y);
            Controls.Add(extractSectionLabel);
            y += 22;

            Panel extractionPanel = new Panel
            {
                Location = new Point(18, y),
                Size = new Size(892, 72),
                BackColor = panelBack,
                Padding = new Padding(8)
            };
            Controls.Add(extractionPanel);
            extractionHintLabel = new Label
            {
                Text = "Select a supported game folder to see its extraction options.",
                Location = new Point(8, 8),
                Size = new Size(680, 20),
                ForeColor = mutedColor
            };
            extractionPanel.Controls.Add(extractionHintLabel);
            keyLabel = new Label
            {
                Text = "Optional key",
                Location = new Point(8, 40),
                Size = new Size(100, 20),
                ForeColor = mutedColor,
                Visible = false
            };
            extractionPanel.Controls.Add(keyLabel);
            keyBox = new TextBox
            {
                Location = new Point(112, 36),
                Size = new Size(398, 26),
                BackColor = inputBack,
                ForeColor = textColor,
                BorderStyle = BorderStyle.FixedSingle,
                Font = uiFont,
                Visible = false
            };
            extractionPanel.Controls.Add(keyBox);
            jpgCopiesBox = new CheckBox
            {
                Text = "Also save JPG",
                Location = new Point(514, 38),
                Size = new Size(172, 22),
                ForeColor = mutedColor,
                Font = uiFont,
                Visible = false
            };
            extractionPanel.Controls.Add(jpgCopiesBox);
            javaModeLabel = new Label
            {
                Text = "Java mode",
                Location = new Point(8, 40),
                Size = new Size(100, 20),
                ForeColor = mutedColor,
                Visible = false
            };
            extractionPanel.Controls.Add(javaModeLabel);
            javaExtractModeBox = new ComboBox
            {
                Location = new Point(112, 36),
                Size = new Size(250, 26),
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = inputBack,
                ForeColor = textColor,
                FlatStyle = FlatStyle.Flat,
                Visible = false
            };
            javaExtractModeBox.Items.Add("Images only");
            javaExtractModeBox.Items.Add("Images + SVG previews");
            javaExtractModeBox.Items.Add("All resources");
            javaExtractModeBox.SelectedIndex = 1;
            extractionPanel.Controls.Add(javaExtractModeBox);
            extractModeMenu = new ContextMenuStrip();
            extractModeMenu.BackColor = panelBack;
            extractModeMenu.ForeColor = textColor;
            extractModeMenu.ShowCheckMargin = false;
            extractModeMenu.ShowImageMargin = false;
            looseModeMenu = new ContextMenuStrip();
            looseModeMenu.BackColor = panelBack;
            looseModeMenu.ForeColor = textColor;
            looseModeMenu.ShowCheckMargin = false;
            looseModeMenu.ShowImageMargin = false;

            startButton = CreateButton("Extract: Auto", new Point(704, 8), new Size(150, 26), successColor, formBack, uiBold);
            startButton.Click += async delegate { await StartDetectedExtractionAsync(); };
            extractionPanel.Controls.Add(startButton);
            extractModeButton = CreateButton("▼", new Point(858, 8), new Size(26, 26), Color.FromArgb(45, 50, 60), textColor, uiBold);
            extractModeButton.Click += delegate { ShowModeMenu(extractModeMenu, extractModeButton); };
            extractionPanel.Controls.Add(extractModeButton);

            collectLooseButton = CreateButton("Collect: Media", new Point(704, 39), new Size(150, 26), Color.FromArgb(45, 50, 60), textColor, uiBold);
            collectLooseButton.Click += async delegate { await StartLooseResourceCollectionAsync(); };
            extractionPanel.Controls.Add(collectLooseButton);
            looseModeButton = CreateButton("▼", new Point(858, 39), new Size(26, 26), Color.FromArgb(45, 50, 60), textColor, uiBold);
            looseModeButton.Click += delegate { ShowModeMenu(looseModeMenu, looseModeButton); };
            extractionPanel.Controls.Add(looseModeButton);
            unityDecensorButton = CreateButton("Unity Decensor...", new Point(514, 39), new Size(180, 26), Color.FromArgb(95, 65, 80), textColor, uiBold);
            unityDecensorButton.Click += delegate { OpenUnityDecensor(); };
            unityDecensorButton.Visible = false;
            extractionPanel.Controls.Add(unityDecensorButton);
            y += 82;

            unlockerSectionLabel = CreateSectionLabel("Gallery Unlocker for Ren'Py", y);
            Controls.Add(unlockerSectionLabel);
            y += 22;
            unlockerModeBox = new ComboBox
            {
                Location = new Point(18, y),
                Size = new Size(100, 26),
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = inputBack,
                ForeColor = textColor,
                FlatStyle = FlatStyle.Flat
            };
            unlockerModeBox.Items.Add("Soft");
            unlockerModeBox.Items.Add("Hard");
            unlockerModeBox.SelectedIndex = 0;
            Controls.Add(unlockerModeBox);
            unlockerButton = CreateButton("Install Unlocker", new Point(130, y - 3), new Size(170, 30), pinkColor, formBack, uiBold);
            unlockerButton.Click += delegate { InstallUnlocker(); };
            Controls.Add(unlockerButton);
            removeUnlockerButton = CreateButton("Remove Unlocker", new Point(310, y - 3), new Size(170, 30), Color.FromArgb(95, 65, 80), textColor, uiBold);
            removeUnlockerButton.Click += delegate { RemoveUnlocker(); };
            Controls.Add(removeUnlockerButton);
            y += 42;

            pauseButton = CreateButton("Pause", new Point(18, y), new Size(100, 30), warningColor, Color.Black, uiBold);
            pauseButton.Enabled = false;
            pauseButton.Click += delegate { TogglePause(); };
            Controls.Add(pauseButton);
            cancelButton = CreateButton("Cancel", new Point(126, y), new Size(100, 30), dangerColor, textColor, uiBold);
            cancelButton.Enabled = false;
            cancelButton.Click += delegate { CancelOperation(); };
            Controls.Add(cancelButton);
            openOutputButton = CreateButton("Open Output Folder", new Point(236, y), new Size(180, 30), Color.FromArgb(45, 50, 60), textColor, uiBold);
            openOutputButton.Enabled = false;
            openOutputButton.Click += delegate { OpenOutputFolder(); };
            Controls.Add(openOutputButton);
            lastResultButton = CreateButton("Last Result", new Point(426, y), new Size(150, 30), Color.FromArgb(45, 50, 60), textColor, uiBold);
            lastResultButton.Enabled = false;
            lastResultButton.Click += delegate { ShowLastResult(); };
            Controls.Add(lastResultButton);
            toggleLogButton = CreateButton("Show Log", new Point(586, y), new Size(120, 30), Color.FromArgb(45, 50, 60), textColor, uiBold);
            toggleLogButton.Click += delegate { ToggleLog(); };
            Controls.Add(toggleLogButton);
            skipGalleryIndexCheckBox = new CheckBox
            {
                Text = "Skip gallery index",
                Location = new Point(724, y + 5),
                Size = new Size(186, 24),
                ForeColor = mutedColor,
                BackColor = Color.Transparent,
                Checked = false
            };
            Controls.Add(skipGalleryIndexCheckBox);
            y += 40;

            progressBar = new ProgressBar
            {
                Location = new Point(18, y),
                Size = new Size(892, 24),
                Style = ProgressBarStyle.Continuous
            };
            Controls.Add(progressBar);
            y += 30;
            statusLabel = new Label
            {
                Text = "Waiting to start",
                Location = new Point(18, y),
                Size = new Size(892, 20),
                ForeColor = textColor,
                Font = uiBold
            };
            Controls.Add(statusLabel);
            y += 22;
            statsLabel = new Label
            {
                Text = "Processed: 0 / 0 | Size: -- | ETA: --:--",
                Location = new Point(18, y),
                Size = new Size(892, 20),
                ForeColor = mutedColor
            };
            Controls.Add(statsLabel);
            y += 26;

            logPanel = new Panel
            {
                Location = new Point(18, y),
                Size = new Size(892, 286),
                BackColor = logBack,
                BorderStyle = BorderStyle.FixedSingle,
                Visible = false
            };
            Controls.Add(logPanel);
            logSectionLabel = new Label
            {
                Text = "Log",
                Location = new Point(10, 10),
                Size = new Size(60, 20),
                ForeColor = mutedColor,
                Font = uiBold
            };
            logPanel.Controls.Add(logSectionLabel);
            clearLogButton = CreateButton("Clear", new Point(75, 8), new Size(80, 24), Color.FromArgb(45, 50, 60), textColor, uiFont);
            clearLogButton.Click += delegate { logBox.Clear(); };
            logPanel.Controls.Add(clearLogButton);
            logBox = new TextBox
            {
                Multiline = true,
                ScrollBars = ScrollBars.Vertical,
                ReadOnly = true,
                Location = new Point(10, 36),
                Size = new Size(870, 238),
                BackColor = logBack,
                ForeColor = textColor,
                BorderStyle = BorderStyle.None,
                Font = logFont
            };
            logBox.TextChanged += delegate
            {
                logBox.SelectionStart = logBox.Text.Length;
                logBox.ScrollToCaret();
            };
            logPanel.Controls.Add(logBox);

            uiTimer = new System.Windows.Forms.Timer { Interval = 200 };
            uiTimer.Tick += delegate { UpdateUiFromRun(); };
            actionToolTip = new ToolTip
            {
                AutoPopDelay = 6000,
                InitialDelay = 350,
                ReshowDelay = 150,
                ShowAlways = true
            };
            ConfigureActionTooltips();
            CreateDragHighlightBorders();
            LocalizeUi();
            UpdateEngineContext(GameEngine.Unknown);
        }

        private Label CreateSectionLabel(string text, int y)
        {
            return new Label
            {
                Text = text,
                Location = new Point(18, y),
                Size = new Size(500, 20),
                ForeColor = mutedColor,
                BackColor = Color.Transparent
            };
        }

        private Button CreateButton(string text, Point location, Size size, Color backColor, Color foreColor, Font font)
        {
            ReadableButton button = new ReadableButton
            {
                Text = text,
                Location = location,
                Size = size,
                BackColor = backColor,
                ForeColor = foreColor,
                ActiveBackColor = backColor,
                ActiveForeColor = foreColor,
                DisabledBackColor = Color.FromArgb(42, 48, 58),
                DisabledForeColor = Color.FromArgb(190, 200, 212),
                BorderColor = border,
                Font = font,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            return button;
        }

        private void CreateDragHighlightBorders()
        {
            const int thickness = 4;
            dragHighlightPanels.Add(new Panel { Location = new Point(0, 0), Size = new Size(ClientSize.Width, thickness), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right });
            dragHighlightPanels.Add(new Panel { Location = new Point(0, ClientSize.Height - thickness), Size = new Size(ClientSize.Width, thickness), Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right });
            dragHighlightPanels.Add(new Panel { Location = new Point(0, 0), Size = new Size(thickness, ClientSize.Height), Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left });
            dragHighlightPanels.Add(new Panel { Location = new Point(ClientSize.Width - thickness, 0), Size = new Size(thickness, ClientSize.Height), Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Right });
            foreach (Panel panel in dragHighlightPanels)
            {
                panel.BackColor = accentColor;
                panel.Enabled = false;
                panel.Visible = false;
                Controls.Add(panel);
                panel.BringToFront();
            }
        }

        private void SetDragHighlight(bool visible)
        {
            foreach (Panel panel in dragHighlightPanels)
            {
                panel.Visible = visible;
                if (visible) panel.BringToFront();
            }
        }
    }
}
