using Analogy.Common.DataTypes;
using Analogy.CommonControls.DataTypes;
using Analogy.DataTypes;
using Analogy.Interfaces;
using Analogy.Interfaces.DataTypes;
using Analogy.Managers;
using DevExpress.LookAndFeel;
using DevExpress.Utils;
using DevExpress.XtraBars.Ribbon;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using Octokit;
using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Formatters.Binary;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using FileMode = System.IO.FileMode;

namespace Analogy
{
    public static class Utils
    {
        private static IAnalogyUserSettings Settings => ServicesProvider.Instance.GetService<IAnalogyUserSettings>();

        [DllImport("user32.dll")]
        private static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);

        /// <summary>
        /// No filter. All allowed.
        /// </summary>
        internal const string DateFilterNone = "All";

        /// <summary>
        /// From Today.
        /// </summary>
        internal const string DateFilterToday = "Today";

        /// <summary>
        /// From last 2 days.
        /// </summary>
        internal const string DateFilterLast2Days = "Last 2 days";

        /// <summary>
        /// From last 3 days.
        /// </summary>
        internal const string DateFilterLast3Days = "Last 3 days";

        /// <summary>
        /// From last week.
        /// </summary>
        internal const string DateFilterLastWeek = "Last one week";

        /// <summary>
        /// From last 2 weeks.
        /// </summary>
        internal const string DateFilterLast2Weeks = "Last 2 weeks";

        /// <summary>
        /// From last month.
        /// </summary>
        internal const string DateFilterLastMonth = "Last one month";

        private static Regex hasQuestionMarkRegEx = new Regex(@"\?", RegexOptions.Compiled);
        private static Regex illegalCharactersRegex = new Regex("[" + @"\/:<>|" + "\"]", RegexOptions.Compiled);
        private static Regex catchExtensionRegex = new Regex(@"^\s*.+\.([^\.]+)\s*$", RegexOptions.Compiled);
        private static string nonDotCharacters = @"[^.]*";
        public static List<string> LogLevels { get; } = Enum.GetValues(typeof(AnalogyLogLevel)).Cast<AnalogyLogLevel>().Select(e => e.ToString()).ToList();

        /// <summary>
        ///
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="item"></param>
        /// <param name="filename"></param>
        public static void SerializeToBinaryFile<T>(T item, string filename)
        {
#pragma warning disable SYSLIB0011
            var formatter = new BinaryFormatter();
            var directoryName = Path.GetDirectoryName(filename);
            try
            {
                if (!string.IsNullOrEmpty(directoryName) && !Directory.Exists(directoryName))
                {
                    Directory.CreateDirectory(directoryName);
                }

                using (Stream myWriter = File.Open(filename, FileMode.Create, FileAccess.ReadWrite))
                {
                    formatter.Serialize(myWriter, item);
                }
            }
            catch (SerializationException ex)
            {
                throw new Exception("GeneralDataUtils: Error in SerializeToBinaryFile", ex);
            }
#pragma warning restore SYSLIB0011
        }

        /// <summary>
        ///
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="filename"></param>
        /// <returns></returns>
        public static T DeSerializeBinaryFile<T>(string filename)
            where T : class, new()
        {
#pragma warning disable SYSLIB0011
            var formatter = new BinaryFormatter();
            if (File.Exists(filename))
            {
                try
                {
                    using (Stream myReader = File.Open(filename, FileMode.Open, FileAccess.Read))
                    {
                        return (T)formatter.Deserialize(myReader);
                    }
                }
                catch (Exception ex)
                {
                    throw new Exception("GeneralDataUtils: Error in DeSerializeBinaryFile", ex);
                }
            }
            throw new FileNotFoundException("GeneralDataUtils: File does not exist: " + filename, filename);
#pragma warning restore SYSLIB0011
        }

        public static void SetSkin(Control control, string skinName)
        {
            if (control is RibbonControl ribbonControl)
            {
                SetLookAndFellSkin(ribbonControl.GetController().LookAndFeel, skinName);
                return;
            }
            if (control is ISupportLookAndFeel feel)
            {
                SetLookAndFellSkin(feel.LookAndFeel, skinName);
            }
            foreach (Control c in control.Controls)
            {
                SetSkin(c, skinName);
            }
        }
        private static void SetLookAndFellSkin(UserLookAndFeel lookAndFeel, string skinName)
        {
            lookAndFeel.UseDefaultLookAndFeel = false;
            lookAndFeel.SkinName = skinName;
        }

        public static string GetFileNameAsDataSource(string fileName)
        {
            string file = Path.GetFileName(fileName);
            return fileName != null && fileName.Equals(file) ? fileName : $"{file} ({fileName})";
        }

        private static long GetLastInputTime()
        {
            uint idleTime = 0;
            LASTINPUTINFO lastInputInfo = default(LASTINPUTINFO);
            lastInputInfo.CbSize = (uint)Marshal.SizeOf(lastInputInfo);
            lastInputInfo.DwTime = 0;

            uint envTicks = (uint)Environment.TickCount;

            if (GetLastInputInfo(ref lastInputInfo))
            {
                uint lastInputTick = lastInputInfo.DwTime;

                idleTime = envTicks - lastInputTick;
            }

            return (idleTime > 0) ? (idleTime / 1000) : 0;
        }
        public static TimeSpan IdleTime() => TimeSpan.FromSeconds(GetLastInputTime());

        public static bool MatchedAll(string pattern, IEnumerable<string> files)
        {
            Regex reg = Convert(pattern);
            return files.All(f => reg.IsMatch(f));
        }

        private static Regex Convert(string pattern)
        {
            if (pattern == null)
            {
                throw new ArgumentNullException();
            }
            pattern = pattern.Trim();
            if (pattern.Length == 0)
            {
                throw new ArgumentException("Pattern is empty.");
            }
            if (illegalCharactersRegex.IsMatch(pattern))
            {
                throw new ArgumentException("Pattern contains illegal characters.");
            }
            bool hasExtension = catchExtensionRegex.IsMatch(pattern);
            bool matchExact = false;
            if (hasQuestionMarkRegEx.IsMatch(pattern))
            {
                matchExact = true;
            }
            else if (hasExtension)
            {
                matchExact = catchExtensionRegex.Match(pattern).Groups[1].Length != 3;
            }
            string regexString = Regex.Escape(pattern);
            regexString = "^" + Regex.Replace(regexString, @"\\\*", ".*");
            regexString = Regex.Replace(regexString, @"\\\?", ".");
            if (!matchExact && hasExtension)
            {
                regexString += nonDotCharacters;
            }
            regexString += "$";
            Regex regex = new Regex(regexString, RegexOptions.Compiled | RegexOptions.IgnoreCase);
            return regex;
        }

        public static bool IsCompressedArchive(string filename)
        {
            return filename.EndsWith(".gz", StringComparison.InvariantCultureIgnoreCase) ||
                   filename.EndsWith(".zip", StringComparison.InvariantCultureIgnoreCase);
        }

        public static void SetLogLevel(CheckedListBoxControl chkLstLogLevel)
        {
            chkLstLogLevel.Items.Clear();
            switch (Settings.LogLevelSelection)
            {
                case LogLevelSelectionType.Single:
                    chkLstLogLevel.CheckMode = CheckMode.Single;
                    chkLstLogLevel.CheckStyle = CheckStyles.Radio;
                    CheckedListBoxItem[] radioLevels =
                    {
                        new CheckedListBoxItem("Trace"),
                        new CheckedListBoxItem("Error + Critical"),
                        new CheckedListBoxItem("Warning"),
                        new CheckedListBoxItem("Debug"),
                        new CheckedListBoxItem("Verbose"),
                    };
                    chkLstLogLevel.Items.AddRange(radioLevels);
                    break;
                case LogLevelSelectionType.Multiple:
                    chkLstLogLevel.CheckMode = CheckMode.Multiple;
                    chkLstLogLevel.CheckStyle = CheckStyles.Standard;
                    chkLstLogLevel.Items.AddRange(LogLevels.Select(l => new CheckedListBoxItem(l, false)).ToArray());
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
        public static void FillLogLevels(CheckedListBoxControl chkLstLogLevel)
        {
            chkLstLogLevel.Items.Clear();
            chkLstLogLevel.CheckStyle = CheckStyles.Standard;
            chkLstLogLevel.Items.AddRange(LogLevels.Select(l => new CheckedListBoxItem(l, Settings.FilteringExclusion.IsLogLevelExcluded(l))).ToArray());
        }

        public static void OpenLink(string url)
        {
            try
            {
                Process.Start(new ProcessStartInfo(url)
                {
                    UseShellExecute = true,
                    Verb = "open",
                });
            }
            catch (Exception exception)
            {
                ServicesProvider.Instance.GetService<ILogger>().LogError($"Error: {exception.Message}", exception, "");
            }
        }

        public static string CurrentDirectory()
        {
            string location = System.Reflection.Assembly.GetExecutingAssembly().Location;
            var directory = System.IO.Path.GetDirectoryName(location);
            return directory;
        }

        public static string GetOpenFilter(string openFilter)
        {
            if (!Settings.EnableCompressedArchives)
            {
                return openFilter;
            }

            //if (openFilter.Contains("*.gz") || openFilter.Contains("*.zip")) return openFilter;
            //string compressedFilter = "|Compressed archives (*.gz, *.zip)|*.gz;*.zip";
            //return openFilter + compressedFilter;
            if (!openFilter.Contains("*.zip", StringComparison.InvariantCultureIgnoreCase))
            {
                string compressedFilter = "|Compressed Zip Archive (*.zip)|*.zip";
                openFilter = openFilter + compressedFilter;
            }
            if (!openFilter.Contains("*.gz", StringComparison.InvariantCultureIgnoreCase))
            {
                string compressedFilter = "|Compressed Gzip Archive (*.gz)|*.gz";
                openFilter = openFilter + compressedFilter;
            }

            return openFilter;
        }

        public static T? GetLogWindows<T>(Control mainControl)
            where T : class
        {
            while (true)
            {
                if (mainControl is T logWindow)
                {
                    return logWindow;
                }

                if (mainControl is SplitContainer split)
                {
                    var log1 = GetLogWindows<T>(split.Panel1);
                    if (log1 != null)
                    {
                        return log1;
                    }

                    mainControl = split.Panel2;
                    continue;
                }

                for (int i = 0; i < mainControl.Controls.Count; i++)
                {
                    var control = mainControl.Controls[i];
                    if (control is T logWindow2)
                    {
                        return logWindow2;
                    }

                    if (GetLogWindows<T>(control) is T log)
                    {
                        return log;
                    }
                }

                return null;
            }
        }

        public static string ExtractJsonObject(string mixedString)
        {
            for (var i = mixedString.IndexOf('{'); i > -1; i = mixedString.IndexOf('{', i + 1))
            {
                for (var j = mixedString.LastIndexOf('}'); j > -1; j = mixedString.LastIndexOf("}", j - 1, StringComparison.Ordinal))
                {
                    var jsonProbe = mixedString.Substring(i, j - i + 1);
                    try
                    {
                        var valid = JsonConvert.DeserializeObject(jsonProbe);
                        return jsonProbe;
                    }
                    catch
                    {
                    }
                }
            }

            return string.Empty;
        }

        public static DateTimeOffset GetOffsetTime(DateTimeOffset time)
        {
            return Settings.TimeOffsetType switch
            {
                TimeOffsetType.None => time,
                TimeOffsetType.Predefined => time.Add(Settings.TimeOffset),
                TimeOffsetType.UtcToLocalTime => time.ToLocalTime(),
                TimeOffsetType.LocalTimeToUtc => time.ToUniversalTime(),
                _ => time,
            };
        }

        public static SuperToolTip GetSuperTip(string title, string content)
        {
            SuperToolTip toolTip = new SuperToolTip();

            // Create an object to initialize the SuperToolTip.
            SuperToolTipSetupArgs args = new SuperToolTipSetupArgs();
            args.Title.Text = title;
            args.Contents.Text = content;

            // args.Contents.Image = realTime.ToolTip.Image;
            toolTip.Setup(args);
            return toolTip;
        }

        public static async Task<IReadOnlyList<Release>?> GetReleases()
        {
            try
            {
                var client = new GitHubClient(new ProductHeaderValue("Analogy.LogViewer.Analogy"));
                IReadOnlyList<Release>? releases = await client.Repository.Release.GetAll(AnalogyNonPersistSettings.Instance.AnalogyOrganizationName, AnalogyNonPersistSettings.Instance.AnalogyRepositoryName);
                return releases;
            }
            catch (Exception e)
            {
                ServicesProvider.Instance.GetService<ILogger>().LogError($"Error getting releases from Github: {e.Message}", e);
                return new List<Release>();
            }
        }
        public static bool IsRunningFromProgramFileFolder()
        {
            var nominalValue =
                AppDomain.CurrentDomain.BaseDirectory.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), StringComparison.Ordinal)
                || AppDomain.CurrentDomain.BaseDirectory.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), StringComparison.Ordinal);
            return nominalValue;
        }
        public static string ApplicationBaseDirectory => AppDomain.CurrentDomain.BaseDirectory;
    }
}