using System.Globalization;
using Heimdall.Application;
using Heimdall.Application.Interfaces;

namespace Heimdall.Dcs
{
    /// <summary>Builds the pure DCS landing card dashboard state from saved workspaces, Fly Now! state, and live connected hardware.</summary>
    public static class DcsLandingDashboardBuilder
    {
        #region BEGIN Public
        /// <summary>Loads all saved modules, previews Mode A UI Layer composition for deployed modules, and builds the dashboard state.</summary>
        public static async Task<DcsLandingDashboardState> BuildAsync(
            IDcsEditorWorkspaceRepository workspaces,
            DcsFlyNowState flyNowState,
            DcsFlyNowDeployment? legacyActive,
            IReadOnlySet<Guid> connectedPhysicalGuids,
            string destination,
            CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(workspaces);
            ArgumentNullException.ThrowIfNull(flyNowState);
            ArgumentNullException.ThrowIfNull(connectedPhysicalGuids);

            var snapshots = new List<DcsEditorWorkspaceSnapshot>();
            foreach (var id in await workspaces.ListAsync(ct))
            {
                ct.ThrowIfCancellationRequested();
                if (await workspaces.GetAsync(id, ct) is { } snapshot)
                    snapshots.Add(snapshot);
            }

            var deployedIds = CollectDeployedModuleIds(flyNowState, legacyActive);
            var preview = BuildUiLayerPreview(snapshots, deployedIds, connectedPhysicalGuids);
            return Build(snapshots, flyNowState, legacyActive, connectedPhysicalGuids, destination, preview);
        }

        /// <summary>Projects saved workspaces, deployment state, connected hardware, and optional Mode A preview into dashboard cards.</summary>
        public static DcsLandingDashboardState Build(
            IReadOnlyList<DcsEditorWorkspaceSnapshot> workspaces,
            DcsFlyNowState flyNowState,
            DcsFlyNowDeployment? legacyActive,
            IReadOnlySet<Guid> connectedPhysicalGuids,
            string destination,
            DcsUiLayerCompositionResult? uiLayerPreview = null)
        {
            ArgumentNullException.ThrowIfNull(workspaces);
            ArgumentNullException.ThrowIfNull(flyNowState);
            ArgumentNullException.ThrowIfNull(connectedPhysicalGuids);

            var normalizedDestination = destination?.Trim() ?? string.Empty;
            var moduleCards = workspaces
                .Select(snapshot => BuildModuleCard(snapshot, flyNowState, legacyActive, connectedPhysicalGuids))
                .OrderBy(card => card.DisplayName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(card => card.DcsId, StringComparer.OrdinalIgnoreCase)
                .ThenBy(card => card.ModuleId)
                .ToArray();

            var uiLayerCard = BuildUiLayerCard(moduleCards, flyNowState, legacyActive, normalizedDestination, uiLayerPreview);
            return new DcsLandingDashboardState(normalizedDestination, uiLayerCard, moduleCards);
        }
        #endregion END Public

        #region BEGIN private helpers
        private static HashSet<Guid> CollectDeployedModuleIds(DcsFlyNowState flyNowState, DcsFlyNowDeployment? legacyActive)
        {
            var ids = flyNowState.Modules.Select(m => m.ModuleId).ToHashSet();
            if (legacyActive is not null)
                ids.Add(legacyActive.ModuleId);
            return ids;
        }

        private static DcsUiLayerCompositionResult? BuildUiLayerPreview(
            IReadOnlyList<DcsEditorWorkspaceSnapshot> snapshots,
            HashSet<Guid> deployedIds,
            IReadOnlySet<Guid> connectedPhysicalGuids)
        {
            if (deployedIds.Count == 0)
                return null;

            var sources = new List<DcsUiLayerSource>();
            foreach (var snapshot in snapshots.Where(s => deployedIds.Contains(s.Configuration.Module.Id)))
            {
                var payload = DcsSnapshotLuaPayloadRenderer.Generate(snapshot);
                var uiFiles = DcsUiLayerHardwareFilter.ExtractUiLayerFiles(payload);
                if (uiFiles.Count > 0)
                    sources.Add(new(snapshot.Configuration.Module.DisplayName, uiFiles));
            }
            return sources.Count == 0 ? null : DcsUiLayerHardwareFilter.Compose(sources, connectedPhysicalGuids);
        }

        private static DcsLandingModuleCard BuildModuleCard(
            DcsEditorWorkspaceSnapshot snapshot,
            DcsFlyNowState flyNowState,
            DcsFlyNowDeployment? legacyActive,
            IReadOnlySet<Guid> connectedPhysicalGuids)
        {
            var module = snapshot.Configuration.Module;
            var deployedEntry = flyNowState.Modules.FirstOrDefault(m => m.ModuleId == module.Id);
            var isLegacyMatch = legacyActive is not null && legacyActive.ModuleId == module.Id;
            var isDeployed = deployedEntry is not null || isLegacyMatch;
            var isClearing = deployedEntry?.Clearing == true || (isLegacyMatch && legacyActive!.Clearing);
            var controllers = ExtractModuleControllers(snapshot, connectedPhysicalGuids);
            var kneeboardCount = Math.Max(snapshot.Pages.Count, snapshot.Images.Count);
            return new DcsLandingModuleCard(
                module.Id,
                module.DisplayName,
                module.DcsId,
                isDeployed,
                isClearing,
                kneeboardCount,
                controllers);
        }

        private static DcsLandingControllerPill[] ExtractModuleControllers(
            DcsEditorWorkspaceSnapshot snapshot,
            IReadOnlySet<Guid> connectedPhysicalGuids)
        {
            var seen = new Dictionary<Guid, string>();
            foreach (var profile in snapshot.Configuration.Profiles)
            {
                var guid = DcsPhysicalIdentity.FromFileName(profile.SourceName);
                if (guid is null || seen.ContainsKey(guid.Value))
                    continue;
                seen[guid.Value] = DcsPhysicalIdentity.NameFromFileName(profile.SourceName);
            }

            return seen
                .OrderBy(pair => pair.Value, StringComparer.OrdinalIgnoreCase)
                .ThenBy(pair => pair.Key)
                .Select(pair => new DcsLandingControllerPill(
                    pair.Value,
                    pair.Key,
                    connectedPhysicalGuids.Contains(pair.Key)
                        ? DcsLandingControllerState.Connected
                        : DcsLandingControllerState.Disconnected))
                .ToArray();
        }

        private static DcsLandingUiLayerCard BuildUiLayerCard(
            IReadOnlyList<DcsLandingModuleCard> moduleCards,
            DcsFlyNowState flyNowState,
            DcsFlyNowDeployment? legacyActive,
            string destination,
            DcsUiLayerCompositionResult? preview)
        {
            var deployedModules = moduleCards.Where(m => m.IsDeployed).ToArray();
            var uiDeployment = flyNowState.ActiveUiLayer;
            var isDeployed = uiDeployment is not null || legacyActive is not null;
            var isClearing = uiDeployment?.Clearing == true || legacyActive?.Clearing == true;
            var hasCollisions = preview?.HasCollisions == true;
            var controllers = BuildUiLayerControllerPills(deployedModules, preview);
            var canSync = !isClearing && destination.Length > 0 && deployedModules.Length > 0;
            var canClear = isDeployed;

            if (isClearing)
            {
                return new DcsLandingUiLayerCard(
                    DcsLandingUiLayerStatus.Clearing,
                    "Clearing…",
                    "Previous UI Layer cleanup did not finish. Click Clear to retry.",
                    isDeployed,
                    false,
                    true,
                    controllers);
            }

            if (hasCollisions)
            {
                return new DcsLandingUiLayerCard(
                    DcsLandingUiLayerStatus.Conflict,
                    "Modifier Conflict",
                    FormatConflictSummary(preview!),
                    isDeployed,
                    canSync,
                    canClear,
                    controllers);
            }

            if (deployedModules.Length == 0 && !isDeployed)
            {
                return new DcsLandingUiLayerCard(
                    DcsLandingUiLayerStatus.NotSynced,
                    "Not Synced",
                    "Deploy one or more aircraft modules below, then click Sync UI Layer.",
                    false,
                    false,
                    false,
                    controllers);
            }

            if (!isDeployed)
            {
                var connectedCount = controllers.Count(c => c.State == DcsLandingControllerState.Connected);
                var readySummary = string.Create(
                    CultureInfo.InvariantCulture,
                    $"Ready to sync {connectedCount} connected controller(s) for {deployedModules.Length} deployed module(s).");
                return new DcsLandingUiLayerCard(
                    DcsLandingUiLayerStatus.NotSynced,
                    "Not Synced",
                    readySummary,
                    false,
                    canSync,
                    false,
                    controllers);
            }

            if (HasRigChangedSinceSync(uiDeployment, preview))
            {
                return new DcsLandingUiLayerCard(
                    DcsLandingUiLayerStatus.NeedsSync,
                    "Rig Changed · Needs Sync",
                    "Connected hardware or deployed modules changed since last sync. Click Sync UI Layer to refresh Config/Input/UiLayer/.",
                    true,
                    canSync,
                    canClear,
                    controllers);
            }

            return new DcsLandingUiLayerCard(
                DcsLandingUiLayerStatus.Synced,
                "Synced · Connected Rig",
                FormatSyncedSummary(controllers, preview),
                true,
                canSync,
                canClear,
                controllers);
        }

        private static DcsLandingControllerPill[] BuildUiLayerControllerPills(
            IReadOnlyList<DcsLandingModuleCard> deployedModules,
            DcsUiLayerCompositionResult? preview)
        {
            var unique = new Dictionary<Guid, DcsLandingControllerPill>();
            foreach (var module in deployedModules)
            {
                foreach (var pill in module.Controllers)
                {
                    if (unique.ContainsKey(pill.PhysicalGuid))
                        continue;
                    var isConflict = pill.State == DcsLandingControllerState.Connected
                                     && IsControllerInConflict(pill, preview);
                    var state = isConflict ? DcsLandingControllerState.Conflict : pill.State;
                    unique[pill.PhysicalGuid] = new DcsLandingControllerPill(
                        pill.DisplayName,
                        pill.PhysicalGuid,
                        state,
                        IsOmittedFromUiLayer: state == DcsLandingControllerState.Disconnected);
                }
            }

            return unique.Values
                .OrderBy(p => p.DisplayName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(p => p.PhysicalGuid)
                .ToArray();
        }

        private static bool IsControllerInConflict(
            DcsLandingControllerPill pill,
            DcsUiLayerCompositionResult? preview)
        {
            if (preview is null || !preview.HasCollisions)
                return false;

            var guidText = pill.PhysicalGuid.ToString("D", CultureInfo.InvariantCulture);
            return preview.Collisions.Any(c =>
                ContainsToken(c.Key, pill.DisplayName, guidText) ||
                ContainsToken(c.FirstDetail, pill.DisplayName, guidText) ||
                ContainsToken(c.SecondDetail, pill.DisplayName, guidText));
        }

        private static bool ContainsToken(string text, string displayName, string guidText) =>
            text.Contains(guidText, StringComparison.OrdinalIgnoreCase) ||
            text.Contains(displayName, StringComparison.OrdinalIgnoreCase);

        private static bool HasRigChangedSinceSync(
            DcsFlyNowUiLayerDeployment? uiDeployment,
            DcsUiLayerCompositionResult? preview)
        {
            if (uiDeployment is null || preview is null)
                return false;

            var deployedPaths = uiDeployment.Files.ToHashSet(StringComparer.OrdinalIgnoreCase);
            var previewPaths = preview.Files.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase);
            return !deployedPaths.SetEquals(previewPaths);
        }

        private static string FormatConflictSummary(DcsUiLayerCompositionResult preview)
        {
            var first = preview.Collisions[0];
            var extra = preview.Collisions.Count > 1
                ? string.Create(CultureInfo.InvariantCulture, $" (+{preview.Collisions.Count - 1} more)")
                : string.Empty;
            return string.Create(
                CultureInfo.InvariantCulture,
                $"Conflict: {first.FirstSource} and {first.SecondSource} both define {first.Key}{extra}. Unplug the unused stick or rename one modifier.");
        }

        private static string FormatSyncedSummary(
            IReadOnlyList<DcsLandingControllerPill> controllers,
            DcsUiLayerCompositionResult? preview)
        {
            if (preview is not null && preview.OmittedModifiers.Count > 0)
            {
                var names = string.Join(
                    ", ",
                    preview.OmittedModifiers.Select(m => m.Name).Distinct(StringComparer.OrdinalIgnoreCase));
                var prunedSuffix = preview.PrunedBindings.Count > 0
                    ? string.Create(CultureInfo.InvariantCulture, $" & pruned {preview.PrunedBindings.Count} dependent binding(s)")
                    : string.Empty;
                return string.Create(
                    CultureInfo.InvariantCulture,
                    $"Healthy for DCS · Omitted {preview.OmittedModifiers.Count} disconnected modifier(s) ({names}){prunedSuffix}.");
            }

            var connectedCount = controllers.Count(c => c.State == DcsLandingControllerState.Connected);
            return connectedCount == 0
                ? "Healthy for DCS · UI Layer is synced."
                : string.Create(CultureInfo.InvariantCulture, $"Healthy for DCS · {connectedCount} connected controller profile(s) active.");
        }
        #endregion END private helpers
    }
}
