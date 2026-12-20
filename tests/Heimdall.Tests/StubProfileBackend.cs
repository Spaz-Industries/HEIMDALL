using Heimdall.Application;
using Heimdall.Application.Games;
using Heimdall.Application.Interfaces;
using Heimdall.Application.Validation;
using Heimdall.Domain.MultiSim;

namespace Heimdall.Tests
{
    /// <summary>Minimal test backend demonstrating an Open/Closed simulator plugin (e.g. MSFS 2020).</summary>
    public sealed class StubProfileBackend(string simId) : ISimProfileBackend
    {
        #region BEGIN Public
        /// <inheritdoc/>
        public string SimId => simId;
        /// <inheritdoc/>
        public SimBackendCapabilities Capabilities => new(1, [BindingMode.Press], false, false, false);
        /// <inheritdoc/>
        public ProfileValidationDefinition ValidationDefinition => new(1, simId, 1, 1, [], []);
        /// <inheritdoc/>
        public ProfileValidationResult Validate(ProfileDocument profile, ProfileValidationDefinition definition, CancellationToken cancellationToken = default) => new([]);
        /// <inheritdoc/>
        public ProfileDocument Import(string contextId, IReadOnlyDictionary<string, string> sources, CancellationToken cancellationToken = default) =>
            new() { BackendId = simId, ContextId = contextId, ProfileId = simId + "/" + contextId, Name = "MSFS Test Profile" };
        /// <inheritdoc/>
        public SimProfileExportPlan Export(ProfileDocument profile, CancellationToken cancellationToken = default) =>
            new(new Dictionary<string, string>(StringComparer.Ordinal) { ["profile.xml"] = "<Profile />" }, []);
        /// <inheritdoc/>
        public ICommandCatalog GetCatalog(ProfileDocument profile) =>
            new StubCommandCatalog(simId, [new SimCommand { Id = simId + ":pitch", DisplayName = "Elevator Axis", Category = "Flight", Type = CommandType.Axis }]);
        /// <inheritdoc/>
        public SimDeviceResolution ResolveDevice(PhysicalDeviceIdentity identity, IReadOnlyList<PhysicalDeviceIdentity> connected) =>
            new("unresolved", []);
        #endregion END Public
    }
}
