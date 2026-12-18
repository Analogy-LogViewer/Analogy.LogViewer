using Analogy.Common.Interfaces;
using Analogy.CommonControls.DataTypes;
using Analogy.CommonControls.Interfaces;
using Analogy.Interfaces;
using Analogy.Interfaces.DataTypes;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Analogy.CommonControls.Managers
{
    public interface IPagingManager
    {
        event EventHandler<AnalogyClearedHistoryEventArgs> OnHistoryCleared;
        event EventHandler<AnalogyPagingChanged> OnPageChanged;
        int TotalPages { get; }
        void ClearLogs();
        DataRow AppendMessage(IAnalogyLogMessage message, string dataSource);
        List<(DataRow, IAnalogyLogMessage)> AppendMessages(List<IAnalogyLogMessage> messages, string dataSource);
        AnalogyPageInformation NextPage();
        AnalogyPageInformation PrevPage();
        DataTable FirstPage();
        DataTable LastPage();
        List<IAnalogyLogMessage> GetAllMessages();
        DataTable CurrentPage();
        bool IsCurrentPageInView(DataTable currentView);
        void IncrementTotalMissedMessages();
        void UpdateOffsets();
    }

    public class PagingManager : IPagingManager
    {
        //public List<string> CurrentColumns { get; set; }
        private static ManualResetEvent columnAdderSync = new ManualResetEvent(false);
        public ReaderWriterLockSlim ColumnsLockSlim = new ReaderWriterLockSlim(LockRecursionPolicy.SupportsRecursion);
        private readonly UserControl owner;
        public event EventHandler<AnalogyClearedHistoryEventArgs> OnHistoryCleared;
        public event EventHandler<AnalogyPagingChanged> OnPageChanged;
        public ReaderWriterLockSlim LockSlim = new ReaderWriterLockSlim(LockRecursionPolicy.SupportsRecursion);
        private static int totalMissedMessages;
        private readonly List<IAnalogyLogMessage> allMessages;
        private IUserSettingsManager Settings { get; set; }
        private List<DataTable> pages;
        private readonly int pageSize;
        private int currentPageStartRowIndex;
        public int CurrentPageNumber { get; set; }

        private DataTable currentTable;

        public static int TotalMissedMessages => totalMissedMessages;

        public int TotalPages
        {
            get
            {
                LockSlim.EnterReadLock();
                var count = pages.Count;
                LockSlim.ExitReadLock();
                return count;
            }
        }

        public PagingManager(UserControl owner, IUserSettingsManager settings)
        {
            Settings = settings;
            this.owner = owner;
            pageSize = Settings.PagingEnabled ? Settings.PagingSize : int.MaxValue;
            pages = new List<DataTable>();

            currentTable = Utils.DataTableConstructor();

            //foreach (DataColumn column in currentTable.Columns)
            //{
            //    CurrentColumns.Add(column.ColumnName);
            //}
            pages.Add(currentTable);
            CurrentPageNumber = 1;
            allMessages = new List<IAnalogyLogMessage>();
        }

        public IEnumerable<List<T>> SplitList<T>(List<T> locations)
        {
            for (int i = 0; i < locations.Count; i += pageSize)
            {
                yield return locations.GetRange(i, Math.Min(pageSize, locations.Count - i));
            }
        }

        public void ClearLogs()
        {
            LockSlim.EnterWriteLock();
            var oldMessages = allMessages.ToList();
            try
            {
                pages = new List<DataTable>();
                currentPageStartRowIndex = 0;
                CurrentPageNumber = 1;
                var first = Utils.DataTableConstructor();
                currentTable = first;
                pages.Add(first);
            }
            finally
            {
                LockSlim.ExitWriteLock();
            }
            OnHistoryCleared?.Invoke(this, new AnalogyClearedHistoryEventArgs(oldMessages));
            AnalogyPageInformation analogyPage = new AnalogyPageInformation(currentTable, 1, currentPageStartRowIndex);
            OnPageChanged?.Invoke(this, new AnalogyPagingChanged(analogyPage));
        }

        public DataRow AppendMessage(IAnalogyLogMessage message, string dataSource)
        {
            try
            {
                LockSlim.EnterWriteLock();
                allMessages.Add(message);
            }
            finally
            {
                LockSlim.ExitWriteLock();
            }
            var table = pages.Last();
            if (table.Rows.Count + 1 > pageSize)
            {
                table = Utils.DataTableConstructor();
                pages.Add(table);
                var pageStartRowIndex = (pages.Count - 1) * pageSize;
                OnPageChanged?.Invoke(this, new AnalogyPagingChanged(new AnalogyPageInformation(table, pages.Count, pageStartRowIndex)));
            }

            if (message.AdditionalProperties != null && message.AdditionalProperties.Any() && Settings.CheckAdditionalInformation)
            {
                AddExtraColumnsIfNeeded(table, message);
            }
            try
            {
                LockSlim.EnterWriteLock();
                DataRow dtr = Utils.CreateRow(table, message, dataSource, Settings.TimeOffsetType, Settings.TimeOffset);
                table.Rows.Add(dtr);
                return dtr;
            }
            finally
            {
                LockSlim.ExitWriteLock();
            }
        }

        public List<(DataRow, IAnalogyLogMessage)> AppendMessages(List<IAnalogyLogMessage> messages, string dataSource)
        {
            var table = pages.Last();
            var countInsideTable = table.Rows.Count;
            List<(DataRow Row, IAnalogyLogMessage Message)> rows = new List<(DataRow Row, IAnalogyLogMessage Message)>(messages.Count);
            foreach (var message in messages)
            {
                if (message.Level == AnalogyLogLevel.None)
                {
                    continue; //ignore those messages
                }
                try
                {
                    LockSlim.EnterWriteLock();
                    allMessages.Add(message);
                }
                finally
                {
                    LockSlim.ExitWriteLock();
                }
                if (countInsideTable + 1 > pageSize)
                {
                    table = Utils.DataTableConstructor();
                    pages.Add(table);
                    countInsideTable = 0;
                    var pageStartRowIndex = (pages.Count - 1) * pageSize;
                    OnPageChanged?.Invoke(this,
                        new AnalogyPagingChanged(new AnalogyPageInformation(table, pages.Count,
                            pageStartRowIndex)));
                }

                if (message.AdditionalProperties != null && message.AdditionalProperties.Any() &&
                    Settings.CheckAdditionalInformation)
                {
                    AddExtraColumnsIfNeeded(table, message);
                }

                countInsideTable++;
                try
                {
                    LockSlim.EnterWriteLock();
                    DataRow dtr = Utils.CreateRow(table, message, dataSource, Settings.TimeOffsetType, Settings.TimeOffset);
                    table.Rows.Add(dtr);
                    rows.Add((dtr, message));
                }
                finally
                {
                    LockSlim.ExitWriteLock();
                }
            }
            return rows;
        }

        private void AddExtraColumnsIfNeeded(DataTable table, IAnalogyLogMessage message)
        {
            if (message.AdditionalProperties != null && message.AdditionalProperties.Any() && Settings.CheckAdditionalInformation)
            {
                foreach (KeyValuePair<string, string> info in message.AdditionalProperties)
                {
                    if (!table.Columns.Contains(info.Key))
                    {
                        if (!owner.InvokeRequired)
                        {
                            try
                            {
                                ColumnsLockSlim.EnterWriteLock();
                                if (!table.Columns.Contains(info.Key))
                                {
                                    DataColumn dt = new DataColumn(info.Key);
                                    dt.ReadOnly = true;
                                    table.Columns.Add(dt);
                                }
                            }
                            finally
                            {
                                ColumnsLockSlim.ExitWriteLock();
                            }
                        }
                        else
                        {
                            owner.BeginInvoke(new MethodInvoker(() =>
                            {
                                try
                                {
                                    ColumnsLockSlim.EnterWriteLock();
                                    if (!table.Columns.Contains(info.Key))
                                    {
                                        ColumnsLockSlim.EnterWriteLock();
                                        if (!table.Columns.Contains(info.Key))
                                        {
                                            table.Columns.Add(info.Key);
                                            columnAdderSync.Set();
                                        }
                                    }
                                }
                                finally
                                {
                                    ColumnsLockSlim.ExitWriteLock();
                                }
                            }));
                            columnAdderSync.WaitOne();
                            columnAdderSync.Reset();
                        }
                    }
                }
            }
        }

        public AnalogyPageInformation NextPage()
        {
            LockSlim.EnterReadLock();

            if (pages.Last() != currentTable)
            {
                CurrentPageNumber++;
                currentTable = pages[CurrentPageNumber - 1];
                currentPageStartRowIndex = pages.IndexOf(currentTable) * pageSize;
            }
            LockSlim.ExitReadLock();
            return new AnalogyPageInformation(currentTable, CurrentPageNumber, currentPageStartRowIndex);
        }

        public AnalogyPageInformation PrevPage()
        {
            LockSlim.EnterReadLock();
            if (pages.First() != currentTable)
            {
                CurrentPageNumber--;
                currentTable = pages[CurrentPageNumber - 1];
                currentPageStartRowIndex = pages.IndexOf(currentTable) * pageSize;
            }
            LockSlim.ExitReadLock();
            return new AnalogyPageInformation(currentTable, CurrentPageNumber, currentPageStartRowIndex);
        }

        public DataTable FirstPage()
        {
            LockSlim.EnterReadLock();
            currentTable = pages.First();
            CurrentPageNumber = 1;
            LockSlim.ExitReadLock();
            return currentTable;
        }
        public DataTable LastPage()
        {
            LockSlim.EnterReadLock();
            currentTable = pages.Last();
            CurrentPageNumber = pages.Count;
            LockSlim.ExitReadLock();
            return currentTable;
        }

        public List<IAnalogyLogMessage> GetAllMessages()
        {
            try
            {
                LockSlim.EnterReadLock();
                var items = allMessages.ToList();
                return items;
            }
            finally
            {
                LockSlim.ExitReadLock();
            }
        }

        public DataTable CurrentPage()
        {
            LockSlim.EnterReadLock();
            var table = currentTable;
            LockSlim.ExitReadLock();
            return table;
        }

        public bool IsCurrentPageInView(DataTable currentView)
        {
            LockSlim.EnterReadLock();
            var current = currentTable == currentView;
            LockSlim.ExitReadLock();
            return current;
        }

        public void IncrementTotalMissedMessages()
        {
            Interlocked.Increment(ref totalMissedMessages);
        }

        public void UpdateOffsets()
        {
            LockSlim.EnterWriteLock();
            foreach (DataTable dataTable in pages)
            {
                Utils.ChangeOffset(dataTable, Settings);
            }
            LockSlim.ExitWriteLock();
        }
    }
}