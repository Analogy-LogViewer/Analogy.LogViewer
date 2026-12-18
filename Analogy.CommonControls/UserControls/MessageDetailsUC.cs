using Analogy.Common;
using Analogy.Common.Interfaces;
using Analogy.CommonControls.Tools;
using Analogy.Interfaces;
using Analogy.Interfaces.DataTypes;
using DevExpress.XtraEditors;
using Markdig;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Analogy.CommonControls.UserControls
{
    public partial class MessageDetailsUC : XtraUserControl
    {
        private IAnalogyLogMessage? Message { get; set; }
        private List<IAnalogyLogMessage> Messages { get; }
        private string DataSource { get; }
        private MarkdownPipeline? Pipeline { get; set; }
        private JsonTreeUC jsonTreeView;
        private IUserSettingsManager Settings { get; }
        private MessageDetailsUC()
        {
            InitializeComponent();
            Messages = new List<IAnalogyLogMessage>(0);
        }

        public MessageDetailsUC(AnalogyLogMessage msg, List<IAnalogyLogMessage> messages, string dataSource, IUserSettingsManager settings) : this()
        {
            Message = msg;
            Messages = messages;
            DataSource = dataSource;
            Settings = settings;
        }

        private async void UCMessageDetails_Load(object sender, EventArgs e)
        {
            if (DesignMode)
            {
                return;
            }
            Pipeline = new MarkdownPipelineBuilder().UseAdvancedExtensions()
                .Build();
            xtraTabControlMessageInfo.SelectedTabPage = xtraTabPageRenderedText;

            jsonTreeView = new JsonTreeUC();
            splitContainerControl1.Panel2.Controls.Add(jsonTreeView);
            jsonTreeView.Dock = DockStyle.Fill;
            await LoadMessage();
        }
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Left)
            {
                LoadPreviousMessage();
                return true;
            }

            if (keyData == Keys.Right)
            {
                LoadNextMessage();
                return true;
            }

            if (keyData == Keys.Escape)
            {
                ParentForm?.Close();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        public async Task LoadMessage()
        {
            if (Message == null)
            {
                return;
            }

            xtraTabPageAdditionalInformation.PageVisible =
                Message.AdditionalProperties != null && Message.AdditionalProperties.Any();
            if (Message.AdditionalProperties != null)
            {
                memoAdditionalInformation.Text = string.Join(Environment.NewLine,
                    Message.AdditionalProperties.Select(kv => $"{kv.Key}:{kv.Value}"));
            }

            memoText.Text = Utils.ProcessLinuxMessage(Message.Text, Settings.SupportLinuxFormatting);
            txtbMachineName.Text = Message.MachineName;
            txtID.Text = Message.Id.ToString();
            txtbDataSource.Text = DataSource;
            txtbDateValue.Text = Message.Date.ToString(Settings.DateTimePattern, System.Globalization.CultureInfo.InvariantCulture);
            txtbLevelValue.Text = Message.Level.ToString();
            txtbProcessModuleName.Text = Message.Module;
            txtbProcessId.Text = Message.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture);
            txtbThreadId.Text = Message.ThreadId.ToString(System.Globalization.CultureInfo.InvariantCulture);
            txtSourceValue.Text = Message.Source;
            txtbMethod.Text = Message.MethodName;
            txtbFileName.Text = Message.FileName;
            txtbUser.Text = Message.User;
            txtbLineNumber.Text = Message.LineNumber.ToString(System.Globalization.CultureInfo.InvariantCulture);
            txtbIndex.Text = $@"{Messages.IndexOf(Message) + 1} of {Messages.Count}";
            recMessageDetails.HtmlText = Markdown.ToHtml(Message.Text, Pipeline);
            recMessageDetailsRawText.Text = Message.RawText;
            var jsonRawData = Message.RawTextType == AnalogyRowTextType.JSON;
            if (jsonRawData)
            {
                var json = Utils.ExtractJsonObject(jsonRawData ? Message.RawText : Message.Text);
                jsonTreeView.ClearList();
                if (!string.IsNullOrEmpty(json))
                {
                    await jsonTreeView.ShowJson(json);
                }

                splitContainerControl1.PanelVisibility = SplitPanelVisibility.Both;
            }
            else
            {
                splitContainerControl1.PanelVisibility = SplitPanelVisibility.Panel1;
            }
        }

        private void BtnNext_Click(object sender, EventArgs e)
        {
            LoadNextMessage();
        }

        private async void LoadPreviousMessage()
        {
            if (Messages.First() == Message)
            {
                return;
            }

            Message = Messages[Messages.IndexOf(Message) - 1];
            await LoadMessage();
        }
        private async void LoadNextMessage()
        {
            if (Messages.Last() == Message)
            {
                return;
            }

            Message = Messages[Messages.IndexOf(Message) + 1];
            await LoadMessage();
        }
        private void BtnPrev_Click(object sender, EventArgs e)
        {
            LoadPreviousMessage();
        }
    }
}