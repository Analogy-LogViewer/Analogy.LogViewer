using Analogy.DataTypes;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;
using System.Collections.Generic;
using System.IO;

namespace Analogy.Managers
{
    public class AnalogyNonPersistSettings
    {
        private static readonly Lazy<AnalogyNonPersistSettings> InstanceLazy =
            new Lazy<AnalogyNonPersistSettings>(() => new AnalogyNonPersistSettings());
        public static AnalogyNonPersistSettings Instance => InstanceLazy.Value;
        private static string AnalogyRegistryKey => @"SOFTWARE\Analogy.LogViewer";
        public List<string> AdditionalAssembliesDependenciesLocations { get; }
        public bool DisableUpdatesByDataProvidersOverrides { get; set; }
        public bool DisableUpdateFromRegistry { get; set; }
        public string CurrentLogLayoutFileName { get; } = "AnalogyLogsCurrentLayout.xml";
        public string CurrentLogLayoutName { get; } = "Active Layout";
        public bool UpdateAreDisabled => DisableUpdateFromRegistry || DisableUpdatesByDataProvidersOverrides || Utils.IsRunningFromProgramFileFolder();
        public string AnalogyOrganizationName => "Analogy-LogViewer";
        public string AnalogyRepositoryName => "Analogy.LogViewer";
        public AnalogyNonPersistSettings()
        {
            AdditionalAssembliesDependenciesLocations = new List<string>();
            try
            {
                using (RegistryKey? key = Registry.LocalMachine.OpenSubKey(AnalogyRegistryKey))
                {
                    object? updateRegistryValue = key?.GetValue("DisableUpdates");
                    if (updateRegistryValue != null && bool.TryParse(updateRegistryValue.ToString(), out var disable))
                    {
                        ServicesProvider.Instance.GetService<ILogger>().LogInformation($"Disable mode: {disable}");
                        DisableUpdateFromRegistry = disable;
                    }
                }
            }
            catch (Exception e)
            {
                AnalogyLogManager.Instance.LogError($"Error reading registry: {e}", nameof(AnalogyNonPersistSettings));
            }
        }

        public void AddDependencyLocation(string path)
        {
            if (Directory.Exists(path))
            {
                if (!AdditionalAssembliesDependenciesLocations.Contains(path, StringComparison.Ordinal))
                {
                    AdditionalAssembliesDependenciesLocations.Add(path);
                }
                else
                {
                    AnalogyLogManager.Instance.LogWarning($"{path} already exist in dependencies list", nameof(AddDependencyLocation));
                }
            }
            else
            {
                AnalogyLogManager.Instance.LogError($"{path} does not exist. Ignoring", nameof(AddDependencyLocation));
            }
        }
    }
}