namespace Heimdall.Application.VisualConfig
{
    /// <summary>Application-wide theme defaults and readability bounds.</summary>
    public sealed record UiAppearanceVisualConfig(
        string DefaultTheme,
        string FreeEditionTheme,
        double MaxPhotoOpacity,
        double MinimumContrastRatio,
        double DefaultControlOpacity,
        double DefaultPanelOpacity,
        double DefaultArtworkOpacity);
}
