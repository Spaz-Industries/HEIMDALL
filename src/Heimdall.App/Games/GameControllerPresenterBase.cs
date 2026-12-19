using Heimdall.Application;
using Heimdall.Application.Games;

namespace Heimdall.App.Games
{
    /// <summary>Shares live-input/identification lifecycle, guarded input scans, and refresh suppression across multi-sim controller presenters.</summary>
    internal abstract class GameControllerPresenterBase(GameProfileAppWorkspaceContextBase context) : IDisposable
    {
        private bool _observingInputState;
        #region BEGIN Public
        /// <summary>Gets the shared live input feedback presenter.</summary>
        internal HardwareInputFeedback Input { get; private set; } = null!;
        /// <summary>Gets the optional controller identification coordinator.</summary>
        protected GameControllerIdentification? IdentificationCore { get; private set; }
        /// <summary>Gets whether this presenter has been disposed.</summary>
        protected bool IsDisposed { get; private set; }
        /// <summary>Gets whether live input testing or controller identification is currently active.</summary>
        protected bool IsLiveInputRunning => (IdentificationCore?.Running ?? false) || (Input?.Running ?? false);
        /// <summary>Stops both live input testing and controller identification if running.</summary>
        internal void StopLiveInput()
        {
            Input?.Stop();
            IdentificationCore?.Stop();
        }
        /// <summary>Releases timers, foreground input handles, and outstanding discovery scans.</summary>
        public void Dispose()
        {
            IsDisposed = true;
            DisposeNative();
            context.StopActivity();
            if (_observingInputState && Input is not null)
            {
                Input.StateChanged -= InputStateChangedHandler;
                _observingInputState = false;
            }
            IdentificationCore?.Dispose();
            Input?.Dispose();
        }
        #endregion END Public

        /// <summary>Gets the shared workspace context.</summary>
        protected GameProfileAppWorkspaceContextBase BaseContext => context;

        /// <summary>Attaches the live input feedback coordinator and optionally subscribes to its state changes.</summary>
        protected void AttachInput(HardwareInputFeedback input, bool observeState = false)
        {
            Input = input;
            if (observeState) SubscribeInputState();
        }

        /// <summary>Subscribes to <see cref="HardwareInputFeedback.StateChanged"/> once.</summary>
        protected void SubscribeInputState()
        {
            if (_observingInputState || Input is null) return;
            Input.StateChanged += InputStateChangedHandler;
            _observingInputState = true;
        }

        /// <summary>Attaches the optional controller identification coordinator.</summary>
        protected void AttachIdentification(GameControllerIdentification identification) => IdentificationCore = identification;

        /// <summary>Executes UI picker updates while temporarily suppressing user-change handlers.</summary>
        protected void WithRefreshing(Action action)
        {
            var refreshing = context.Refreshing;
            context.Refreshing = true;
            try { action(); }
            finally { context.Refreshing = refreshing; }
        }

        /// <summary>Runs a guarded controller-input discovery scan through <see cref="GameControllerScanRunner"/>.</summary>
        protected Task RunInputScanAsync(
            Action<IReadOnlyList<ControllerObservation>> onCompleted,
            Action<Exception> onError,
            Action? beforeLease = null,
            Action? onStarted = null,
            Action? onFinally = null,
            bool skipWhenBusy = false) =>
            GameControllerScanRunner.RunAsync(
                context,
                () => context.Services.DiscoverInputsAsync(),
                onCompleted,
                onError,
                beforeLease,
                onStarted,
                onFinally,
                skipWhenBusy);

        /// <summary>Called when <see cref="HardwareInputFeedback.StateChanged"/> fires.</summary>
        protected virtual void OnInputStateChanged() { }

        /// <summary>Releases presenter-specific native resources before shared input teardown.</summary>
        protected virtual void DisposeNative() { }

        #region BEGIN private helpers
        private void InputStateChangedHandler(object? sender, EventArgs e) => OnInputStateChanged();
        #endregion END private helpers
    }
}
