using Heimdall.Application;
using Heimdall.Domain;

namespace Heimdall.Dcs
{
    /// <summary>Builds the unified controller drawing option list and resolves the active drawing across global default, bundled, custom, and generic sources.</summary>
    public static class ControllerDrawingCatalog
    {
        #region BEGIN Public
        /// <summary>Builds ordered drawing choices for one module controller from inventory defaults, compatible bundled drawings, custom revisions, and generic controls.</summary>
        public static IReadOnlyList<ControllerDrawingOption> Build(
            InventoryHardwareChoice? inventoryChoice,
            IReadOnlyList<WorkspaceHardware> bundledHardware,
            IReadOnlyDictionary<string, string> hardwareSources,
            IReadOnlyList<UserMappingRevision> customRevisions)
        {
            ArgumentNullException.ThrowIfNull(bundledHardware);
            ArgumentNullException.ThrowIfNull(hardwareSources);
            ArgumentNullException.ThrowIfNull(customRevisions);

            var options = new List<ControllerDrawingOption>();
            WorkspaceHardware? sharedDefault = null;
            if (inventoryChoice is not null)
            {
                sharedDefault = DcsInventoryHardwareAuthoring.SharedDrawing(inventoryChoice, bundledHardware, hardwareSources);
                var defaultName = sharedDefault is not null ? sharedDefault.Label : "Generic controls (no artwork)";
                options.Add(new(
                    ControllerDrawingOptionKind.GlobalDefault,
                    "global:" + (sharedDefault?.DeviceId ?? "generic"),
                    $"Use global default ({defaultName})",
                    sharedDefault));

                var compatible = DcsInventoryHardwareAuthoring.Drawings(bundledHardware, inventoryChoice)
                    .Concat(sharedDefault is null ? [] : [sharedDefault])
                    .DistinctBy(x => x.DeviceId, StringComparer.Ordinal)
                    .OrderBy(x => x.Label, StringComparer.Ordinal);
                foreach (var hardware in compatible)
                    options.Add(new(ControllerDrawingOptionKind.Bundled, "bundled:" + hardware.DeviceId, "[Bundled] " + hardware.Label, hardware));
            }
            else
            {
                foreach (var hardware in bundledHardware
                    .Where(x => x.Diagram.GenericCapabilities is null)
                    .DistinctBy(x => x.DeviceId, StringComparer.Ordinal)
                    .OrderBy(x => x.Label, StringComparer.Ordinal))
                    options.Add(new(ControllerDrawingOptionKind.Bundled, "bundled:" + hardware.DeviceId, "[Bundled] " + hardware.Label, hardware));
            }

            foreach (var revision in customRevisions
                .Where(x => !IsBundledArtworkRevision(x))
                .DistinctBy(x => x.Id, StringComparer.Ordinal)
                .OrderBy(x => x.Title, StringComparer.Ordinal))
                options.Add(new(ControllerDrawingOptionKind.Custom, "custom:" + revision.Id, "[Custom] " + revision.Title, CustomRevision: revision));

            if (inventoryChoice is not null)
            {
                var generic = GenericHardwareLayout.Create(inventoryChoice.Definition) with { Label = "Generic controls (no artwork)" };
                options.Add(new(ControllerDrawingOptionKind.Generic, "generic:" + generic.DeviceId, "[Generic] Controls only (no artwork)", generic));
            }

            return options;
        }

        /// <summary>Finds the option matching the controller's currently active diagram, or null if unlinked/unmatched.</summary>
        public static ControllerDrawingOption? FindActive(
            IReadOnlyList<ControllerDrawingOption> options,
            UiLayerDiagram? diagram,
            string? currentDeviceId)
        {
            ArgumentNullException.ThrowIfNull(options);
            if (diagram is null || diagram.DrawingUnlinked) return null;
            if (diagram.CustomMapping is { } custom && !IsBundledArtworkRevision(custom))
                return options.FirstOrDefault(x => x.Kind == ControllerDrawingOptionKind.Custom &&
                    string.Equals(x.CustomRevision?.Id, custom.Id, StringComparison.Ordinal));
            if (diagram.GenericCapabilities is not null && diagram.CustomMapping is null)
                return options.FirstOrDefault(x => x.Kind == ControllerDrawingOptionKind.Generic);
            if (!string.IsNullOrWhiteSpace(currentDeviceId))
                return options.FirstOrDefault(x => x.Kind == ControllerDrawingOptionKind.Bundled &&
                    string.Equals(x.BundledHardware?.DeviceId, currentDeviceId, StringComparison.Ordinal));
            return null;
        }

        /// <summary>Reports whether an option represents the same drawing already active on the controller.</summary>
        public static bool IsAlreadyActive(
            ControllerDrawingOption option,
            UiLayerDiagram? diagram,
            string? currentDeviceId)
        {
            ArgumentNullException.ThrowIfNull(option);
            if (diagram is null || diagram.DrawingUnlinked) return false;
            return option.Kind switch
            {
                ControllerDrawingOptionKind.GlobalDefault => option.BundledHardware is { } bundled
                    ? MatchesBundled(diagram, currentDeviceId, bundled)
                    : diagram.GenericCapabilities is not null && diagram.CustomMapping is null,
                ControllerDrawingOptionKind.Bundled => option.BundledHardware is { } hw && MatchesBundled(diagram, currentDeviceId, hw),
                ControllerDrawingOptionKind.Custom => diagram.CustomMapping is { } active &&
                    !IsBundledArtworkRevision(active) &&
                    string.Equals(active.Id, option.CustomRevision?.Id, StringComparison.Ordinal),
                ControllerDrawingOptionKind.Generic => diagram.GenericCapabilities is not null && diagram.CustomMapping is null,
                _ => false
            };
        }

        /// <summary>Replaces a controller's diagram with generated generic controls while retaining profile identity and assignments.</summary>
        public static DcsEditorWorkspaceSnapshot ApplyGeneric(
            DcsEditorWorkspaceSnapshot workspace,
            Guid profileId,
            InventoryHardwareChoice choice)
        {
            ArgumentNullException.ThrowIfNull(workspace);
            ArgumentNullException.ThrowIfNull(choice);
            var generic = GenericHardwareLayout.Create(choice.Definition);
            var configuration = workspace.Configuration;
            var profiles = configuration.Profiles.Select(profile => profile.Id == profileId
                ? new DcsDeviceProfile(profile.Id, generic.DeviceId, profile.Instance, profile.Role, profile.SourceName) : profile).ToArray();
            var diagrams = workspace.Diagrams.Select(diagram => diagram.ProfileId == profileId
                ? generic.Diagram with { ProfileId = profileId, DrawingUnlinked = false } : diagram).ToArray();
            return workspace with
            {
                Configuration = new(configuration.Module, profiles, configuration.Modifiers, configuration.Bindings, configuration.Provenance),
                Diagrams = diagrams
            };
        }

        /// <summary>Switches a controller to a different verified drawing revision for the same physical capabilities, preserving assignments, labels, and history.</summary>
        public static DcsEditorWorkspaceSnapshot ReplaceDrawingWithRevision(
            DcsEditorWorkspaceSnapshot workspace,
            Guid profileId,
            InventoryHardwareChoice choice,
            UserMappingRevision revision)
        {
            ArgumentNullException.ThrowIfNull(workspace);
            ArgumentNullException.ThrowIfNull(choice);
            ArgumentNullException.ThrowIfNull(revision);
            DrawioMappingImporter.Validate(revision);

            var current = workspace.Diagrams.Single(x => x.ProfileId == profileId);
            var previousHistory = (current.MappingHistory ?? [])
                .Concat(current.CustomMapping is { } previous ? [previous] : [])
                .Where(x => !string.Equals(x.Id, revision.Id, StringComparison.Ordinal))
                .DistinctBy(x => x.Id, StringComparer.Ordinal)
                .ToArray();
            var labelsByInput = current.Controls
                .GroupBy(x => revision.Definition.Capabilities.DcsKeys
                    .FirstOrDefault(key => DcsInputKey.SamePhysicalInput(key, x.InputKey)) ?? x.InputKey, StringComparer.Ordinal)
                .ToDictionary(x => x.Key, x => x.OrderBy(y => y.Control.EndsWith("-shifted", StringComparison.Ordinal)).First().Label, StringComparer.Ordinal);

            var generic = GenericHardwareLayout.Create(choice.Definition, labelsByInput).Diagram with
            {
                ProfileId = profileId,
                DrawingUnlinked = true
            };
            var baseline = workspace with
            {
                Diagrams = workspace.Diagrams.Select(d => d.ProfileId == profileId ? generic : d).ToArray()
            };
            var applied = DcsUserMappingAdoption.Apply(baseline, profileId, revision);
            if (previousHistory.Length == 0) return applied;
            var updatedDiagram = applied.Diagrams.Single(x => x.ProfileId == profileId) with
            {
                MappingHistory = previousHistory
            };
            DcsUserMappingAdoption.Validate(updatedDiagram);
            return applied with
            {
                Diagrams = applied.Diagrams.Select(d => d.ProfileId == profileId ? updatedDiagram : d).ToArray()
            };
        }
        #endregion END Public

        #region BEGIN private helpers
        private static bool IsBundledArtworkRevision(UserMappingRevision revision) =>
            string.Equals(revision.ApplicationVersion, "bundled-artwork", StringComparison.Ordinal);

        private static bool MatchesBundled(UiLayerDiagram diagram, string? currentDeviceId, WorkspaceHardware target) =>
            (diagram.CustomMapping is null || IsBundledArtworkRevision(diagram.CustomMapping)) &&
            diagram.GenericCapabilities is null &&
            string.Equals(currentDeviceId, target.DeviceId, StringComparison.Ordinal) &&
            (string.IsNullOrWhiteSpace(target.Diagram.Svg) || string.Equals(diagram.Svg, target.Diagram.Svg, StringComparison.Ordinal));
        #endregion END private helpers
    }
}
