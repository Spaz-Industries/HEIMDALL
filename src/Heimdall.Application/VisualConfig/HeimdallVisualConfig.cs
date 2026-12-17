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

    /// <summary>Pinned rendering font resources, SVG family aliases and role-based typography sizes.</summary>
    public sealed record TypographyVisualConfig(
        string BoldFontResource,
        string RegularFontResource,
        IReadOnlyList<string> SvgFamilyAliases,
        float KneeboardTitleSize,
        float KneeboardKickerSize,
        float KneeboardFooterSize,
        float KneeboardLegendHeadingSize,
        float KneeboardLegendItemSize,
        float GenericTitleSize,
        float GenericBodySize,
        float CalloutMinSize,
        float CalloutMaxSize,
        float CalloutFallbackSize,
        float ReferenceHeadingSize,
        float ReferenceBodySize);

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
        IReadOnlyDictionary<string, AccentStyleConfig> SummaryAccents);

    /// <summary>Fill and stroke color pair for a named summary card accent.</summary>
    public sealed record AccentStyleConfig(string Fill, string Stroke);

    /// <summary>Paper catalog, layout spacing and page limits for PDF/PNG reference sheets.</summary>
    public sealed record ReferenceSheetVisualConfig(
        float Margin,
        float HeaderLineHeight,
        float RowLineHeight,
        int MaxPages,
        float LeftColumnRatio,
        float RightColumnRatio,
        IReadOnlyDictionary<string, PaperSizeConfig> Papers);

    /// <summary>Portrait paper dimensions in typographic points.</summary>
    public sealed record PaperSizeConfig(float Width, float Height);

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
