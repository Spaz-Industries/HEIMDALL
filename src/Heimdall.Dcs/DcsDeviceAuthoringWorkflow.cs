using System.Text.Json;
using Heimdall.Application;
using Heimdall.Domain;

namespace Heimdall.Dcs
{
    /// <summary>Pure DCS device-authoring snapshot workflows extracted from presentation code-behind.</summary>
    public static class DcsDeviceAuthoringWorkflow
    {
        private const string HardwareCatalogKey = "config/ipia-hardware.json";
        private static readonly string[] AuthoritativeCatalogKeys =
        [
            HardwareCatalogKey,
            "config/ipia-device-map.json",
            "config/ipia-hardware-diagnostics.json"
        ];

        #region BEGIN Public
        /// <summary>Resolves a managed device's physical GUID from its explicit identity or native DCS filename.</summary>
        public static Guid? ResolvePhysicalGuid(DcsWorkspaceDevice device)
        {
            ArgumentNullException.ThrowIfNull(device);
            return device.PhysicalGuid ?? DcsPhysicalIdentity.FromFileName(device.FileName);
        }

        /// <summary>Deserializes bundled hardware entries from a loaded shared-catalog source map.</summary>
        public static WorkspaceHardware[] ReadBundledHardware(IReadOnlyDictionary<string, string> sources)
        {
            ArgumentNullException.ThrowIfNull(sources);
            return sources.TryGetValue(HardwareCatalogKey, out var json)
                ? JsonSerializer.Deserialize<WorkspaceHardware[]>(json) ?? []
                : [];
        }

        /// <summary>Merges bundled shared-catalog sources into a workspace while retaining workspace-local generic hardware.</summary>
        public static DcsEditorWorkspaceSnapshot MergeBundledHardwareSources(
            DcsEditorWorkspaceSnapshot workspace,
            IReadOnlyDictionary<string, string> bundledSources)
        {
            ArgumentNullException.ThrowIfNull(workspace);
            ArgumentNullException.ThrowIfNull(bundledSources);
            var sources = CloneSources(workspace);
            foreach (var pair in bundledSources)
            {
                if (AuthoritativeCatalogKeys.Contains(pair.Key, StringComparer.Ordinal) || !sources.ContainsKey(pair.Key))
                    sources[pair.Key] = pair.Value;
            }
            var generic = DcsWorkspaceStructureEditor.Hardware(workspace).Where(x => x.Diagram.GenericCapabilities is not null);
            var bundled = ReadBundledHardware(sources);
            sources[HardwareCatalogKey] = JsonSerializer.Serialize(bundled.Concat(generic).DistinctBy(x => x.DeviceId).ToArray());
            return workspace with { Sources = sources };
        }

        /// <summary>Pins one hardware entry into the workspace catalog source while preserving existing source entries.</summary>
        public static DcsEditorWorkspaceSnapshot PinInventoryHardware(
            DcsEditorWorkspaceSnapshot workspace,
            WorkspaceHardware hardware,
            IReadOnlyDictionary<string, string>? inventorySources = null)
        {
            ArgumentNullException.ThrowIfNull(workspace);
            ArgumentNullException.ThrowIfNull(hardware);
            var sources = CloneSources(workspace);
            if (inventorySources is not null)
            {
                foreach (var pair in inventorySources)
                {
                    if (!sources.ContainsKey(pair.Key)) sources[pair.Key] = pair.Value;
                }
            }
            var catalog = DcsWorkspaceStructureEditor.Hardware(workspace).Where(x => x.DeviceId != hardware.DeviceId).Append(hardware);
            sources[HardwareCatalogKey] = JsonSerializer.Serialize(catalog.ToArray());
            return workspace with { Sources = sources };
        }

        /// <summary>Reports whether an existing workspace device for <paramref name="choice"/> uses uncustomized generic controls.</summary>
        public static bool HasUncustomizedGenericProfile(DcsEditorWorkspaceSnapshot workspace, InventoryHardwareChoice choice)
        {
            ArgumentNullException.ThrowIfNull(workspace);
            ArgumentNullException.ThrowIfNull(choice);
            var device = FindDevice(workspace, choice.Instance.PhysicalGuid);
            var diagram = device is null ? null : workspace.Diagrams.Single(x => x.ProfileId == device.ProfileId);
            return diagram?.GenericCapabilities is not null && diagram.CustomMapping is null;
        }

        /// <summary>Reports whether adding <paramref name="choice"/> with <paramref name="hardware"/> requires importing bundled artwork source.</summary>
        public static bool RequiresArtworkSource(
            DcsEditorWorkspaceSnapshot workspace,
            InventoryHardwareChoice choice,
            WorkspaceHardware hardware)
        {
            ArgumentNullException.ThrowIfNull(workspace);
            ArgumentNullException.ThrowIfNull(choice);
            ArgumentNullException.ThrowIfNull(hardware);
            var exactInputs = DcsInputKey.SamePhysicalInputs(
                hardware.Diagram.Controls.Select(c => c.InputKey),
                choice.Definition.Capabilities.DcsKeys);
            return !exactInputs || (hardware.Diagram.GenericCapabilities is null && HasUncustomizedGenericProfile(workspace, choice));
        }

        /// <summary>Adds scope membership for an inventory device, pinning hardware only when the physical unit is new to the workspace.</summary>
        public static DcsEditorWorkspaceSnapshot AddInventoryMembership(
            DcsEditorWorkspaceSnapshot workspace,
            InventoryHardwareChoice choice,
            AssignmentLayer layer,
            WorkspaceHardware hardware,
            IReadOnlyDictionary<string, string> inventorySources)
        {
            ArgumentNullException.ThrowIfNull(workspace);
            ArgumentNullException.ThrowIfNull(choice);
            ArgumentNullException.ThrowIfNull(hardware);
            ArgumentNullException.ThrowIfNull(inventorySources);
            var existing = FindDevice(workspace, choice.Instance.PhysicalGuid);
            var prepared = existing is null ? PinInventoryHardware(workspace, hardware, inventorySources) : workspace;
            return DcsInventoryHardwareAuthoring.Add(prepared, choice, layer, hardware);
        }

        /// <summary>Adds an inventory device and applies bundled draw.io artwork when the unit is new or uses uncustomized generic controls.</summary>
        public static DcsEditorWorkspaceSnapshot AddInventoryWithArtwork(
            DcsEditorWorkspaceSnapshot workspace,
            InventoryHardwareChoice choice,
            AssignmentLayer layer,
            WorkspaceHardware hardware,
            IReadOnlyDictionary<string, string> inventorySources,
            string drawioSource)
        {
            ArgumentNullException.ThrowIfNull(workspace);
            ArgumentNullException.ThrowIfNull(choice);
            ArgumentNullException.ThrowIfNull(hardware);
            ArgumentNullException.ThrowIfNull(inventorySources);
            ArgumentNullException.ThrowIfNull(drawioSource);
            var existing = FindDevice(workspace, choice.Instance.PhysicalGuid);
            var added = AddInventoryMembership(workspace, choice, layer, GenericHardwareLayout.Create(choice.Definition), inventorySources);
            if (existing is not null && !HasUncustomizedGenericProfile(workspace, choice)) return added;
            var profile = DcsWorkspaceStructureEditor.Describe(added).Devices
                .Single(x => x.PhysicalGuid == choice.Instance.PhysicalGuid && x.Layer == layer);
            return ApplyBundledDrawing(added, profile.ProfileId, choice, hardware, drawioSource);
        }

        /// <summary>Unlinks the active drawing if needed and applies bundled artwork while retaining assignments and physical identity.</summary>
        public static DcsEditorWorkspaceSnapshot ApplyBundledDrawing(
            DcsEditorWorkspaceSnapshot workspace,
            Guid profileId,
            InventoryHardwareChoice choice,
            WorkspaceHardware hardware,
            string drawioSource)
        {
            ArgumentNullException.ThrowIfNull(workspace);
            ArgumentNullException.ThrowIfNull(choice);
            ArgumentNullException.ThrowIfNull(hardware);
            ArgumentNullException.ThrowIfNull(drawioSource);
            var unlinked = EnsureDrawingUnlinked(workspace, profileId);
            var preferredChoice = choice with { Instance = choice.Instance with { PreferredHardwareId = hardware.DeviceId } };
            return DcsInventoryHardwareAuthoring.ApplyDrawing(unlinked, profileId, preferredChoice, hardware, drawioSource);
        }

        /// <summary>Reports whether a custom mapping review has only marker-ID conflicts and can replace the drawing cleanly via inventory choice.</summary>
        public static bool IsMarkerOnlyCustomSwitch(InventoryHardwareChoice? choice, DcsMappingRevisionReview review)
        {
            ArgumentNullException.ThrowIfNull(review);
            return choice is not null
                && review.Conflicts.Count > 0
                && !review.Conflicts.Any(x => x.StartsWith("Native controls differ", StringComparison.Ordinal));
        }

        /// <summary>Applies a reviewed custom mapping revision using marker-only replacement or unlinked adoption.</summary>
        public static DcsEditorWorkspaceSnapshot ApplyCustomDrawing(
            DcsEditorWorkspaceSnapshot workspace,
            Guid profileId,
            InventoryHardwareChoice? choice,
            UserMappingRevision revision,
            bool markerOnlySwitch)
        {
            ArgumentNullException.ThrowIfNull(workspace);
            ArgumentNullException.ThrowIfNull(revision);
            if (markerOnlySwitch && choice is not null)
                return ControllerDrawingCatalog.ReplaceDrawingWithRevision(workspace, profileId, choice, revision);
            return DcsUserMappingAdoption.Apply(EnsureDrawingUnlinked(workspace, profileId), profileId, revision);
        }

        /// <summary>Builds hardware inventory edits that update the preferred global drawing for one physical controller.</summary>
        public static IReadOnlyList<HardwareInventoryEdit> BuildGlobalDefaultEdits(
            IReadOnlyList<HardwareInventoryCandidate> candidates,
            Guid targetPhysicalGuid,
            string? preferredHardwareId)
        {
            ArgumentNullException.ThrowIfNull(candidates);
            return candidates.Select(candidate =>
            {
                var isTarget = candidate.PhysicalGuid == targetPhysicalGuid;
                var existing = candidate.Saved;
                var templates = isTarget
                    ? (preferredHardwareId is null ? Array.Empty<string>() : [preferredHardwareId])
                    : (existing?.TemplateCandidates ?? []);
                return new HardwareInventoryEdit(
                    candidate,
                    existing?.Selected ?? false,
                    existing?.Label ?? candidate.Observed?.Device.Name ?? "",
                    existing?.Role ?? "",
                    false,
                    templates,
                    ReviewMapping: isTarget);
            }).ToArray();
        }
        #endregion END Public

        #region BEGIN private helpers
        private static Dictionary<string, string> CloneSources(DcsEditorWorkspaceSnapshot workspace) =>
            new(workspace.Sources ?? new Dictionary<string, string>(), StringComparer.Ordinal);

        private static DcsWorkspaceDevice? FindDevice(DcsEditorWorkspaceSnapshot workspace, Guid physicalGuid) =>
            DcsWorkspaceStructureEditor.Describe(workspace).Devices
                .FirstOrDefault(x => ResolvePhysicalGuid(x) == physicalGuid);

        private static DcsEditorWorkspaceSnapshot EnsureDrawingUnlinked(DcsEditorWorkspaceSnapshot workspace, Guid profileId)
        {
            var diagram = workspace.Diagrams.Single(x => x.ProfileId == profileId);
            return diagram.DrawingUnlinked
                ? workspace
                : DcsWorkspaceStructureEditor.SetDrawingLinked(workspace, profileId, false);
        }
        #endregion END private helpers
    }
}
