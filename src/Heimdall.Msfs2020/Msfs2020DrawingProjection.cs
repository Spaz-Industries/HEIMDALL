using Heimdall.Application;
using Heimdall.Application.Games;
using Heimdall.Application.Interfaces;
using Heimdall.Domain.MultiSim;

namespace Heimdall.Msfs2020
{
    /// <summary>Projects MSFS 2020 controller bindings onto shared controller diagrams via <see cref="GameDrawingProjection"/>.</summary>
    public static class Msfs2020DrawingProjection
    {
        #region BEGIN Public
        /// <summary>Builds a labeled kneeboard composite for an MSFS 2020 device, optionally filtered by context name.</summary>
        public static KneeboardComposite Diagram(
            string title,
            UiLayerDiagram diagram,
            ProfileDocument profile,
            ICommandCatalog catalog,
            string contextFilter = "All")
        {
            ArgumentNullException.ThrowIfNull(diagram);
            ArgumentNullException.ThrowIfNull(profile);
            ArgumentNullException.ThrowIfNull(catalog);

            var commands = catalog.Commands.ToDictionary(c => c.Id, StringComparer.Ordinal);
            var device = profile.Devices.FirstOrDefault();
            return GameDrawingProjection.CreateComposite(
                title,
                "MSFS 2020 · " + contextFilter,
                diagram,
                control => LabelsForControl(device, commands, control, contextFilter));
        }
        #endregion END Public

        #region BEGIN private helpers
        private static IEnumerable<string> LabelsForControl(
            LogicalDevice? device,
            Dictionary<string, SimCommand> commands,
            HardwareGraphicControl control,
            string contextFilter)
        {
            if (device is null) yield break;
            foreach (var button in device.Buttons)
            {
                if (!string.Equals(button.SourceButton, control.InputKey, StringComparison.Ordinal)) continue;
                if (!MatchesContext(button.SimSpecific, contextFilter)) continue;
                var label = commands.TryGetValue(button.CommandId, out var cmd) ? cmd.DisplayName : button.CommandId;
                if (button.Modifiers.Count > 0) label += " [Chord]";
                yield return label;
            }
            foreach (var axis in device.Axes)
            {
                if (!string.Equals(axis.SourceAxis, control.InputKey, StringComparison.Ordinal)) continue;
                if (!MatchesContext(axis.SimSpecific, contextFilter)) continue;
                yield return commands.TryGetValue(axis.CommandId, out var cmd) ? cmd.DisplayName : axis.CommandId;
            }
        }

        private static bool MatchesContext(Dictionary<string, object> extensions, string contextFilter) =>
            contextFilter == "All"
            || (extensions.TryGetValue("msfs.context", out var value) && string.Equals(value?.ToString(), contextFilter, StringComparison.Ordinal));
        #endregion END private helpers
    }
}
