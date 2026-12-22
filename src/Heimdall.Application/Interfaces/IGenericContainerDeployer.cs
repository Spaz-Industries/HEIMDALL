using Heimdall.Application.Games;
using Heimdall.Domain.MultiSim;

namespace Heimdall.Application.Interfaces
{
    /// <summary>Optional backend capability enabling turn-key in-place deployment into existing simulator profile containers with automatic backup and restore.</summary>
    public interface IGenericContainerDeployer
    {
        #region BEGIN Public
        /// <summary>Gets the folder-picker dialog title for deployment.</summary>
        string DeployDialogTitle { get; }

        /// <summary>Gets the default simulator profile container directory when present on disk, or null.</summary>
        string? DefaultDeployFolder { get; }

        /// <summary>Gets the process name (without .exe) that must be closed before deploying.</summary>
        string RunningProcessName { get; }

        /// <summary>Scans <paramref name="targetFolder"/> and plans in-place updates for each controller in <paramref name="profile"/>.</summary>
        GenericDeployPlan PlanDeployment(ProfileDocument profile, string targetFolder);

        /// <summary>Creates a timestamped ZIP backup in <paramref name="backupRootFolder"/> and writes all matched container files atomically.</summary>
        GenericDeployResult ExecuteDeployment(GenericDeployPlan plan, string backupRootFolder);

        /// <summary>Restores container files from a previously created backup ZIP archive into <paramref name="targetFolder"/>.</summary>
        void RestoreBackup(string backupZipPath, string targetFolder);
        #endregion END Public
    }
}
