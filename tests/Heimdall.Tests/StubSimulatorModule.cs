using Heimdall.Application.Games;
using Heimdall.Application.Interfaces;

namespace Heimdall.Tests
{
    /// <summary>Minimal test simulator module proving a new simulator requires only a descriptor and backend.</summary>
    public sealed class StubSimulatorModule : IGameSimulatorModule
    {
        #region BEGIN Public
        /// <inheritdoc/>
        public SimulatorDescriptor Descriptor { get; } = new(
            "msfs-2020",
            "Microsoft Flight Simulator 2020",
            "MSFS",
            "Msfs",
            "MsfsWorkspaceWindow",
            "MSFS 2020 workspace",
            4,
            CardSubtitle: "Aircraft control profiles",
            CardActionLabel: "Select controls profile →");

        /// <inheritdoc/>
        public ISimProfileBackend CreateBackend() => new StubProfileBackend(Descriptor.BackendId);
        /// <inheritdoc/>
        public string ImportFileFilter => "MSFS 2020 XML (*.xml)|*.xml";
        /// <inheritdoc/>
        public string ImportDialogTitle => "Import MSFS 2020 profile";
        /// <inheritdoc/>
        public string DefaultContextId => "aircraft";
        #endregion END Public
    }
}
