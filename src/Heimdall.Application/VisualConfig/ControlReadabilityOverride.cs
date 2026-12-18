namespace Heimdall.Application.VisualConfig
{
    /// <summary>Optional per-control readability overrides for a specific callout or input key.</summary>
    public sealed record ControlReadabilityOverride(
        float? FontSize = null,
        float? MinFontSize = null,
        string? Color = null,
        bool? DarkCockpitContrast = null);
}
