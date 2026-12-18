using Heimdall.Application;
using Heimdall.Application.Games;
using Heimdall.EliteDangerous;
using Heimdall.TestSupport;
using Xunit;

namespace Heimdall.Tests
{
    /// <summary>Verifies guarded controller-input scan admission, stale-scan cancellation, error filtering, and cleanup.</summary>
    public sealed class GameControllerScanRunnerTests
    {
        #region BEGIN Public
        /// <summary>Completed scans deliver observations and invoke cleanup hooks when the workspace identity stays active.</summary>
        [Fact]
        public async Task RunAsync_delivers_observations_and_runs_lifecycle_hooks_when_active()
        {
            using var issuer = new OwnerLicenseTestIssuer();
            using var context = new ProfileWorkspaceContextProbe();
            context.Session = Open(issuer.Policy);
            var events = new List<string>();
            IReadOnlyList<ControllerObservation>? received = null;

            await GameControllerScanRunner.RunAsync(
                context,
                () =>
                {
                    Assert.True(context.Scanning);
                    return Task.FromResult<IReadOnlyList<ControllerObservation>>([]);
                },
                observations => { received = observations; events.Add("completed"); },
                _ => events.Add("error"),
                beforeLease: () => events.Add("before"),
                onStarted: () => events.Add("started"),
                onFinally: () => events.Add("finally"));

            Assert.NotNull(received);
            Assert.False(context.Scanning);
            Assert.Equal(["before", "started", "completed", "finally"], events);
        }

        /// <summary>Disposed or busy workspaces skip scan execution before acquiring a lease.</summary>
        [Fact]
        public async Task RunAsync_skips_when_disposed_or_busy()
        {
            using var issuer = new OwnerLicenseTestIssuer();
            var context = new ProfileWorkspaceContextProbe();
            context.Session = Open(issuer.Policy);
            var ran = false;

            await context.RunOperationAsync(WorkspaceOperationKind.Save, async _ =>
            {
                await GameControllerScanRunner.RunAsync(
                    context,
                    () => { ran = true; return Task.FromResult<IReadOnlyList<ControllerObservation>>([]); },
                    _ => ran = true,
                    _ => ran = true,
                    skipWhenBusy: true);
                return new(WorkspaceOperationOutcome.Applied, "");
            }, default);
            Assert.False(ran);

            context.Dispose();
            await GameControllerScanRunner.RunAsync(
                context,
                () => { ran = true; return Task.FromResult<IReadOnlyList<ControllerObservation>>([]); },
                _ => ran = true,
                _ => ran = true);
            Assert.False(ran);
        }

        /// <summary>Replacing the session or stopping the activity mid-scan suppresses stale completion and stale errors.</summary>
        [Fact]
        public async Task RunAsync_suppresses_stale_results_and_errors_after_session_switch_or_cancel()
        {
            using var issuer = new OwnerLicenseTestIssuer();
            using var context = new ProfileWorkspaceContextProbe();
            context.Session = Open(issuer.Policy);
            var completed = false;
            var errored = false;
            var finallyCount = 0;

            var gate = new TaskCompletionSource<IReadOnlyList<ControllerObservation>>();
            var scanTask = GameControllerScanRunner.RunAsync(
                context,
                () => gate.Task,
                _ => completed = true,
                _ => errored = true,
                onFinally: () => finallyCount++);

            context.StopActivity();
            context.Session = Open(issuer.Policy);
            gate.SetResult([]);
            await scanTask;
            Assert.False(completed);
            Assert.False(errored);
            Assert.Equal(1, finallyCount);

            var failGate = new TaskCompletionSource<IReadOnlyList<ControllerObservation>>();
            var cancelTask = GameControllerScanRunner.RunAsync(
                context,
                () => failGate.Task,
                _ => completed = true,
                _ => errored = true,
                onFinally: () => finallyCount++);

            context.StopActivity();
            failGate.SetException(new InvalidOperationException("cancelled scan"));
            await cancelTask;
            Assert.False(completed);
            Assert.False(errored);
            Assert.Equal(2, finallyCount);
        }

        /// <summary>Active-scan exceptions are routed to the error handler and still release the scan lease.</summary>
        [Fact]
        public async Task RunAsync_reports_active_errors_and_releases_lease()
        {
            using var issuer = new OwnerLicenseTestIssuer();
            using var context = new ProfileWorkspaceContextProbe();
            context.Session = Open(issuer.Policy);
            Exception? captured = null;
            var finallyCalled = false;

            await GameControllerScanRunner.RunAsync(
                context,
                () => Task.FromException<IReadOnlyList<ControllerObservation>>(new IOException("device offline")),
                _ => Assert.Fail("Should not complete on error"),
                error => captured = error,
                onFinally: () => finallyCalled = true);

            Assert.IsType<IOException>(captured);
            Assert.True(finallyCalled);
            Assert.False(context.Scanning);
        }

        /// <summary>When an exclusive activity already blocks scan admission, the scan exits cleanly without invoking hooks.</summary>
        [Fact]
        public async Task RunAsync_exits_when_scan_admission_is_blocked()
        {
            using var issuer = new OwnerLicenseTestIssuer();
            using var context = new ProfileWorkspaceContextProbe();
            context.Session = Open(issuer.Policy);
            Assert.True(context.TryStartActivity(WorkspaceActivityKind.Test, out var testLease).Enabled);
            using var activeTest = testLease;
            var started = false;

            await GameControllerScanRunner.RunAsync(
                context,
                () => { started = true; return Task.FromResult<IReadOnlyList<ControllerObservation>>([]); },
                _ => started = true,
                _ => started = true,
                onStarted: () => started = true);

            Assert.False(started);
        }
        #endregion END Public

        #region BEGIN private helpers
        private static GameProfileSession Open(EditionPolicy policy)
        {
            var backend = new EliteDangerousProfileBackend();
            var profile = backend.Import("controls", new Dictionary<string, string> { ["controls.binds"] = "<Root PresetName=\"Test\" MajorVersion=\"4\" MinorVersion=\"0\" />" });
            return new(backend, new(1, Guid.NewGuid(), "Native", profile, new()), policy, [], () => []);
        }
        #endregion END private helpers
    }
}
