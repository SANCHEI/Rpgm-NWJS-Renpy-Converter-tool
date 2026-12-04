using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace RpgmvpConverterWinForms
{
    public sealed partial class RpgmvpConverterForm
    {
        private CancellationTokenSource galleryIndexCancellation;

        /// <summary>
        /// Prepares the results gallery index in the background after extraction completes.
        /// Runs off the UI thread so the completion dialog opens immediately.
        /// </summary>
        private void StartBackgroundGalleryIndex(string outputDir)
        {
            if (string.IsNullOrWhiteSpace(outputDir) || !Directory.Exists(outputDir)) return;

            CancellationTokenSource previous = galleryIndexCancellation;
            if (previous != null)
                previous.Cancel();

            CancellationTokenSource cts = new CancellationTokenSource();
            CancellationToken token = cts.Token;
            galleryIndexCancellation = cts;
            WriteLog("Gallery index: preparing in background...");

            Task.Run(delegate
            {
                int count = ResultsGalleryForm.PrepareIndexCache(outputDir, token);
                BeginUi(delegate
                {
                    if (!token.IsCancellationRequested)
                        WriteLog("Gallery index ready: " + count + " file(s)");
                });
            }, token).ContinueWith(delegate(Task task)
            {
                if (task.IsFaulted && !task.IsCanceled)
                    SafeLog("Gallery index failed: " + task.Exception.GetBaseException().Message);
                if (ReferenceEquals(galleryIndexCancellation, cts))
                    galleryIndexCancellation = null;
                cts.Dispose();
            });
        }

        /// <summary>
        /// Cancels any in-progress gallery index build. Called during form closing.
        /// </summary>
        internal void CancelGalleryIndex()
        {
            if (galleryIndexCancellation != null)
            {
                galleryIndexCancellation.Cancel();
                galleryIndexCancellation = null;
            }
        }
    }
}
