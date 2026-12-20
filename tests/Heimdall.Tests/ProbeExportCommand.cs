using Heimdall.Application;
using Heimdall.Application.Games;
using Heimdall.Application.Interfaces;

namespace Heimdall.Tests
{
    /// <summary>Test double exercising GameExportCommandBase contracts.</summary>
    public sealed class ProbeExportCommand(GameProfileWorkspaceContextBase context, Action<ProfileCommandReceipt> onAccepted)
        : GameExportCommandBase<string, string>(context, new NoWorkspaceInput())
    {
        #region BEGIN Public
        /// <summary>Prepares the test export request.</summary>
        protected override string Prepare(string request) => string.IsNullOrEmpty(request) ? "" : "exported:" + request;

        /// <summary>Runs the test export operation.</summary>
        protected override Task<ProfileCommandReceipt> RunNativeAsync(string prepared, IWorkspaceOperationLease lease) =>
            Task.FromResult(string.IsNullOrEmpty(prepared)
                ? new ProfileCommandReceipt(ProfileCommandOutcome.Cancelled, "cancelled")
                : new ProfileCommandReceipt(ProfileCommandOutcome.Succeeded, prepared, prepared));

        /// <summary>Accepts the test export receipt.</summary>
        protected override void Accept(ProfileCommandReceipt result, IWorkspaceOperationLease lease) => onAccepted(result);
        #endregion END Public
    }
}
