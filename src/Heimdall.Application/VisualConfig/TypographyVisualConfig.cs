namespace Heimdall.Application.VisualConfig
{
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
}
