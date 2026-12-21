using Heimdall.Application.Games;
using Heimdall.Application.Interfaces;
using Heimdall.Msfs2020;

namespace Heimdall.App.Games
{
    /// <summary>Plugin module mounting Microsoft Flight Simulator 2020 into the generic workspace host.</summary>
    internal sealed class Msfs2020SimulatorModule : IGameSimulatorModule
    {
        #region BEGIN Public
        /// <inheritdoc/>
        public SimulatorDescriptor Descriptor => SimulatorCatalog.Msfs2020;
        /// <inheritdoc/>
        public ISimProfileBackend CreateBackend() => new Msfs2020ProfileBackend();
        /// <inheritdoc/>
        public string ImportFileFilter => "MSFS 2020 controller profiles (*.xml;*.*)|*.xml;*.*";
        /// <inheritdoc/>
        public string ImportDialogTitle => "Import MSFS 2020 controller profile";
        /// <inheritdoc/>
        public string DefaultContextId => "aircraft";
        #endregion END Public
    }
}
