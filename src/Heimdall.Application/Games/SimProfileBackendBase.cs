using System.Text.Json;
using System.Text.Json.Serialization;
using Heimdall.Application.Interfaces;
using Heimdall.Application.Validation;
using Heimdall.Domain.MultiSim;

namespace Heimdall.Application.Games
{
    /// <summary>Shares declarative validation, strict native-evidence parsing and explicit instance-ID resolution across simulator backends.</summary>
    public abstract class SimProfileBackendBase : ISimProfileBackend
    {
        /// <summary>Strict JSON serializer options that reject unmapped native-evidence properties.</summary>
        protected static readonly JsonSerializerOptions StrictEvidenceOptions = new()
        {
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
        };

        #region BEGIN Public
        /// <inheritdoc/>
        public abstract string SimId { get; }
        /// <inheritdoc/>
        public abstract SimBackendCapabilities Capabilities { get; }
        /// <summary>Gets the versioned declarative contract packaged from the adapter's validation JSON file.</summary>
        public ProfileValidationDefinition ValidationDefinition => ProfileValidationDefinitions.BuiltIn(SimId);
        /// <summary>Validates without mutation using common rules plus the adapter's optional native semantic snapshot.</summary>
        public ProfileValidationResult Validate(ProfileDocument profile, ProfileValidationDefinition definition, CancellationToken cancellationToken = default) =>
            ProfileValidationEngine.Validate(this, profile, definition, CreateValidationSnapshot(profile), cancellationToken);
        /// <inheritdoc/>
        public abstract ProfileDocument Import(string contextId, IReadOnlyDictionary<string, string> sources, CancellationToken cancellationToken = default);
        /// <inheritdoc/>
        public abstract SimProfileExportPlan Export(ProfileDocument profile, CancellationToken cancellationToken = default);
        /// <inheritdoc/>
        public abstract ICommandCatalog GetCatalog(ProfileDocument profile);
        /// <summary>Resolves only explicit instance evidence; saved names, duplicates and ordinals never select a physical unit.</summary>
        public virtual SimDeviceResolution ResolveDevice(PhysicalDeviceIdentity identity, IReadOnlyList<PhysicalDeviceIdentity> connected)
        {
            ArgumentNullException.ThrowIfNull(identity);
            ArgumentNullException.ThrowIfNull(connected);
            if (string.IsNullOrWhiteSpace(identity.InstanceId)) return new("unresolved", []);
            var matches = connected.Where(candidate => string.Equals(candidate.InstanceId, identity.InstanceId, StringComparison.OrdinalIgnoreCase)).ToArray();
            return new(matches.Length switch { 0 => "disconnected", 1 => "resolved", _ => "ambiguous" }, matches);
        }
        #endregion END Public

        #region BEGIN protected helpers
        /// <summary>Optional native validation snapshot provider for adapters with custom range or syntax rules.</summary>
        protected virtual Func<JsonElement>? CreateValidationSnapshot(ProfileDocument profile) => null;
        /// <summary>Reads and deserializes the single native evidence payload using strict member handling.</summary>
        protected static TEvidence ReadStrictEvidence<TEvidence>(ProfileDocument profile, string simId, string evidenceKey, string envelopeError, string missingError)
            where TEvidence : class
        {
            ArgumentNullException.ThrowIfNull(profile);
            if (profile.SchemaVersion != 1 || profile.BackendId != simId || profile.BackendVersion != 1
                || profile.NativeData is null || profile.NativeData.Count != 1 || !profile.NativeData.TryGetValue(evidenceKey, out var data))
                throw new InvalidOperationException(envelopeError);
            return data.Deserialize<TEvidence>(StrictEvidenceOptions) ?? throw new InvalidOperationException(missingError);
        }
        #endregion END protected helpers
    }
}
