namespace Heimdall.Application.VisualConfig
{
    /// <summary>Functional colors and opacity tokens for assignment callouts, legends and live feedback.</summary>
    public sealed record CalloutVisualConfig(
        string Base,
        string UiBase,
        string UnusedModifier,
        string Unassigned,
        string Inactive,
        double TextOpacity,
        double UnassignedOpacity,
        IReadOnlyList<string> ModuleShifts,
        IReadOnlyList<string> UiShifts);
}
