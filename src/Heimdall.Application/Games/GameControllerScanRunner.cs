using Heimdall.Application.Interfaces;

namespace Heimdall.Application.Games
{
    /// <summary>Coordinates guarded controller-input discovery scans with lease admission and stale-scan cancellation.</summary>
    public static class GameControllerScanRunner
    {
        #region BEGIN Public
        /// <summary>Runs one guarded <see cref="WorkspaceActivityKind.Scan"/> discovery pass, discarding results if the workspace is disposed, cancelled, or switched.</summary>
        public static async Task RunAsync(
            GameProfileWorkspaceContextBase context,
            Func<Task<IReadOnlyList<ControllerObservation>>> discoverInputs,
            Action<IReadOnlyList<ControllerObservation>> onCompleted,
            Action<Exception> onError,
            Action? beforeLease = null,
            Action? onStarted = null,
            Action? onFinally = null,
            bool skipWhenBusy = false)
        {
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(discoverInputs);
            ArgumentNullException.ThrowIfNull(onCompleted);
            ArgumentNullException.ThrowIfNull(onError);
            if (context.Disposed || (skipWhenBusy && context.Busy)) return;
            beforeLease?.Invoke();
            if (!context.TryStartActivity(WorkspaceActivityKind.Scan, out var lease).Enabled) return;
            using var scan = lease!;
            try
            {
                onStarted?.Invoke();
                var observations = await discoverInputs();
                if (IsStale(context, scan)) return;
                onCompleted(observations);
            }
            catch (Exception error)
            {
                if (!IsStale(context, scan))
                    onError(error);
            }
            finally
            {
                scan.Dispose();
                if (!context.Disposed)
                    onFinally?.Invoke();
            }
        }
        #endregion END Public

        #region BEGIN private helpers
        private static bool IsStale(GameProfileWorkspaceContextBase context, IWorkspaceActivityLease scan) =>
            context.Disposed || scan.Cancellation.IsCancellationRequested || scan.Identity != context.State.Identity;
        #endregion END private helpers
    }
}
