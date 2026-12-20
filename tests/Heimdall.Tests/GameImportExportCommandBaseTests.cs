using Heimdall.Application;
using Heimdall.Application.Games;
using Heimdall.Application.Interfaces;
using Heimdall.EliteDangerous;
using Heimdall.Infrastructure;
using Heimdall.TestSupport;
using Xunit;

namespace Heimdall.Tests
{
    /// <summary>Verifies shared import/export command base contracts and unique import-name allocation.</summary>
    public sealed class GameImportExportCommandBaseTests
    {
        #region BEGIN Public
        /// <summary>GameImportCommandBase admits imports, recovers workspaces, reports no persistence effects, and accepts non-null results.</summary>
        [Fact]
        public async Task Import_command_base_enforces_invariant_import_contract()
        {
            using var context = new ProfileWorkspaceContextProbe();
            var accepted = "";
            var command = new ProbeImportCommand(context, result => accepted = result);

            Assert.True(command.Availability.Enabled);
            var receipt = await command.ExecuteAsync("controls.binds", CancellationToken.None);
            Assert.Equal(WorkspaceOperationOutcome.Applied, receipt.Completion.Outcome);
            Assert.Equal("imported:controls.binds", accepted);
            Assert.False(receipt.Completion.Committed);

            var skipped = await command.ExecuteAsync("", CancellationToken.None);
            Assert.Equal(WorkspaceOperationOutcome.NoChange, skipped.Completion.Outcome);
        }

        /// <summary>GameExportCommandBase blocks unsaved or closed profiles and succeeds with OutputWrite effects when saved.</summary>
        [Fact]
        public async Task Export_command_base_gates_on_saved_profile_and_reports_output_write()
        {
            using var issuer = new OwnerLicenseTestIssuer();
            using var context = new ProfileWorkspaceContextProbe();
            var accepted = "";
            var command = new ProbeExportCommand(context, receipt => accepted = receipt.Message);

            var closed = command.Availability;
            Assert.False(closed.Enabled);
            Assert.Equal("Save the profile before exporting.", closed.Reason);

            context.Session = Open(issuer.Policy);
            Assert.False(command.Availability.Enabled);

            context.Revision = "rev-1";
            Assert.True(command.Availability.Enabled);
            var result = await command.ExecuteAsync("out", CancellationToken.None);
            Assert.Equal(WorkspaceOperationOutcome.Applied, result.Completion.Outcome);
            Assert.True(result.Completion.Committed);
            Assert.Equal("exported:out", accepted);

            var cancelled = await command.ExecuteAsync("", CancellationToken.None);
            Assert.Equal(WorkspaceOperationOutcome.NoChange, cancelled.Completion.Outcome);
        }

        /// <summary>UniqueImportName appends incrementing numeric suffixes when names collide case-insensitively.</summary>
        [Fact]
        public void UniqueImportName_appends_incrementing_suffix_on_collision()
        {
            var root = Path.Combine(Path.GetTempPath(), "heimdall-import-name-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                var store = new FileGameWorkspaceStore(root);
                var backend = new EliteDangerousProfileBackend();
                var profile = backend.Import("controls", new Dictionary<string, string>
                {
                    ["controls.binds"] = "<Root PresetName=\"Test\" MajorVersion=\"4\" MinorVersion=\"0\" />"
                });
                Assert.Equal("Squadrons Controls", GameStoreProfileCatalog.UniqueImportName(store, "Squadrons Controls"));
                store.Save(new(1, Guid.NewGuid(), "Squadrons Controls", profile, new()), null);
                Assert.Equal("squadrons controls 2", GameStoreProfileCatalog.UniqueImportName(store, "squadrons controls"));
                store.Save(new(1, Guid.NewGuid(), "Squadrons Controls 2", profile, new()), null);
                Assert.Equal("Squadrons Controls 3", GameStoreProfileCatalog.UniqueImportName(store, "Squadrons Controls", "elite-dangerous"));
            }
            finally { Directory.Delete(root, true); }
        }
        #endregion END Public

        #region BEGIN private helpers
        private static GameProfileSession Open(EditionPolicy policy)
        {
            var backend = new EliteDangerousProfileBackend();
            var profile = backend.Import("controls", new Dictionary<string, string>
            {
                ["controls.binds"] = "<Root PresetName=\"Test\" MajorVersion=\"4\" MinorVersion=\"0\" />"
            });
            return new(backend, new(1, Guid.NewGuid(), "Native", profile, new()), policy, [], () => []);
        }
        #endregion END private helpers
    }
}
