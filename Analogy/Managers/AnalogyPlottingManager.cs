using Analogy.CommonControls.DataTypes;
using Analogy.DataTypes;
using Analogy.Interfaces;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Analogy.Managers
{
    public class AnalogyPlottingManager
    {
        private static readonly Lazy<AnalogyPlottingManager> InstanceLazy =
            new Lazy<AnalogyPlottingManager>(() => new AnalogyPlottingManager());

        public static AnalogyPlottingManager Instance => InstanceLazy.Value;

        private Dictionary<IAnalogyPlotting, AnalogyPlottingInteractor> Interactors { get; }

        private AnalogyPlottingManager()
        {
            Interactors = new Dictionary<IAnalogyPlotting, AnalogyPlottingInteractor>();
        }

        public AnalogyPlottingInteractor GetOrCreateInteractor(IAnalogyPlotting plotter)
        {
            if (!Interactors.TryGetValue(plotter, out AnalogyPlottingInteractor? value))
            {
                value = new AnalogyPlottingInteractor();
                Interactors.Add(plotter, value);
            }
            return value;
        }
    }
}