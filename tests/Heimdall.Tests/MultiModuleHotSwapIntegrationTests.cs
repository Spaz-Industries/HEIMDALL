using System.Text;
using System.Text.Json;
using Heimdall.Application;
using Heimdall.Dcs;
using Heimdall.Domain;
using Heimdall.Infrastructure;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Heimdall.Tests
{
    /// <summary>End-to-end integration tests for multi-module DCS Fly Now! and Mode A hot-swap UI Layer synchronization.</summary>
    public sealed class MultiModuleHotSwapIntegrationTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "heimdall-hotswap-" + Guid.NewGuid().ToString("N"));
        private static readonly Guid Ab9Guid = Guid.Parse("11111111-1111-1111-1111-111111111111");
        private static readonly Guid SidestickGuid = Guid.Parse("22222222-2222-2222-2222-222222222222");
        private static readonly Guid ThrottleGuid = Guid.Parse("33333333-3333-3333-3333-333333333333");

        private static readonly string Ab9Name = $"MOZA AB9 {{{Ab9Guid:D}}}";
        private static readonly string SidestickName = $"F16 Sidestick {{{SidestickGuid:D}}}";
        private static readonly string ThrottleName = $"Viper TQS {{{ThrottleGuid:D}}}";

        #region BEGIN Public
        /// <summary>Deploys F/A-18C and F-16C together, hot-swaps UI Layer between AB9 and Sidestick rigs, survives restart, and clears cleanly.</summary>
        [Fact]
        public async Task Multi_module_deploy_and_connected_rig_hot_swap_end_to_end()
        {
            Directory.CreateDirectory(_root);
            var destination = Path.Combine(_root, "DCS");
            Directory.CreateDirectory(destination);
            File.WriteAllText(Path.Combine(destination, "unrelated.txt"), "keep");

            var connection = "Data Source=" + Path.Combine(_root, "ipia.db") + ";Pooling=False";
            await new SqliteMigrationRunner(connection).MigrateAsync();
            var repo = new DcsSqliteEditorWorkspaceRepository(connection);
            var backups = Path.Combine(_root, "FlyNowBackups");
            var flyNow = new DcsSqliteFlyNowService(connection, backups, new DcsFlyNowPayloadBuilder(repo));

            // Save two complete managed DCS modules: F/A-18C (AB9 + Throttle) and F-16C (Sidestick + Throttle).
            var hornetId = await SaveManagedModuleAsync(
                repo, "FA-18C_hornet", "F/A-18C Hornet",
                Ab9Guid, Ab9Name, "AB9_SHIFT", "JOY_BTN4",
                "d2605", "VR Spyglass", "JOY_BTN11");
            var viperId = await SaveManagedModuleAsync(
                repo, "F-16C_50", "F-16C Viper",
                SidestickGuid, SidestickName, "F16_SHIFT", "JOY_BTN3",
                "d2606", "VR Recenter", "JOY_BTN12");

            // Step 1: Deploy both aircraft modules without touching Config/Input/UiLayer/.
            var afterHornet = await flyNow.DeployModuleAsync(hornetId, destination);
            var afterBoth = await flyNow.DeployModuleAsync(viperId, destination);
            Assert.Equal(2, afterBoth.Modules.Count);
            Assert.Null(afterBoth.ActiveUiLayer);
            Assert.True(File.Exists(Path.Combine(destination, "Config/Input/FA-18C_hornet/modifiers.lua")));
            Assert.True(File.Exists(Path.Combine(destination, "Config/Input/F-16C_50/modifiers.lua")));
            Assert.False(File.Exists(Path.Combine(destination, "Config/Input/UiLayer/modifiers.lua")));

            // Step 2: Rig 1 — AB9 + Throttle connected, F-16 Sidestick unplugged.
            var rig1Composition = await DcsUiLayerSyncWorkflow.ComposeForModulesAsync(
                repo, [hornetId, viperId], new HashSet<Guid> { Ab9Guid, ThrottleGuid });
            Assert.True(rig1Composition.IsDeployable);
            Assert.Contains(rig1Composition.OmittedModifiers, m => m.Name == "F16_SHIFT");
            Assert.Contains(rig1Composition.PrunedBindings, b => b.CommandName == "VR Recenter");

            var rig1State = await flyNow.DeployUiLayerAsync(null, "Center Stick AB9", destination, rig1Composition.Files);
            Assert.NotNull(rig1State.ActiveUiLayer);
            Assert.True(File.Exists(Path.Combine(destination, $"Config/Input/UiLayer/joystick/{Ab9Name}.diff.lua")));
            Assert.False(File.Exists(Path.Combine(destination, $"Config/Input/UiLayer/joystick/{SidestickName}.diff.lua")));
            AssertNoDanglingUiLayerModifiers(destination);

            var rig1Mods = ReadUiLayerModifiers(destination);
            Assert.Contains("AB9_SHIFT", rig1Mods);
            Assert.DoesNotContain("F16_SHIFT", rig1Mods);

            // Step 3: Hot-swap to Rig 2 — F-16 Sidestick + Throttle connected, AB9 unplugged.
            var rig2Composition = await DcsUiLayerSyncWorkflow.ComposeForModulesAsync(
                repo, [hornetId, viperId], new HashSet<Guid> { SidestickGuid, ThrottleGuid });
            Assert.True(rig2Composition.IsDeployable);
            Assert.Contains(rig2Composition.OmittedModifiers, m => m.Name == "AB9_SHIFT");
            Assert.Contains(rig2Composition.PrunedBindings, b => b.CommandName == "VR Spyglass");

            var rig2State = await flyNow.DeployUiLayerAsync(null, "Sidestick F-16", destination, rig2Composition.Files);
            Assert.Equal("Sidestick F-16", rig2State.ActiveUiLayer!.Label);
            Assert.False(File.Exists(Path.Combine(destination, $"Config/Input/UiLayer/joystick/{Ab9Name}.diff.lua")));
            Assert.True(File.Exists(Path.Combine(destination, $"Config/Input/UiLayer/joystick/{SidestickName}.diff.lua")));
            AssertNoDanglingUiLayerModifiers(destination);

            var rig2Mods = ReadUiLayerModifiers(destination);
            Assert.Contains("F16_SHIFT", rig2Mods);
            Assert.DoesNotContain("AB9_SHIFT", rig2Mods);

            // Both aircraft modules remain intact on disk after hot-swap.
            Assert.True(File.Exists(Path.Combine(destination, "Config/Input/FA-18C_hornet/modifiers.lua")));
            Assert.True(File.Exists(Path.Combine(destination, "Config/Input/F-16C_50/modifiers.lua")));

            // Step 4: Restart service, clear only F-16C, verify F/A-18C + UI Layer remain, then Clear All.
            var reopened = new DcsSqliteFlyNowService(connection, backups, new DcsFlyNowPayloadBuilder(repo));
            var persisted = await reopened.GetStateAsync();
            Assert.Equal(2, persisted.Modules.Count);
            Assert.Equal("Sidestick F-16", persisted.ActiveUiLayer!.Label);

            var afterClearViper = await reopened.ClearModuleAsync(viperId);
            Assert.Single(afterClearViper.Modules);
            Assert.False(File.Exists(Path.Combine(destination, "Config/Input/F-16C_50/modifiers.lua")));
            Assert.True(File.Exists(Path.Combine(destination, "Config/Input/FA-18C_hornet/modifiers.lua")));
            Assert.True(File.Exists(Path.Combine(destination, "Config/Input/UiLayer/modifiers.lua")));

            await reopened.ClearAsync();
            Assert.True((await reopened.GetStateAsync()).IsEmpty);
            Assert.False(File.Exists(Path.Combine(destination, "Config/Input/FA-18C_hornet/modifiers.lua")));
            Assert.False(File.Exists(Path.Combine(destination, "Config/Input/UiLayer/modifiers.lua")));
            Assert.Equal("keep", File.ReadAllText(Path.Combine(destination, "unrelated.txt")));
        }

        /// <summary>Cleans up temporary test folders.</summary>
        public void Dispose()
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(_root))
                Directory.Delete(_root, true);
        }
        #endregion END Public

        #region BEGIN private helpers
        private static async Task<Guid> SaveManagedModuleAsync(
            DcsSqliteEditorWorkspaceRepository repo,
            string dcsId,
            string displayName,
            Guid stickGuid,
            string stickNativeName,
            string modifierName,
            string modifierKey,
            string shiftedCommandId,
            string shiftedCommandName,
            string throttleShiftedKey)
        {
            var moduleId = Guid.NewGuid();
            var stickProfileId = Guid.NewGuid();
            var throttleProfileId = Guid.NewGuid();
            var stickFile = stickNativeName + ".diff.lua";
            var throttleFile = ThrottleName + ".diff.lua";

            var config = new DcsModuleConfiguration(
                new DcsModule(moduleId, dcsId, displayName),
                [
                    new DcsDeviceProfile(stickProfileId, "stick-" + dcsId, null, "Stick", stickFile),
                    new DcsDeviceProfile(throttleProfileId, "throttle", null, "Throttle", throttleFile)
                ],
                [], [], "integration-test");

            var stickDiagram = new UiLayerDiagram("stick-" + dcsId, null, "stick.svg", 400, 400, [], [])
            {
                ProfileId = stickProfileId,
                Svg = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"400\" height=\"400\"></svg>",
                Controls = [new HardwareGraphicControl("btn4", "Modifier", modifierKey, 10, 10, 80, 24, false)]
            };
            var throttleDiagram = new UiLayerDiagram("throttle", null, "throttle.svg", 400, 400, [], [])
            {
                ProfileId = throttleProfileId,
                Svg = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"400\" height=\"400\"></svg>",
                Controls =
                [
                    new HardwareGraphicControl("btn10", "Zoom", "JOY_BTN10", 10, 10, 80, 24, false),
                    new HardwareGraphicControl("btn11", "Shifted", throttleShiftedKey, 10, 40, 80, 24, false)
                ]
            };

            var management = new DcsWorkspaceManagement(
                [
                    new DcsWorkspaceDevice(stickProfileId, AssignmentLayer.Module, stickFile, "stick-" + dcsId, "Stick", stickGuid),
                    new DcsWorkspaceDevice(stickProfileId, AssignmentLayer.UiLayer, stickFile, "stick-" + dcsId, "Stick", stickGuid),
                    new DcsWorkspaceDevice(throttleProfileId, AssignmentLayer.UiLayer, throttleFile, "throttle", "Throttle", ThrottleGuid)
                ],
                [
                    new DcsWorkspaceModifier(AssignmentLayer.UiLayer, stickProfileId, modifierName, modifierKey, modifierName, ModifierMode.Hold, stickNativeName)
                ]);

            var throttleUiLua = $$"""
                local diff = {
                  ["keyDiffs"] = {
                    ["d2604"] = { ["added"] = { [1] = { ["key"] = "JOY_BTN10" } }, ["name"] = "VR Zoom" },
                    ["{{shiftedCommandId}}"] = { ["added"] = { [1] = { ["key"] = "{{throttleShiftedKey}}", ["reformers"] = { [1] = "{{modifierName}}" } } }, ["name"] = "{{shiftedCommandName}}" },
                  },
                }
                return diff
                """;

            var kneeboardManifest = JsonSerializer.Serialize(new
            {
                profiles = new Dictionary<string, string>
                {
                    ["stick"] = stickFile,
                    ["throttle"] = throttleFile
                },
                pages = new[]
                {
                    new { profile = "stick", file = "01-STICK", title = "STICK", kicker = "CONTROLS" },
                    new { profile = "throttle", file = "02-THROTTLE", title = "THROTTLE", kicker = "CONTROLS" }
                },
                summaryPages = new[]
                {
                    new
                    {
                        type = "summary",
                        file = "00-OVERVIEW",
                        title = "OVERVIEW",
                        kicker = "DEVICES",
                        items = new[] { new { key = "STICK", text = "Flight controls", accent = "blue" } }
                    }
                }
            });

            var sources = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [DcsWorkspaceManagement.SourcePath] = JsonSerializer.Serialize(management),
                ["config/ipia-ui-" + stickProfileId.ToString("N") + ".lua"] = "local diff = { [\"keyDiffs\"] = {} }\nreturn diff\n",
                ["config/ipia-ui-" + throttleProfileId.ToString("N") + ".lua"] = throttleUiLua,
                ["config/kneeboard.json"] = kneeboardManifest
            };

            var summaryPage = new KneeboardPage(
                Guid.NewGuid(), moduleId, null, KneeboardPageKind.Summary, "00-OVERVIEW", "Overview", [], 0);
            var stickPage = new KneeboardPage(
                Guid.NewGuid(), moduleId, null, KneeboardPageKind.Device, "01-STICK", "Stick", [stickProfileId], 1);
            var throttlePage = new KneeboardPage(
                Guid.NewGuid(), moduleId, null, KneeboardPageKind.Device, "02-THROTTLE", "Throttle", [throttleProfileId], 2);

            var snapshot = new DcsEditorWorkspaceSnapshot(
                config,
                [summaryPage, stickPage, throttlePage],
                [],
                [stickDiagram, throttleDiagram],
                [],
                [
                    new DcsCommandDefinition(Guid.NewGuid(), moduleId, "d2604", "VR Zoom", "General", false),
                    new DcsCommandDefinition(Guid.NewGuid(), moduleId, shiftedCommandId, shiftedCommandName, "General", false)
                ],
                [
                    new DcsDraftAssignment(
                        new DcsDraftAssignmentSlot(moduleId, throttleProfileId, AssignmentLayer.UiLayer, BindingSection.Key, "JOY_BTN10"),
                        new("d2604", "VR Zoom", false, AssignmentLayer.UiLayer)),
                    new DcsDraftAssignment(
                        new DcsDraftAssignmentSlot(moduleId, throttleProfileId, AssignmentLayer.UiLayer, BindingSection.Key, throttleShiftedKey, modifierName),
                        new(shiftedCommandId, shiftedCommandName, false, AssignmentLayer.UiLayer))
                ],
                new Dictionary<string, string>(StringComparer.Ordinal),
                sources);

            await repo.SaveAsync(snapshot);
            return moduleId;
        }

        private static string[] ReadUiLayerModifiers(string destination)
        {
            var lua = File.ReadAllText(Path.Combine(destination, "Config/Input/UiLayer/modifiers.lua"));
            return DcsLuaParser.ParseModifiers(lua).Select(m => m.Name).ToArray();
        }

        private static void AssertNoDanglingUiLayerModifiers(string destination)
        {
            var declared = ReadUiLayerModifiers(destination).ToHashSet(StringComparer.Ordinal);
            var uiDir = Path.Combine(destination, "Config/Input/UiLayer");
            foreach (var diffFile in Directory.GetFiles(uiDir, "*.diff.lua", SearchOption.AllDirectories))
            {
                var bindings = DcsLuaParser.ParseProfile(File.ReadAllText(diffFile), Guid.NewGuid());
                foreach (var reformer in bindings.Where(b => b.Disposition != BindingDisposition.Removed).SelectMany(b => b.Reformers))
                    Assert.Contains(reformer, declared);
            }
        }
        #endregion END private helpers
    }
}
