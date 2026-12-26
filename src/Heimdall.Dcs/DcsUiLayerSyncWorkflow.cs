using System.Globalization;
using System.Text;
using Heimdall.Application;
using Heimdall.Application.Interfaces;

namespace Heimdall.Dcs
{
    /// <summary>Orchestrates Mode A hardware-aware UI Layer composition and status formatting across saved DCS modules.</summary>
    public static class DcsUiLayerSyncWorkflow
    {
        #region BEGIN Public
        /// <summary>Loads the specified saved modules, extracts their UI Layer Lua files, and composes a connected-hardware UI Layer.</summary>
        public static async Task<DcsUiLayerCompositionResult> ComposeForModulesAsync(
            IDcsEditorWorkspaceRepository workspaces,
            IReadOnlyList<Guid> moduleIds,
            IReadOnlySet<Guid> connectedPhysicalGuids,
            CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(workspaces);
            ArgumentNullException.ThrowIfNull(moduleIds);
            ArgumentNullException.ThrowIfNull(connectedPhysicalGuids);

            var sources = new List<DcsUiLayerSource>();
            foreach (var moduleId in moduleIds.Distinct())
            {
                ct.ThrowIfCancellationRequested();
                var snapshot = await workspaces.GetAsync(moduleId, ct)
                    ?? throw new InvalidOperationException("A deployed module is no longer present in the database.");
                var payload = DcsSnapshotLuaPayloadRenderer.Generate(snapshot);
                var uiFiles = DcsUiLayerHardwareFilter.ExtractUiLayerFiles(payload);
                if (uiFiles.Count > 0)
                    sources.Add(new(snapshot.Configuration.Module.DisplayName, uiFiles));
            }
            return DcsUiLayerHardwareFilter.Compose(sources, connectedPhysicalGuids);
        }

        /// <summary>Formats a concise single-line status summary for the MainWindow Fly Now! status bar.</summary>
        public static string FormatStateStatus(DcsFlyNowDeployment? legacyActive, DcsFlyNowState state)
        {
            ArgumentNullException.ThrowIfNull(state);
            if (legacyActive is not null)
            {
                return $"Active: {legacyActive.DisplayName} → {legacyActive.Destination}. " +
                       (legacyActive.Clearing
                           ? "Cleanup is incomplete; retry Clear."
                           : "Clear before deploying another module. The active UI Layer belongs to this module.");
            }
            if (state.IsEmpty)
                return "No module is active in Fly Now!.";

            var parts = new List<string>();
            if (state.Modules.Count > 0)
            {
                var names = string.Join(", ", state.Modules.Select(m => m.DisplayName));
                parts.Add($"Deployed modules ({state.Modules.Count}): {names}");
            }
            if (state.ActiveUiLayer is { } ui)
                parts.Add($"UI Layer: {ui.Label} ({ui.Files.Count} files)");
            else
                parts.Add("UI Layer: not synced");
            var suffix = state.Modules.Any(m => m.Clearing) || state.ActiveUiLayer?.Clearing == true
                ? " Cleanup is incomplete; retry Clear."
                : "";
            return string.Join(" · ", parts) + $" → {state.Destination}.{suffix}";
        }

        /// <summary>Formats a user-facing summary of omitted disconnected hardware/modifiers and pruned bindings after a successful sync.</summary>
        public static string FormatSyncSummary(DcsUiLayerCompositionResult result, string destination)
        {
            ArgumentNullException.ThrowIfNull(result);
            var sb = new StringBuilder();
            sb.Append(CultureInfo.InvariantCulture, $"Synced UI Layer ({result.Files.Count} files, {result.IncludedDevices.Count} connected profile(s)) to {destination}.");
            if (result.OmittedModifiers.Count > 0)
            {
                var modNames = string.Join(", ", result.OmittedModifiers.Select(m => m.Name).Distinct(StringComparer.OrdinalIgnoreCase));
                sb.Append(CultureInfo.InvariantCulture, $" Omitted {result.OmittedModifiers.Count} disconnected modifier(s): {modNames}.");
            }
            if (result.OmittedDevices.Count > 0)
                sb.Append(CultureInfo.InvariantCulture, $" Omitted {result.OmittedDevices.Count} disconnected controller profile(s).");
            if (result.PrunedBindings.Count > 0)
                sb.Append(CultureInfo.InvariantCulture, $" Pruned {result.PrunedBindings.Count} dependent binding(s).");
            return sb.ToString();
        }

        /// <summary>Formats actionable collision details when two connected sources define conflicting UI Layer modifiers or bindings.</summary>
        public static string FormatCollisionReport(DcsUiLayerCompositionResult result)
        {
            ArgumentNullException.ThrowIfNull(result);
            var sb = new StringBuilder("UI Layer sync blocked due to connected-hardware conflicts:\n");
            foreach (var collision in result.Collisions)
                sb.Append(CultureInfo.InvariantCulture, $"\n• [{collision.Kind}] {collision.Key}: {collision.FirstSource} ({collision.FirstDetail}) vs {collision.SecondSource} ({collision.SecondDetail})");
            sb.Append("\n\nResolve the conflict in one module or disconnect the unused controller, then retry Sync UI Layer.");
            return sb.ToString();
        }
        #endregion END Public
    }
}
