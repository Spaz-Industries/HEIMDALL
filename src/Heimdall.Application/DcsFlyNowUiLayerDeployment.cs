namespace Heimdall.Application
{
    /// <summary>The active global DCS UI Layer footprint, tracked independently of deployed aircraft modules.</summary>
    /// <param name="SourceModuleId">Optional owning module identity when derived from one module, or null for shared/rig sync.</param>
    /// <param name="Label">Human-readable description captured at deployment (e.g. module or connected-rig name).</param>
    /// <param name="Destination">Original absolute DCS Saved Games instance folder.</param>
    /// <param name="Files">DCS-relative <c>Config/Input/UiLayer/</c> paths owned by this activation.</param>
    /// <param name="Clearing">Whether cleanup must finish before repeat UI Layer deployment.</param>
    public sealed record DcsFlyNowUiLayerDeployment(
        Guid? SourceModuleId,
        string Label,
        string Destination,
        IReadOnlyList<string> Files,
        bool Clearing = false);
}
