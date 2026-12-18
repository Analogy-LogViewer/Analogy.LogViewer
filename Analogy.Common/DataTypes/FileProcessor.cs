using Analogy.Common.Interfaces;
using Analogy.Common.Managers;
using Analogy.Interfaces;
using Analogy.Interfaces.DataTypes;
using Analogy.Interfaces.WinForms;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Analogy.Common.DataTypes
{
    public class FileProcessor
    {
        public event EventHandler<string> OnFileReadingFinished;
        public DateTimeOffset LastNewestMessage;
        private IUserSettingsManager Settings { get; }
        private ILogMessageCreatedHandler DataWindow { get; }
        private FileProcessingManager FileProcessingManager { get; }
        public ILogger Logger { get; }

        public FileProcessor(IUserSettingsManager settingsManager, ILogMessageCreatedHandler dataWindow, FileProcessingManager fileProcessingManager, ILogger logger)
        {
            DataWindow = dataWindow;
            FileProcessingManager = fileProcessingManager;
            Logger = logger;
            Settings = settingsManager;
        }

        public async Task<IEnumerable<IAnalogyLogMessage>> Process(IAnalogyOfflineDataProvider fileDataProvider,
            string filename, CancellationToken token, bool isReload = false)
        {
            if (string.IsNullOrEmpty(filename))
            {
                return new List<AnalogyLogMessage>();
            }

            if (!isReload && !DataWindow.ForceNoFileCaching &&
                FileProcessingManager.AlreadyProcessed(filename) &&
                Settings.EnableFileCaching) //get it from the cache
            {
                var cachedMessages = FileProcessingManager.GetMessages(filename);
                DataWindow.AppendMessages(cachedMessages, GetFileNameAsDataSource(filename));
                OnFileReadingFinished?.Invoke(this, filename);
                return cachedMessages;
            }

            if (FileProcessingManager.IsFileCurrentlyBeingProcessed(filename))
            {
                while (FileProcessingManager.IsFileCurrentlyBeingProcessed(filename))
                {
                    await Task.Delay(1000);
                }

                var cachedMessages = FileProcessingManager.GetMessages(filename);
                DataWindow.AppendMessages(cachedMessages, GetFileNameAsDataSource(filename));
                OnFileReadingFinished?.Invoke(this, filename);
                return cachedMessages;
            }

            //otherwise read file:
            try
            {
                if (fileDataProvider.CanOpenFile(filename)) //if can open natively: add to processing and process
                {
                    FileProcessingManager.AddProcessingFile(filename);

                    if (!DataWindow.DoNotAddToRecentHistory)
                    {
                        Settings.AddToRecentFiles(fileDataProvider.Id, filename);
                    }

                    var messages = (await fileDataProvider.Process(filename, DataWindow, token).ConfigureAwait(false))
                        .ToList();
                    FileProcessingManager.DoneProcessingFile(messages.ToList(), filename);
                    if (messages.Any())
                    {
                        LastNewestMessage = messages.Select(m => m.Date).Max();
                    }

                    OnFileReadingFinished?.Invoke(this, filename);
                    return messages;
                }
                else //cannot open natively. is it compressed file?
                {
                    if (Settings.EnableCompressedArchives && IsCompressedArchive(filename))
                    {
                        var compressedMessages = new List<IAnalogyLogMessage>();
                        string extractedPath = UnzipFilesIntoTempFolder(filename, fileDataProvider);
                        if (string.IsNullOrEmpty(extractedPath))
                        {
                            string msg = $"File is not supported by {fileDataProvider}. File: {filename}";
                            Logger.LogCritical("{Source}: {Message}", "Analogy", msg);
                            AnalogyLogMessage error = new AnalogyErrorMessage(msg, "Analogy");
                            error.Source = nameof(FileProcessor);
                            error.Module = "Analogy";
                            DataWindow.AppendMessage(error, fileDataProvider.GetType().FullName);
                            return new List<AnalogyLogMessage> { error };
                        }
                        CleanupManager.Instance.AddFolder(extractedPath);
                        var files = Directory.GetFiles(extractedPath, "*", SearchOption.AllDirectories);

                        /*----fileDataProvider does not support parallelism----*/
                        /*
                        object addLock = new object();
                        ParallelOptions parallelOptions = new ParallelOptions()
                        {
                            MaxDegreeOfParallelism = 4
                        };
                        await Parallel.ForEachAsync(files, parallelOptions, async (file, token2) =>
                        {
                            var messages = await Process(fileDataProvider, file, token2, isReload);
                            lock (addLock)
                            {
                                compressedMessages.AddRange(messages);
                            }
                        });
                        */
                        foreach (string file in files)
                        {
                            var messages = await Process(fileDataProvider, file, token, isReload);
                            compressedMessages.AddRange(messages);
                        }

                        return compressedMessages.OrderBy(m => m.Date);
                    }
                    else
                    {
                        string msg = $"File is not supported by {fileDataProvider}. File: {filename}";
                        Logger.LogCritical("{Source}: {Message}", "Analogy", msg);
                        AnalogyLogMessage error = new AnalogyErrorMessage(msg, "Analogy");
                        error.Source = nameof(FileProcessor);
                        error.Module = "Analogy";
                        DataWindow.AppendMessage(error, fileDataProvider.GetType().FullName);
                        return new List<AnalogyLogMessage> { error };
                    }
                }
            }
            catch (Exception e)
            {
                Logger.LogCritical("{Source}: Error parsing file: {Error}{NewLine}{StackTrace}", "Analogy", e, Environment.NewLine, e.StackTrace);
                var error = new AnalogyErrorMessage($"Error reading file {filename}: Error: {e.Message}{Environment.NewLine}{e.StackTrace}", "Analogy");
                error.Source = nameof(FileProcessor);
                error.Module = "Analogy";
                DataWindow.AppendMessage(error, fileDataProvider.GetType().FullName);
                return new List<AnalogyLogMessage> { error };
            }
        }
        private static string GetFileNameAsDataSource(string fileName)
        {
            string file = Path.GetFileName(fileName);
            return fileName is not null && fileName.Equals(file) ? fileName : $"{file} ({fileName})";
        }

        private string UnzipFilesIntoTempFolder(string zipPath, IAnalogyOfflineDataProvider fileDataProvider)
        {
            string extractPath = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            Directory.CreateDirectory(extractPath);
            if (zipPath.EndsWith("zip", StringComparison.InvariantCultureIgnoreCase))
            {
                UnzipZipFileIntoTempFolder(zipPath, extractPath, fileDataProvider);
            }
            else if (zipPath.EndsWith("gz", StringComparison.InvariantCultureIgnoreCase))
            {
                UnzipGzFileIntoTempFolder(zipPath, extractPath);
            }
            else
            {
                Logger.LogError("{Method}: Unsupported file: {ZipPath}.", nameof(UnzipFilesIntoTempFolder), zipPath);
                return string.Empty;
            }

            return extractPath;
        }

        private void UnzipGzFileIntoTempFolder(string zipPath, string extractPath)
        {
            FileInfo fileToDecompress = new FileInfo(zipPath);
            using (FileStream originalFileStream = fileToDecompress.OpenRead())
            {
                string currentFileName = fileToDecompress.Name;
                string newFileName = Path.Combine(extractPath, currentFileName.Remove(currentFileName.Length - fileToDecompress.Extension.Length));

                using (FileStream decompressedFileStream = File.Create(newFileName))
                {
                    using (GZipStream decompressionStream = new GZipStream(originalFileStream, CompressionMode.Decompress))
                    {
                        decompressionStream.CopyTo(decompressedFileStream);
                    }
                }
            }
        }

        private void UnzipZipFileIntoTempFolder(string zipPath, string extractPath, IAnalogyOfflineDataProvider fileDataProvider)
        {
            using (FileStream zipToOpen = new FileStream(zipPath, FileMode.Open))
            {
                using (ZipArchive archive = new ZipArchive(zipToOpen, ZipArchiveMode.Read))
                {
                    //build a list of files to be extracted
                    var entries = archive.Entries.Where(entry => !entry.FullName.EndsWith("/", StringComparison.Ordinal) && (fileDataProvider.CanOpenFile(entry.FullName) || IsCompressedArchive(entry.FullName)));
                    foreach (ZipArchiveEntry entry in entries)
                    {
                        string fullTempName = Path.Combine(extractPath, entry.FullName);
                        string directoryName = Path.GetDirectoryName(fullTempName) ?? string.Empty;
                        if (!Directory.Exists(directoryName))
                        {
                            Directory.CreateDirectory(directoryName);
                        }

                        entry.ExtractToFile(fullTempName);
                    }

                    if (!Directory.GetFiles(extractPath, "*", SearchOption.AllDirectories).Any())
                    {
                        Logger.LogError("{Method}: Zip file does not contain any supported files", nameof(UnzipFilesIntoTempFolder));
                    }
                }
            }
        }
        private static bool IsCompressedArchive(string filename)
        {
            return filename.EndsWith(".gz", StringComparison.InvariantCultureIgnoreCase) ||
                   filename.EndsWith(".zip", StringComparison.InvariantCultureIgnoreCase);
        }
    }
}