using System.Windows;
using Heimdall.App.Games.Elite;
using Heimdall.App.Games.Squadrons;
using Heimdall.App.Games.WarThunder;
using Heimdall.Application.Games;
using Heimdall.Application.Interfaces;

namespace Heimdall.App.Games
{
    /// <summary>Registry mapping non-DCS simulator backend identifiers to their WPF workspace launchers.</summary>
    internal sealed class SimulatorHostRegistry
    {
        private readonly Dictionary<string, SimulatorHostRegistration> _byBackendId;

        /// <summary>Initializes the registry with the supplied simulator host registrations.</summary>
        public SimulatorHostRegistry(IEnumerable<SimulatorHostRegistration> registrations)
        {
            ArgumentNullException.ThrowIfNull(registrations);
            _byBackendId = registrations.ToDictionary(entry => entry.Descriptor.BackendId, StringComparer.Ordinal);
        }

        #region BEGIN Public
        /// <summary>Creates the built-in HEIMDALL simulator host registry.</summary>
        public static SimulatorHostRegistry CreateDefault(SimulatorCatalog? catalog = null)
        {
            var resolved = catalog ?? SimulatorCatalog.Default;
            return new SimulatorHostRegistry(
            [
                new(resolved.Find(SimulatorCatalog.EliteDangerous.BackendId) ?? SimulatorCatalog.EliteDangerous, async (owner, services, initial) =>
                {
                    var hardware = await GameWorkspaceServices.HardwareAsync();
                    return new EliteWorkspaceWindow(services, hardware, initial) { Owner = owner };
                }, OfferDcsHardwareSetupAfterClose: true),
                new(resolved.Find(SimulatorCatalog.Squadrons.BackendId) ?? SimulatorCatalog.Squadrons, (owner, services, initial) =>
                    Task.FromResult<GameWorkspaceWindow>(new SquadronsWorkspaceWindow(services, initial) { Owner = owner })),
                new(resolved.Find(SimulatorCatalog.WarThunder.BackendId) ?? SimulatorCatalog.WarThunder, (owner, services, initial) =>
                    Task.FromResult<GameWorkspaceWindow>(new WarThunderWorkspaceWindow(services, initial) { Owner = owner }))
            ]).WithModule(new Msfs2020SimulatorModule());
        }

        /// <summary>Finds the host registration for a simulator backend identifier, if registered.</summary>
        public SimulatorHostRegistration? Find(string? backendId) =>
            backendId is not null && _byBackendId.TryGetValue(backendId, out var registration) ? registration : null;

        /// <summary>Returns a new registry that hosts <paramref name="module"/> in <see cref="GenericGameWorkspaceWindow"/>.</summary>
        public SimulatorHostRegistry WithModule(IGameSimulatorModule module)
        {
            ArgumentNullException.ThrowIfNull(module);
            var registration = new SimulatorHostRegistration(
                module.Descriptor,
                (owner, services, initial) => Task.FromResult<GameWorkspaceWindow>(new GenericGameWorkspaceWindow(module, services, initial) { Owner = owner }));
            var updated = _byBackendId.Values
                .Where(existing => !string.Equals(existing.Descriptor.BackendId, module.Descriptor.BackendId, StringComparison.Ordinal))
                .Append(registration);
            return new(updated);
        }
        #endregion END Public
    }
}
