using System.IO;
using Heimdall.Application;
using Heimdall.Application.Games;
using Heimdall.Application.Interfaces;
using Heimdall.Domain.MultiSim;
using Heimdall.Rendering;

namespace Heimdall.App.Games
{
    /// <summary>Renders and exports PNG reference sheets across all saved profiles for a generic simulator.</summary>
    internal static class GenericReferencePackExporter
    {
        #region BEGIN Public
        /// <summary>Exports one PNG reference sheet per saved profile that matches a bundled drawing.</summary>
        internal static (int Exported, int Skipped) ExportAll(
            IGameWorkspaceStore store,
            ISimProfileBackend backend,
            string gameName,
            string backendId,
            IReadOnlyList<WorkspaceHardware> drawings,
            Func<string, WorkspaceHardware?> matchDrawing,
            string outputFolder)
        {
            var exported = 0;
            var skipped = 0;
            var entries = GameStoreProfileCatalog.ListEntries(store, backendId);
            foreach (var entry in entries)
            {
                var loaded = store.Load(entry.Id);
                var profile = loaded.Workspace.Profile;
                var device = profile.Devices.FirstOrDefault();
                if (device is null) { skipped++; continue; }

                var pinnedDrawingId = loaded.Workspace.Hardware.GetValueOrDefault(device.LogicalId)?.HardwareId;
                var hardware = (pinnedDrawingId is not null ? drawings.FirstOrDefault(d => d.DeviceId == pinnedDrawingId) : null)
                    ?? matchDrawing(device.Identity?.WindowsName ?? "");
                if (hardware is null) { skipped++; continue; }

                var commands = backend.GetCatalog(profile).Commands.ToDictionary(c => c.Id, StringComparer.Ordinal);
                var title = string.IsNullOrWhiteSpace(device.Identity?.WindowsName) ? hardware.Label : device.Identity.WindowsName;
                var composite = GameDrawingProjection.CreateComposite(
                    title,
                    $"{gameName} · All",
                    hardware.Diagram,
                    control => LabelsFor(device, commands, control.InputKey));
                var png = CompositeKneeboardRenderer.Render(hardware.Diagram, composite, $"{gameName} — {loaded.Workspace.Name}");
                var fileName = SanitizeFileName(loaded.Workspace.Name) + ".png";
                File.WriteAllBytes(Path.Combine(outputFolder, fileName), png);
                exported++;
            }
            return (exported, skipped);
        }
        #endregion END Public

        #region BEGIN private helpers
        private static IEnumerable<string> LabelsFor(LogicalDevice device, Dictionary<string, SimCommand> commands, string inputKey)
        {
            foreach (var button in device.Buttons)
            {
                if (!string.Equals(button.SourceButton, inputKey, StringComparison.Ordinal)) continue;
                var label = commands.GetValueOrDefault(button.CommandId)?.DisplayName ?? button.CommandId;
                yield return button.Modifiers.Count > 0 ? label + " [Chord]" : label;
            }
            foreach (var axis in device.Axes)
            {
                if (!string.Equals(axis.SourceAxis, inputKey, StringComparison.Ordinal)) continue;
                yield return commands.GetValueOrDefault(axis.CommandId)?.DisplayName ?? axis.CommandId;
            }
        }

        private static string SanitizeFileName(string name)
        {
            var invalid = Path.GetInvalidFileNameChars();
            var cleaned = new string(name.Select(ch => invalid.Contains(ch) ? '-' : ch).ToArray()).Trim();
            return cleaned.Length == 0 ? "reference" : cleaned;
        }
        #endregion END private helpers
    }
}
