namespace Heimdall.Application.Games
{
    /// <summary>One controller matched to an existing simulator profile container file for in-place deployment.</summary>
    public sealed record GenericDeployMatch(
        string ControllerName,
        string LogicalId,
        string TargetFilePath,
        string ExistingFriendlyName,
        string XmlPayload);
}
