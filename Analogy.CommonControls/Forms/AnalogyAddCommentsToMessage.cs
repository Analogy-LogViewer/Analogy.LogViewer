using Analogy.Common.Interfaces;
using Analogy.Interfaces;
using Analogy.Interfaces.DataTypes;
using DevExpress.XtraEditors;
using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace Analogy.CommonControls.Forms
{
    public partial class AnalogyAddCommentsToMessage : XtraForm
    {
        public AnalogyLogMessage Message { get; set; }
        private IUserSettingsManager Settings { get; }

        public AnalogyAddCommentsToMessage()
        {
            InitializeComponent();
        }

        public AnalogyAddCommentsToMessage(AnalogyLogMessage m, IUserSettingsManager settings) : this()
        {
            Message = m;
            Settings = settings;
        }
        private void SBtnOk_Click(object sender, EventArgs e)
        {
            DialogResult = DialogResult.OK;
            Close();
        }

        private void SBtnCancel_Click(object sender, EventArgs e)
        {
            DialogResult = DialogResult.Cancel;
            Close();
        }

        private void AnalogyAddCommentsToMessage_Load(object sender, EventArgs e)
        {
            lblMessage.Text = $"Message: {Message.Text}";
        }

        private void BtnFull_Click(object sender, EventArgs e)
        {
            var details = new FormMessageDetails(Message, new List<IAnalogyLogMessage>() { Message }, "", Settings);
            details.Show();
        }

        private void BtnAddNote_Click(object sender, EventArgs e)
        {
            if (!string.IsNullOrEmpty(memoNoteKey.Text))
            {
                Message.AddOrReplaceAdditionalProperty(memoNoteKey.Text, memoText.Text, StringComparer.Ordinal);
            }
        }
    }
}