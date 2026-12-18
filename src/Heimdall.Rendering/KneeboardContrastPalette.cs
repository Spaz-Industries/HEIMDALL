using Heimdall.Application;
using Heimdall.Application.VisualConfig;

namespace Heimdall.Rendering
{
    /// <summary>Applies dark-cockpit contrast brightening and per-control color overrides to kneeboard composites.</summary>
    internal static class KneeboardContrastPalette
    {
        private static readonly Dictionary<string, string> DarkCockpitMap = new(StringComparer.OrdinalIgnoreCase)
        {
            ["#007ACC"] = "#66d9ff",
            ["#0891b2"] = "#38e8ff",
            ["#dc2626"] = "#ff6b6b",
            ["#ea580c"] = "#ffb347",
            ["#c026d3"] = "#f08cff",
            ["#16a34a"] = "#5fda91",
            ["#9333ea"] = "#dfa6ff",
            ["#7c3aed"] = "#dfa6ff",
            ["#be185d"] = "#ff75b5",
            ["#0f766e"] = "#4de8d8"
        };

        internal static string Map(string color, bool darkCockpitContrast) =>
            darkCockpitContrast && DarkCockpitMap.TryGetValue(color, out var bright) ? bright : color;

        internal static KneeboardComposite ApplyScoped(
            KneeboardComposite page,
            UiLayerDiagram diagram,
            HeimdallVisualConfig config,
            string? deviceId = null,
            string? moduleId = null)
        {
            var effectiveDevice = deviceId ?? diagram.Device;
            var defaultContrast = config.Kneeboard.DarkCockpitContrast;
            var inputKeys = diagram.Controls
                .GroupBy(c => c.Control, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.First().InputKey, StringComparer.Ordinal);

            var labels = page.Labels.ToDictionary(
                pair => pair.Key,
                pair => ApplyControlVariants(pair.Key, pair.Value, inputKeys, config, effectiveDevice, moduleId, defaultContrast),
                StringComparer.Ordinal);
            var legend = defaultContrast
                ? page.Legend.Select(entry => entry with { Color = Map(entry.Color, true) }).ToArray()
                : page.Legend;
            return page with { Labels = labels, Legend = legend };
        }

        private static IReadOnlyList<KneeboardLabelVariant> ApplyControlVariants(
            string controlId,
            IReadOnlyList<KneeboardLabelVariant> variants,
            Dictionary<string, string> inputKeys,
            HeimdallVisualConfig config,
            string? deviceId,
            string? moduleId,
            bool defaultContrast)
        {
            inputKeys.TryGetValue(controlId, out var inputKey);
            var controlOverride = KneeboardReadabilityResolver.ResolveControl(config, controlId, inputKey, deviceId, moduleId);
            var contrast = controlOverride.DarkCockpitContrast ?? defaultContrast;
            if (controlOverride.Color is null && !contrast)
                return variants;
            return variants.Select(variant => variant with
            {
                Color = controlOverride.Color ?? Map(variant.Color, contrast)
            }).ToArray();
        }
    }
}
