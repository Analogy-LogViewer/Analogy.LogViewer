using Analogy.Common.DataTypes;
using Analogy.Common.Managers;
using Analogy.DataTypes;
using Analogy.Interfaces;
using Analogy.Interfaces.DataTypes;
using Analogy.Interfaces.WinForms;
using DevExpress.XtraEditors;
using Microsoft.Extensions.Logging;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Threading.Tasks;

namespace Analogy.UserControls
{
    public partial class FilesOperationsUC : XtraUserControl, ILogMessageCreatedHandler
    {
        public bool ForceNoFileCaching { get; set; }
        public bool DoNotAddToRecentHistory { get; set; }
        private CancellationTokenSource cancellationTokenSource = new CancellationTokenSource();
        private int refreshDelay = 100;
        private DateTime lastReportUpdate = DateTime.Now;
        public IAnalogyOfflineDataProviderWinForms DataProvider { get; set; }

        private FileProcessingManager Manager { get; } = new FileProcessingManager();
        private IProgress<AnalogyProgressReport> ProgressReporter { get; set; }
        private IProgress<string> TextProgressReporter { get; set; }
        private List<string> FileNames { get; set; }
        private List<string> TextMessages { get; set; }

        private List<Tuple<string, IAnalogyLogMessage>> Messages { get; } = new List<Tuple<string, IAnalogyLogMessage>>();
        private object lockObject = new object();
        private bool aborted;

        private bool Aborted
        {
            get
            {
                return aborted;
            }

            set
            {
                aborted = value;
                if (aborted)
                {
                    cancellationTokenSource.Cancel();
                    TextProgressReporter.Report("Cancellation in progress. Please wait");
                }
            }
        }

        public FilesOperationsUC()
        {
            InitializeComponent();
            TextMessages = new List<string>();
            ProgressReporter = new Progress<AnalogyProgressReport>((value) =>
            {
                string status = $"{value.Prefix}:{value.FinishedProcessing}";
                TextMessages.Add(status);
                if (DateTime.Now.Subtract(lastReportUpdate).TotalMilliseconds > refreshDelay || (value.Processed == value.Total))
                {
                    if (IsDisposed)
                    {
                        return;
                    }

                    lastReportUpdate = DateTime.Now;
                    richTextBox1.Text += status + Environment.NewLine;
                    richTextBox1.SelectionStart = richTextBox1.Text.Length;
                    richTextBox1.ScrollToCaret();
                    progressBar1.Maximum = value.Total;
                    progressBar1.Value = value.Processed;
                    lblStatus.Text = $"Processed File {value.Processed} out of {value.Total}";
                }
            });
            TextProgressReporter = new Progress<string>(text =>
            {
                //if (DateTime.Now.Subtract(LastReportUpdate).TotalMilliseconds > refreshDelay)
                //{
                if (IsDisposed)
                {
                    return;
                }

                //LastReportUpdate = DateTime.Now;
                richTextBox1.Text += text + Environment.NewLine;
                richTextBox1.SelectionStart = richTextBox1.Text.Length;
                richTextBox1.ScrollToCaret();

                //}
            });
        }

        public FilesOperationsUC(List<string> filenames) : this()
        {
            FileNames = filenames;
        }

        public async Task ProcessFilesAndSearch(IAnalogyOfflineDataProviderWinForms dataProvider, string txtToSearch)
        {
            DataProvider = dataProvider;
            Aborted = false;
            sBtnAbort.Enabled = true;
            int processed = 0;
            foreach (string filename in FileNames)
            {
                if (Manager.AlreadyProcessed(Path.GetFileName(filename)))
                {
                    continue;
                }

                FileProcessor fp = new FileProcessor(ServicesProvider.Instance.GetService<IAnalogyUserSettings>(), this,
                    ServicesProvider.Instance.GetService<FileProcessingManager>(),
                    ServicesProvider.Instance.GetService<ILogger>());
                await fp.Process(DataProvider, filename, cancellationTokenSource.Token);
                processed += 1;
                ProgressReporter.Report(new AnalogyProgressReport("Processed", processed, FileNames.Count, filename));
                if (Aborted)
                {
                    ProgressReporter.Report(new AnalogyProgressReport("Aborted", FileNames.Count, FileNames.Count, filename));
                    break;
                }
                var found = Messages.Where(entry => entry.Item2.Text.Contains(txtToSearch)).Select(e => e.Item1).Distinct(StringComparer.Ordinal)
                    .ToList();
                richTextBox1.Text = $"Found text: ({txtToSearch}) in the following files:";

                foreach (string file in found)
                {
                    richTextBox1.Text += Environment.NewLine + file;
                }
                Messages.Clear();
            }
        }

        public async Task ProcessFilesAndCombine(IAnalogyOfflineDataProviderWinForms dataProvider)
        {
            DataProvider = dataProvider;
            Aborted = false;
            sBtnAbort.Enabled = true;
            int processed = 0;
            foreach (string filename in FileNames)
            {
                if (Manager.AlreadyProcessed(Path.GetFileName(filename)))
                {
                    richTextBox1.Text += Environment.NewLine +
                                         $"File {filename} was already processed. getting data from cache";
                    continue;
                }

                FileProcessor fp = new FileProcessor(ServicesProvider.Instance.GetService<IAnalogyUserSettings>(), this,
                    ServicesProvider.Instance.GetService<FileProcessingManager>(),
                    ServicesProvider.Instance.GetService<ILogger>());
                await fp.Process(DataProvider, filename, cancellationTokenSource.Token);
                processed += 1;
                ProgressReporter.Report(new AnalogyProgressReport("Processed", processed, FileNames.Count, filename));
                if (Aborted)
                {
                    ProgressReporter.Report(new AnalogyProgressReport("Aborted", FileNames.Count, FileNames.Count,
                        filename));
                    break;
                }
            }
        }

        public void AppendMessage(IAnalogyLogMessage message, string dataSource)
        {
            lock (lockObject)
            {
                Messages.Add(new Tuple<string, IAnalogyLogMessage>(dataSource, message));
            }
        }

        public void AppendMessages(List<IAnalogyLogMessage> messages, string dataSource)
        {
            lock (lockObject)
            {
                Messages.AddRange(messages.Select(m => new Tuple<string, IAnalogyLogMessage>(dataSource, m)));
                Manager.DoneProcessingFile(messages, dataSource);
            }
        }

        public void AppendMessage(DataRow dtr, string dataSource)
        {
            AnalogyLogMessage message = (AnalogyLogMessage)dtr[Common.CommonUtils.AnalogyMessageColumn];
            AppendMessage(message, dataSource);
        }

        public Task LoadFilesAsync(List<string> fileNames, bool clearLogBeforeLoading)
        {
            throw new NotImplementedException();
        }

        public void SetFilesToProcess(List<string> files) => FileNames = files;

        public List<IAnalogyLogMessage> GetMessages() => Messages.Select(m => m.Item2).ToList();

        private void SBtnAbort_Click(object sender, EventArgs e)
        {
            Aborted = true;
            sBtnAbort.Enabled = false;
        }

        public void CollapsePanel(bool top)
        {
            splitContainerControl1.PanelVisibility = top ? SplitPanelVisibility.Panel1 : SplitPanelVisibility.Panel2;
        }
        public void ReportFileReadProgress(AnalogyFileReadProgress progress)
        {
            //noop
        }
    }
}