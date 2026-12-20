using Heimdall.Application.Games;
using Heimdall.Application.Interfaces;

namespace Heimdall.Tests
{
    /// <summary>Test double exercising GameImportCommandBase contracts.</summary>
    public sealed class ProbeImportCommand(IGameWorkspaceContext context, Action<string> onAccepted)
        : GameImportCommandBase<string, string, string?>(context, new NoWorkspaceInput())
    {
        #region BEGIN Public
        /// <summary>Prepares the test import request.</summary>
        protected override string Prepare(string request) => string.IsNullOrEmpty(request) ? "" : "imported:" + request;

        /// <summary>Runs the test import operation.</summary>
        protected override Task<string?> RunNativeAsync(string prepared, IWorkspaceOperationLease lease) =>
            Task.FromResult(string.IsNullOrEmpty(prepared) ? null : prepared);

        /// <summary>Accepts the test import result.</summary>
        protected override void Accept(string? result, IWorkspaceOperationLease lease) => onAccepted(result ?? "");
        #endregion END Public
    }
}
