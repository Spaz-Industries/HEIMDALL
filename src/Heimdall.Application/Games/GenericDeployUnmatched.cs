namespace Heimdall.Application.Games
{
    /// <summary>One controller that could not be matched to an existing simulator profile container.</summary>
    public sealed record GenericDeployUnmatched(
        string ControllerName,
        string LogicalId,
        string Reason);
}
