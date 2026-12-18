using Analogy.Common.Interfaces;
using Analogy.Interfaces.Factories;
using DevExpress.XtraEditors;
using System.Diagnostics;
using System.Reflection;

namespace Analogy.Forms
{
    internal partial class AboutDataSourceBox : XtraForm
    {
        private IFactoriesManager FactoriesManager { get; }
        private readonly IAnalogyFactory factory;
        private readonly Assembly factoryAssembly;
        public AboutDataSourceBox(IFactoriesManager factoriesManager)
        {
            FactoriesManager = factoriesManager;
            InitializeComponent();
        }

        public AboutDataSourceBox(IAnalogyFactory factory, IFactoriesManager factoriesManager) : this(factoriesManager)
        {
            this.factory = factory;
            factoryAssembly = FactoriesManager.GetAssemblyOfFactory(factory);
        }

        private string AssemblyTitle
        {
            get
            {
                object[] attributes = factoryAssembly.GetCustomAttributes(typeof(AssemblyTitleAttribute), false);
                if (attributes.Length > 0)
                {
                    AssemblyTitleAttribute titleAttribute = (AssemblyTitleAttribute)attributes[0];
                    if (titleAttribute.Title != "")
                    {
                        return titleAttribute.Title;
                    }
                }
                return System.IO.Path.GetFileNameWithoutExtension(factoryAssembly.Location);
            }
        }

        private string AssemblyVersion => FileVersionInfo.GetVersionInfo(factoryAssembly.Location).FileVersion ?? "";

        private string AssemblyDescription
        {
            get
            {
                object[] attributes = factoryAssembly.GetCustomAttributes(typeof(AssemblyDescriptionAttribute), false);
                if (attributes.Length == 0)
                {
                    return "";
                }
                return ((AssemblyDescriptionAttribute)attributes[0]).Description;
            }
        }

        private string AssemblyProduct
        {
            get
            {
                object[] attributes = factoryAssembly.GetCustomAttributes(typeof(AssemblyProductAttribute), false);
                if (attributes.Length == 0)
                {
                    return "";
                }
                return ((AssemblyProductAttribute)attributes[0]).Product;
            }
        }

        private string AssemblyCopyright
        {
            get
            {
                object[] attributes = factoryAssembly.GetCustomAttributes(typeof(AssemblyCopyrightAttribute), false);
                if (attributes.Length == 0)
                {
                    return "";
                }
                return ((AssemblyCopyrightAttribute)attributes[0]).Copyright;
            }
        }

        private string AssemblyCompany
        {
            get
            {
                object[] attributes = factoryAssembly.GetCustomAttributes(typeof(AssemblyCompanyAttribute), false);
                if (attributes.Length == 0)
                {
                    return "";
                }
                return ((AssemblyCompanyAttribute)attributes[0]).Company;
            }
        }

        private void AboutDataSourceBox_Load(object sender, EventArgs e)
        {
            Text = $"About {AssemblyTitle}";
            labelProductName.Text = AssemblyProduct;
            labelVersion.Text = $"Version {AssemblyVersion}";
            labelCopyright.Text = AssemblyCopyright;
            labelCompanyName.Text = AssemblyCompany;
            meDescription.Text = $"{AssemblyDescription}{Environment.NewLine}{factory.About}";
            meChangeLog.Text = string.Join(Environment.NewLine,
                factory.ChangeLog.OrderByDescending(c => c.Date).Select(cl => $"{cl.Date.ToString(System.Globalization.CultureInfo.InvariantCulture)}: {cl.ChangeInformation} ({cl.Name})"));
            meContributions.Text = string.Join(Environment.NewLine, factory.Contributors);
        }

        private void BtnOK_Click(object sender, EventArgs e)
        {
            Close();
        }
    }
}