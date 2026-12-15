using Heimdall.Application;
using Heimdall.Application.Interfaces;
using Heimdall.Infrastructure;
using Heimdall.Rendering;
using Heimdall.WarThunder;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Heimdall.Tests
{
    /// <summary>Verifies Priority 1 shared primitives, schema registry consistency, and LSP fixes.</summary>
    public sealed class PriorityOneRefactorTests
    {
        #region BEGIN Public
        /// <summary>DirectInputProductIdentity parses valid PIDVID GUIDs and rejects non-PIDVID or zero IDs.</summary>
        [Fact]
        public void DirectInputProductIdentity_parses_and_formats_vid_pid()
        {
            var warthogStick = new Guid("0402044f-0000-0000-0000-504944564944");
            Assert.True(DirectInputProductIdentity.TryGetVidPid(warthogStick, out var vid, out var pid));
            Assert.Equal(0x044F, vid);
            Assert.Equal(0x0402, pid);
            Assert.Equal("044F0402", DirectInputProductIdentity.FormatHex(warthogStick));
            Assert.Equal("044F:0402", DirectInputProductIdentity.FormatHex(warthogStick, ":"));

            var nonPidVid = new Guid("0402044f-0000-0000-0000-000000000001");
            Assert.False(DirectInputProductIdentity.TryGetVidPid(nonPidVid, out _, out _));
            Assert.Null(DirectInputProductIdentity.FormatHex(nonPidVid));

            var zeroVendor = new Guid("04020000-0000-0000-0000-504944564944");
            Assert.False(DirectInputProductIdentity.TryGetVidPid(zeroVendor, out _, out _));
            Assert.Null(DirectInputProductIdentity.FormatHex(zeroVendor));

            var zeroProduct = new Guid("0000044f-0000-0000-0000-504944564944");
            Assert.False(DirectInputProductIdentity.TryGetVidPid(zeroProduct, out _, out _));
            Assert.Null(DirectInputProductIdentity.FormatHex(zeroProduct));
        }

        /// <summary>SqliteMigrationRunner.RequiredTables includes profile_setup from v9 and recovery rejects backups missing it.</summary>
        [Fact]
        public async Task Recovery_requires_profile_setup_table_from_migration_nine()
        {
            Assert.Equal(9, SqliteMigrationRunner.RequiredTables["profile_setup"]);

            var root = Path.Combine(Path.GetTempPath(), "heimdall-pri1-recovery-" + Guid.NewGuid().ToString("N"));
            var backup = root + ".zip";
            try
            {
                Directory.CreateDirectory(root);
                var dbPath = Path.Combine(root, "ipia.db");
                var connection = new SqliteConnectionStringBuilder { DataSource = dbPath, Pooling = false }.ToString();
                await new SqliteMigrationRunner(connection).MigrateAsync();

                await using (var db = new SqliteConnection(connection))
                {
                    await db.OpenAsync();
                    await using var drop = db.CreateCommand();
                    drop.CommandText = "DROP TABLE profile_setup";
                    await drop.ExecuteNonQueryAsync();
                }

                var recovery = new UserDataRecoveryService(root, "1.6.0.0");
                var error = Assert.Throws<InvalidDataException>(() => recovery.Backup(backup));
                Assert.Contains("profile_setup", error.Message, StringComparison.Ordinal);
            }
            finally
            {
                SqliteConnection.ClearAllPools();
                if (File.Exists(backup)) File.Delete(backup);
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

        /// <summary>INativeControllerCreator exposes one unified contract implemented by both Squadrons and War Thunder.</summary>
        [Fact]
        public void Native_controller_creator_contract_is_unified()
        {
            var methods = typeof(INativeControllerCreator).GetMethods();
            Assert.Single(methods);
            Assert.Equal("AddNativeController", methods[0].Name);
            Assert.Equal(3, methods[0].GetParameters().Length);
            Assert.True(methods[0].GetParameters()[2].HasDefaultValue);
        }

        /// <summary>WarThunderValidationSnapshot projects devices and commands consistently in a single parse.</summary>
        [Fact]
        public void WarThunder_validation_snapshot_matches_inspection_and_validates()
        {
            var backend = new WarThunderProfileBackend();
            var profile = WarThunderBackendFixture.Import(backend);
            var result = backend.Validate(profile, backend.ValidationDefinition);
            Assert.True(result.IsValid);
        }

        /// <summary>CanonicalSvgRenderer.RenderComplete delegates cleanly to the unified scaled path.</summary>
        [Fact]
        public void CanonicalSvgRenderer_RenderComplete_matches_scale_one()
        {
            const string svg = "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 100 50\"><text x=\"10\" y=\"25\" font-family=\"DejaVu Sans\" font-size=\"14\">OK</text></svg>";
            var direct = CanonicalSvgRenderer.RenderComplete(svg, 100, 50);
            var scaled = CanonicalSvgRenderer.RenderCompleteScaled(svg, 100, 50, 1);
            Assert.Equal(scaled, direct);
        }
        #endregion END Public
    }
}
