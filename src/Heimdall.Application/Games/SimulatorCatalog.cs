namespace Heimdall.Application.Games
{
    /// <summary>Immutable catalog of declarative simulator descriptors used for shell dispatch, appearance targets, and tracing.</summary>
    public sealed class SimulatorCatalog
    {
        private readonly IReadOnlyList<SimulatorDescriptor> _all;
        private readonly Dictionary<string, SimulatorDescriptor> _byBackendId;

        /// <summary>Initializes a catalog from the supplied simulator descriptors.</summary>
        public SimulatorCatalog(IEnumerable<SimulatorDescriptor> descriptors)
        {
            ArgumentNullException.ThrowIfNull(descriptors);
            var list = descriptors.ToArray();
            var map = new Dictionary<string, SimulatorDescriptor>(StringComparer.Ordinal);
            foreach (var descriptor in list)
            {
                ArgumentNullException.ThrowIfNull(descriptor);
                ArgumentException.ThrowIfNullOrWhiteSpace(descriptor.BackendId);
                map[descriptor.BackendId] = descriptor;
            }
            _all = Array.AsReadOnly(list);
            _byBackendId = map;
        }

        #region BEGIN Public
        /// <summary>Gets the built-in DCS World simulator descriptor.</summary>
        public static SimulatorDescriptor Dcs { get; } =
            new("dcs", "DCS World", "DCS", "Dcs", "ModuleWorkspaceWindow", "DCS module workspace", 0,
                CardSubtitle: "Aircraft profiles", CardActionLabel: "Select aircraft →");

        /// <summary>Gets the built-in Elite Dangerous simulator descriptor.</summary>
        public static SimulatorDescriptor EliteDangerous { get; } =
            new("elite-dangerous", "Elite Dangerous", "Elite", "Elite", "EliteWorkspaceWindow", "Elite Dangerous workspace", 1,
                CardSubtitle: "Ship, SRV and on-foot controls");

        /// <summary>Gets the built-in Star Wars: Squadrons simulator descriptor.</summary>
        public static SimulatorDescriptor Squadrons { get; } =
            new("star-wars-squadrons", "Star Wars: Squadrons", "Squadrons", "Squadrons", "SquadronsWorkspaceWindow", "Star Wars: Squadrons workspace", 2, RequiresNativeHardwareLinks: true,
                CardSubtitle: "Captured flight and menu controls");

        /// <summary>Gets the built-in War Thunder simulator descriptor.</summary>
        public static SimulatorDescriptor WarThunder { get; } =
            new("war-thunder", "War Thunder", "WarThunder", "WarThunder", "WarThunderWorkspaceWindow", "War Thunder workspace", 3, RequiresNativeHardwareLinks: true,
                CardSubtitle: "Captured controls BLK profiles");

        /// <summary>Gets the built-in Microsoft Flight Simulator 2020 simulator descriptor.</summary>
        public static SimulatorDescriptor Msfs2020 { get; } =
            new("msfs-2020", "MSFS 2020", "MSFS2020", "Msfs2020", "Msfs2020WorkspaceWindow", "MSFS 2020 workspace", 4,
                CardSubtitle: "Aircraft controller XML profiles",
                CardActionLabel: "Select controls profile →");

        /// <summary>Gets the built-in HEIMDALL simulator catalog.</summary>
        public static SimulatorCatalog Default { get; } = new([Dcs, EliteDangerous, Squadrons, WarThunder, Msfs2020]);

        /// <summary>Gets all registered simulator descriptors in declaration order.</summary>
        public IReadOnlyList<SimulatorDescriptor> All => _all;

        /// <summary>Finds a simulator descriptor by its persisted backend identifier.</summary>
        public SimulatorDescriptor? Find(string? backendId) =>
            backendId is not null && _byBackendId.TryGetValue(backendId, out var descriptor) ? descriptor : null;

        /// <summary>Finds a simulator descriptor by its shell game-switcher index.</summary>
        public SimulatorDescriptor? FindByPickerIndex(int index) =>
            index < 0 ? null : _all.FirstOrDefault(descriptor => descriptor.PickerIndex == index);

        /// <summary>Resolves the display name for a backend identifier, preserving the legacy fallback when unrecognized.</summary>
        public string DisplayNameFor(string? backendId, string fallback = "Elite Dangerous") =>
            Find(backendId)?.DisplayName ?? fallback;

        /// <summary>Infers the performance-trace component name from the owning type prefix.</summary>
        public string TraceComponentFor(Type owner)
        {
            ArgumentNullException.ThrowIfNull(owner);
            var name = owner.Name;
            foreach (var descriptor in _all)
            {
                if (descriptor.TypePrefix.Length > 0 && name.StartsWith(descriptor.TypePrefix, StringComparison.Ordinal))
                    return descriptor.TraceComponent;
            }
            return "Shared";
        }

        /// <summary>Returns a new catalog with <paramref name="descriptor"/> added or replacing an existing entry with the same backend ID.</summary>
        public SimulatorCatalog With(SimulatorDescriptor descriptor)
        {
            ArgumentNullException.ThrowIfNull(descriptor);
            var updated = _all.Where(existing => !string.Equals(existing.BackendId, descriptor.BackendId, StringComparison.Ordinal))
                .Append(descriptor);
            return new(updated);
        }
        #endregion END Public
    }
}
