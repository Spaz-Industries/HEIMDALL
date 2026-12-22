namespace Heimdall.Application.Games
{
    /// <summary>Reviewed deployment plan mapping workspace controllers to existing simulator container files.</summary>
    public sealed record GenericDeployPlan(
        string TargetFolder,
        IReadOnlyList<GenericDeployMatch> Matched,
        IReadOnlyList<GenericDeployUnmatched> Unmatched);
}
