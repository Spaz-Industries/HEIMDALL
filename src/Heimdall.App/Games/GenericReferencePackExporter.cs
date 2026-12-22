using System.IO;
using Heimdall.Application;
using Heimdall.Application.Games;
using Heimdall.Application.Interfaces;
using Heimdall.Domain.MultiSim;
using Heimdall.Rendering;

namespace Heimdall.App.Games
{
    /// <summary>Renders and exports PNG reference sheets across all controllers in all saved profiles for a generic simulator.</summary>
    internal static class GenericReferencePackExporter
    {
        #region BEGIN Public
        /// <summary>Exports one PNG reference sheet per controller across all saved profiles that match a bundled drawing.</summary>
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
            var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var entries = GameStoreProfileCatalog.ListEntries(store, backendId);
            foreach (var entry in entries)
            {
                var loaded = store.Load(entry.Id);
                var profile = loaded.Workspace.Profile;
                if (profile.Devices.Count == 0) { skipped++; continue; }

                var commands = backend.GetCatalog(profile).Commands.ToDictionary(c => c.Id, StringComparer.Ordinal);
                foreach (var device in profile.Devices)
                {
                    var hardware = ResolveDrawing(loaded.Workspace, device, drawings, matchDrawing);
                    if (hardware is null) { skipped++; continue; }

                    var title = string.IsNullOrWhiteSpace(device.Identity?.WindowsName) ? hardware.Label : device.Identity.WindowsName;
                    var composite = GameDrawingProjection.CreateComposite(
                        title,
                        gameName,
                        hardware.Diagram,
                        control => LabelsFor(device, commands, control.InputKey));
                    var png = CompositeKneeboardRenderer.Render(hardware.Diagram, composite, $"{gameName} — {loaded.Workspace.Name}");
                    var baseName = profile.Devices.Count == 1
                        ? SanitizeFileName(loaded.Workspace.Name)
                        : SanitizeFileName($"{loaded.Workspace.Name} - {title}");
                    var fileName = UniquePngName(baseName, usedNames);
                    File.WriteAllBytes(Path.Combine(outputFolder, fileName), png);
                    exported++;
                }
            }
            return (exported, skipped);
        }
        #endregion END Public

        #region BEGIN private helpers
        private static WorkspaceHardware? ResolveDrawing(
            GameWorkspace workspace,
            LogicalDevice device,
            IReadOnlyList<WorkspaceHardware> drawings,
            Func<string, WorkspaceHardware?> matchDrawing)
        {
            string? pinnedId = null;
            if (workspace.Hardware.TryGetValue(device.LogicalId, out var pin))
                pinnedId = pin.DrawingHidden ? null : pin.HardwareId;
            else
                pinnedId = workspace.UnlinkedDrawings.GetValueOrDefault(device.LogicalId);

            return (!string.IsNullOrWhiteSpace(pinnedId) ? drawings.FirstOrDefault(d => string.Equals(d.DeviceId, pinnedId, StringComparison.OrdinalIgnoreCase)) : null)
                ?? matchDrawing(device.Identity?.WindowsName ?? "");
        }

        private static string UniquePngName(string baseName, HashSet<string> usedNames)
        {
            var candidate = baseName + ".png";
            var suffix = 2;
            while (!usedNames.Add(candidate))
                candidate = $"{baseName}_{suffix++}.png";
            return candidate;
        }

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
