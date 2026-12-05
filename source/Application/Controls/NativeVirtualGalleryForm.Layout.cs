using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using RpgmvpConverterWinForms;

namespace GameAssetTool.ApplicationUi
{
    internal partial class NativeVirtualGalleryForm
    {
        public NativeVirtualGalleryForm(string initialPath, bool russian)
        {
            this.russian = russian;
            Text = russian ? "Галерея результатов" : "Results Gallery";
            MinimumSize = new Size(920, 620);
            Size = new Size(1120, 760);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(15, 18, 24);
            ForeColor = Color.WhiteSmoke;
            AllowDrop = true;
            controlToolTip = new ToolTip();
            controlToolTip.AutoPopDelay = 12000;
            controlToolTip.InitialDelay = 400;
            controlToolTip.ReshowDelay = 120;
            manifestStore = new GalleryManifestStore(Path.Combine(Path.GetTempPath(), "GameAssetTool", "gallery-index-" + Guid.NewGuid().ToString("N")));

            thumbnails = new ImageList();
            thumbnails.ColorDepth = ColorDepth.Depth32Bit;
            thumbnails.ImageSize = new Size(thumbnailSize, thumbnailSize);
            ThumbnailService.SeedImageList(thumbnails, thumbnailSize);

            Label titleLabel = new Label();
            titleLabel.AutoSize = true;
            titleLabel.Font = new Font("Segoe UI", 14F, FontStyle.Bold, GraphicsUnit.Point);
            titleLabel.Text = russian ? "Галерея результатов" : "Results Gallery";
            titleLabel.Location = new Point(16, 14);
            titleLabel.ForeColor = Color.White;

            hintLabel = new Label();
            hintLabel.AutoSize = true;
            hintLabel.Text = russian
                ? "Перетащите папку сюда. Двойной клик открывает файл. Миниатюры загружаются через Windows Shell, где возможно."
                : "Drop extracted folder here. Double-click opens a file. Thumbnails use Windows Shell when possible.";
            hintLabel.Location = new Point(18, 46);
            hintLabel.ForeColor = Color.FromArgb(170, 185, 205);

            Label pathLabel = CreateLabel(russian ? "Папка" : "Folder", 18, 82);
            pathBox = new TextBox();
            pathBox.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            pathBox.Location = new Point(18, 104);
            pathBox.Size = new Size(760, 24);
            pathBox.BackColor = Color.FromArgb(7, 10, 14);
            pathBox.ForeColor = Color.WhiteSmoke;
            pathBox.BorderStyle = BorderStyle.FixedSingle;

            browseButton = CreateButton(russian ? "Обзор..." : "Browse...", 790, 102, 140, 28);
            browseButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            browseButton.Click += delegate { BrowseForFolder(); };

            Button scanButton = CreateButton(russian ? "Сканировать" : "Scan", 942, 102, 140, 28);
            scanButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            scanButton.Click += delegate { LoadFolder(pathBox.Text); };

            Label filterLabel = CreateLabel(russian ? "Фильтр" : "Filter", 18, 145);
            filterCombo = new ComboBox();
            filterCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            filterCombo.Items.AddRange(new object[]
            {
                russian ? "Все" : "All media",
                russian ? "Изображения" : "Images",
                russian ? "Спрайты" : "Sprites",
                "UI",
                russian ? "Фоны/CG" : "Backgrounds/CG",
                russian ? "Крупные" : "Large images",
                russian ? "Очень крупные" : "Huge images",
                russian ? "Широкие CG" : "Wide CG",
                russian ? "Портрет" : "Portrait",
                russian ? "Пейзаж" : "Landscape",
                russian ? "Кадры анимации" : "Animation frames",
                "SVG",
                russian ? "Видео" : "Video"
            });
            filterCombo.SelectedIndex = 0;
            filterCombo.Location = new Point(18, 168);
            filterCombo.Size = new Size(150, 24);
            filterCombo.BackColor = Color.FromArgb(7, 10, 14);
            filterCombo.ForeColor = Color.WhiteSmoke;
            filterCombo.SelectedIndexChanged += delegate { ScheduleFilter(); };
            controlToolTip.SetToolTip(filterCombo, russian
                ? "Фильтр списка по типу ассета: спрайты, UI, фоны/CG, портреты, кадры анимации и медиа-типы. Часть фильтров использует имя файла и размер изображения."
                : "Filter by asset class: sprites, UI, backgrounds/CG, portraits, animation frames and media types. Some filters use file names and image dimensions.");

            Label searchLabel = CreateLabel(russian ? "Поиск" : "Search", 184, 145);
            searchBox = new TextBox();
            searchBox.Location = new Point(184, 168);
            searchBox.Size = new Size(330, 24);
            searchBox.BackColor = Color.FromArgb(7, 10, 14);
            searchBox.ForeColor = Color.WhiteSmoke;
            searchBox.BorderStyle = BorderStyle.FixedSingle;
            searchBox.TextChanged += delegate { ScheduleFilter(); };
            controlToolTip.SetToolTip(searchBox, russian ? "Поиск по имени и полному пути. Фильтрация запускается с небольшой задержкой, чтобы окно не зависало при вводе." : "Search by file name and full path. Filtering is delayed slightly to keep typing responsive.");

            Label sortLabel = CreateLabel(russian ? "Сортировка" : "Sort", 530, 145);
            sortCombo = new ComboBox();
            sortCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            sortCombo.Items.AddRange(new object[]
            {
                russian ? "Имя" : "Name",
                russian ? "Тип" : "Type",
                russian ? "Размер" : "Size",
                russian ? "Дата" : "Modified"
            });
            sortCombo.SelectedIndex = 0;
            sortCombo.Location = new Point(530, 168);
            sortCombo.Size = new Size(120, 24);
            sortCombo.BackColor = Color.FromArgb(7, 10, 14);
            sortCombo.ForeColor = Color.WhiteSmoke;
            sortCombo.SelectedIndexChanged += delegate { ScheduleFilter(); };
            controlToolTip.SetToolTip(sortCombo, russian ? "Сортировка видимых файлов." : "Sort visible files.");

            Label groupLabel = CreateLabel(russian ? "Группа" : "Group", 666, 145);
            groupCombo = new ComboBox();
            groupCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            groupCombo.Items.AddRange(new object[]
            {
                russian ? "Нет" : "None",
                russian ? "Папка" : "Folder",
                russian ? "Тип" : "Type",
                russian ? "Вид" : "Kind",
                russian ? "Размер" : "Size",
                russian ? "Первая папка" : "Top folder"
            });
            groupCombo.SelectedIndex = 0;
            groupCombo.Location = new Point(666, 168);
            groupCombo.Size = new Size(105, 24);
            groupCombo.BackColor = Color.FromArgb(7, 10, 14);
            groupCombo.ForeColor = Color.WhiteSmoke;
            groupCombo.SelectedIndexChanged += delegate { ScheduleFilter(); };
            controlToolTip.SetToolTip(groupCombo, russian ? "Группировка видимых файлов: папка, расширение, тип медиа или размер." : "Group visible files by folder, extension, media kind or size.");

            Label sizeLabel = CreateLabel(russian ? "Миниат." : "Thumb", 787, 145);
            thumbnailSizeCombo = new ComboBox();
            thumbnailSizeCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            thumbnailSizeCombo.Items.AddRange(new object[] { "64", "96", "112", "128", "160", "224" });
            thumbnailSizeCombo.SelectedItem = thumbnailSize.ToString();
            thumbnailSizeCombo.Location = new Point(787, 168);
            thumbnailSizeCombo.Size = new Size(78, 24);
            thumbnailSizeCombo.BackColor = Color.FromArgb(7, 10, 14);
            thumbnailSizeCombo.ForeColor = Color.WhiteSmoke;
            thumbnailSizeCombo.SelectedIndexChanged += delegate { ChangeThumbnailSize(); };
            controlToolTip.SetToolTip(thumbnailSizeCombo, russian ? "Размер миниатюр. Больше = удобнее смотреть, но тяжелее для больших папок." : "Thumbnail size. Larger is easier to inspect but heavier for big folders.");

            upscaleCheckBox = new CheckBox();
            upscaleCheckBox.AutoSize = true;
            upscaleCheckBox.Text = russian ? "Увелич." : "Upscale";
            upscaleCheckBox.Location = new Point(878, 170);
            upscaleCheckBox.ForeColor = Color.FromArgb(190, 205, 225);
            upscaleCheckBox.CheckedChanged += delegate
            {
                allowThumbnailUpscale = upscaleCheckBox.Checked;
                ResetThumbnails(false);
            };

            spriteSheetButton = CreateButton(russian ? "Спрайты..." : "Sheet...", 450, 198, 110, 28);
            spriteSheetButton.Enabled = false;
            spriteSheetButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            spriteSheetButton.Click += delegate { OpenSpriteSheetTool(); };
            controlToolTip.SetToolTip(spriteSheetButton, russian ? "Открыть выбранное изображение как sprite sheet и экспортировать отдельный кадр." : "Open the selected image as a sprite sheet and export a single frame.");

            openModelsButton = CreateButton(russian ? "Модели..." : "Models...", 572, 198, 110, 28);
            openModelsButton.Enabled = false;
            openModelsButton.Visible = false;
            openModelsButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            openModelsButton.Click += delegate { OpenModelFolder(); };
            controlToolTip.SetToolTip(openModelsButton, russian ? "Открыть папку с экспортированными .obj моделями. Полный 3D-просмотр не загружается, чтобы галерея оставалась быстрой." : "Open the folder with exported .obj models. Full 3D preview is intentionally not loaded to keep the gallery fast.");

            openButton = CreateButton(russian ? "Открыть" : "Open", 694, 198, 110, 28);
            openButton.Enabled = false;
            openButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            openButton.Click += delegate { OpenSelectedFile(); };

            showInFolderButton = CreateButton(russian ? "Показать в папке" : "Show in Folder", 816, 198, 145, 28);
            showInFolderButton.Enabled = false;
            showInFolderButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            showInFolderButton.Click += delegate { ShowSelectedInFolder(); };

            Button refreshButton = CreateButton(russian ? "Обновить" : "Refresh", 974, 198, 108, 28);
            refreshButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            refreshButton.Click += delegate { LoadFolder(pathBox.Text); };

            contentSplit = new SplitContainer();
            contentSplit.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            contentSplit.Location = new Point(18, 234);
            contentSplit.Size = new Size(1064, 447);
            contentSplit.BackColor = Color.FromArgb(15, 18, 24);
            contentSplit.FixedPanel = FixedPanel.None;
            contentSplit.Panel1MinSize = 420;
            contentSplit.Panel2MinSize = 260;
            contentSplit.SplitterWidth = 6;
            contentSplit.SplitterDistance = 730;
            contentSplit.Panel1.BackColor = Color.FromArgb(10, 14, 20);
            contentSplit.Panel2.BackColor = Color.FromArgb(10, 14, 20);

            listView = new SmoothListView();
            listView.Dock = DockStyle.Fill;
            listView.BackColor = Color.FromArgb(10, 14, 20);
            listView.ForeColor = Color.WhiteSmoke;
            listView.BorderStyle = BorderStyle.FixedSingle;
            listView.HideSelection = false;
            listView.LargeImageList = thumbnails;
            listView.View = View.LargeIcon;
            listView.VirtualMode = true;
            listView.VirtualListSize = 0;
            listView.MultiSelect = false;
            listView.ShowItemToolTips = true;
            listView.RetrieveVirtualItem += OnRetrieveVirtualItem;
            listView.CacheVirtualItems += OnCacheVirtualItems;
            listView.SelectedIndexChanged += delegate
            {
                UpdateSelectionButtons();
                UpdatePreviewFromSelection();
            };
            listView.DoubleClick += delegate { OpenSelectedFile(); };
            contentSplit.Panel1.Controls.Add(listView);

            Panel previewPanel = new Panel();
            previewPanel.Dock = DockStyle.Fill;
            previewPanel.Padding = new Padding(12);
            previewPanel.BackColor = Color.FromArgb(10, 14, 20);
            contentSplit.Panel2.Controls.Add(previewPanel);

            previewTitleLabel = new Label();
            previewTitleLabel.Dock = DockStyle.Top;
            previewTitleLabel.Height = 48;
            previewTitleLabel.AutoEllipsis = true;
            previewTitleLabel.Font = new Font("Segoe UI", 10F, FontStyle.Bold, GraphicsUnit.Point);
            previewTitleLabel.ForeColor = Color.WhiteSmoke;
            previewTitleLabel.Text = russian ? "Просмотр" : "Preview";

            previewMetaLabel = new Label();
            previewMetaLabel.Dock = DockStyle.Bottom;
            previewMetaLabel.Height = 74;
            previewMetaLabel.AutoEllipsis = true;
            previewMetaLabel.ForeColor = Color.FromArgb(170, 185, 205);
            previewMetaLabel.Text = russian
                ? "Выберите изображение, gif, webp или видео для предпросмотра."
                : "Select an image, gif, webp or video to preview it here.";

            previewBox = new PictureBox();
            previewBox.Dock = DockStyle.Fill;
            previewBox.BackColor = Color.FromArgb(7, 10, 14);
            previewBox.BorderStyle = BorderStyle.FixedSingle;
            previewBox.SizeMode = PictureBoxSizeMode.Zoom;
            previewBox.DoubleClick += delegate { OpenSelectedFile(); };

            previewPanel.Controls.Add(previewBox);
            previewPanel.Controls.Add(previewMetaLabel);
            previewPanel.Controls.Add(previewTitleLabel);

            statusLabel = new Label();
            statusLabel.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            statusLabel.AutoEllipsis = true;
            statusLabel.Location = new Point(18, 692);
            statusLabel.Size = new Size(1064, 24);
            statusLabel.ForeColor = Color.FromArgb(170, 185, 205);
            statusLabel.Text = russian
                ? "Готово. Выберите папку extracted или перетащите её в окно."
                : "Ready. Choose an extracted folder or drag it into this window.";

            filterTimer = new System.Windows.Forms.Timer();
            filterTimer.Interval = 180;
            filterTimer.Tick += delegate
            {
                filterTimer.Stop();
                ApplyFilter();
            };

            thumbnailInvalidateTimer = new System.Windows.Forms.Timer();
            thumbnailInvalidateTimer.Interval = 90;
            thumbnailInvalidateTimer.Tick += delegate
            {
                thumbnailInvalidateTimer.Stop();
                if (!IsDisposed) listView.Invalidate();
            };

            Controls.Add(titleLabel);
            Controls.Add(hintLabel);
            Controls.Add(pathLabel);
            Controls.Add(pathBox);
            Controls.Add(browseButton);
            Controls.Add(scanButton);
            Controls.Add(filterLabel);
            Controls.Add(filterCombo);
            Controls.Add(searchLabel);
            Controls.Add(searchBox);
            Controls.Add(sortLabel);
            Controls.Add(sortCombo);
            Controls.Add(groupLabel);
            Controls.Add(groupCombo);
            Controls.Add(sizeLabel);
            Controls.Add(thumbnailSizeCombo);
            controlToolTip.SetToolTip(upscaleCheckBox, russian ? "Увеличивать маленькие картинки в миниатюрах." : "Upscale small images in thumbnails.");
            Controls.Add(upscaleCheckBox);
            Controls.Add(spriteSheetButton);
            Controls.Add(openModelsButton);
            Controls.Add(openButton);
            Controls.Add(showInFolderButton);
            Controls.Add(refreshButton);
            Controls.Add(contentSplit);
            Controls.Add(statusLabel);

            DragEnter += OnDragEnter;
            DragDrop += OnDragDrop;
            FormClosing += OnFormClosing;

            if (!string.IsNullOrWhiteSpace(initialPath))
            {
                Shown += delegate { if (!IsDisposed) LoadFolder(initialPath); };
            }
        }

        private static Label CreateLabel(string text, int x, int y)
        {
            Label label = new Label();
            label.AutoSize = true;
            label.Text = text;
            label.Location = new Point(x, y);
            label.ForeColor = Color.FromArgb(190, 205, 225);
            return label;
        }

        private static Button CreateButton(string text, int x, int y, int width, int height)
        {
            Button button = new Button();
            button.Text = text;
            button.Location = new Point(x, y);
            button.Size = new Size(width, height);
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderColor = Color.FromArgb(75, 90, 112);
            button.FlatAppearance.MouseOverBackColor = Color.FromArgb(38, 49, 64);
            button.BackColor = Color.FromArgb(36, 44, 58);
            button.ForeColor = Color.WhiteSmoke;
            return button;
        }
    }
}
