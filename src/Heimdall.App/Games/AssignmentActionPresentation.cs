using System.Windows;
using System.Windows.Controls;
using Heimdall.Application.Games;

namespace Heimdall.App.Games
{
    /// <summary>Renders the same capability state on source buttons and context-menu items.</summary>
    internal static class AssignmentActionPresentation
    {
        #region BEGIN Public
        /// <summary>Hides unsupported actions and explains supported actions that are currently unavailable.</summary>
        internal static void Show(Control control, WorkspaceAssignmentActionState state)
        {
            control.Visibility = state.Supported ? Visibility.Visible : Visibility.Collapsed;
            control.IsEnabled = state.Enabled;
            control.ToolTip = state.Enabled ? null : state.Reason;
            ToolTipService.SetShowOnDisabled(control, true);
        }

        /// <summary>Updates live input test Start/Stop buttons and toggles their alternate visibility consistently across simulators.</summary>
        internal static void ShowInputTest(Button startButton, Button stopButton, GameAssignmentEditingBase editing, bool ready, bool running)
        {
            Show(startButton, editing.AssignmentAction(WorkspaceAssignmentAction.StartInput,
                ready, "Select one linked, connected controller for input testing."));
            Show(stopButton, editing.AssignmentAction(WorkspaceAssignmentAction.StopInput, true));
            FeatureActionBar.ShowAlternate(startButton, stopButton, running);
        }
        #endregion END Public
    }
}
