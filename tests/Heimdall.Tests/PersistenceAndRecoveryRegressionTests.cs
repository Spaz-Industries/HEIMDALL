using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Heimdall.Infrastructure;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Heimdall.Tests
{
    /// <summary>Regression tests for confirmed persistence, migration, backup/restore, and malformed storage failures.</summary>
    public sealed class PersistenceAndRecoveryRegressionTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "heimdall-pr07-" + Guid.NewGuid().ToString("N"));

        #region BEGIN Public
        /// <summary>SqliteMigrationRunner handles an empty schema_migrations table without throwing InvalidCastException.</summary>
        [Fact]
        public async Task MigrationRunner_handles_empty_schema_migrations_table()
        {
            Directory.CreateDirectory(_root);
            var dbPath = Path.Combine(_root, "empty-migrations.db");
            var connectionString = Connection(dbPath);
            using (var db = new SqliteConnection(connectionString))
            {
                db.Open();
                using var cmd = db.CreateCommand();
                cmd.CommandText = "CREATE TABLE schema_migrations(version INTEGER NOT NULL PRIMARY KEY, applied_utc TEXT NOT NULL)";
                cmd.ExecuteNonQuery();
            }

            await new SqliteMigrationRunner(connectionString).MigrateAsync();

            using var verify = new SqliteConnection(connectionString);
            verify.Open();
            using var check = verify.CreateCommand();
            check.CommandText = "SELECT max(version) FROM schema_migrations";
            Assert.Equal(SqliteMigrationRunner.CurrentVersion, Convert.ToInt32(check.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture));
        }

        /// <summary>UserDataRecoveryService rejects a backup whose database has an empty schema_migrations table with InvalidDataException.</summary>
        [Fact]
        public async Task RecoveryService_rejects_empty_schema_migrations_as_InvalidDataException()
        {
            var dataDir = Path.Combine(_root, "profile");
            Directory.CreateDirectory(dataDir);
            var liveDb = Path.Combine(dataDir, "ipia.db");
            await new SqliteMigrationRunner(Connection(liveDb)).MigrateAsync();

            var badDir = Path.Combine(_root, "bad-source");
            Directory.CreateDirectory(badDir);
            var badDb = Path.Combine(badDir, "ipia.db");
            await new SqliteMigrationRunner(Connection(badDb)).MigrateAsync();
            using (var db = new SqliteConnection(Connection(badDb)))
            {
                db.Open();
                using var cmd = db.CreateCommand();
                cmd.CommandText = "DELETE FROM schema_migrations";
                cmd.ExecuteNonQuery();
            }

            var archive = Path.Combine(_root, "empty-migrations-backup.zip");
            var dbBytes = File.ReadAllBytes(badDb);
            var sha = Convert.ToHexString(SHA256.HashData(dbBytes));
            var manifest = "{\"FormatVersion\":1,\"ApplicationVersion\":\"1.7.0.0\",\"DatabaseSchemaVersion\":10,\"Files\":{\"ipia.db\":{\"Length\":" +
                           dbBytes.Length + ",\"Sha256\":\"" + sha + "\"}}}";
            using (var zip = ZipFile.Open(archive, ZipArchiveMode.Create))
            {
                using (var entry = zip.CreateEntry("ipia.db").Open()) entry.Write(dbBytes);
                using var manifestWriter = new StreamWriter(zip.CreateEntry("ipia-backup.json").Open());
                manifestWriter.Write(manifest);
            }

            var service = new UserDataRecoveryService(dataDir, "1.7.0.0");
            Assert.Throws<InvalidDataException>(() => service.Inspect(archive));
            Assert.Throws<InvalidDataException>(() => service.Restore(archive));
        }

        /// <summary>UserDataRecoveryService wraps malformed backup manifests and corrupt restore journals as InvalidDataException.</summary>
        [Fact]
        public void RecoveryService_wraps_malformed_manifest_and_journal_json_as_InvalidDataException()
        {
            var dataDir = Path.Combine(_root, "corrupt-json-profile");
            Directory.CreateDirectory(dataDir);

            var archive = Path.Combine(_root, "malformed-manifest.zip");
            using (var zip = ZipFile.Open(archive, ZipArchiveMode.Create))
            {
                using var writer = new StreamWriter(zip.CreateEntry("ipia-backup.json").Open());
                writer.Write("{not-valid-json");
            }

            var service = new UserDataRecoveryService(dataDir, "1.7.0.0");
            Assert.Throws<InvalidDataException>(() => service.Inspect(archive));

            File.WriteAllText(dataDir + ".restore.json", "{corrupt-journal");
            Assert.Throws<InvalidDataException>(() => service.RecoverInterruptedRestore());
        }

        /// <summary>FileUserMappingLibrary reports malformed mapping JSON files as InvalidDataException on ListAsync and DeleteAsync.</summary>
        [Fact]
        public async Task FileUserMappingLibrary_wraps_malformed_mapping_json_as_InvalidDataException()
        {
            var profileDir = Path.Combine(_root, "mapping-profile");
            var mappingsDir = Path.Combine(profileDir, "UserMappings");
            Directory.CreateDirectory(mappingsDir);
            File.WriteAllText(Path.Combine(mappingsDir, "rev-broken.json"), "{not-valid-json");

            var library = new FileUserMappingLibrary(profileDir);
            await Assert.ThrowsAsync<InvalidDataException>(() => library.ListAsync());
            await Assert.ThrowsAsync<InvalidDataException>(() => library.DeleteAsync("rev-broken"));
        }

        /// <summary>DcsSqliteEditorWorkspaceRepository wraps corrupt stored workspace and history JSON as InvalidDataException.</summary>
        [Fact]
        public async Task EditorWorkspaceRepository_wraps_corrupt_snapshot_json_as_InvalidDataException()
        {
            Directory.CreateDirectory(_root);
            var dbPath = Path.Combine(_root, "corrupt-workspace.db");
            var connectionString = Connection(dbPath);
            await new SqliteMigrationRunner(connectionString).MigrateAsync();

            var moduleId = Guid.NewGuid();
            const string badJson = "{corrupt-snapshot";
            var badHash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(badJson)));
            using (var db = new SqliteConnection(connectionString))
            {
                db.Open();
                using var cmd = db.CreateCommand();
                cmd.CommandText = """
                    INSERT INTO modules(id, dcs_id, display_name, provenance) VALUES($id, 'TEST', 'Test', 'fixture');
                    INSERT INTO editor_workspaces(module_id, snapshot_json, updated_utc) VALUES($id, $json, '2026-01-01T00:00:00Z');
                    INSERT INTO module_update_history(module_id, snapshot_json, content_sha256) VALUES($id, $json, $hash);
                    """;
                cmd.Parameters.AddWithValue("$id", moduleId.ToString("D"));
                cmd.Parameters.AddWithValue("$json", badJson);
                cmd.Parameters.AddWithValue("$hash", badHash);
                cmd.ExecuteNonQuery();
            }

            var repo = new DcsSqliteEditorWorkspaceRepository(connectionString);
            await Assert.ThrowsAsync<InvalidDataException>(() => repo.GetAsync(moduleId));
            await Assert.ThrowsAsync<InvalidDataException>(() => repo.GetPriorAsync(moduleId));
        }

        /// <summary>Removes temporary test directories after each test.</summary>
        public void Dispose()
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(_root))
                Directory.Delete(_root, true);
        }
        #endregion END Public

        #region BEGIN private helpers
        private static string Connection(string path) =>
            new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString();
        #endregion END private helpers
    }
}
