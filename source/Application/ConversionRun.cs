using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace RpgmvpConverterWinForms
{
    /// <summary>
    /// Multi-threaded RPG Maker MV/MZ asset conversion runner.
    ///
    /// Encrypted .rpgmvp/.png_ files are decrypted with the supplied key and
    /// written to the output directory. Optionally a sibling format (PNG↔JPG)
    /// is saved for each decrypted image.
    ///
    /// Previously a private nested class inside <see cref="RpgmvpConverterForm"/>;
    /// it is now a standalone class so the conversion logic can be tested and
    /// reasoned about independently of the WinForms UI.
    /// </summary>
    public sealed class ConversionRun
    {
        private static readonly object outputPathLock = new object();
        private static readonly HashSet<string> outputPathReservations = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private readonly ConcurrentQueue<string> queue;
        private readonly byte[] keyBytes;
        private readonly bool saveExtraFormat;
        private readonly ManualResetEventSlim pauseGate = new ManualResetEventSlim(true);
        private readonly CancellationTokenSource cancellation = new CancellationTokenSource();
        private int processedCount;
        private int errorCount;
        private int renamedCount;
        private long totalBytes;

        public ConversionRun(string rootPath, List<string> files, byte[] keyBytes, bool saveExtraFormat)
        {
            RootPath = rootPath;
            TotalCount = files.Count;
            this.keyBytes = keyBytes;
            this.saveExtraFormat = saveExtraFormat;
            queue = new ConcurrentQueue<string>(files);
            OutputDir = Path.Combine(rootPath, "extracted", "rpgm");
            Directory.CreateDirectory(OutputDir);
            StartUtc = DateTime.UtcNow;
            Completion = Task.FromResult(0);
        }

        public string RootPath { get; private set; }
        public string OutputDir { get; private set; }
        public int TotalCount { get; private set; }
        public int ProcessedCount { get { return processedCount; } }
        public int ErrorCount { get { return errorCount; } }
        public int RenamedCount { get { return renamedCount; } }
        public long TotalBytes { get { return totalBytes; } }
        public bool IsPaused { get; private set; }
        public DateTime StartUtc { get; private set; }
        public Task Completion { get; private set; }

        public void Start()
        {
            int workers = Math.Min(Math.Max(Environment.ProcessorCount, 2), Math.Min(8, TotalCount));
            Completion = Task.WhenAll(Enumerable.Range(0, workers).Select(delegate(int _) { return Task.Run((Action)ProcessQueue); }));
        }

        public void Pause() { IsPaused = true; pauseGate.Reset(); }
        public void Resume() { IsPaused = false; pauseGate.Set(); }
        public void Cancel() { cancellation.Cancel(); pauseGate.Set(); }

        private void ProcessQueue()
        {
            while (!cancellation.IsCancellationRequested)
            {
                pauseGate.Wait(cancellation.Token);
                string filePath;
                if (!queue.TryDequeue(out filePath)) break;
                try
                {
                    byte[] bytes = File.ReadAllBytes(filePath);
                    byte[] data;
                    string extension;
                    if (CryptoService.HasEncryptedHeader(bytes))
                    {
                        data = CryptoService.Decrypt(bytes, keyBytes);
                        extension = CryptoService.DetectImageExtension(data);
                        if (extension == null)
                            throw new InvalidDataException("Decrypted file has an unknown format (wrong key?): " + filePath);
                    }
                    else
                    {
                        extension = CryptoService.DetectImageExtension(bytes);
                        if (extension == null)
                            throw new InvalidDataException("File is neither encrypted RPGM nor a plain image: " + filePath);
                        data = bytes;
                    }

                    string relative = filePath.Substring(RootPath.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                    string outputPath = Path.ChangeExtension(Path.Combine(OutputDir, relative), extension);
                    Directory.CreateDirectory(Path.GetDirectoryName(outputPath));
                    bool renamed;
                    outputPath = GetUniqueFilePath(outputPath, out renamed);
                    if (renamed) Interlocked.Increment(ref renamedCount);
                    File.WriteAllBytes(outputPath, data);
                    Interlocked.Add(ref totalBytes, data.Length);
                    if (saveExtraFormat)
                        SaveExtraFormat(data, extension, outputPath);
                }
                catch
                {
                    Interlocked.Increment(ref errorCount);
                }
                finally
                {
                    Interlocked.Increment(ref processedCount);
                }
            }
        }

        private void SaveExtraFormat(byte[] data, string extension, string outputPath)
        {
            string siblingExtension = string.Equals(extension, ".png", StringComparison.OrdinalIgnoreCase) ? ".jpg" : ".png";
            try
            {
                bool collision;
                string sibling = GetUniqueFilePath(Path.ChangeExtension(outputPath, siblingExtension), out collision);
                using (MemoryStream input = new MemoryStream(data, false))
                using (Image image = Image.FromStream(input))
                {
                    if (string.Equals(siblingExtension, ".jpg", StringComparison.OrdinalIgnoreCase))
                    {
                        ImageCodecInfo encoder = GetJpegEncoder();
                        if (encoder == null) throw new InvalidOperationException("JPEG encoder is unavailable.");
                        using (EncoderParameters parameters = new EncoderParameters(1))
                        {
                            parameters.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 90L);
                            image.Save(sibling, encoder, parameters);
                        }
                    }
                    else
                    {
                        image.Save(sibling, ImageFormat.Png);
                    }
                }
                if (collision) Interlocked.Increment(ref renamedCount);
                try { Interlocked.Add(ref totalBytes, new FileInfo(sibling).Length); }
                catch { }
            }
            catch
            {
                Interlocked.Increment(ref errorCount);
            }
        }

        private static ImageCodecInfo GetJpegEncoder()
        {
            ImageCodecInfo[] encoders = ImageCodecInfo.GetImageEncoders();
            for (int i = 0; i < encoders.Length; i++)
                if (encoders[i].FormatID == ImageFormat.Jpeg.Guid) return encoders[i];
            return null;
        }

        private static string GetUniqueFilePath(string path, out bool renamed)
        {
            lock (outputPathLock)
            {
                string candidate = path;
                string directory = Path.GetDirectoryName(path);
                string filename = Path.GetFileNameWithoutExtension(path);
                string extension = Path.GetExtension(path);
                int suffix = 2;
                while (File.Exists(candidate) || outputPathReservations.Contains(candidate))
                {
                    candidate = Path.Combine(directory, filename + " (" + suffix + ")" + extension);
                    suffix++;
                }
                outputPathReservations.Add(candidate);
                renamed = !string.Equals(candidate, path, StringComparison.OrdinalIgnoreCase);
                return candidate;
            }
        }
    }
}
