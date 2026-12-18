namespace Heimdall.Application.VisualConfig
{
    /// <summary>Module-scoped kneeboard readability overrides with optional per-device and per-control refinements.</summary>
    public sealed record ModuleKneeboardOverride(
        string? SplitMode = null,
        float? SplitLandscapeAspectRatio = null,
        float? SplitTopBottomOverlap = null,
        float? SplitLeftRightOverlap = null,
        bool? DarkCockpitContrast = null,
        IReadOnlyDictionary<string, KneeboardReadabilityOverride>? Devices = null,
        IReadOnlyDictionary<string, ControlReadabilityOverride>? Controls = null);
}
