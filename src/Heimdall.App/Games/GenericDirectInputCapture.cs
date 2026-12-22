using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Heimdall.Application.Games;
using Heimdall.Application.Interfaces;

namespace Heimdall.App.Games
{
    /// <summary>Short-lived foreground DirectInput press/move capture shared across all simulator workspaces.</summary>
    internal sealed class GenericDirectInputCapture : IDisposable
    {
        private readonly Window _owner;
        private readonly Action<string> _onCaptured;
        private readonly Action<string> _onStatus;
        private readonly Action _onStateChanged;
        private readonly Func<nint, IReadOnlyList<Guid>, IDeviceInputSource> _sourceFactory;
        private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(30) };
        private IDeviceInputSource? _source;
        private Dictionary<string, double>? _baseline;
        private Guid _physicalGuid;

        #region BEGIN Public
        /// <summary>Creates a foreground-only DirectInput capture helper with Escape and focus-loss cancellation.</summary>
        internal GenericDirectInputCapture(
            Window owner,
            Action<string> onCaptured,
            Action<string> onStatus,
            Action onStateChanged,
            Func<nint, IReadOnlyList<Guid>, IDeviceInputSource>? sourceFactory = null)
        {
            _owner = owner;
            _onCaptured = onCaptured;
            _onStatus = onStatus;
            _onStateChanged = onStateChanged;
            _sourceFactory = sourceFactory ?? ((handle, ids) => new WindowsDeviceInputSource(handle, ids));
            _timer.Tick += Poll;
            _owner.Deactivated += Deactivated;
            _owner.PreviewKeyDown += OnOwnerPreviewKeyDown;
        }

        /// <summary>Gets whether DirectInput capture is currently listening.</summary>
        internal bool Running => _source is not null;

        /// <summary>Applies the unified availability state, label, and disabled-aware tooltip to a Capture button.</summary>
        internal static void ApplyButtonState(Button button, InputCaptureAvailability state)
        {
            button.Content = state.Label;
            button.IsEnabled = state.Enabled;
            button.ToolTip = state.Reason;
            ToolTipService.SetShowOnDisabled(button, true);
        }

        /// <summary>Toggles live DirectInput capture for the resolved physical controller.</summary>
        internal void Toggle(Func<(Guid Guid, string Name)?> resolvePhysical, Action? stopConflictingInput = null)
        {
            if (Running) { Stop(); _onStatus("Live capture cancelled."); return; }
            var physical = resolvePhysical();
            if (physical is not { } target)
            {
                _onStatus("Connect and link a physical controller before capturing live input.");
                return;
            }
            stopConflictingInput?.Invoke();
            Start(target.Guid, target.Name);
        }

        /// <summary>Starts listening for one button press, POV direction, or axis movement on <paramref name="physicalGuid"/>.</summary>
        internal void Start(Guid physicalGuid, string deviceName)
        {
            Stop();
            _physicalGuid = physicalGuid;
            _baseline = null;
            try
            {
                _source = _sourceFactory(new WindowInteropHelper(_owner).EnsureHandle(), [physicalGuid]);
                _timer.Start();
                _onStatus($"Listening on {deviceName} — press a button, hat, or move an axis (Esc to cancel)…");
                _onStateChanged();
            }
            catch (Exception error)
            {
                Stop();
                _onStatus("Unable to start live capture: " + error.Message);
            }
        }

        /// <summary>Stops listening and releases any DirectInput handle.</summary>
        internal void Stop()
        {
            var wasRunning = _source is not null;
            _timer.Stop();
            _source?.Dispose();
            _source = null;
            _baseline = null;
            if (wasRunning) _onStateChanged();
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            Stop();
            _timer.Tick -= Poll;
            _owner.Deactivated -= Deactivated;
            _owner.PreviewKeyDown -= OnOwnerPreviewKeyDown;
        }
        #endregion END Public

        #region BEGIN private helpers
        private void OnOwnerPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (!Running || e.Key != Key.Escape) return;
            Stop();
            _onStatus("Live capture cancelled.");
            e.Handled = true;
        }

        private void Deactivated(object? sender, EventArgs e)
        {
            if (!Running) return;
            Stop();
            _onStatus("Live capture stopped on focus loss.");
        }

        private void Poll(object? sender, EventArgs e)
        {
            if (_source is null) return;
            try
            {
                var frame = _source.Read().FirstOrDefault(x => x.PhysicalGuid == _physicalGuid);
                if (frame is null)
                {
                    Stop();
                    _onStatus("Live capture stopped: controller disconnected.");
                    return;
                }
                if (_baseline is null)
                {
                    _baseline = new Dictionary<string, double>(frame.Inputs, StringComparer.Ordinal);
                    return;
                }
                if (GenericDirectInputDetector.DetectActivatedInput(_baseline, frame.Inputs) is { } captured)
                {
                    Stop();
                    _onCaptured(captured);
                }
            }
            catch (Exception error)
            {
                Stop();
                _onStatus("Live capture stopped: " + error.Message);
            }
        }
        #endregion END private helpers
    }
}
