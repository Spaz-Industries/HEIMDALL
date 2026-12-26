using Heimdall.Application;

namespace Heimdall.Infrastructure
{
    /// <summary>A durable copy intent with rollback bytes written before any DCS files change.</summary>
    /// <param name="Active">Legacy single-module candidate or completed active deployment.</param>
    /// <param name="Previous">Legacy single-module activation to restore after an interrupted copy.</param>
    /// <param name="BackupFolder">Operation directory below the configured backup root.</param>
    /// <param name="ReplacedFiles">Files in this copy/delete attempt; existing ones have rollback backups.</param>
    /// <param name="Writing">Whether copying/deleting has not yet committed.</param>
    /// <param name="State">Two-layer multi-module deployment state (v2), or null for legacy v1 journals.</param>
    /// <param name="PreviousState">Two-layer state to restore after an interrupted v2 operation.</param>
    internal sealed record DcsFlyNowJournal(
        DcsFlyNowDeployment? Active,
        DcsFlyNowDeployment? Previous,
        string BackupFolder,
        IReadOnlyDictionary<string, bool> ReplacedFiles,
        bool Writing,
        DcsFlyNowState? State = null,
        DcsFlyNowState? PreviousState = null);
}
