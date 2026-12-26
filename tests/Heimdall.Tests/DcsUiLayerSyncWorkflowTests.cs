using Heimdall.Application;
using Heimdall.Dcs;
using Heimdall.Domain;
using Heimdall.Infrastructure;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Heimdall.Tests
{
    /// <summary>Verifies DcsUiLayerSyncWorkflow multi-module composition, status formatting, and collision diagnostics.</summary>
    public sealed class DcsUiLayerSyncWorkflowTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "heimdall-sync-wf-" + Guid.NewGuid().ToString("N"));

        #region BEGIN Public
        /// <summary>FormatStateStatus preserves legacy messages and formats empty, multi-module, and clearing states accurately.</summary>
        [Fact]
        public void FormatStateStatus_handles_empty_legacy_and_multi_module_states()
        {
            Assert.Equal("No module is active in Fly Now!.", DcsUiLayerSyncWorkflow.FormatStateStatus(null, DcsFlyNowState.Empty));

            var legacy = new DcsFlyNowDeployment(Guid.NewGuid(), "F/A-18C", @"C:\DCS", ["a.lua"]);
            Assert.Contains("Active: F/A-18C", DcsUiLayerSyncWorkflow.FormatStateStatus(legacy, DcsFlyNowState.Empty), StringComparison.Ordinal);
            Assert.Contains("retry Clear", DcsUiLayerSyncWorkflow.FormatStateStatus(legacy with { Clearing = true }, DcsFlyNowState.Empty), StringComparison.Ordinal);

            var multiNoUi = new DcsFlyNowState(
                @"C:\DCS",
                [
                    new(Guid.NewGuid(), "F/A-18C", @"C:\DCS", ["a.lua"]),
                    new(Guid.NewGuid(), "F-16C", @"C:\DCS", ["b.lua"])
                ],
                null);
            var noUiText = DcsUiLayerSyncWorkflow.FormatStateStatus(null, multiNoUi);
            Assert.Contains("Deployed modules (2): F/A-18C, F-16C", noUiText, StringComparison.Ordinal);
            Assert.Contains("UI Layer: not synced", noUiText, StringComparison.Ordinal);

            var multiWithUi = multiNoUi with
            {
                ActiveUiLayer = new DcsFlyNowUiLayerDeployment(null, "Connected Rig", @"C:\DCS", ["Config/Input/UiLayer/modifiers.lua"], Clearing: true)
            };
            var withUiText = DcsUiLayerSyncWorkflow.FormatStateStatus(null, multiWithUi);
            Assert.Contains("UI Layer: Connected Rig (1 files)", withUiText, StringComparison.Ordinal);
            Assert.Contains("retry Clear", withUiText, StringComparison.Ordinal);
        }

        /// <summary>FormatSyncSummary and FormatCollisionReport include omitted modifiers, pruned bindings, and conflict details.</summary>
        [Fact]
        public void FormatSyncSummary_and_FormatCollisionReport_render_clear_diagnostics()
        {
            var result = new DcsUiLayerCompositionResult(
                new Dictionary<string, byte[]> { ["Config/Input/UiLayer/modifiers.lua"] = [1] },
                ["Config/Input/UiLayer/joystick/ab9.diff.lua"],
                ["Config/Input/UiLayer/joystick/sidestick.diff.lua"],
                [new("F16_SHIFT", "Sidestick {22222222-2222-2222-2222-222222222222}", Guid.NewGuid(), "F-16C")],
                [new("Config/Input/UiLayer/joystick/tqs.diff.lua", "VR Spyglass", "JOY_BTN11", ["F16_SHIFT"])],
                [new("Modifier", "MOD_1", "F/A-18C", "AB9 [JOY_BTN4, Hold]", "F-16C", "Sidestick [JOY_BTN3, Hold]")]);

            var summary = DcsUiLayerSyncWorkflow.FormatSyncSummary(result, @"C:\DCS");
            Assert.Contains("1 files, 1 connected profile(s)", summary, StringComparison.Ordinal);
            Assert.Contains("Omitted 1 disconnected modifier(s): F16_SHIFT", summary, StringComparison.Ordinal);
            Assert.Contains("Omitted 1 disconnected controller profile(s)", summary, StringComparison.Ordinal);
            Assert.Contains("Pruned 1 dependent binding(s)", summary, StringComparison.Ordinal);

            var report = DcsUiLayerSyncWorkflow.FormatCollisionReport(result);
            Assert.Contains("[Modifier] MOD_1", report, StringComparison.Ordinal);
            Assert.Contains("F/A-18C (AB9 [JOY_BTN4, Hold]) vs F-16C (Sidestick [JOY_BTN3, Hold])", report, StringComparison.Ordinal);
        }

        /// <summary>ComposeForModulesAsync loads saved modules from SQLite, extracts UI Layer files, and rejects missing modules.</summary>
        [Fact]
        public async Task ComposeForModulesAsync_reads_saved_workspaces_and_fails_on_missing_module()
        {
            Directory.CreateDirectory(_root);
            var connection = "Data Source=" + Path.Combine(_root, "ipia.db") + ";Pooling=False";
            await new SqliteMigrationRunner(connection).MigrateAsync();
            var repo = new DcsSqliteEditorWorkspaceRepository(connection);

            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                DcsUiLayerSyncWorkflow.ComposeForModulesAsync(repo, [Guid.NewGuid()], new HashSet<Guid>()));

            var moduleId = Guid.NewGuid();
            var profileId = Guid.NewGuid();
            var stickGuid = Guid.Parse("11111111-1111-1111-1111-111111111111");
            var stickFile = $"MOZA AB9 {{{stickGuid:D}}}.diff.lua";
            var config = new DcsModuleConfiguration(
                new DcsModule(moduleId, "FA-18C_hornet", "F/A-18C"),
                [new DcsDeviceProfile(profileId, "ab9", null, "Stick", stickFile)],
                [], [], "test");
            var management = new DcsWorkspaceManagement(
                [new DcsWorkspaceDevice(profileId, AssignmentLayer.UiLayer, stickFile, "ab9", "Stick", stickGuid)],
                [new DcsWorkspaceModifier(AssignmentLayer.UiLayer, profileId, "AB9_SHIFT", "JOY_BTN4", "AB9 Shift", ModifierMode.Hold, $"MOZA AB9 {{{stickGuid:D}}}")]);
            var diagram = new UiLayerDiagram("ab9", null, "ab9.svg", 400, 400, [], [])
            {
                ProfileId = profileId,
                Svg = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"400\" height=\"400\"></svg>",
                Controls = [new HardwareGraphicControl("btn4", "Button 4", "JOY_BTN4", 10, 10, 80, 24, false)]
            };
            var sources = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [DcsWorkspaceManagement.SourcePath] = System.Text.Json.JsonSerializer.Serialize(management),
                ["config/ipia-ui-" + profileId.ToString("N") + ".lua"] = "local diff = { [\"keyDiffs\"] = {} }\nreturn diff\n"
            };
            var snapshot = new DcsEditorWorkspaceSnapshot(
                config, [], [], [diagram], [], [], [], new Dictionary<string, string>(StringComparer.Ordinal), sources);
            await repo.SaveAsync(snapshot);

            var connected = await DcsUiLayerSyncWorkflow.ComposeForModulesAsync(repo, [moduleId], new HashSet<Guid> { stickGuid });
            Assert.True(connected.IsDeployable);
            Assert.Empty(connected.OmittedModifiers);

            var disconnected = await DcsUiLayerSyncWorkflow.ComposeForModulesAsync(repo, [moduleId], new HashSet<Guid>());
            Assert.True(disconnected.IsDeployable);
            Assert.Single(disconnected.OmittedModifiers);
            Assert.Equal("AB9_SHIFT", disconnected.OmittedModifiers[0].Name);
        }

        /// <summary>Cleans up temporary test databases.</summary>
        public void Dispose()
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(_root))
                Directory.Delete(_root, true);
        }
        #endregion END Public
    }
}
