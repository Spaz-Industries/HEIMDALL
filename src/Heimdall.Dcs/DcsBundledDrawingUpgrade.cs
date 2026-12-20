using Heimdall.Application;

namespace Heimdall.Dcs
{
    /// <summary>Refreshes saved non-custom bundled controller diagrams when bundled SharedAssets artwork changes.</summary>
    public static class DcsBundledDrawingUpgrade
    {
        #region BEGIN Public
        /// <summary>Upgrades stale bundled controller diagrams in a saved workspace while preserving custom mappings, generic layouts, and unlinked drawings.</summary>
        /// <param name="snapshot">Saved module editor workspace snapshot.</param>
        /// <param name="bundledHardware">Current verified bundled hardware catalog entries.</param>
        /// <returns>The original snapshot when no diagram changed, otherwise an updated immutable snapshot.</returns>
        public static DcsEditorWorkspaceSnapshot Apply(
            DcsEditorWorkspaceSnapshot snapshot,
            IReadOnlyList<WorkspaceHardware> bundledHardware)
        {
            ArgumentNullException.ThrowIfNull(snapshot);
            ArgumentNullException.ThrowIfNull(bundledHardware);
            if (bundledHardware.Count == 0 || snapshot.Diagrams.Count == 0)
                return snapshot;

            var bundledByDeviceId = bundledHardware
                .Where(x => x.Diagram.GenericCapabilities is null && !string.IsNullOrWhiteSpace(x.Diagram.Svg))
                .GroupBy(x => x.DeviceId, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
            if (bundledByDeviceId.Count == 0)
                return snapshot;

            var profilesById = snapshot.Configuration.Profiles.ToDictionary(x => x.Id);
            var changed = false;
            var diagrams = new UiLayerDiagram[snapshot.Diagrams.Count];
            for (var index = 0; index < snapshot.Diagrams.Count; index++)
            {
                var diagram = snapshot.Diagrams[index];
                diagrams[index] = diagram;
                if (diagram.DrawingUnlinked || diagram.GenericCapabilities is not null)
                    continue;
                if (diagram.CustomMapping is { } custom &&
                    !string.Equals(custom.ApplicationVersion, "bundled-artwork", StringComparison.Ordinal))
                    continue;
                if (!profilesById.TryGetValue(diagram.ProfileId, out var profile) ||
                    !bundledByDeviceId.TryGetValue(profile.DeviceId, out var bundled))
                    continue;

                var target = bundled.Diagram;
                if (string.Equals(diagram.Svg, target.Svg, StringComparison.Ordinal) &&
                    diagram.Width == target.Width &&
                    diagram.Height == target.Height &&
                    diagram.CustomMapping is null)
                    continue;

                diagrams[index] = diagram with
                {
                    Path = target.Path,
                    Svg = target.Svg,
                    Width = target.Width,
                    Height = target.Height,
                    Controls = target.Controls,
                    CustomMapping = null
                };
                changed = true;
            }

            return changed ? snapshot with { Diagrams = diagrams } : snapshot;
        }
        #endregion END Public
    }
}
