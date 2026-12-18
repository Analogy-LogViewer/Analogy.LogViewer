using Analogy.Common.DataTypes;
using Analogy.Common.Managers;
using Analogy.DataTypes;
using Analogy.Interfaces;
using Analogy.Interfaces.DataTypes;
using Analogy.Interfaces.WinForms;
using Analogy.UserControls;
using Microsoft.Extensions.Logging;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace Analogy.Managers;

internal class FilePoolingManager : ILogMessageCreatedHandler
{
    private readonly CancellationTokenSource cancellationTokenSource;
    private readonly AnalogyLogMessageCustomEqualityComparer customEqualityComparer;
    private readonly UCLogs logUI;
    private readonly List<IAnalogyLogMessage> messages;

    //Instantiate a Singleton of the Semaphore with a value of 1. This means that only 1 thread can be granted access at a time.
    private readonly SemaphoreSlim watcherSemaphore = new(1, 1);

    private readonly object sync;
    private DateTime lastRead;
    private DateTime lastWriteTime = DateTime.MinValue;
    private bool readingInprogress;
    private FileSystemWatcher watchFile;
    public EventHandler<(List<IAnalogyLogMessage> Messages, string DataSource)> OnNewMessages;
    private IAnalogyUserSettings Settings { get; }

    public FilePoolingManager(IAnalogyUserSettings settings, string filter, string initialFilename, UCLogs logUI,
        IAnalogyOfflineDataProviderWinForms offlineDataProvider)
    {
        sync = new object();
        Settings = settings;
        this.logUI = logUI;
        customEqualityComparer = new AnalogyLogMessageCustomEqualityComparer { CompareId = false };
        cancellationTokenSource = new CancellationTokenSource();
        OfflineDataProvider = offlineDataProvider;
        messages = new List<IAnalogyLogMessage>();
        FileName = initialFilename;
        FileFilter = filter;
        FileProcessor = new FileProcessor(Settings, this, ServicesProvider.Instance.GetService<FileProcessingManager>(), ServicesProvider.Instance.GetService<ILogger>());
    }

    private string FileName { get; }
    private FileProcessor FileProcessor { get; }
    private IAnalogyOfflineDataProviderWinForms OfflineDataProvider { get; }

    public string FileFilter { get; set; }

    public bool HasFileFilter { get; set; }
    public bool ForceNoFileCaching { get; set; } = true;
    public bool DoNotAddToRecentHistory { get; set; } = true;

    public void AppendMessage(IAnalogyLogMessage message, string dataSource)
    {
        lock (sync)
        {
            if (!messages.Contains(message))
            {
                messages.Add(message);
                OnNewMessages?.Invoke(this, (new List<IAnalogyLogMessage> { message }, dataSource));
            }
        }
    }

    public void AppendMessages(List<IAnalogyLogMessage> messages, string dataSource)
    {
        lock (sync)
        {
            List<IAnalogyLogMessage> newMessages = messages.Except(messages, customEqualityComparer).ToList();
            if (newMessages.Any())
            {
                this.messages.AddRange(newMessages);
                OnNewMessages?.Invoke(this, (newMessages, dataSource));
            }
        }
    }

    public void ReportFileReadProgress(AnalogyFileReadProgress progress)
    {
        //noop
    }

    public Task Init()
    {
        HasFileFilter = !FileFilter.Equals(FileName);
        watchFile = new FileSystemWatcher
        {
            Path = Path.GetDirectoryName(FileName),
            Filter = Path.GetFileName(FileFilter),
        };
        watchFile.Changed += WatchFile_Changed;
        if (!HasFileFilter)
        {
            watchFile.Deleted += WatchFile_Deleted;
            watchFile.Renamed += WatchFile_Renamed;
        }
        watchFile.Error += WatchFile_Error;
        watchFile.EnableRaisingEvents = true;
        AnalogyLogMessage m = new()
        {
            Text = $"Start monitoring file {FileFilter}.",
            FileName = FileFilter,
            Level = AnalogyLogLevel.Analogy,
            Source = "Analogy",
            Class = AnalogyLogClass.General,
            Date = DateTime.Now,
        };
        OnNewMessages?.Invoke(this, (new List<IAnalogyLogMessage> { m }, FileName));
        if (!HasFileFilter)
        {
            return FileProcessor.Process(OfflineDataProvider, FileName, cancellationTokenSource.Token);
        }

        List<Task> tasks = new();
        if (watchFile.Path != null)
        {
            foreach (string? file in Directory.GetFiles(watchFile.Path, watchFile.Filter, SearchOption.TopDirectoryOnly))
            {
                tasks.Add(FileProcessor.Process(OfflineDataProvider, file, cancellationTokenSource.Token));
            }
        }

        return Task.WhenAll(tasks);
    }

    public void StopMonitoring()
    {
        watchFile.EnableRaisingEvents = false;
        watchFile.Changed -= WatchFile_Changed;
        if (!HasFileFilter)
        {
            watchFile.Deleted -= WatchFile_Deleted;
            watchFile.Renamed -= WatchFile_Renamed;
        }
        watchFile.Error -= WatchFile_Error;
        watchFile.Dispose();
    }

    private void WatchFile_Error(object sender, ErrorEventArgs e)
    {
        watcherSemaphore.Wait();
        try
        {
            watchFile.EnableRaisingEvents = false;
            watchFile.Dispose();
            AnalogyLogMessage m = new()
            {
                Text = $"Error monitoring file {FileName}. Reason {e.GetException()}",
                FileName = FileName,
                Level = AnalogyLogLevel.Critical,
                Source = "Analogy",
                Class = AnalogyLogClass.General,
                Date = DateTime.Now,
            };
            OnNewMessages?.Invoke(this, (new List<IAnalogyLogMessage> { m }, FileName));
        }
        finally
        {
            watcherSemaphore.Release();
        }
    }

    private async void WatchFile_Renamed(object sender, RenamedEventArgs e)
    {
        await watcherSemaphore.WaitAsync();
        try
        {
            watchFile.EnableRaisingEvents = false;
            AnalogyLogMessage m = new()
            {
                Text = $"{FileName} has changed to {e.FullPath} from {e.OldName}. restarting monitoring",
                FileName = FileName,
                Level = AnalogyLogLevel.Warning,
                Source = "Analogy",
                Class = AnalogyLogClass.General,
                Date = DateTime.Now,
            };
            watchFile.Dispose();
            OnNewMessages?.Invoke(this, (new List<IAnalogyLogMessage> { m }, FileName));
            await Init();
        }
        finally
        {
            watcherSemaphore.Release();
        }
    }

    private void WatchFile_Deleted(object sender, FileSystemEventArgs e)
    {
        watcherSemaphore.Wait();
        try
        {
            watchFile.EnableRaisingEvents = false;
            AnalogyLogMessage m = new()
            {
                Text = $"{FileName} has been deleted. Stopping monitoring",
                FileName = FileName,
                Level = AnalogyLogLevel.Warning,
                Class = AnalogyLogClass.General,
                Date = DateTime.Now,
            };
            watchFile.Dispose();
            OnNewMessages?.Invoke(this, (new List<IAnalogyLogMessage> { m }, FileName));
        }
        finally
        {
            watcherSemaphore.Release();
        }
    }

    private async void WatchFile_Changed(object sender, FileSystemEventArgs e)
    {
        await watcherSemaphore.WaitAsync();
        try
        {
            if (readingInprogress)
            {
                return;
            }

            FileInfo f = new(e.FullPath);
            if (lastWriteTime == f.LastWriteTime)
            {
                return;
            }

            lock (sync)
            {
                if (readingInprogress || (Settings.EnableFilePoolingDelay && DateTime.Now.Subtract(lastRead).TotalSeconds <= Settings.FilePoolingDelayInterval))
                {
                    return;
                }

                lastWriteTime = f.LastWriteTime;
                lastRead = DateTime.Now;
                watchFile.EnableRaisingEvents = false;
                readingInprogress = true;
            }
            try
            {
                if (e.ChangeType == WatcherChangeTypes.Changed)
                {
                    logUI.SetReloadColorDate(FileProcessor.LastNewestMessage);
                    await FileProcessor.Process(OfflineDataProvider, e.FullPath, cancellationTokenSource.Token);
                }
            }
            catch (Exception exception)
            {
                AnalogyLogMessage m = new()
                {
                    Text = $"Error monitoring file {e.FullPath}. Reason {exception}",
                    FileName = FileName,
                    Level = AnalogyLogLevel.Warning,
                    Class = AnalogyLogClass.General,
                    Date = DateTime.Now,
                };
                OnNewMessages?.Invoke(this, (new List<IAnalogyLogMessage> { m }, e.FullPath));
                AnalogyLogManager.Instance.LogErrorMessage(m);
            }
            finally
            {
                readingInprogress = false;
                watchFile.EnableRaisingEvents = true;
            }
        }
        finally
        {
            watcherSemaphore.Release();
        }
    }
}