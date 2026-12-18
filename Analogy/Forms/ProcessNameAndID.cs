using Analogy.DataTypes;
using Analogy.Interfaces;
using DevExpress.XtraEditors;
using System.Diagnostics;
using System.Windows.Forms;

namespace Analogy.Forms
{
    public partial class ProcessNameAndID : XtraForm
    {
        private IOrderedEnumerable<ProcessName> processes;
        public ProcessNameAndID()
        {
            InitializeComponent();
        }

        private void ProcessNameAndID_Load(object sender, EventArgs e)
        {
            Icon = ServicesProvider.Instance.GetService<IAnalogyUserSettings>().GetIcon();
            processes = Process.GetProcesses().Select(p => new ProcessName(p.ProcessName, p.Id)).OrderByDescending(p => p.ID);
            gridControl1.DataSource = processes;
        }

        private void TextBox1_KeyUp(object sender, KeyEventArgs e)
        {
            label1.Text = "NA";
            if (e.KeyCode == Keys.Enter)
            {
                label1.Text = int.TryParse(textBox1.Text, System.Globalization.CultureInfo.InvariantCulture, out var val)
                    ? processes.FirstOrDefault(p => p.ID == val)?.Name
                    : processes.FirstOrDefault(p => p.Name.Equals(textBox1.Text, StringComparison.InvariantCultureIgnoreCase))?.ID.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
        }

        private class ProcessName
        {
            public string Name { get; }
            public int ID { get; }

            public ProcessName(string name, int id)
            {
                Name = name;
                ID = id;
            }
        }
    }
}