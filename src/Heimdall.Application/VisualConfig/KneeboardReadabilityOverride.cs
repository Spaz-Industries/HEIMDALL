namespace Heimdall.Application.VisualConfig
{
    /// <summary>Partial kneeboard readability overrides applicable at global-device or module+device scope.</summary>
    public sealed record KneeboardReadabilityOverride(
        string? SplitMode = null,
        float? SplitLandscapeAspectRatio = null,
        float? SplitTopBottomOverlap = null,
        float? SplitLeftRightOverlap = null,
        bool? DarkCockpitContrast = null,
        IReadOnlyDictionary<string, ControlReadabilityOverride>? Controls = null);
}
