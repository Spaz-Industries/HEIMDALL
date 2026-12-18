namespace Heimdall.Application.VisualConfig
{
    /// <summary>Canvas geometry, colors, legend metrics and summary card accents for kneeboard rendering.</summary>
    public sealed record KneeboardVisualConfig(
        int CanvasWidth,
        int CanvasHeight,
        string BackgroundColor,
        string TitleColor,
        string KickerColor,
        string FooterColor,
        string GenericFooterColor,
        string LegendBackgroundColor,
        string LegendBorderColor,
        string LegendHeadingColor,
        string LegendItemColor,
        float LegendX,
        float LegendY,
        float LegendWidth,
        float LegendRowHeight,
        float LegendCornerRadius,
        IReadOnlyDictionary<string, AccentStyleConfig> SummaryAccents,
        string SplitMode = "Single",
        float SplitLandscapeAspectRatio = 1.15f,
        float SplitTopBottomOverlap = 0.04f,
        float SplitLeftRightOverlap = 0.22f,
        bool DarkCockpitContrast = false,
        IReadOnlyDictionary<string, KneeboardReadabilityOverride>? DeviceOverrides = null,
        IReadOnlyDictionary<string, ModuleKneeboardOverride>? ModuleOverrides = null,
        IReadOnlyDictionary<string, ControlReadabilityOverride>? ControlOverrides = null);
}
