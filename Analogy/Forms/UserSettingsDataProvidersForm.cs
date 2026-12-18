using Analogy.Common.Interfaces;
using Analogy.DataTypes;
using Analogy.Interfaces;
using Analogy.Interfaces.WinForms;
using Analogy.Managers;
using Analogy.Properties;
using DevExpress.XtraEditors;
using DevExpress.XtraTab;
using System.Windows.Forms;

namespace Analogy.Forms
{
    public partial class UserSettingsDataProvidersForm : XtraForm
    {
        private IFactoriesManager FactoriesManager { get; }
        private struct RealTimeCheckItem
        {
            public string Name;
            public Guid ID;

            public RealTimeCheckItem(string name, Guid id)
            {
                Name = name;
                ID = id;
            }

            public override string ToString() => $"{Name} ({ID})";
        }

        private readonly int initialSelection = -1;

        public UserSettingsDataProvidersForm(IFactoriesManager factoriesManager)
        {
            FactoriesManager = factoriesManager;
            InitializeComponent();
        }

        public UserSettingsDataProvidersForm(int tabIndex, IFactoriesManager factoriesManager) : this(factoriesManager)
        {
            initialSelection = tabIndex;
        }

        public UserSettingsDataProvidersForm(string tabName, IFactoriesManager factoriesManager) : this(factoriesManager)
        {
            var tab = tabControlMain.TabPages.SingleOrDefault(t => string.Equals(t.Name, tabName, StringComparison.Ordinal));
            if (tab != null)
            {
                initialSelection = tab.TabIndex;
            }
        }

        private void LoadSettings()
        {
            AddExternalUserControlSettings();
        }

        private void AddExternalUserControlSettings()
        {
            foreach (IAnalogyDataProviderSettingsWinForms settings in FactoriesManager.GetProvidersSettings())
            {
                XtraTabPage tab = new XtraTabPage();
                tab.Text = settings.Title;
                UserControl uc = settings.DataProviderSettings;
                tab.Controls.Add(uc);
                tab.Image = settings.LargeImage ?? Resources.Technology_32x32;

                //ab.
                uc.Dock = DockStyle.Fill;
                tabControlMain.TabPages.Add(tab);
            }
        }

        private void UserSettingsForm_Load(object sender, EventArgs e)
        {
            Icon = ServicesProvider.Instance.GetService<IAnalogyUserSettings>().GetIcon();
            LoadSettings();

            if (initialSelection >= 0)
            {
                tabControlMain.SelectedTabPageIndex = initialSelection;
            }
        }

        private void UserSettingsDataProvidersForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            SaveSetting();
        }

        public async void SaveSetting()
        {
            foreach (IAnalogyDataProviderSettings settings in FactoriesManager.GetProvidersSettings())
            {
                try
                {
                    await settings.SaveSettingsAsync();
                }
                catch (Exception e)
                {
                    AnalogyLogManager.Instance.LogError("Error during call for SaveSetting for data provider: " + e, nameof(SaveSetting));
                }
            }
        }
    }
}