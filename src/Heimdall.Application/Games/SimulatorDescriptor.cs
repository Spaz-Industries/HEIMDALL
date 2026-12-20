namespace Heimdall.Application.Games
{
    /// <summary>Declarative metadata for one simulator supported by HEIMDALL.</summary>
    /// <param name="BackendId">Stable persisted backend identifier (e.g. "dcs", "elite-dangerous", "msfs-2020").</param>
    /// <param name="DisplayName">User-facing simulator title.</param>
    /// <param name="TraceComponent">Short component tag emitted by performance tracing.</param>
    /// <param name="TypePrefix">Owning C# type-name prefix used to infer <paramref name="TraceComponent"/>.</param>
    /// <param name="WorkspaceWindowKey">Stable appearance target key for the simulator's workspace window.</param>
    /// <param name="WorkspaceWindowTitle">User-facing appearance target label for the simulator's workspace window.</param>
    /// <param name="PickerIndex">Stable zero-based index in the shell game switcher, or -1 if unlisted.</param>
    /// <param name="RequiresNativeHardwareLinks">Whether saved hardware links require non-empty product GUIDs and distinct physical instances.</param>
    /// <param name="CardSubtitle">Short descriptive subtitle shown on the game selection tile.</param>
    /// <param name="CardActionLabel">Action prompt shown at the bottom of the game selection tile.</param>
    public sealed record SimulatorDescriptor(
        string BackendId,
        string DisplayName,
        string TraceComponent,
        string TypePrefix,
        string WorkspaceWindowKey,
        string WorkspaceWindowTitle,
        int PickerIndex = -1,
        bool RequiresNativeHardwareLinks = false,
        string CardSubtitle = "Controls profile",
        string CardActionLabel = "Select controls profile →");
}
