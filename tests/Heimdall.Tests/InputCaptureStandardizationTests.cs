using Heimdall.Application.Games;
using Xunit;

namespace Heimdall.Tests
{
    /// <summary>Verifies standardized live DirectInput Capture availability and transition detection across simulators.</summary>
    public sealed class InputCaptureStandardizationTests
    {
        #region BEGIN Public
        /// <summary>InputCaptureAvailability evaluates consistent labels, enabled state, and disabled-reason tooltips.</summary>
        [Fact]
        public void InputCaptureAvailability_evaluates_all_gating_states_consistently()
        {
            var running = InputCaptureAvailability.Evaluate(true, true, true, running: true, testingOrBusy: false);
            Assert.True(running.Enabled);
            Assert.Equal("Stop", running.Label);
            Assert.Contains("Escape", running.Reason, StringComparison.OrdinalIgnoreCase);

            var noProfile = InputCaptureAvailability.Evaluate(false, true, true, running: false, testingOrBusy: false);
            Assert.False(noProfile.Enabled);
            Assert.Equal("Capture…", noProfile.Label);
            Assert.Contains("profile", noProfile.Reason, StringComparison.OrdinalIgnoreCase);

            var busy = InputCaptureAvailability.Evaluate(true, true, true, running: false, testingOrBusy: true);
            Assert.False(busy.Enabled);
            Assert.Contains("Stop", busy.Reason, StringComparison.OrdinalIgnoreCase);

            var readOnly = InputCaptureAvailability.Evaluate(true, false, true, running: false, testingOrBusy: false);
            Assert.False(readOnly.Enabled);
            Assert.Contains("editable", readOnly.Reason, StringComparison.OrdinalIgnoreCase);

            var disconnected = InputCaptureAvailability.Evaluate(true, true, false, running: false, testingOrBusy: false);
            Assert.False(disconnected.Enabled);
            Assert.Contains("Connect and link", disconnected.Reason, StringComparison.OrdinalIgnoreCase);

            var ready = InputCaptureAvailability.Evaluate(true, true, true, running: false, testingOrBusy: false);
            Assert.True(ready.Enabled);
            Assert.Equal("Capture…", ready.Label);
            Assert.Contains("Esc", ready.Reason, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>GenericDirectInputDetector detects new button presses, POV hats, and significant axis movement while ignoring held baselines.</summary>
        [Fact]
        public void GenericDirectInputDetector_handles_buttons_hats_axes_and_held_baselines()
        {
            var baseline = new Dictionary<string, double>
            {
                ["JOY_BTN1"] = 1.0, // already held at start
                ["JOY_BTN2"] = 0.0,
                ["JOY_BTN_POV1_U"] = 0.0,
                ["JOY_X"] = 0.50
            };

            // No change or small axis jitter stays idle
            var idle = new Dictionary<string, double>(baseline) { ["JOY_X"] = 0.55 };
            Assert.Null(GenericDirectInputDetector.DetectActivatedInput(baseline, idle));

            // New button press wins over held baseline
            var buttonPressed = new Dictionary<string, double>(baseline) { ["JOY_BTN2"] = 1.0 };
            Assert.Equal("JOY_BTN2", GenericDirectInputDetector.DetectActivatedInput(baseline, buttonPressed));

            // POV hat direction activates cleanly
            var povPressed = new Dictionary<string, double>(baseline) { ["JOY_BTN_POV1_U"] = 1.0 };
            Assert.Equal("JOY_BTN_POV1_U", GenericDirectInputDetector.DetectActivatedInput(baseline, povPressed));

            // Axis movement exceeding threshold (0.15) is detected
            var axisMoved = new Dictionary<string, double>(baseline) { ["JOY_X"] = 0.80 };
            Assert.Equal("JOY_X", GenericDirectInputDetector.DetectActivatedInput(baseline, axisMoved));
        }
        #endregion END Public
    }
}
