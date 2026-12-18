using Analogy.Common.Interfaces;
using Analogy.CommonControls.Interfaces;
using Analogy.Interfaces;
using Analogy.Interfaces.DataTypes;
using DevExpress.XtraEditors;
using MessagePack;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Windows.Forms;

namespace Analogy.CommonControls.Forms
{
    public partial class AnalogyOTAForm : XtraForm
    {
        private static readonly MessagePackFormatterResolver MessagePackResolver =
            new MessagePackFormatterResolver(MessagePackFormatterFactory.Default.WithContractless());
        private static readonly MessagePackSerializerOptions MessagePackOptions =
            new MessagePackSerializerOptions(MessagePackResolver);

        private class ComboboxItem
        {
            public string Name { get; set; }
            public IAnalogyShareable Shareable { get; set; }
        }
        private IAnalogyShareable Shareable { get; set; }
        private List<IAnalogyLogMessage> messages;
        public AnalogyOTAForm()
        {
            messages = new List<IAnalogyLogMessage>();
            InitializeComponent();
        }

        public AnalogyOTAForm(DataTable data, List<IFactoryContainer> factories, IUserSettingsManager userSettingsManager) : this()
        {
            Icon = userSettingsManager.GetIcon();

            List<ComboboxItem> items = new List<ComboboxItem>();
            foreach (DataRow dataRow in data.Rows)
            {
                messages.Add(dataRow[Common.CommonUtils.AnalogyMessageColumn] as AnalogyLogMessage);
            }

            foreach (var fc in factories)
            {
                foreach (var sf in fc.ShareableFactories)
                {
                    foreach (var share in sf.Shareables)
                    {
                        items.Add(new ComboboxItem() { Name = sf.Title, Shareable = share });
                    }
                }
            }

            cbShares.DataSource = items;
            cbShares.DisplayMember = "Name";
        }

        private void AnalogyOTAForm_Load(object sender, EventArgs e)
        {
        }

        private async void AnalogyOTAForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (Shareable != null)
            {
                await Shareable.CleanupSender();
            }
        }

        private async void SbtnInit_Click(object sender, EventArgs e)
        {
            if (cbShares.SelectedItem == null || !(cbShares.SelectedItem is ComboboxItem item))
            {
                return;
            }

            Shareable = item.Shareable;
            await Shareable.InitializeSender();
            sBtnSend.Enabled = true;
        }

        private void SBtnSend_Click(object sender, EventArgs e)
        {
            if (rbList.Checked)
            {
                Shareable.SendMessages(messages, "");
            }
            else
            {
                List<AnalogyLogMessage> serializableMessages = messages.Cast<AnalogyLogMessage>().ToList();
                byte[] data = MessagePackSerializer.Serialize(serializableMessages, MessagePackOptions);
                Shareable.SendMessages(data, "");
            }
        }
    }
}