using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using RpgmvpConverterWinForms;

namespace GameAssetTool.ApplicationUi
{
    internal partial class NativeVirtualGalleryForm : Form
    {

        private readonly TextBox pathBox;
        private readonly Button browseButton;
        private readonly ComboBox filterCombo;
        private readonly TextBox searchBox;
        private readonly ComboBox sortCombo;
        private readonly ComboBox groupCombo;
        private readonly ComboBox thumbnailSizeCombo;
        private readonly CheckBox upscaleCheckBox;
        private readonly Button spriteSheetButton;
        private readonly Button openModelsButton;
        private readonly Button showInFolderButton;
        private readonly Button openButton;
        private readonly Label statusLabel;
        private readonly Label hintLabel;
        private readonly SplitContainer contentSplit;
        private readonly SmoothListView listView;
        private readonly PictureBox previewBox;
        private readonly Label previewTitleLabel;
        private readonly Label previewMetaLabel;
        private readonly ImageList thumbnails;
        private readonly System.Windows.Forms.Timer filterTimer;
        private readonly System.Windows.Forms.Timer thumbnailInvalidateTimer;
        private readonly object thumbnailLock = new object();
        private readonly Dictionary<string, int> thumbnailIndices = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> queuedThumbnails = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly SemaphoreSlim thumbnailSlots = new SemaphoreSlim(4, 4);
        private readonly ToolTip controlToolTip;
        private readonly GalleryManifestStore manifestStore;
        private readonly bool russian;

        private CancellationTokenSource indexCts;
        private CancellationTokenSource filterCts;
        private CancellationTokenSource previewCts;
        private List<GalleryFile> allFiles = new List<GalleryFile>();
        private List<GalleryFile> visibleFiles = new List<GalleryFile>();
        private Dictionary<string, int> skippedPreviewExtensions = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private List<string> modelFiles = new List<string>();
        private int skippedPreviewCount;
        private int thumbnailVersion;
        private int previewVersion;
        private int filterVersion;
        private Image previewImage;
        private MemoryStream previewImageStream;
        private int thumbnailSize = ThumbnailService.DefaultThumbnailSize;
        private bool allowThumbnailUpscale;
        private bool indexing;

        public NativeVirtualGalleryForm(string initialPath)
            : this(initialPath, false)
        {
        }

        private void BrowseForFolder()
        {
            string selectedFolder;
            if (ModernFolderPicker.TryShow(Handle, ResolveFolder(pathBox.Text), russian, out selectedFolder))
            {
                if (!string.IsNullOrEmpty(selectedFolder))
                {
                    LoadFolder(selectedFolder);
                }

                return;
            }

            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = russian ? "Выберите папку extracted для просмотра" : "Choose extracted folder to preview";
                dialog.ShowNewFolderButton = false;
                if (Directory.Exists(pathBox.Text))
                {
                    dialog.SelectedPath = pathBox.Text;
                }

                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    LoadFolder(dialog.SelectedPath);
                }
            }
        }

        private void LoadFolder(string inputPath)
        {
            string folder = ResolveFolder(inputPath);
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
            {
                MessageBox.Show(
                    this,
                    russian ? "Папка не найдена." : "Folder not found.",
                    russian ? "Галерея результатов" : "Results Gallery",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            CancelIndexing();
            pathBox.Text = folder;
            allFiles = new List<GalleryFile>();
            visibleFiles = new List<GalleryFile>();
            skippedPreviewExtensions = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            modelFiles = new List<string>();
            skippedPreviewCount = 0;
            openModelsButton.Enabled = false;
            openModelsButton.Visible = false;
            thumbnailVersion++;
            lock (thumbnailLock)
            {
                queuedThumbnails.Clear();
                thumbnailIndices.Clear();
            }

            listView.VirtualListSize = 0;
            ClearPreview(
                russian ? "Просмотр" : "Preview",
                russian ? "Выберите изображение, gif, webp или видео для предпросмотра." : "Select an image, gif, webp or video to preview it here.");
            GalleryScanResult cachedResult;
            if (manifestStore.TryLoad(folder, out cachedResult))
            {
                allFiles = cachedResult.Files;
                skippedPreviewExtensions = cachedResult.SkippedExtensions;
                skippedPreviewCount = cachedResult.SkippedCount;
                modelFiles = cachedResult.ModelFiles;
                openModelsButton.Visible = modelFiles.Count > 0;
                openModelsButton.Enabled = modelFiles.Count > 0;
                indexing = false;
                ApplyFilter();
                return;
            }

            statusLabel.Text = russian ? "Индексация медиафайлов..." : "Indexing media files...";
            indexing = true;

            indexCts = new CancellationTokenSource();
            CancellationToken token = indexCts.Token;
            Task.Factory.StartNew(delegate { return GalleryIndexer.ScanFiles(folder, token); }, token)
                .ContinueWith(delegate(Task<GalleryScanResult> task)
                {
                    if (IsDisposed)
                    {
                        return;
                    }

                    BeginInvokeSafe(new Action(delegate
                    {
                        indexing = false;
                        if (task.IsCanceled || token.IsCancellationRequested)
                        {
                            statusLabel.Text = "Indexing canceled.";
                            return;
                        }

                        if (task.IsFaulted)
                        {
                            statusLabel.Text = "Indexing failed: " + task.Exception.GetBaseException().Message;
                            return;
                        }

                        GalleryScanResult result = task.Result ?? new GalleryScanResult();
                        manifestStore.Save(folder, result);
                        allFiles = result.Files;
                        skippedPreviewExtensions = result.SkippedExtensions;
                        skippedPreviewCount = result.SkippedCount;
                        modelFiles = result.ModelFiles;
                        openModelsButton.Visible = modelFiles.Count > 0;
                        openModelsButton.Enabled = modelFiles.Count > 0;
                        ApplyFilter();
                    }));
                });
        }

        private static string ResolveFolder(string inputPath)
        {
            if (string.IsNullOrWhiteSpace(inputPath))
            {
                return null;
            }

            string trimmed = inputPath.Trim().Trim('"');
            if (Directory.Exists(trimmed))
            {
                return Path.GetFullPath(trimmed);
            }

            if (File.Exists(trimmed))
            {
                string directory = Path.GetDirectoryName(Path.GetFullPath(trimmed));
                return directory;
            }

            return trimmed;
        }

        private void BeginInvokeSafe(Action action)
        {
            if (action == null || IsDisposed || !IsHandleCreated)
            {
                return;
            }

            try
            {
                BeginInvoke(action);
            }
            catch (ObjectDisposedException)
            {
            }
            catch (InvalidOperationException)
            {
            }
        }

        private void ScheduleFilter()
        {
            filterTimer.Stop();
            filterTimer.Start();
        }

        private void ChangeThumbnailSize()
        {
            int newSize;
            if (thumbnailSizeCombo.SelectedItem == null ||
                !int.TryParse(thumbnailSizeCombo.SelectedItem.ToString(), out newSize) ||
                newSize <= 0 ||
                newSize == thumbnailSize)
            {
                return;
            }

            thumbnailSize = newSize;
            ResetThumbnails(true);
        }

        private void ResetThumbnails(bool resetImageList)
        {
            thumbnailVersion++;
            lock (thumbnailLock)
            {
                queuedThumbnails.Clear();
                thumbnailIndices.Clear();
            }

            if (resetImageList)
            {
                thumbnails.Images.Clear();
                thumbnails.ImageSize = new Size(thumbnailSize, thumbnailSize);
                ThumbnailService.SeedImageList(thumbnails, thumbnailSize);
                listView.LargeImageList = thumbnails;
            }

            ScheduleThumbnailInvalidate();
            QueueInitialThumbnails();
        }

        private void ApplyFilter()
        {
            string query = searchBox.Text.Trim();
            int filter = filterCombo.SelectedIndex;
            int sort = sortCombo.SelectedIndex;
            int group = groupCombo.SelectedIndex;
            string root = ResolveFolder(pathBox.Text);
            List<GalleryFile> source = allFiles.ToList();

            if (filterCts != null)
            {
                filterCts.Cancel();
                filterCts.Dispose();
            }
            filterCts = new CancellationTokenSource();
            CancellationToken token = filterCts.Token;
            int version = Interlocked.Increment(ref filterVersion);

            if (source.Count > 1500)
                statusLabel.Text = russian ? "Фильтрация медиафайлов..." : "Filtering media files...";

            Task.Factory.StartNew(delegate
            {
                return GalleryIndexer.BuildFilteredFiles(source, query, filter, sort, group, root, token);
            }, token).ContinueWith(delegate(Task<List<GalleryFile>> task)
            {
                if (IsDisposed)
                    return;

                BeginInvokeSafe(new Action(delegate
                {
                    if (version != filterVersion || token.IsCancellationRequested)
                        return;

                    if (task.IsCanceled)
                    {
                        statusLabel.Text = BuildStatusText();
                        return;
                    }

                    if (task.IsFaulted)
                    {
                        statusLabel.Text = "Filter failed: " + task.Exception.GetBaseException().Message;
                        return;
                    }

                    visibleFiles = task.Result ?? new List<GalleryFile>();
                    thumbnailVersion++;

                    listView.BeginUpdate();
                    try
                    {
                        listView.VirtualListSize = 0;
                        listView.VirtualListSize = visibleFiles.Count;
                    }
                    finally
                    {
                        listView.EndUpdate();
                    }

                    QueueInitialThumbnails();
                    UpdateSelectionButtons();
                    UpdatePreviewFromSelection();
                    statusLabel.Text = BuildStatusText();
                }));
            });
        }

        private string BuildStatusText()
        {
            string suffix = indexing ? " | indexing..." : "";
            string skipped = skippedPreviewCount > 0 ? " | skipped non-preview: " + skippedPreviewCount.ToString("n0") + BuildSkippedExtensionText() : "";
            string models = modelFiles.Count > 0 ? " | models: " + modelFiles.Count.ToString("n0") : "";
            return string.Format(
                "Native ListView VirtualMode | Visible: {0:n0} / Previewable indexed: {1:n0} | Thumb: {2}px | cached thumbnails load lazily{3}{4}{5}",
                visibleFiles.Count,
                allFiles.Count,
                thumbnailSize,
                skipped,
                models,
                suffix);
        }
        private string BuildSkippedExtensionText()
        {
            if (skippedPreviewExtensions == null || skippedPreviewExtensions.Count == 0) return "";
            string[] top = skippedPreviewExtensions
                .OrderByDescending(kv => kv.Value)
                .ThenBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)
                .Take(4)
                .Select(kv => kv.Key + " " + kv.Value.ToString("n0"))
                .ToArray();
            return top.Length == 0 ? "" : " (" + string.Join(", ", top) + ")";
        }

        private static IOrderedEnumerable<GalleryFile> ThenByGroupAwareDescending<TKey>(
            IEnumerable<GalleryFile> files,
            int group,
            Func<GalleryFile, TKey> selector)
        {
            IOrderedEnumerable<GalleryFile> ordered = files as IOrderedEnumerable<GalleryFile>;
            if (group != 0 && ordered != null)
            {
                return ordered.ThenByDescending(selector);
            }

            return files.OrderByDescending(selector);
        }

        private void ScheduleThumbnailInvalidate()
        {
            if (IsDisposed || thumbnailInvalidateTimer == null)
            {
                return;
            }

            thumbnailInvalidateTimer.Stop();
            thumbnailInvalidateTimer.Start();
        }
        private void QueueInitialThumbnails()
        {
            int count = Math.Min(visibleFiles.Count, 120);
            int version = thumbnailVersion;
            for (int i = 0; i < count; i++)
            {
                QueueThumbnail(visibleFiles[i], version);
            }
        }

        private void OnRetrieveVirtualItem(object sender, RetrieveVirtualItemEventArgs e)
        {
            if (e.ItemIndex < 0 || e.ItemIndex >= visibleFiles.Count)
            {
                e.Item = new ListViewItem("");
                return;
            }

            GalleryFile file = visibleFiles[e.ItemIndex];
            int imageIndex;
            lock (thumbnailLock)
            {
                if (!thumbnailIndices.TryGetValue(file.Path, out imageIndex))
                {
                    imageIndex = ThumbnailService.GetFallbackImageIndex(file.Kind);
                }
            }

            QueueThumbnail(file, thumbnailVersion);

            ListViewItem item = new ListViewItem(file.Name, imageIndex);
            item.ToolTipText = file.Path + Environment.NewLine +
                               PreviewService.BuildDimensionText(file) +
                               PreviewService.FormatBytes(file.Size) + " | " +
                               file.Modified.ToString("yyyy-MM-dd HH:mm:ss");
            item.Tag = file.Path;
            e.Item = item;
        }

        private void OnCacheVirtualItems(object sender, CacheVirtualItemsEventArgs e)
        {
            int version = thumbnailVersion;
            int start = Math.Max(0, e.StartIndex);
            int end = Math.Min(visibleFiles.Count - 1, e.EndIndex + 80);
            for (int i = start; i <= end; i++)
            {
                QueueThumbnail(visibleFiles[i], version);
            }
        }

        private void QueueThumbnail(GalleryFile file, int version)
        {
            if (file == null)
            {
                return;
            }

            lock (thumbnailLock)
            {
                if (thumbnailIndices.ContainsKey(file.Path) || queuedThumbnails.Contains(file.Path))
                {
                    return;
                }

                queuedThumbnails.Add(file.Path);
            }

            Task.Factory.StartNew(delegate
            {
                thumbnailSlots.Wait();
                Bitmap bitmap = null;
                try
                {
                    bitmap = ThumbnailService.CreateCachedThumbnail(file, thumbnailSize, allowThumbnailUpscale);
                }
                catch
                {
                    bitmap = null;
                }
                finally
                {
                    thumbnailSlots.Release();
                }

                if (bitmap == null)
                {
                    return;
                }

                if (IsDisposed)
                {
                    bitmap.Dispose();
                    return;
                }

                BeginInvokeSafe(new Action(delegate
                {
                    if (IsDisposed)
                    {
                        bitmap.Dispose();
                        return;
                    }

                    int imageIndex;
                    lock (thumbnailLock)
                    {
                        if (thumbnailIndices.TryGetValue(file.Path, out imageIndex))
                        {
                            bitmap.Dispose();
                            return;
                        }

                        imageIndex = thumbnails.Images.Count;
                        thumbnails.Images.Add(bitmap);
                        thumbnailIndices[file.Path] = imageIndex;
                    }

                    if (version == thumbnailVersion)
                    {
                        ScheduleThumbnailInvalidate();
                    }
                }));
            });
        }

        private void UpdatePreviewFromSelection()
        {
            int selectedIndex = listView.SelectedIndices.Count > 0 ? listView.SelectedIndices[0] : -1;
            if (selectedIndex < 0 || selectedIndex >= visibleFiles.Count)
            {
                ClearPreview("Preview", "Select an image, gif, webp or video to preview it here.");
                return;
            }

            GalleryFile file = visibleFiles[selectedIndex];
            ClearPreview(file.Name, "Loading preview...");
            int version = previewVersion;
            previewMetaLabel.Text = PreviewService.BuildPreviewMeta(file, null);
            CancelPreviewTask();
            previewCts = new CancellationTokenSource();
            CancellationToken token = previewCts.Token;
            int previewSize = Math.Max(320, Math.Min(900, Math.Max(previewBox.Width, previewBox.Height) * 2));

            Task.Factory.StartNew(delegate
            {
                token.ThrowIfCancellationRequested();
                return PreviewService.CreateLargePreview(file, previewSize, token);
            }, token).ContinueWith(delegate(Task<PreviewImage> task)
            {
                if (IsDisposed)
                {
                    PreviewService.DisposePreviewResult(task);
                    return;
                }

                BeginInvokeSafe(new Action(delegate
                {
                    if (version != previewVersion || token.IsCancellationRequested || task.IsFaulted || task.IsCanceled)
                    {
                        PreviewService.DisposePreviewResult(task);
                        return;
                    }

                    PreviewImage result = task.Result;
                    if (result == null || result.Image == null)
                    {
                        ClearPreview(file.Name, "No preview available." + Environment.NewLine + file.Path);
                        return;
                    }

                    ClearPreviewImageOnly();
                    previewImage = result.Image;
                    previewImageStream = result.Stream;
                    previewBox.SizeMode = ShouldCenterPreview(previewImage)
                        ? PictureBoxSizeMode.CenterImage
                        : PictureBoxSizeMode.Zoom;
                    previewBox.Image = previewImage;
                    previewTitleLabel.Text = file.Name;
                    previewMetaLabel.Text = PreviewService.BuildPreviewMeta(file, result);
                }));
            });
        }

        private void ClearPreview(string title, string meta)
        {
            ++previewVersion;
            CancelPreviewTask();
            ClearPreviewImageOnly();
            previewTitleLabel.Text = title;
            previewMetaLabel.Text = meta;
        }

        private void CancelPreviewTask()
        {
            if (previewCts != null)
            {
                previewCts.Cancel();
                previewCts.Dispose();
                previewCts = null;
            }
        }

        private void ClearPreviewImageOnly()
        {
            previewBox.Image = null;
            previewBox.SizeMode = PictureBoxSizeMode.Zoom;

            if (previewImage != null)
            {
                previewImage.Dispose();
                previewImage = null;
            }

            if (previewImageStream != null)
            {
                previewImageStream.Dispose();
                previewImageStream = null;
            }
        }

        private bool ShouldCenterPreview(Image image)
        {
            if (image == null || previewBox.Width <= 0 || previewBox.Height <= 0)
            {
                return false;
            }

            return image.Width <= previewBox.Width && image.Height <= previewBox.Height;
        }

        private void UpdateSelectionButtons()
        {
            bool hasSelection = listView.SelectedIndices.Count > 0;
            openButton.Enabled = hasSelection;
            showInFolderButton.Enabled = hasSelection;
            GalleryFile selected = GetSelectedFile();
            spriteSheetButton.Enabled = selected != null && selected.Kind == FileKind.Image && MediaTypeRegistry.IsClassicBitmap(selected.Extension);
        }

        private GalleryFile GetSelectedFile()
        {
            int index = -1;
            if (listView.SelectedIndices.Count > 0)
            {
                index = listView.SelectedIndices[0];
            }
            else if (listView.FocusedItem != null)
            {
                index = listView.FocusedItem.Index;
            }

            if (index < 0 || index >= visibleFiles.Count)
            {
                return null;
            }

            return visibleFiles[index];
        }

        private string GetSelectedPath()
        {
            GalleryFile file = GetSelectedFile();
            return file == null ? null : file.Path;
        }

        private void OpenSpriteSheetTool()
        {
            GalleryFile file = GetSelectedFile();
            if (file == null || file.Kind != FileKind.Image || !MediaTypeRegistry.IsClassicBitmap(file.Extension) || !File.Exists(file.Path))
            {
                return;
            }

            using (SpriteSheetPreviewForm dialog = new SpriteSheetPreviewForm(file.Path, russian))
            {
                dialog.ShowDialog(this);
            }
        }

        private void OpenSelectedFile()
        {
            string path = GetSelectedPath();
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                return;
            }

            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = path,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Open file failed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void OpenModelFolder()
        {
            string path = modelFiles != null && modelFiles.Count > 0 ? modelFiles[0] : null;
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                return;
            }

            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    Arguments = "/select,\"" + path.Replace("\"", "\\\"") + "\"",
                    UseShellExecute = false
                });
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Explorer failed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void ShowSelectedInFolder()
        {
            string path = GetSelectedPath();
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                return;
            }

            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    Arguments = "/select,\"" + path.Replace("\"", "\\\"") + "\"",
                    UseShellExecute = false
                });
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Explorer failed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void OnDragEnter(object sender, DragEventArgs e)
        {
            if (e.Data != null && e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effect = DragDropEffects.Copy;
            }
        }

        private void OnDragDrop(object sender, DragEventArgs e)
        {
            if (e.Data == null || !e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                return;
            }

            string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);
            if (files != null && files.Length > 0)
            {
                LoadFolder(files[0]);
            }
        }

        private void OnFormClosing(object sender, FormClosingEventArgs e)
        {
            CancelPreviewTask();
            CancelFiltering();
            CancelIndexing();
            ClearPreviewImageOnly();
            manifestStore.Delete();
        }

        private void CancelFiltering()
        {
            if (filterCts != null)
            {
                filterCts.Cancel();
                filterCts.Dispose();
                filterCts = null;
            }
        }

        private void CancelIndexing()
        {
            if (indexCts != null)
            {
                indexCts.Cancel();
                indexCts.Dispose();
                indexCts = null;
            }
        }
    }
}
