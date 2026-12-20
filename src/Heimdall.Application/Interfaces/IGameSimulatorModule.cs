using Heimdall.Application.Games;

namespace Heimdall.Application.Interfaces
{
    /// <summary>Plugin contract allowing a simulator backend to mount in the shared generic workspace host without custom WPF windows.</summary>
    public interface IGameSimulatorModule
    {
        #region BEGIN Public
        /// <summary>Gets the declarative simulator metadata for catalog, shell, tracing, and appearance registration.</summary>
        SimulatorDescriptor Descriptor { get; }
        /// <summary>Creates the simulator's native profile backend owning import, export, catalog, and validation.</summary>
        ISimProfileBackend CreateBackend();
        /// <summary>Gets the native file-picker filter used when importing a profile (e.g. "MSFS 2020 XML (*.xml)|*.xml").</summary>
        string ImportFileFilter { get; }
        /// <summary>Gets the dialog title shown when importing a native profile file.</summary>
        string ImportDialogTitle { get; }
        /// <summary>Gets the default context identifier passed to <see cref="ISimProfileBackend.Import"/>.</summary>
        string DefaultContextId { get; }
        #endregion END Public
    }
}
