using Analogy.Interfaces;
using Analogy.Interfaces.DataTypes;
using Analogy.Managers;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Analogy.DataTypes
{
    public class AnalogyOnDemandPlottingInteractor : IAnalogyOnDemandPlottingInteractor
    {
        private AnalogyOnDemandPlottingManager PlottingManager { get; }

        public AnalogyOnDemandPlottingInteractor(AnalogyOnDemandPlottingManager plottingManager)
        {
            PlottingManager = plottingManager;
        }
        public void ShowPlot(Guid plotId, string plotTitle, AnalogyOnDemandPlottingStartupType startupType)
        {
            PlottingManager.ShowPlot(plotId, plotTitle, startupType);
        }

        public void ClosePlot(Guid plotId)
        {
            PlottingManager.ClosePlot(plotId);
        }

        public void AddSeriesToPlot(Guid plotId, string seriesName)
        {
            PlottingManager.AddSeriesToPlot(plotId, seriesName);
        }

        public void RemoveSeriesFromPlot(Guid plotId, string seriesName)
        {
            PlottingManager.RemoveSeriesFromPlot(plotId, seriesName);
        }

        public void ClearSeriesData(Guid plotId, string seriesNameToClear)
        {
            PlottingManager.ClearSeriesData(plotId, seriesNameToClear);
        }

        public void ClearAllData(Guid plotId)
        {
            PlottingManager.ClearAllData(plotId);
        }

        public void SetDefaultWindow(Guid plotId, int numberOfPointsInWindow)
        {
            throw new NotImplementedException();
        }
    }
}