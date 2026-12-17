namespace Heimdall.Application.VisualConfig
{
    /// <summary>Single declarative, immutable visual and output-rendering configuration root.</summary>
    public sealed record HeimdallVisualConfig(
        int SchemaVersion,
        CalloutVisualConfig Callouts,
        TypographyVisualConfig Typography,
        KneeboardVisualConfig Kneeboard,
        ReferenceSheetVisualConfig ReferenceSheet,
        UiAppearanceVisualConfig UiAppearance);
}
