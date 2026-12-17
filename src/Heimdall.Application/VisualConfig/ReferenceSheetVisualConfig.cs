namespace Heimdall.Application.VisualConfig
{
    /// <summary>Paper catalog, layout spacing and page limits for PDF/PNG reference sheets.</summary>
    public sealed record ReferenceSheetVisualConfig(
        float Margin,
        float HeaderLineHeight,
        float RowLineHeight,
        int MaxPages,
        float LeftColumnRatio,
        float RightColumnRatio,
        IReadOnlyDictionary<string, PaperSizeConfig> Papers);
}
