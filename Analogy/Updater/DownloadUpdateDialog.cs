using Analogy.DataTypes;
using Analogy.Interfaces;
using Analogy.Properties;
using DevExpress.XtraEditors;
using Microsoft.Extensions.Logging;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Cache;
using System.Runtime.Versioning;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Analogy.Updater
{
    internal partial class DownloadUpdateDialog : XtraForm
    {
        public static IWebProxy? Proxy { get; set; }
        private readonly string downloadURL;
        private readonly string targetFolder;
        private readonly TargetFrameworkAttribute currentFrameworkAttribute;
        private readonly TaskCompletionSource<bool> taskCompletionSource;

        private string tempFile;
        public static BasicAuthentication? BasicAuthDownload { get; set; }

        private MyWebClient? webClient;

        private DateTime startedAt;

        public DownloadUpdateDialog(string downloadURL, string targetFolder,
            TargetFrameworkAttribute currentFrameworkAttribute, TaskCompletionSource<bool> taskCompletionSource)
        {
            InitializeComponent();
            Text = "Analogy Log Viewer Updater";
            this.downloadURL = downloadURL;
            this.targetFolder = targetFolder;
            this.currentFrameworkAttribute = currentFrameworkAttribute;
            this.taskCompletionSource = taskCompletionSource;
            tempFile = Path.Combine(Path.GetTempPath(), "Analogy.Updater.zip");
            Icon = ServicesProvider.Instance.GetService<IAnalogyUserSettings>().GetIcon();
        }

        private static string BytesToString(long byteCount)
        {
            string[] suf = { "B", "KB", "MB", "GB", "TB", "PB", "EB" };
            if (byteCount == 0)
            {
                return "0" + suf[0];
            }

            long bytes = Math.Abs(byteCount);
            int place = Convert.ToInt32(Math.Floor(Math.Log(bytes, 1024)));
            double num = Math.Round(bytes / Math.Pow(1024, place), 1);
            return $"{(Math.Sign(byteCount) * num).ToString(CultureInfo.InvariantCulture)} {suf[place]}";
        }

        private void DownloadUpdateDialogLoad(object sender, EventArgs e)
        {
            webClient = new MyWebClient
            {
                CachePolicy = new HttpRequestCachePolicy(HttpRequestCacheLevel.NoCacheNoStore),
            };

            if (Proxy != null)
            {
                webClient.Proxy = Proxy;
            }

            var uri = new Uri(downloadURL);

            if (BasicAuthDownload != null)
            {
                webClient.Headers[HttpRequestHeader.Authorization] = BasicAuthDownload.ToString();
            }

            webClient.DownloadProgressChanged += OnDownloadProgressChanged;

            webClient.DownloadFileCompleted += WebClientOnDownloadFileCompleted;

            webClient.DownloadFileAsync(uri, tempFile);

            void WebClientOnDownloadFileCompleted(object sender, AsyncCompletedEventArgs asyncCompletedEventArgs)
            {
                if (asyncCompletedEventArgs.Cancelled)
                {
                    taskCompletionSource.SetResult(false);
                    return;
                }

                UnzipZipFileIntoTempFolder(tempFile, targetFolder);
                if (asyncCompletedEventArgs.Error != null)
                {
                    XtraMessageBox.Show(asyncCompletedEventArgs.Error.Message,
                        asyncCompletedEventArgs.Error.GetType().ToString(), MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
                }
                webClient?.Dispose();
                DialogResult = DialogResult.OK;
                taskCompletionSource.SetResult(true);
                Close();
            }
        }

        private void UnzipZipFileIntoTempFolder(string zipPath, string extractPath)
        {
            string version = "net472";
            if (currentFrameworkAttribute.FrameworkName.EndsWith("4.7.1", StringComparison.Ordinal))
            {
                version = "net471";
            }
            else if (currentFrameworkAttribute.FrameworkName.EndsWith("4.7.2", StringComparison.Ordinal))
            {
                version = "net472";
            }
            else if (currentFrameworkAttribute.FrameworkName.EndsWith("4.8", StringComparison.Ordinal))
            {
                version = "net48";
            }
            else if (currentFrameworkAttribute.FrameworkName.EndsWith("3.1", StringComparison.Ordinal))
            {
                version = "netcoreapp3.1";
            }
            else if (currentFrameworkAttribute.FrameworkName.EndsWith("5.0", StringComparison.Ordinal))
            {
                version = "net5.0-windows";
            }
            else if (currentFrameworkAttribute.FrameworkName.EndsWith("6.0", StringComparison.Ordinal))
            {
                version = "net6.0-windows";
            }
            else if (currentFrameworkAttribute.FrameworkName.EndsWith("7.0", StringComparison.Ordinal))
            {
                version = "net7.0-windows";
            }
            else if (currentFrameworkAttribute.FrameworkName.EndsWith("8.0", StringComparison.Ordinal))
            {
                version = "net8.0-windows";
            }
            else if (currentFrameworkAttribute.FrameworkName.EndsWith("9.0", StringComparison.Ordinal))
            {
                version = "net9.0-windows";
            }
            else if (currentFrameworkAttribute.FrameworkName.EndsWith("10.0", StringComparison.Ordinal))
            {
                version = "net10.0-windows";
            }
            else if (currentFrameworkAttribute.FrameworkName.EndsWith("11.0", StringComparison.Ordinal))
            {
                version = "net11.0-windows";
            }

            using FileStream zipToOpen = new FileStream(zipPath, FileMode.Open);
            using ZipArchive archive = new ZipArchive(zipToOpen, ZipArchiveMode.Read);
            var entries = archive.Entries.Where(entry =>
                !entry.FullName.EndsWith("/", StringComparison.Ordinal) && entry.FullName.Contains(version));
            foreach (ZipArchiveEntry entry in entries)
            {
                string target = Path.Combine(extractPath, entry.Name);
                string directory = Path.GetDirectoryName(target);
                if (!Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                try
                {
                    entry.ExtractToFile(target, true);
                }
                catch (Exception e)
                {
                    ServicesProvider.Instance.GetService<ILogger>().LogError($"Error unpacking Updater: {e.Message}", e);
                }
            }
        }

        private void OnDownloadProgressChanged(object sender, DownloadProgressChangedEventArgs e)
        {
            if (startedAt == default)
            {
                startedAt = DateTime.Now;
            }
            else
            {
                var timeSpan = DateTime.Now - startedAt;
                long totalSeconds = (long)timeSpan.TotalSeconds;
                if (totalSeconds > 0)
                {
                    var bytesPerSecond = e.BytesReceived / totalSeconds;
                    labelInformation.Text =
                        string.Format(System.Globalization.CultureInfo.InvariantCulture, Resources.DownloadSpeedMessage, BytesToString(bytesPerSecond));
                }
            }

            labelSize.Text = $@"{BytesToString(e.BytesReceived)} / {BytesToString(e.TotalBytesToReceive)}";
            progressBar.Value = e.ProgressPercentage;
        }

        private static string TryToFindFileName(string contentDisposition, string lookForFileName)
        {
            string fileName = string.Empty;
            if (!string.IsNullOrEmpty(contentDisposition))
            {
                var index = contentDisposition.IndexOf(lookForFileName, StringComparison.CurrentCultureIgnoreCase);
                if (index >= 0)
                {
                    fileName = contentDisposition.Substring(index + lookForFileName.Length);
                }

                if (fileName.StartsWith("\"", StringComparison.Ordinal))
                {
                    var file = fileName.Substring(1, fileName.Length - 1);
                    var i = file.IndexOf("\"", StringComparison.CurrentCultureIgnoreCase);
                    if (i != -1)
                    {
                        fileName = file.Substring(0, i);
                    }
                }
            }

            return fileName;
        }

        private void DownloadUpdateDialog_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (webClient == null)
            {
                DialogResult = DialogResult.Cancel;
            }
            else if (webClient.IsBusy)
            {
                webClient.CancelAsync();
                DialogResult = DialogResult.Cancel;
            }
            else
            {
                DialogResult = DialogResult.OK;
            }
        }
    }

    /// <inheritdoc />
    public class MyWebClient : WebClient
    {
        /// <summary>
        ///     Response Uri after any redirects.
        /// </summary>
        public Uri ResponseUri;

        /// <inheritdoc />
        protected override WebResponse GetWebResponse(WebRequest request, IAsyncResult result)
        {
            WebResponse webResponse = base.GetWebResponse(request, result);
            ResponseUri = webResponse.ResponseUri;
            return webResponse;
        }
    }

    public class BasicAuthentication
    {
        private string Username { get; }

        private string Password { get; }

        /// <summary>
        /// Initializes a new instance of the <see cref="BasicAuthentication"/> class.
        /// Initializes credentials for Basic Authentication.
        /// </summary>
        /// <param name="username">Username to use for Basic Authentication.</param>
        /// <param name="password">Password to use for Basic Authentication.</param>
        public BasicAuthentication(string username, string password)
        {
            Username = username;
            Password = password;
        }

        /// <inheritdoc />
        public override string ToString()
        {
            var token = Convert.ToBase64String(Encoding.ASCII.GetBytes($"{Username}:{Password}"));
            return $"Basic {token}";
        }
    }
}