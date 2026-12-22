namespace Heimdall.Application.Games
{
    /// <summary>Result of an atomic simulator container deployment including its automatic backup archive.</summary>
    public sealed record GenericDeployResult(
        string BackupZipPath,
        IReadOnlyList<string> WrittenFiles);
}
