using System.Text;
using System.Text.Json;
using Heimdall.Application;
using Heimdall.Application.Interfaces;
using Heimdall.Infrastructure;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Heimdall.Tests
{
    /// <summary>Exercises two-layer multi-module Fly Now! deployment, UI Layer swapping, legacy journal upgrade, and rollback.</summary>
    public sealed class MultiModuleFlyNowTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "heimdall-multifly-" + Guid.NewGuid().ToString("N"));

        #region BEGIN Public
        /// <summary>Multiple aircraft modules deploy independently without touching Config/Input/UiLayer or each other, and clear individually.</summary>
        [Fact]
        public async Task Multiple_modules_deploy_and_clear_independently_without_touching_ui_layer()
        {
            var (service, destination, builder, _) = await CreateServiceAsync();
            var hornetId = Guid.NewGuid();
            var viperId = Guid.NewGuid();

            builder.SetPayload(hornetId, "F/A-18C", new Dictionary<string, byte[]>
            {
                ["Config/Input/FA-18C_hornet/modifiers.lua"] = Encoding.UTF8.GetBytes("hornet-mods"),
                ["KNEEBOARD/FA-18C_hornet/01.png"] = [1, 2, 3],
                ["Config/Input/UiLayer/modifiers.lua"] = Encoding.UTF8.GetBytes("should-not-write-from-module")
            });
            builder.SetPayload(viperId, "F-16C", new Dictionary<string, byte[]>
            {
                ["Config/Input/F-16C_50/modifiers.lua"] = Encoding.UTF8.GetBytes("viper-mods"),
                ["KNEEBOARD/F-16C_50/01.png"] = [4, 5, 6],
                ["Config/Input/UiLayer/modifiers.lua"] = Encoding.UTF8.GetBytes("should-not-write-from-viper")
            });

            var afterHornet = await service.DeployModuleAsync(hornetId, destination);
            Assert.Single(afterHornet.Modules);
            Assert.Null(afterHornet.ActiveUiLayer);
            Assert.False(File.Exists(Path.Combine(destination, "Config/Input/UiLayer/modifiers.lua")));

            var afterBoth = await service.DeployModuleAsync(viperId, destination);
            Assert.Equal(2, afterBoth.Modules.Count);
            Assert.True(File.Exists(Path.Combine(destination, "Config/Input/FA-18C_hornet/modifiers.lua")));
            Assert.True(File.Exists(Path.Combine(destination, "Config/Input/F-16C_50/modifiers.lua")));

            // Clear F-16C only: F/A-18C stays intact on disk and in state.
            var afterClearViper = await service.ClearModuleAsync(viperId);
            Assert.Single(afterClearViper.Modules);
            Assert.Equal(hornetId, afterClearViper.Modules[0].ModuleId);
            Assert.False(File.Exists(Path.Combine(destination, "Config/Input/F-16C_50/modifiers.lua")));
            Assert.True(File.Exists(Path.Combine(destination, "Config/Input/FA-18C_hornet/modifiers.lua")));

            // Clearing a module that is not deployed is a no-op.
            var afterNoOp = await service.ClearModuleAsync(Guid.NewGuid());
            Assert.Single(afterNoOp.Modules);

            // Clearing the last remaining module leaves an empty state.
            var afterClearAll = await service.ClearModuleAsync(hornetId);
            Assert.True(afterClearAll.IsEmpty);
            Assert.False(File.Exists(Path.Combine(destination, "Config/Input/FA-18C_hornet/modifiers.lua")));
        }

        /// <summary>DeployUiLayerAsync atomically swaps global UI Layer files, deletes obsolete controller diffs, and leaves deployed modules intact.</summary>
        [Fact]
        public async Task UiLayer_deploys_swaps_and_clears_independently_of_deployed_modules()
        {
            var (service, destination, builder, _) = await CreateServiceAsync();
            var hornetId = Guid.NewGuid();
            builder.SetPayload(hornetId, "F/A-18C", new Dictionary<string, byte[]>
            {
                ["Config/Input/FA-18C_hornet/modifiers.lua"] = Encoding.UTF8.GetBytes("hornet")
            });
            await service.DeployModuleAsync(hornetId, destination);

            // Deploy Rig A (sidestick)
            var rigA = await service.DeployUiLayerAsync(null, "Sidestick Rig", destination, new Dictionary<string, byte[]>
            {
                ["Config/Input/UiLayer/modifiers.lua"] = Encoding.UTF8.GetBytes("sidestick-mods"),
                ["Config/Input/UiLayer/joystick/sidestick.diff.lua"] = Encoding.UTF8.GetBytes("sidestick-diff")
            });
            Assert.NotNull(rigA.ActiveUiLayer);
            Assert.Equal("Sidestick Rig", rigA.ActiveUiLayer!.Label);
            Assert.True(File.Exists(Path.Combine(destination, "Config/Input/UiLayer/joystick/sidestick.diff.lua")));

            // Swap to Rig B (Moza AB9 center stick) -> obsolete sidestick.diff.lua is removed, hornet stays intact
            var rigB = await service.DeployUiLayerAsync(hornetId, "Center Stick AB9", destination, new Dictionary<string, byte[]>
            {
                ["Config/Input/UiLayer/modifiers.lua"] = Encoding.UTF8.GetBytes("ab9-mods"),
                ["Config/Input/UiLayer/joystick/ab9.diff.lua"] = Encoding.UTF8.GetBytes("ab9-diff")
            });
            Assert.Equal("Center Stick AB9", rigB.ActiveUiLayer!.Label);
            Assert.Equal("ab9-mods", File.ReadAllText(Path.Combine(destination, "Config/Input/UiLayer/modifiers.lua")));
            Assert.True(File.Exists(Path.Combine(destination, "Config/Input/UiLayer/joystick/ab9.diff.lua")));
            Assert.False(File.Exists(Path.Combine(destination, "Config/Input/UiLayer/joystick/sidestick.diff.lua")));
            Assert.True(File.Exists(Path.Combine(destination, "Config/Input/FA-18C_hornet/modifiers.lua")));

            // Clear UI Layer only -> hornet remains deployed
            var clearedUi = await service.ClearUiLayerAsync();
            Assert.Null(clearedUi.ActiveUiLayer);
            Assert.Single(clearedUi.Modules);
            Assert.False(File.Exists(Path.Combine(destination, "Config/Input/UiLayer/modifiers.lua")));
            Assert.True(File.Exists(Path.Combine(destination, "Config/Input/FA-18C_hornet/modifiers.lua")));

            // ClearAsync clears remaining module
            await service.ClearAsync();
            Assert.True((await service.GetStateAsync()).IsEmpty);
            Assert.False(File.Exists(Path.Combine(destination, "Config/Input/FA-18C_hornet/modifiers.lua")));
        }

        /// <summary>DeployUiLayerAsync rejects non-UiLayer paths, empty payloads, and mismatched destinations.</summary>
        [Fact]
        public async Task UiLayer_and_module_guards_reject_invalid_paths_and_destination_changes()
        {
            var (service, destination, builder, _) = await CreateServiceAsync();
            var other = Path.Combine(_root, "DCS-other");
            Directory.CreateDirectory(other);

            await Assert.ThrowsAsync<InvalidDataException>(() =>
                service.DeployUiLayerAsync(null, "Empty", destination, new Dictionary<string, byte[]>()));
            await Assert.ThrowsAsync<InvalidDataException>(() =>
                service.DeployUiLayerAsync(null, "Wrong Scope", destination, new Dictionary<string, byte[]>
                {
                    ["Config/Input/FA-18C_hornet/modifiers.lua"] = [1]
                }));

            var moduleId = Guid.NewGuid();
            builder.SetPayload(moduleId, "F/A-18C", new Dictionary<string, byte[]>
            {
                ["Config/Input/FA-18C_hornet/modifiers.lua"] = [1]
            });
            await service.DeployModuleAsync(moduleId, destination);

            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                service.DeployModuleAsync(Guid.NewGuid(), other));
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                service.DeployUiLayerAsync(null, "Wrong Dest", other, new Dictionary<string, byte[]>
                {
                    ["Config/Input/UiLayer/modifiers.lua"] = [1]
                }));
        }

        /// <summary>Legacy v1 single-module journals seamlessly upgrade into two-layer state for multi-module workflows.</summary>
        [Fact]
        public async Task Legacy_v1_journal_upgrades_into_two_layer_state()
        {
            var (service, destination, builder, connection) = await CreateServiceAsync();
            var hornetId = Guid.NewGuid();
            var legacyActive = new DcsFlyNowDeployment(
                hornetId, "F/A-18C", destination,
                ["Config/Input/FA-18C_hornet/modifiers.lua", "Config/Input/UiLayer/modifiers.lua"]);

            await using (var db = new SqliteConnection(connection))
            {
                await db.OpenAsync();
                using var cmd = db.CreateCommand();
                cmd.CommandText = "INSERT INTO fly_now_deployment VALUES(1,$json)";
                cmd.Parameters.AddWithValue("$json", JsonSerializer.Serialize(new
                {
                    Active = legacyActive,
                    Previous = (DcsFlyNowDeployment?)null,
                    BackupFolder = "",
                    ReplacedFiles = new Dictionary<string, bool>(),
                    Writing = false
                }));
                await cmd.ExecuteNonQueryAsync();
            }

            var upgraded = await service.GetStateAsync();
            Assert.Equal(destination, upgraded.Destination);
            Assert.Single(upgraded.Modules);
            Assert.Equal(["Config/Input/FA-18C_hornet/modifiers.lua"], upgraded.Modules[0].Files);
            Assert.NotNull(upgraded.ActiveUiLayer);
            Assert.Equal(["Config/Input/UiLayer/modifiers.lua"], upgraded.ActiveUiLayer!.Files);

            // Adding a second module now succeeds on top of the upgraded legacy state.
            var viperId = Guid.NewGuid();
            builder.SetPayload(viperId, "F-16C", new Dictionary<string, byte[]>
            {
                ["Config/Input/F-16C_50/modifiers.lua"] = Encoding.UTF8.GetBytes("viper")
            });
            var both = await service.DeployModuleAsync(viperId, destination);
            Assert.Equal(2, both.Modules.Count);
            Assert.NotNull(both.ActiveUiLayer);
        }

        /// <summary>An interrupted v2 UI Layer swap rolls back overwritten files, deleted obsolete files, and PreviousState.</summary>
        [Fact]
        public async Task Interrupted_v2_ui_layer_swap_rolls_back_completely()
        {
            var (service, destination, builder, connection) = await CreateServiceAsync();
            var hornetId = Guid.NewGuid();
            builder.SetPayload(hornetId, "F/A-18C", new Dictionary<string, byte[]>
            {
                ["Config/Input/FA-18C_hornet/modifiers.lua"] = Encoding.UTF8.GetBytes("hornet")
            });
            await service.DeployModuleAsync(hornetId, destination);
            var previousState = await service.DeployUiLayerAsync(null, "Rig A", destination, new Dictionary<string, byte[]>
            {
                ["Config/Input/UiLayer/modifiers.lua"] = Encoding.UTF8.GetBytes("rigA-mods"),
                ["Config/Input/UiLayer/joystick/sidestick.diff.lua"] = Encoding.UTF8.GetBytes("sidestick")
            });

            // Simulate crash mid-swap to Rig B: modifiers.lua partially overwritten, sidestick deleted, ab9 partially written.
            var backup = Path.Combine(_root, "backups", "interrupted-v2");
            Write(Path.Combine(backup, "original", "Config/Input/UiLayer/modifiers.lua"), "rigA-mods");
            Write(Path.Combine(backup, "original", "Config/Input/UiLayer/joystick/sidestick.diff.lua"), "sidestick");
            Write(Path.Combine(destination, "Config/Input/UiLayer/modifiers.lua"), "partial-rigB");
            File.Delete(Path.Combine(destination, "Config/Input/UiLayer/joystick/sidestick.diff.lua"));
            Write(Path.Combine(destination, "Config/Input/UiLayer/joystick/ab9.diff.lua"), "partial-ab9");

            var candidateState = previousState with
            {
                ActiveUiLayer = new DcsFlyNowUiLayerDeployment(null, "Rig B", destination,
                    ["Config/Input/UiLayer/joystick/ab9.diff.lua", "Config/Input/UiLayer/modifiers.lua"])
            };
            await using (var db = new SqliteConnection(connection))
            {
                await db.OpenAsync();
                using var cmd = db.CreateCommand();
                cmd.CommandText = "INSERT INTO fly_now_deployment VALUES(1,$json) ON CONFLICT(id) DO UPDATE SET journal_json=excluded.journal_json";
                cmd.Parameters.AddWithValue("$json", JsonSerializer.Serialize(new
                {
                    Active = (DcsFlyNowDeployment?)null,
                    Previous = (DcsFlyNowDeployment?)null,
                    BackupFolder = backup,
                    ReplacedFiles = new Dictionary<string, bool>
                    {
                        ["Config/Input/UiLayer/modifiers.lua"] = true,
                        ["Config/Input/UiLayer/joystick/sidestick.diff.lua"] = true,
                        ["Config/Input/UiLayer/joystick/ab9.diff.lua"] = false
                    },
                    Writing = true,
                    State = candidateState,
                    PreviousState = previousState
                }));
                await cmd.ExecuteNonQueryAsync();
            }

            var recovered = await service.GetStateAsync();
            Assert.Equal("Rig A", recovered.ActiveUiLayer!.Label);
            Assert.Single(recovered.Modules);
            Assert.Equal("rigA-mods", File.ReadAllText(Path.Combine(destination, "Config/Input/UiLayer/modifiers.lua")));
            Assert.Equal("sidestick", File.ReadAllText(Path.Combine(destination, "Config/Input/UiLayer/joystick/sidestick.diff.lua")));
            Assert.False(File.Exists(Path.Combine(destination, "Config/Input/UiLayer/joystick/ab9.diff.lua")));
        }

        /// <summary>DcsIsolatedFlyNowService returns empty state and rejects all new multi-module and UI Layer write operations.</summary>
        [Fact]
        public async Task Isolated_service_blocks_all_two_layer_write_operations()
        {
            var isolated = new DcsIsolatedFlyNowService();
            Assert.True((await isolated.GetStateAsync()).IsEmpty);
            await Assert.ThrowsAsync<InvalidOperationException>(() => isolated.DeployModuleAsync(Guid.NewGuid(), _root));
            await Assert.ThrowsAsync<InvalidOperationException>(() => isolated.ClearModuleAsync(Guid.NewGuid()));
            await Assert.ThrowsAsync<InvalidOperationException>(() => isolated.DeployUiLayerAsync(null, "Rig", _root, new Dictionary<string, byte[]>()));
            await Assert.ThrowsAsync<InvalidOperationException>(() => isolated.ClearUiLayerAsync());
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
        private async Task<(DcsSqliteFlyNowService Service, string Destination, MultiModuleFlyNowPayloadBuilder Builder, string Connection)> CreateServiceAsync()
        {
            var destination = Path.Combine(_root, "DCS");
            Directory.CreateDirectory(destination);
            var connection = "Data Source=" + Path.Combine(_root, "ipia.db") + ";Pooling=False";
            await new SqliteMigrationRunner(connection).MigrateAsync();
            var builder = new MultiModuleFlyNowPayloadBuilder();
            return (new DcsSqliteFlyNowService(connection, Path.Combine(_root, "backups"), builder), destination, builder, connection);
        }

        private static void Write(string path, string content)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, content);
        }
        #endregion END private helpers
    }
}
