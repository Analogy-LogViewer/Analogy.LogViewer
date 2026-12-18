using Analogy.CommonControls.DataTypes;
using Analogy.CommonControls.Plotting;
using Analogy.Interfaces;
using Analogy.Interfaces.DataTypes;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Analogy.CommonControls.UserControls
{
    public partial class ValuesPlotterUC : UserControl, IAnalogyPlotting
    {
        private readonly AnalogyPlottingInteractor interactor;
        private readonly List<(string SeriesName, AnalogyPlottingSeriesType SeriesViewType)> series;
        private Func<List<IAnalogyLogMessage>> messages;
        private PlottingUC plottingUC;

        public ValuesPlotterUC()
        {
            interactor = new AnalogyPlottingInteractor();
            InitializeComponent();
            ActiveColumns = new BindingList<string>();
            ColumnNames = new BindingList<string>();
            CmbColumns.DataSource = ColumnNames;
            LstPlotted.DataSource = ActiveColumns;
            series = new List<(string SeriesName, AnalogyPlottingSeriesType SeriesViewType)>();
        }

        public BindingList<string> ColumnNames { get; set; }
        public BindingList<string> ActiveColumns { get; set; }

        public IEnumerable<(string SeriesName, AnalogyPlottingSeriesType SeriesViewType)> GetChartSeries()
        {
            return series;
        }

        public Task InitializePlotting(IAnalogyPlottingInteractor uiInteractor, ILogger logger)
        {
            return Task.CompletedTask;
        }

        public Task StartPlotting()
        {
            plottingUC = new PlottingUC(this, interactor);
            PnlPlot.Controls.Add(plottingUC);
            plottingUC.Dock = DockStyle.Fill;
            plottingUC.Start();
            foreach ((string SeriesName, AnalogyPlottingSeriesType SeriesViewType) series in series)
            {
                List<IAnalogyLogMessage> messages = this.messages.Invoke().Where(i => i.AdditionalProperties != null && i.AdditionalProperties.ContainsKey(series.SeriesName)).OrderBy(i => i.Date)
                    .ToList();
                List<AnalogyPlottingPointData> points = new(messages.Count);
                foreach (IAnalogyLogMessage message in messages)
                {
                    if (double.TryParse(message.AdditionalProperties![series.SeriesName], System.Globalization.CultureInfo.InvariantCulture, out double val))
                    {
                        AnalogyPlottingPointData data = new(series.SeriesName, val, message.Date);
                        points.Add(data);
                    }
                }
                OnNewPointsData?.Invoke(this, points);
            }
            return Task.CompletedTask;
        }

        public Task StopPlotting()
        {
            if (plottingUC != null)
            {
                plottingUC.Stop();
                PnlPlot.Controls.Remove(plottingUC);
                plottingUC.Dispose();
            }
            return Task.CompletedTask;
        }

        public Guid Id { get; set; }
        public Guid FactoryId { get; set; }
        public string Title { get; set; }
        public event EventHandler<AnalogyPlottingPointData>? OnNewPointData;
        public event EventHandler<List<AnalogyPlottingPointData>>? OnNewPointsData;

        public void Init(Func<List<IAnalogyLogMessage>> messagesFunc, ILogger analogyLogger)
        {
            _ = InitializePlotting(interactor, analogyLogger);
            messages = messagesFunc;
            RefreshColumnList();
        }

        private void RefreshColumnList()
        {
            List<IAnalogyLogMessage> m = messages.Invoke();
            ColumnNames.Clear();
            IOrderedEnumerable<string> columns = m.Where(i => i.AdditionalProperties != null).SelectMany(i => i.AdditionalProperties!.Keys).Distinct(StringComparer.Ordinal).OrderBy(i => i, StringComparer.Ordinal);
            foreach (string column in columns)
            {
                ColumnNames.Add(column);
            }
        }

        private async void BtnAdd_Click(object sender, EventArgs e)
        {
            if (CmbColumns.SelectedItem is not string column)
            {
                return;
            }

            if (!ActiveColumns.Contains(column, StringComparer.InvariantCultureIgnoreCase))
            {
                await AddSeries(column);
            }
        }

        private async Task AddSeries(string column)
        {
            ActiveColumns.Add(column);
            await StopPlotting();
            series.Add((column, AnalogyPlottingSeriesType.Line));
            await StartPlotting();
        }

        private async Task RemoveSeries(string column)
        {
            ActiveColumns.Remove(column);
            await StopPlotting();
            series.Remove((column, AnalogyPlottingSeriesType.Line));
            await StartPlotting();
        }

        private void BtnRefreshColumns_Click(object sender, EventArgs e)
        {
            RefreshColumnList();
        }

        private async void BtnDelete_Click(object sender, EventArgs e)
        {
            string? column = LstPlotted.SelectedItem as string;
            if (column != null)
            {
                await RemoveSeries(column);
            }
        }

        public void AppendMessage(IAnalogyLogMessage message, string dataSource)
        {
            foreach ((string SeriesName, AnalogyPlottingSeriesType SeriesViewType) series in series)
            {
                if (message.AdditionalProperties != null && message.AdditionalProperties.ContainsKey(series.SeriesName))
                {
                    if (double.TryParse(message.AdditionalProperties![series.SeriesName], System.Globalization.CultureInfo.InvariantCulture, out double val))
                    {
                        AnalogyPlottingPointData data = new(series.SeriesName, val, message.Date);
                        OnNewPointData?.Invoke(this, data);
                    }
                }
            }
        }

        public void AppendMessages(List<IAnalogyLogMessage> messages, string dataSource)
        {
            foreach ((string SeriesName, AnalogyPlottingSeriesType SeriesViewType) series in series)
            {
                List<IAnalogyLogMessage> messagesFiltered = messages.Where(i => i.AdditionalProperties != null && i.AdditionalProperties.ContainsKey(series.SeriesName)).OrderBy(i => i.Date)
                    .ToList();
                List<AnalogyPlottingPointData> points = new(messagesFiltered.Count);
                foreach (IAnalogyLogMessage message in messagesFiltered)
                {
                    if (double.TryParse(message.AdditionalProperties![series.SeriesName], System.Globalization.CultureInfo.InvariantCulture, out double val))
                    {
                        AnalogyPlottingPointData data = new(series.SeriesName, val, message.Date);
                        points.Add(data);
                    }
                }
                OnNewPointsData?.Invoke(this, points);
            }
        }
    }
}