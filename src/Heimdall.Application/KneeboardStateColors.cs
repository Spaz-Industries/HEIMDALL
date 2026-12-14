namespace Heimdall.Application
{
    /// <summary>Shares functional colors between assignment callouts, live feedback and modifier legends.</summary>
    public static class KneeboardStateColors
    {
        #region BEGIN Public
        /// <summary>Opaque paper background for exported reference callouts.</summary>
        public const string ReferenceBackground = "#ffffff";
        /// <summary>High-contrast functional text on reference sheets; state colors remain on callout stripes.</summary>
        public const string ReferenceText = "#111827";
        /// <summary>Blue identifies unmodified aircraft assignments independently of the UI skin.</summary>
        public const string Base = "#007ACC";
        /// <summary>Cyan identifies unmodified UI Layer assignments.</summary>
        public const string UiBase = "#0891b2";
        /// <summary>Neutral ink identifies an unused modifier without inventing a shift palette slot.</summary>
        public const string UnusedModifier = "#94a3b8";
        /// <summary>Muted neutral ink identifies an unassigned editor hint, independently of assignment scope.</summary>
        public const string Unassigned = "#78818e";
        /// <summary>Muted ink for an assigned variant that is inactive during live input testing.</summary>
        public const string Inactive = "#78818e";
        /// <summary>Opacity of assigned callout lettering in editors and rendered artwork.</summary>
        public const double TextOpacity = 1.0;
        /// <summary>Additional dimming for unassigned editor hints; exports contain no such hints.</summary>
        public const double UnassignedOpacity = 0.55;
        /// <summary>Ordered aircraft shift colors, shared by projections, legends and live feedback.</summary>
        public static IReadOnlyList<string> ModuleShifts { get; } = Array.AsReadOnly(new[]
            { "#dc2626", "#ea580c", "#c026d3", "#16a34a", "#9333ea" });
        /// <summary>Ordered UI Layer shift colors, shared by projections, legends and live feedback.</summary>
        public static IReadOnlyList<string> UiShifts { get; } = Array.AsReadOnly(new[]
            { "#7c3aed", "#be185d", "#0f766e" });
        /// <summary>Resolves live/editor ink while preserving the shared color of UI and shifted variants.</summary>
        public static string Resolve(AssignmentLayer layer, string chord, string variantColor)
        {
            ArgumentNullException.ThrowIfNull(chord);
            ArgumentException.ThrowIfNullOrWhiteSpace(variantColor);
            return layer == AssignmentLayer.Module && chord.Length == 0 ? Base : variantColor;
        }
        #endregion END Public
    }
}
