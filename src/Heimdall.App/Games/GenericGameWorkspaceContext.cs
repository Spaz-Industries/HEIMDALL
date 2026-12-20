using Heimdall.Application.Games;
using Heimdall.Application.Interfaces;

namespace Heimdall.App.Games
{
    /// <summary>Sim-agnostic workspace context hosting any <see cref="IGameSimulatorModule"/> in the generic workspace window.</summary>
    internal sealed class GenericGameWorkspaceContext(
        IGameSimulatorModule module,
        GameWorkspaceServices services,
        IWorkspaceScheduler? scheduler = null)
        : GameProfileAppWorkspaceContextBase(services, scheduler)
    {
        private readonly ISimProfileBackend _backend = module.CreateBackend();

        #region BEGIN Public
        /// <summary>Gets the simulator module hosted by this context.</summary>
        internal IGameSimulatorModule Module => module;

        /// <summary>Gets the active native profile backend.</summary>
        internal ISimProfileBackend Backend => _backend;
        #endregion END Public

        /// <inheritdoc/>
        protected override NativeWorkspaceFacts ReadNativeFacts() =>
            ProfileFacts(ProfileCapabilities(EditionAccess.Policy.HasPremium, Session?.CanLinkCapturedDevices == true));
    }
}
