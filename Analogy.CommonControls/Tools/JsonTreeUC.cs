using Analogy.Interfaces;
using Analogy.Interfaces.DataTypes;
using DevExpress.Data.ExpressionEditor;
using DevExpress.XtraEditors;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Analogy.CommonControls.Tools
{
    public partial class JsonTreeUC : XtraUserControl
    {
        private JsonTreeView jsonTreeView;
        private AnalogyLogMessage? Message { get; }
        private string JsonData { get; set; }
        private readonly bool useRawField;
        public JsonTreeUC()
        {
            InitializeComponent();
        }

        public JsonTreeUC(AnalogyLogMessage message) : this()
        {
            Message = message;
            useRawField = message.RawTextType == AnalogyRowTextType.JSON;
        }

        public JsonTreeUC(string json) : this()
        {
            JsonData = json;
            useRawField = false;
        }
        private async void JsonTreeUC_Load(object sender, EventArgs e)
        {
            if (DesignMode)
            {
                return;
            }

            jsonTreeView = new JsonTreeView();
            jsonTreeView.OnNodeChanged += (s, e) => meSelected.Text = e;
            splitContainerControl2.Panel1.Controls.Add(jsonTreeView);
            jsonTreeView.Dock = DockStyle.Fill;
            if (string.IsNullOrEmpty(JsonData) && Message != null)
            {
                JsonData = Utils.ExtractJsonObject(useRawField ? Message.RawText : Message.Text);
                if (!string.IsNullOrEmpty(JsonData))
                {
                    await jsonTreeView.ShowJson(JsonData);
                }
                return;
            }
            if (!string.IsNullOrEmpty(JsonData))
            {
                await jsonTreeView.ShowJson(JsonData);
            }

            bbiCopyMessage.ItemClick += (_, _) =>
            {
                Clipboard.SetText(jsonTreeView.Message);
            };
        }

        public async Task ShowJson(string json)
        {
            JsonData = json;
            if (!string.IsNullOrEmpty(JsonData))
            {
                await jsonTreeView.ShowJson(JsonData);
            }
        }

        public void ClearList()
        {
            jsonTreeView.ClearList();
        }
    }
}