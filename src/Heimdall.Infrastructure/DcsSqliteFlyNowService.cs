using System.Text.Json;
using Heimdall.Application;
using Heimdall.Application.Interfaces;
using Microsoft.Data.Sqlite;

namespace Heimdall.Infrastructure
{
    /// <summary>Journals native deployment and exact-file cleanup in SQLite with cross-process exclusion.</summary>
    public sealed class DcsSqliteFlyNowService : IDcsFlyNowService
    {
        private const string UiLayerPrefix = "Config/Input/UiLayer/";
        private readonly string _connectionString;
        private readonly string _backupRoot;
        private readonly string _lockPath;
        private readonly IDcsFlyNowPayloadBuilder _builder;

        /// <summary>Creates deployment services for the migrated local database.</summary>
        /// <param name="connectionString">Local SQLite database.</param>
        /// <param name="backupRoot">Durable replacement and recovery backup location.</param>
        /// <param name="builder">Verified saved-state payload builder.</param>
        public DcsSqliteFlyNowService(string connectionString, string backupRoot, IDcsFlyNowPayloadBuilder builder)
        {
            _connectionString = connectionString;
            _backupRoot = Path.GetFullPath(backupRoot);
            _lockPath = Path.GetFullPath(new SqliteConnectionStringBuilder(connectionString).DataSource) + ".flynow.lock";
            _builder = builder ?? throw new ArgumentNullException(nameof(builder));
        }

        #region BEGIN Public
        /// <inheritdoc/>
        public Task<DcsFlyNowDeployment?> GetActiveAsync(CancellationToken ct = default) => Task.Run(() =>
        {
            using var lease = Acquire();
            Recover();
            var journal = Read();
            if (journal is null) return null;
            if (journal.Active is not null) return journal.Active;
            return journal.State is { Modules.Count: 1 } state ? state.Modules[0] : null;
        }, ct);

        /// <inheritdoc/>
        public Task<DcsFlyNowState> GetStateAsync(CancellationToken ct = default) => Task.Run(() =>
        {
            using var lease = Acquire();
            Recover();
            return ToState(Read());
        }, ct);

        /// <inheritdoc/>
        public async Task<DcsFlyNowDeployment> DeployAsync(Guid moduleId, string destination, CancellationToken ct = default)
        {
            using var lease = Acquire();
            Recover();
            var journal = Read();
            var previous = journal?.Active;
            var previousState = ToState(journal);
            if (previous is not null && (previous.ModuleId != moduleId || previous.Clearing))
                throw new InvalidOperationException("Press Clear to remove the active Fly Now! module before deploying another module.");
            if (previous is null && !previousState.IsEmpty &&
                (previousState.Modules.Any(m => m.ModuleId != moduleId || m.Clearing) || previousState.ActiveUiLayer?.Clearing == true))
                throw new InvalidOperationException("Press Clear to remove active Fly Now! deployments before running single-module deploy.");
            var root = ValidateRoot(destination);
            var existingDestination = previous?.Destination ?? previousState.Destination;
            if (existingDestination is not null && !string.Equals(existingDestination, root, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Press Clear before changing the active module's Saved Games destination.");
            var payload = await _builder.BuildAsync(moduleId, ct);
            var files = payload.Files.ToDictionary(x => x.Key, x => x.Value.ToArray(), StringComparer.OrdinalIgnoreCase);
            if (files.Count == 0)
                throw new InvalidDataException("The selected module produced no deployable files.");
            foreach (var path in files.Keys) ValidateFile(root, path);
            var manifest = (previous?.Files ?? []).Concat(files.Keys).Distinct(StringComparer.OrdinalIgnoreCase)
                .Order(StringComparer.Ordinal).ToArray();
            var active = new DcsFlyNowDeployment(moduleId, payload.DisplayName, root, manifest);
            var nextState = SplitLegacyDeployment(active);
            ExecuteFileSwap(root, files, [], active, previous, nextState, previousState, ct);
            return active;
        }

        /// <inheritdoc/>
        public async Task<DcsFlyNowState> DeployModuleAsync(Guid moduleId, string destination, CancellationToken ct = default)
        {
            using var lease = Acquire();
            Recover();
            var previousState = ToState(Read());
            var root = ValidateRoot(destination);
            EnsureDestinationMatches(previousState, root);
            var existing = previousState.Modules.FirstOrDefault(m => m.ModuleId == moduleId);
            if (existing?.Clearing == true)
                throw new InvalidOperationException("Finish clearing this module before deploying it again.");
            var payload = await _builder.BuildAsync(moduleId, ct);
            var files = payload.Files
                .Where(x => !IsUiLayerPath(x.Key))
                .ToDictionary(x => x.Key, x => x.Value.ToArray(), StringComparer.OrdinalIgnoreCase);
            if (files.Count == 0)
                throw new InvalidDataException("The selected module produced no deployable aircraft or kneeboard files.");
            foreach (var path in files.Keys) ValidateFile(root, path);
            var manifest = (existing?.Files ?? []).Concat(files.Keys).Distinct(StringComparer.OrdinalIgnoreCase)
                .Order(StringComparer.Ordinal).ToArray();
            var updated = new DcsFlyNowDeployment(moduleId, payload.DisplayName, root, manifest);
            var modules = previousState.Modules.Where(m => m.ModuleId != moduleId)
                .Append(updated).OrderBy(m => m.DisplayName, StringComparer.OrdinalIgnoreCase).ThenBy(m => m.ModuleId).ToArray();
            var nextState = new DcsFlyNowState(root, modules, previousState.ActiveUiLayer);
            ExecuteFileSwap(root, files, [], null, null, nextState, previousState, ct);
            return nextState;
        }

        /// <inheritdoc/>
        public Task<DcsFlyNowState> ClearModuleAsync(Guid moduleId, CancellationToken ct = default) => Task.Run(() =>
        {
            using var lease = Acquire();
            Recover();
            var state = ToState(Read());
            var target = state.Modules.FirstOrDefault(m => m.ModuleId == moduleId);
            if (target is null) return state;
            ValidateRoot(target.Destination, false);
            foreach (var path in target.Files) ValidateFile(target.Destination, path);
            var marking = state with
            {
                Modules = state.Modules.Select(m => m.ModuleId == moduleId ? m with { Clearing = true } : m).ToArray()
            };
            SaveState(marking);
            DeleteRecordedFiles(target.Destination, target.Files, "Module clear is incomplete; retry ClearModuleAsync.", ct);
            var remaining = state.Modules.Where(m => m.ModuleId != moduleId).ToArray();
            var next = remaining.Length == 0 && state.ActiveUiLayer is null
                ? DcsFlyNowState.Empty
                : new DcsFlyNowState(state.Destination, remaining, state.ActiveUiLayer);
            SaveState(next);
            return next;
        }, ct);

        /// <inheritdoc/>
        public Task<DcsFlyNowState> DeployUiLayerAsync(Guid? sourceModuleId, string label, string destination,
            IReadOnlyDictionary<string, byte[]> files, CancellationToken ct = default) => Task.Run(() =>
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(label);
            ArgumentNullException.ThrowIfNull(files);
            if (files.Count == 0)
                throw new InvalidDataException("UI Layer deployment requires at least one Config/Input/UiLayer/ file.");
            using var lease = Acquire();
            Recover();
            var previousState = ToState(Read());
            var root = ValidateRoot(destination);
            EnsureDestinationMatches(previousState, root);
            if (previousState.ActiveUiLayer?.Clearing == true)
                throw new InvalidOperationException("Finish clearing the active UI Layer before deploying a new UI Layer.");
            var normalized = files.ToDictionary(x => x.Key, x => x.Value.ToArray(), StringComparer.OrdinalIgnoreCase);
            foreach (var path in normalized.Keys)
            {
                if (!IsUiLayerPath(path))
                    throw new InvalidDataException("UI Layer deployment only accepts Config/Input/UiLayer/ paths: " + path);
                ValidateFile(root, path);
            }
            var obsolete = (previousState.ActiveUiLayer?.Files ?? [])
                .Where(path => !normalized.ContainsKey(path))
                .ToArray();
            foreach (var path in obsolete) ValidateFile(root, path);
            var manifest = normalized.Keys.Order(StringComparer.Ordinal).ToArray();
            var uiLayer = new DcsFlyNowUiLayerDeployment(sourceModuleId, label.Trim(), root, manifest);
            var nextState = new DcsFlyNowState(root, previousState.Modules, uiLayer);
            ExecuteFileSwap(root, normalized, obsolete, null, null, nextState, previousState, ct);
            return nextState;
        }, ct);

        /// <inheritdoc/>
        public Task<DcsFlyNowState> ClearUiLayerAsync(CancellationToken ct = default) => Task.Run(() =>
        {
            using var lease = Acquire();
            Recover();
            var state = ToState(Read());
            if (state.ActiveUiLayer is not { } uiLayer) return state;
            ValidateRoot(uiLayer.Destination, false);
            foreach (var path in uiLayer.Files) ValidateFile(uiLayer.Destination, path);
            SaveState(state with { ActiveUiLayer = uiLayer with { Clearing = true } });
            DeleteRecordedFiles(uiLayer.Destination, uiLayer.Files, "UI Layer clear is incomplete; retry ClearUiLayerAsync.", ct);
            var next = state.Modules.Count == 0
                ? DcsFlyNowState.Empty
                : new DcsFlyNowState(state.Destination, state.Modules, null);
            SaveState(next);
            return next;
        }, ct);

        /// <inheritdoc/>
        public Task ClearAsync(CancellationToken ct = default) => Task.Run(() =>
        {
            using var lease = Acquire();
            Recover();
            var journal = Read();
            if (journal is null) return;
            var state = ToState(journal);
            var destination = journal.Active?.Destination ?? state.Destination;
            if (destination is null) { Save(null); return; }
            ValidateRoot(destination, false);
            var allFiles = CollectAllFiles(journal, state);
            foreach (var path in allFiles) ValidateFile(destination, path);
            var clearingActive = journal.Active is null ? null : journal.Active with { Clearing = true };
            var clearingState = new DcsFlyNowState(
                destination,
                state.Modules.Select(m => m with { Clearing = true }).ToArray(),
                state.ActiveUiLayer is null ? null : state.ActiveUiLayer with { Clearing = true });
            Save(journal with { Active = clearingActive, State = clearingState });
            DeleteRecordedFiles(destination, allFiles, "Clear is incomplete; the active module remains locked. Retry Clear.", ct);
            Save(null);
        }, ct);
        #endregion END Public

        #region BEGIN private helpers
        private void ExecuteFileSwap(
            string root,
            IReadOnlyDictionary<string, byte[]> files,
            IReadOnlyList<string> obsoleteFiles,
            DcsFlyNowDeployment? legacyActive,
            DcsFlyNowDeployment? legacyPrevious,
            DcsFlyNowState nextState,
            DcsFlyNowState previousState,
            CancellationToken ct)
        {
            var folder = Path.Combine(_backupRoot, Guid.NewGuid().ToString("N"));
            var replaced = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            foreach (var (path, bytes) in files)
            {
                ct.ThrowIfCancellationRequested();
                var target = ValidateFile(root, path);
                var existed = File.Exists(target);
                replaced[path] = existed;
                WriteBytes(Path.Combine(folder, "staged", path), bytes);
                if (existed) CopyFile(target, Path.Combine(folder, "original", path));
            }
            foreach (var path in obsoleteFiles)
            {
                ct.ThrowIfCancellationRequested();
                var target = ValidateFile(root, path);
                if (!File.Exists(target)) continue;
                replaced[path] = true;
                CopyFile(target, Path.Combine(folder, "original", path));
            }
            var prevForJournal = previousState.IsEmpty ? null : previousState;
            Save(new DcsFlyNowJournal(legacyActive, legacyPrevious, folder, replaced, true, nextState, prevForJournal));
            try
            {
                foreach (var path in files.Keys)
                {
                    ct.ThrowIfCancellationRequested();
                    CopyFile(Path.Combine(folder, "staged", path), ValidateFile(root, path), Path.GetFileName(folder));
                }
                foreach (var path in obsoleteFiles)
                {
                    ct.ThrowIfCancellationRequested();
                    var target = ValidateFile(root, path);
                    if (File.Exists(target)) File.Delete(target);
                }
                Save(new DcsFlyNowJournal(legacyActive, null, folder, replaced, false, nextState, null));
            }
            catch (Exception copyError)
            {
                try { Recover(); }
                catch (Exception recoveryError)
                {
                    throw new IOException("Deployment interrupted; rollback needs attention. Retry Clear before deploying. "
                        + recoveryError.Message, copyError);
                }
                throw;
            }
        }

        private static void DeleteRecordedFiles(string destination, IReadOnlyList<string> files, string errorPrefix, CancellationToken ct)
        {
            var failures = new List<string>();
            foreach (var path in files)
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    var target = ValidateFile(destination, path);
                    if (File.Exists(target)) File.Delete(target);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                { failures.Add(path + ": " + ex.Message); }
            }
            if (failures.Count > 0)
                throw new IOException(errorPrefix + " " + string.Join("; ", failures));
        }

        private static string[] CollectAllFiles(DcsFlyNowJournal journal, DcsFlyNowState state) =>
            (journal.Active?.Files ?? [])
                .Concat(state.Modules.SelectMany(m => m.Files))
                .Concat(state.ActiveUiLayer?.Files ?? [])
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Order(StringComparer.Ordinal)
                .ToArray();

        private static DcsFlyNowState ToState(DcsFlyNowJournal? journal)
        {
            if (journal is null) return DcsFlyNowState.Empty;
            if (journal.State is not null) return journal.State;
            return journal.Active is null ? DcsFlyNowState.Empty : SplitLegacyDeployment(journal.Active);
        }

        private static DcsFlyNowState SplitLegacyDeployment(DcsFlyNowDeployment deployment)
        {
            var moduleFiles = deployment.Files.Where(f => !IsUiLayerPath(f)).ToArray();
            var uiFiles = deployment.Files.Where(IsUiLayerPath).ToArray();
            var modules = moduleFiles.Length > 0
                ? new[] { deployment with { Files = moduleFiles } }
                : Array.Empty<DcsFlyNowDeployment>();
            var uiLayer = uiFiles.Length > 0
                ? new DcsFlyNowUiLayerDeployment(deployment.ModuleId, deployment.DisplayName, deployment.Destination, uiFiles, deployment.Clearing)
                : null;
            return new DcsFlyNowState(deployment.Destination, modules, uiLayer);
        }

        private static bool IsUiLayerPath(string relative) =>
            relative.StartsWith(UiLayerPrefix, StringComparison.OrdinalIgnoreCase);

        private static void EnsureDestinationMatches(DcsFlyNowState state, string root)
        {
            if (state.Destination is not null && !string.Equals(state.Destination, root, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Clear existing Fly Now! deployments before changing the Saved Games destination.");
        }

        private void SaveState(DcsFlyNowState state)
        {
            if (state.IsEmpty) { Save(null); return; }
            Save(new DcsFlyNowJournal(null, null, "", new Dictionary<string, bool>(), false, state, null));
        }

        private FileStream Acquire()
        {
            if (File.Exists(Path.Combine(Path.GetDirectoryName(_backupRoot)!, "deployment-review.json")))
                throw new InvalidOperationException("Restored deployment records need review under Data & recovery before Fly Now or Clear can run. DCS files have not been changed.");
            try { return new FileStream(_lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
            catch (IOException ex) { throw new IOException("Another Fly Now! or Clear operation is running. Try again when it finishes.", ex); }
        }

        private DcsFlyNowJournal? Read()
        {
            using var db = new SqliteConnection(_connectionString);
            db.Open();
            using var cmd = db.CreateCommand();
            cmd.CommandText = "SELECT journal_json FROM fly_now_deployment WHERE id=1";
            var json = cmd.ExecuteScalar() as string;
            return json is null ? null : InfrastructureJson.Deserialize<DcsFlyNowJournal>(json, "The Fly Now! deployment record is invalid.");
        }

        private void Save(DcsFlyNowJournal? journal)
        {
            using var db = new SqliteConnection(_connectionString);
            db.Open();
            using var cmd = db.CreateCommand();
            cmd.CommandText = journal is null ? "DELETE FROM fly_now_deployment WHERE id=1"
                : "INSERT INTO fly_now_deployment(id,journal_json) VALUES(1,$json) ON CONFLICT(id) DO UPDATE SET journal_json=excluded.journal_json";
            if (journal is not null) cmd.Parameters.AddWithValue("$json", JsonSerializer.Serialize(journal));
            cmd.ExecuteNonQuery();
        }

        private void Recover()
        {
            var journal = Read();
            if (journal?.Writing != true) return;
            var destination = journal.State?.Destination ?? journal.Active?.Destination
                ?? throw new InvalidDataException("Interrupted deployment record has no destination.");
            var root = ValidateRoot(destination, false);
            var backup = Path.GetFullPath(journal.BackupFolder);
            if (!backup.StartsWith(_backupRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Deployment recovery backup is outside the configured backup folder.");
            RejectLinks(backup);
            foreach (var (path, existed) in journal.ReplacedFiles)
            {
                var target = ValidateFile(root, path);
                if (existed)
                {
                    var original = Path.Combine(backup, "original", path);
                    RejectLinks(original);
                    CopyFile(original, target, Path.GetFileName(backup));
                }
                else
                {
                    if (File.Exists(target)) File.Delete(target);
                    var temporary = target + "." + Path.GetFileName(backup) + ".ipia-tmp";
                    RejectLinks(temporary);
                    if (File.Exists(temporary)) File.Delete(temporary);
                }
            }
            if (journal.Previous is null && (journal.PreviousState is null || journal.PreviousState.IsEmpty))
                Save(null);
            else
                Save(new DcsFlyNowJournal(journal.Previous, null, backup, new Dictionary<string, bool>(), false, journal.PreviousState, null));
        }

        private static string ValidateRoot(string destination, bool mustExist = true)
        {
            if (string.IsNullOrWhiteSpace(destination) || !Path.IsPathFullyQualified(destination))
                throw new ArgumentException("Choose an existing DCS Saved Games instance folder in Settings.", nameof(destination));
            var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(destination));
            if (mustExist && !Directory.Exists(root))
                throw new DirectoryNotFoundException("The configured DCS Saved Games folder does not exist: " + root);
            RejectLinks(root);
            return root;
        }

        private static string ValidateFile(string root, string relative)
        {
            if (string.IsNullOrWhiteSpace(relative) || relative.Contains('\\') || relative.Contains(':') ||
                relative.StartsWith('/') || relative.Split('/').Any(x => x is "" or "." or "..") ||
                !(relative.StartsWith("Config/Input/", StringComparison.Ordinal) || relative.StartsWith("KNEEBOARD/", StringComparison.Ordinal)))
                throw new InvalidDataException("Unsafe DCS deployment path: " + relative);
            var target = Path.GetFullPath(Path.Combine(root, relative));
            if (!target.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("DCS file escapes the selected destination: " + relative);
            RejectLinks(target);
            if (Directory.Exists(target))
                throw new IOException("A directory occupies the deployment file path: " + target);
            return target;
        }

        private static void RejectLinks(string path)
        {
            for (var current = path; !string.IsNullOrEmpty(current); current = Path.GetDirectoryName(current))
            {
                var entry = new FileInfo(current);
                if (entry.LinkTarget is not null || ((File.Exists(current) || Directory.Exists(current)) &&
                    (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0))
                    throw new IOException("Linked deployment paths are not supported: " + current);
            }
        }

        private static void WriteBytes(string path, byte[] bytes)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, bytes);
        }

        private static void CopyFile(string source, string target, string? operation = null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            var temporary = target + "." + (operation ?? Guid.NewGuid().ToString("N")) + ".ipia-tmp";
            RejectLinks(temporary);
            try
            {
                File.Copy(source, temporary, true);
                File.Move(temporary, target, true);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
        #endregion END private helpers
    }
}
