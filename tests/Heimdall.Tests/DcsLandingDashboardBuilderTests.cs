using System.Text.Json;
using Heimdall.Application;
using Heimdall.Dcs;
using Heimdall.Domain;
using Heimdall.Infrastructure;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Heimdall.Tests
{
    /// <summary>Verifies pure DCS landing card dashboard projection across multi-module, rig-change, conflict, and legacy states.</summary>
    public sealed class DcsLandingDashboardBuilderTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "heimdall-landing-cards-" + Guid.NewGuid().ToString("N"));
        private static readonly Guid Ab9Guid = Guid.Parse("11111111-1111-1111-1111-111111111111");
        private static readonly Guid F16StickGuid = Guid.Parse("22222222-2222-2222-2222-222222222222");
        private static readonly Guid TqsGuid = Guid.Parse("33333333-3333-3333-3333-333333333333");

        #region BEGIN Public
        /// <summary>Empty workspace and deployment state produces a clean Not Synced UI Layer card and zero modules.</summary>
        [Fact]
        public void Build_handles_empty_state()
        {
            var dashboard = DcsLandingDashboardBuilder.Build(
                [],
                DcsFlyNowState.Empty,
                null,
                new HashSet<Guid>(),
                string.Empty);

            Assert.Equal(string.Empty, dashboard.Destination);
            Assert.Equal(0, dashboard.TotalModuleCount);
            Assert.Equal(0, dashboard.DeployedCount);
            Assert.False(dashboard.HasAnyDeployment);
            Assert.Equal(DcsLandingUiLayerStatus.NotSynced, dashboard.UiLayer.Status);
            Assert.Equal("Not Synced", dashboard.UiLayer.StatusBadgeText);
            Assert.False(dashboard.UiLayer.CanSync);
            Assert.False(dashboard.UiLayer.CanClear);
            Assert.Empty(dashboard.UiLayer.Controllers);
            Assert.Empty(dashboard.Modules);
        }

        /// <summary>Module cards project connected vs disconnected pills, deduplicate GUIDs, ignore keyboard profiles, and format footers.</summary>
        [Fact]
        public void Build_projects_module_cards_controller_pills_and_deterministic_order()
        {
            var hornetId = Guid.NewGuid();
            var viperId = Guid.NewGuid();
            var keyboardOnlyId = Guid.NewGuid();
            var hornet = CreateSnapshot(
                hornetId,
                "FA-18C_hornet",
                "F/A-18C Hornet",
                [
                    ("ab9", $"Moza AB9 {{{Ab9Guid:D}}}.diff.lua"),
                    ("tqs", $"Viper TQS {{{TqsGuid:D}}}.diff.lua"),
                    ("kbd", "Keyboard.diff.lua")
                ],
                kneeboardCount: 4);
            var viper = CreateSnapshot(
                viperId,
                "F-16C_50",
                "F-16C Viper",
                [
                    ("f16stick", $"F-16 Sidestick {{{F16StickGuid:D}}}.diff.lua"),
                    ("tqs", $"Viper TQS {{{TqsGuid:D}}}.diff.lua")
                ],
                kneeboardCount: 1);
            var keyboardOnly = CreateSnapshot(
                keyboardOnlyId,
                "TF-51D",
                "TF-51D Mustang",
                [("kbd", "Keyboard.diff.lua")],
                kneeboardCount: 0);

            var flyNowState = new DcsFlyNowState(
                @"C:\SavedGames\DCS",
                [new(hornetId, "F/A-18C Hornet", @"C:\SavedGames\DCS", ["a.lua"])],
                null);

            var dashboard = DcsLandingDashboardBuilder.Build(
                [keyboardOnly, hornet, viper],
                flyNowState,
                null,
                new HashSet<Guid> { Ab9Guid, TqsGuid },
                @"C:\SavedGames\DCS");

            Assert.Equal(3, dashboard.TotalModuleCount);
            Assert.Equal(1, dashboard.DeployedCount);
            Assert.True(dashboard.HasAnyDeployment);

            // Alphabetical order: F-16C Viper, F/A-18C Hornet, TF-51D Mustang
            Assert.Equal("F-16C Viper", dashboard.Modules[0].DisplayName);
            Assert.Equal("Saved", dashboard.Modules[0].StatusBadgeText);
            Assert.Equal("1/2 connected · 1 kneeboard", dashboard.Modules[0].FooterSummary);
            Assert.Equal(DcsLandingControllerState.Disconnected, dashboard.Modules[0].Controllers[0].State);
            Assert.Equal(DcsLandingControllerState.Connected, dashboard.Modules[0].Controllers[1].State);

            Assert.Equal("F/A-18C Hornet", dashboard.Modules[1].DisplayName);
            Assert.Equal("Deployed", dashboard.Modules[1].StatusBadgeText);
            Assert.Equal("2/2 connected · 4 kneeboards", dashboard.Modules[1].FooterSummary);
            Assert.All(dashboard.Modules[1].Controllers, c => Assert.Equal(DcsLandingControllerState.Connected, c.State));

            Assert.Equal("TF-51D Mustang", dashboard.Modules[2].DisplayName);
            Assert.Equal("No physical controllers · 0 kneeboards", dashboard.Modules[2].FooterSummary);

            Assert.Equal(DcsLandingUiLayerStatus.NotSynced, dashboard.UiLayer.Status);
            Assert.True(dashboard.UiLayer.CanSync);
            Assert.False(dashboard.UiLayer.CanClear);
            Assert.Contains("Ready to sync 2 connected controller(s)", dashboard.UiLayer.SummaryText, StringComparison.Ordinal);
        }

        /// <summary>UI Layer card transitions cleanly between Synced (with omitted modifiers), NeedsSync on rig swap, Conflict, and Clearing.</summary>
        [Fact]
        public void Build_projects_ui_layer_synced_omitted_needs_sync_conflict_and_clearing_states()
        {
            var hornetId = Guid.NewGuid();
            var viperId = Guid.NewGuid();
            var hornet = CreateSnapshot(hornetId, "FA-18C_hornet", "F/A-18C Hornet",
                [("ab9", $"Moza AB9 {{{Ab9Guid:D}}}.diff.lua"), ("tqs", $"Viper TQS {{{TqsGuid:D}}}.diff.lua")]);
            var viper = CreateSnapshot(viperId, "F-16C_50", "F-16C Viper",
                [("f16stick", $"F-16 Sidestick {{{F16StickGuid:D}}}.diff.lua"), ("tqs", $"Viper TQS {{{TqsGuid:D}}}.diff.lua")]);

            var ab9Path = $"Config/Input/UiLayer/joystick/Moza AB9 {{{Ab9Guid:D}}}.diff.lua";
            var f16Path = $"Config/Input/UiLayer/joystick/F-16 Sidestick {{{F16StickGuid:D}}}.diff.lua";
            var modsPath = "Config/Input/UiLayer/modifiers.lua";

            var baseState = new DcsFlyNowState(
                @"C:\SavedGames\DCS",
                [
                    new(hornetId, "F/A-18C Hornet", @"C:\SavedGames\DCS", ["a.lua"]),
                    new(viperId, "F-16C Viper", @"C:\SavedGames\DCS", ["b.lua"])
                ],
                new DcsFlyNowUiLayerDeployment(null, "Connected Rig", @"C:\SavedGames\DCS", [modsPath, ab9Path]));

            // 1. Synced with omitted disconnected modifier & pruned binding
            var syncedPreview = new DcsUiLayerCompositionResult(
                new Dictionary<string, byte[]> { [modsPath] = [1], [ab9Path] = [2] },
                [ab9Path],
                [f16Path],
                [new("F16_SHIFT", $"F-16 Sidestick {{{F16StickGuid:D}}}", F16StickGuid, "F-16C Viper")],
                [new("tqs.diff.lua", "VR Spyglass", "JOY_BTN11", ["F16_SHIFT"])],
                []);
            var synced = DcsLandingDashboardBuilder.Build(
                [hornet, viper], baseState, null, new HashSet<Guid> { Ab9Guid, TqsGuid }, @"C:\SavedGames\DCS", syncedPreview);

            Assert.Equal(DcsLandingUiLayerStatus.Synced, synced.UiLayer.Status);
            Assert.Equal("Synced · Connected Rig", synced.UiLayer.StatusBadgeText);
            Assert.Contains("Omitted 1 disconnected modifier(s) (F16_SHIFT) & pruned 1 dependent binding(s)", synced.UiLayer.SummaryText, StringComparison.Ordinal);
            var omittedPill = synced.UiLayer.Controllers.Single(c => c.PhysicalGuid == F16StickGuid);
            Assert.Equal(DcsLandingControllerState.Disconnected, omittedPill.State);
            Assert.True(omittedPill.IsOmittedFromUiLayer);
            Assert.Equal("F-16 Sidestick · omitted", omittedPill.BadgeLabel);

            // 2. Rig changed (user swapped AB9 for F-16 Sidestick, so preview files differ from deployed files)
            var swappedPreview = new DcsUiLayerCompositionResult(
                new Dictionary<string, byte[]> { [modsPath] = [1], [f16Path] = [2] },
                [f16Path],
                [ab9Path],
                [], [], []);
            var needsSync = DcsLandingDashboardBuilder.Build(
                [hornet, viper], baseState, null, new HashSet<Guid> { F16StickGuid, TqsGuid }, @"C:\SavedGames\DCS", swappedPreview);

            Assert.Equal(DcsLandingUiLayerStatus.NeedsSync, needsSync.UiLayer.Status);
            Assert.Equal("Rig Changed · Needs Sync", needsSync.UiLayer.StatusBadgeText);
            Assert.True(needsSync.UiLayer.CanSync);

            // 3. Conflict (both sticks plugged in and both declare MOD_1)
            var conflictPreview = new DcsUiLayerCompositionResult(
                new Dictionary<string, byte[]>(),
                [], [], [], [],
                [
                    new("Modifier", "MOD_1", "F/A-18C Hornet", $"Moza AB9 {{{Ab9Guid:D}}} [JOY_BTN4]", "F-16C Viper", $"F-16 Sidestick {{{F16StickGuid:D}}} [JOY_BTN3]"),
                    new("Modifier", "MOD_2", "F/A-18C Hornet", $"Moza AB9 {{{Ab9Guid:D}}} [JOY_BTN5]", "F-16C Viper", $"F-16 Sidestick {{{F16StickGuid:D}}} [JOY_BTN6]")
                ]);
            var conflict = DcsLandingDashboardBuilder.Build(
                [hornet, viper], baseState, null, new HashSet<Guid> { Ab9Guid, F16StickGuid, TqsGuid }, @"C:\SavedGames\DCS", conflictPreview);

            Assert.Equal(DcsLandingUiLayerStatus.Conflict, conflict.UiLayer.Status);
            Assert.Equal("Modifier Conflict", conflict.UiLayer.StatusBadgeText);
            Assert.Contains("(+1 more)", conflict.UiLayer.SummaryText, StringComparison.Ordinal);
            Assert.Equal("Moza AB9 (conflict)", conflict.UiLayer.Controllers.Single(c => c.PhysicalGuid == Ab9Guid).BadgeLabel);
            Assert.Equal("F-16 Sidestick (conflict)", conflict.UiLayer.Controllers.Single(c => c.PhysicalGuid == F16StickGuid).BadgeLabel);
            Assert.Equal(DcsLandingControllerState.Connected, conflict.UiLayer.Controllers.Single(c => c.PhysicalGuid == TqsGuid).State);

            // 4. Clearing state
            var clearingState = baseState with
            {
                ActiveUiLayer = baseState.ActiveUiLayer! with { Clearing = true }
            };
            var clearing = DcsLandingDashboardBuilder.Build(
                [hornet, viper], clearingState, null, new HashSet<Guid> { Ab9Guid }, @"C:\SavedGames\DCS", syncedPreview);

            Assert.Equal(DcsLandingUiLayerStatus.Clearing, clearing.UiLayer.Status);
            Assert.False(clearing.UiLayer.CanSync);
            Assert.True(clearing.UiLayer.CanClear);
        }

        /// <summary>Legacy single-module active deployments are reflected as deployed cards and a synced or clearing UI Layer.</summary>
        [Fact]
        public void Build_supports_legacy_active_deployment()
        {
            var hornetId = Guid.NewGuid();
            var hornet = CreateSnapshot(hornetId, "FA-18C_hornet", "F/A-18C Hornet",
                [("ab9", $"Moza AB9 {{{Ab9Guid:D}}}.diff.lua")]);
            var legacy = new DcsFlyNowDeployment(hornetId, "F/A-18C Hornet", @"C:\SavedGames\DCS", ["a.lua"]);

            var synced = DcsLandingDashboardBuilder.Build(
                [hornet], DcsFlyNowState.Empty, legacy, new HashSet<Guid> { Ab9Guid }, @"C:\SavedGames\DCS");
            Assert.Single(synced.Modules);
            Assert.True(synced.Modules[0].IsDeployed);
            Assert.Equal(DcsLandingUiLayerStatus.Synced, synced.UiLayer.Status);
            Assert.Contains("1 connected controller profile(s) active", synced.UiLayer.SummaryText, StringComparison.Ordinal);

            var clearing = DcsLandingDashboardBuilder.Build(
                [hornet], DcsFlyNowState.Empty, legacy with { Clearing = true }, new HashSet<Guid> { Ab9Guid }, @"C:\SavedGames\DCS");
            Assert.True(clearing.Modules[0].IsClearing);
            Assert.Equal("Clearing…", clearing.Modules[0].StatusBadgeText);
            Assert.Equal(DcsLandingUiLayerStatus.Clearing, clearing.UiLayer.Status);
        }

        /// <summary>BuildAsync loads saved SQLite workspaces and runs live Mode A UI Layer preview for deployed modules.</summary>
        [Fact]
        public async Task BuildAsync_loads_saved_workspaces_and_evaluates_live_mode_a_preview()
        {
            Directory.CreateDirectory(_root);
            var connection = "Data Source=" + Path.Combine(_root, "ipia.db") + ";Pooling=False";
            await new SqliteMigrationRunner(connection).MigrateAsync();
            var repo = new DcsSqliteEditorWorkspaceRepository(connection);

            var hornetId = Guid.NewGuid();
            var profileId = Guid.NewGuid();
            var stickFile = $"Moza AB9 {{{Ab9Guid:D}}}.diff.lua";
            var config = new DcsModuleConfiguration(
                new DcsModule(hornetId, "FA-18C_hornet", "F/A-18C Hornet"),
                [new DcsDeviceProfile(profileId, "ab9", null, "Stick", stickFile)],
                [], [], "test");
            var management = new DcsWorkspaceManagement(
                [new DcsWorkspaceDevice(profileId, AssignmentLayer.UiLayer, stickFile, "ab9", "Stick", Ab9Guid)],
                [new DcsWorkspaceModifier(AssignmentLayer.UiLayer, profileId, "AB9_SHIFT", "JOY_BTN4", "AB9 Shift", ModifierMode.Hold, $"Moza AB9 {{{Ab9Guid:D}}}")]);
            var diagram = new UiLayerDiagram("ab9", null, "ab9.svg", 400, 400, [], [])
            {
                ProfileId = profileId,
                Svg = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"400\" height=\"400\"></svg>",
                Controls = [new HardwareGraphicControl("btn4", "Button 4", "JOY_BTN4", 10, 10, 80, 24, false)]
            };
            var sources = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [DcsWorkspaceManagement.SourcePath] = JsonSerializer.Serialize(management),
                ["config/ipia-ui-" + profileId.ToString("N") + ".lua"] = "local diff = { [\"keyDiffs\"] = {} }\nreturn diff\n"
            };
            var snapshot = new DcsEditorWorkspaceSnapshot(
                config, [], [], [diagram], [], [], [], new Dictionary<string, string>(StringComparer.Ordinal), sources);
            await repo.SaveAsync(snapshot);

            var deployedState = new DcsFlyNowState(
                @"C:\SavedGames\DCS",
                [new(hornetId, "F/A-18C Hornet", @"C:\SavedGames\DCS", ["a.lua"])],
                new DcsFlyNowUiLayerDeployment(null, "Connected Rig", @"C:\SavedGames\DCS", ["Config/Input/UiLayer/modifiers.lua"]));

            var disconnectedDashboard = await DcsLandingDashboardBuilder.BuildAsync(
                repo, deployedState, null, new HashSet<Guid>(), @"C:\SavedGames\DCS");

            Assert.Single(disconnectedDashboard.Modules);
            Assert.Equal(DcsLandingUiLayerStatus.Synced, disconnectedDashboard.UiLayer.Status);
            Assert.Contains("Omitted 1 disconnected modifier(s) (AB9_SHIFT)", disconnectedDashboard.UiLayer.SummaryText, StringComparison.Ordinal);
        }

        /// <summary>Cleans up temporary test databases.</summary>
        public void Dispose()
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(_root))
                Directory.Delete(_root, true);
        }
        #endregion END Public

        #region BEGIN private helpers
        private static DcsEditorWorkspaceSnapshot CreateSnapshot(
            Guid moduleId,
            string dcsId,
            string displayName,
            IEnumerable<(string DeviceId, string SourceName)> profiles,
            int kneeboardCount = 0)
        {
            var deviceProfiles = profiles
                .Select(p => new DcsDeviceProfile(Guid.NewGuid(), p.DeviceId, null, "Controller", p.SourceName))
                .ToArray();
            var config = new DcsModuleConfiguration(
                new DcsModule(moduleId, dcsId, displayName),
                deviceProfiles,
                [], [], "test");
            var pages = Enumerable.Range(1, kneeboardCount)
                .Select(i => new KneeboardPage(Guid.NewGuid(), moduleId, null, KneeboardPageKind.Device, $"Page {i}", $"page-{i}.png", [], i))
                .ToArray();
            return new DcsEditorWorkspaceSnapshot(
                config, pages, [], [], [], [], [], new Dictionary<string, string>(StringComparer.Ordinal));
        }
        #endregion END private helpers
    }
}
