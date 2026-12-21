using Heimdall.Domain.MultiSim;

namespace Heimdall.App.Games
{
    /// <summary>Human-readable controller list item for <see cref="GenericGameWorkspaceWindow"/>.</summary>
    internal sealed record GenericGameDeviceItem(LogicalDevice Device, string Label);
}
