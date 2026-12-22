namespace Heimdall.Application.Games
{
    /// <summary>Unified availability and tooltip contract for live DirectInput Capture across all simulators.</summary>
    public sealed record InputCaptureAvailability(bool Enabled, string Label, string Reason)
    {
        #region BEGIN Public
        /// <summary>Evaluates consistent enabled state, button label, and tooltip text for Capture…</summary>
        public static InputCaptureAvailability Evaluate(
            bool hasOpenProfile,
            bool canEdit,
            bool hasConnectedController,
            bool running,
            bool testingOrBusy)
        {
            if (running)
                return new(true, "Stop", "Click Stop or press Escape to cancel live input capture.");
            if (!hasOpenProfile)
                return new(false, "Capture…", "Open or import a profile before capturing live input.");
            if (testingOrBusy)
                return new(false, "Capture…", "Stop live input testing or finish the current operation before capturing.");
            if (!canEdit)
                return new(false, "Capture…", "Select an editable controller before capturing live input.");
            if (!hasConnectedController)
                return new(false, "Capture…", "Connect and link a physical controller before capturing live input.");
            return new(true, "Capture…", "Press a button, hat, or move an axis on the linked controller to fill Input (Esc to cancel).");
        }
        #endregion END Public
    }
}
