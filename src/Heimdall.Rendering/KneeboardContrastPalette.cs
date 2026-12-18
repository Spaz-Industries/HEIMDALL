using Heimdall.Application;

namespace Heimdall.Rendering
{
    /// <summary>Brightens low-contrast dark-cockpit callout and legend inks for VR and dark-theme kneeboards.</summary>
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

        internal static KneeboardComposite Apply(KneeboardComposite page, bool darkCockpitContrast)
        {
            if (!darkCockpitContrast) return page;
            var labels = page.Labels.ToDictionary(
                pair => pair.Key,
                pair => (IReadOnlyList<KneeboardLabelVariant>)pair.Value
                    .Select(variant => variant with { Color = Map(variant.Color, true) }).ToArray(),
                StringComparer.Ordinal);
            var legend = page.Legend.Select(entry => entry with { Color = Map(entry.Color, true) }).ToArray();
            return page with { Labels = labels, Legend = legend };
        }
    }
}
