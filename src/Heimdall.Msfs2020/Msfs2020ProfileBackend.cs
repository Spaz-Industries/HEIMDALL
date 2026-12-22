using System.Globalization;
using System.Text.Json;
using Heimdall.Application;
using Heimdall.Application.Games;
using Heimdall.Application.Interfaces;
using Heimdall.Domain.MultiSim;

namespace Heimdall.Msfs2020
{
    /// <summary>Native Microsoft Flight Simulator 2020 profile backend preserving XML fragments losslessly.</summary>
    public sealed class Msfs2020ProfileBackend : SimProfileBackendBase, IGenericBindingEditor, IGenericAxisTuningEditor, IGenericFolderImporter, INativeControllerCreator, ISimControllerRemoval, IGenericContainerDeployer
    {
        private const string EvidenceKey = "msfs.v1";
        private const long MaxImportFileBytes = 4 * 1024 * 1024;
        private static readonly string[] Slots = ["Primary", "Secondary"];

        #region BEGIN Public
        /// <inheritdoc/>
        public override string SimId => SimulatorCatalog.Msfs2020.BackendId;

        /// <inheritdoc/>
        public override SimBackendCapabilities Capabilities { get; } =
            new(1, [BindingMode.Press, BindingMode.Hold], true, true, false);

        /// <inheritdoc/>
        public override ProfileDocument Import(string contextId, IReadOnlyDictionary<string, string> sources, CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(contextId);
            ArgumentNullException.ThrowIfNull(sources);
            cancellationToken.ThrowIfCancellationRequested();
            if (sources.Count != 1)
                throw new InvalidDataException("MSFS 2020 import expects exactly one controller profile XML file.");
            var entry = sources.Single();
            var document = new Msfs2020NativeDocument(entry.Value);
            return Project(new(contextId, entry.Key, entry.Value), document);
        }

        /// <inheritdoc/>
        public override SimProfileExportPlan Export(ProfileDocument profile, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                var evidence = ReadEvidence(profile);
                _ = new Msfs2020NativeDocument(evidence.Xml);
                var files = new Dictionary<string, string>(StringComparer.Ordinal) { [evidence.FileName] = evidence.Xml };
                foreach (var extra in evidence.AdditionalDevices ?? [])
                {
                    _ = new Msfs2020NativeDocument(extra.Xml);
                    files[extra.FileName] = extra.Xml;
                }
                return new(files, []);
            }
            catch (Exception error) when (error is InvalidOperationException or InvalidDataException)
            {
                return new(new Dictionary<string, string>(StringComparer.Ordinal), [new("MSFS_EXPORT_INVALID", error.Message, true)]);
            }
        }

        /// <inheritdoc/>
        public override ICommandCatalog GetCatalog(ProfileDocument profile) =>
            new Msfs2020CommandCatalog(new(ReadEvidence(profile).Xml));

        /// <inheritdoc/>
        public IReadOnlyList<string> AvailableSlots => Slots;

        /// <inheritdoc/>
        public ProfileDocument AddNativeController(ProfileDocument profile, string nativeName, ControllerObservation? observation = null)
        {
            ArgumentNullException.ThrowIfNull(profile);
            ArgumentException.ThrowIfNullOrWhiteSpace(nativeName);
            var evidence = ReadEvidence(profile);
            var primaryDoc = new Msfs2020NativeDocument(evidence.Xml);
            var existingIds = profile.Devices.Select(d => d.LogicalId).ToHashSet(StringComparer.Ordinal);
            var guid = observation?.Device.PhysicalGuid is { } observedGuid && observedGuid != Guid.Empty
                ? observedGuid
                : Guid.NewGuid();
            var logicalId = "msfs:" + guid.ToString("D").ToLowerInvariant();
            if (existingIds.Contains(logicalId))
            {
                guid = Guid.NewGuid();
                logicalId = "msfs:" + guid.ToString("D").ToLowerInvariant();
            }
            var productId = observation?.Device.ProductGuid is { } prodGuid && prodGuid != Guid.Empty
                ? ((ushort)(prodGuid.ToByteArray()[2] | (prodGuid.ToByteArray()[3] << 8))).ToString(CultureInfo.InvariantCulture)
                : "0";
            var xml = Msfs2020NativeDocument.CreateBlank(nativeName.Trim(), "{" + guid.ToString("D").ToUpperInvariant() + "}", productId, nativeName.Trim());
            var existingFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { evidence.FileName };
            foreach (var extra in evidence.AdditionalDevices ?? []) existingFiles.Add(extra.FileName);
            var fileName = UniqueFileName(nativeName.Trim(), existingFiles);
            var updatedExtras = (evidence.AdditionalDevices ?? []).Concat([new Msfs2020ExtraDevice(logicalId, fileName, xml)]).ToArray();
            var updatedEvidence = evidence with { AdditionalDevices = updatedExtras };
            return Project(updatedEvidence, primaryDoc, profile.ProfileId, profile.Name);
        }

        /// <inheritdoc/>
        public SimControllerRemoval RemoveController(ProfileDocument profile, string logicalId)
        {
            ArgumentNullException.ThrowIfNull(profile);
            ArgumentException.ThrowIfNullOrWhiteSpace(logicalId);
            var evidence = ReadEvidence(profile);
            var primaryDoc = new Msfs2020NativeDocument(evidence.Xml);
            var primaryId = "msfs:" + primaryDoc.DeviceGuid.Trim('{', '}').ToLowerInvariant();
            var extras = (evidence.AdditionalDevices ?? []).ToList();
            var removedDevice = profile.Devices.FirstOrDefault(d => d.LogicalId == logicalId)
                ?? throw new InvalidOperationException("Selected controller was not found in this MSFS 2020 profile.");
            Msfs2020NativeEvidence updatedEvidence;
            Msfs2020NativeDocument newPrimary;
            if (string.Equals(logicalId, primaryId, StringComparison.Ordinal))
            {
                if (extras.Count == 0)
                    throw new InvalidOperationException("An MSFS 2020 profile must retain at least one controller. Use Delete to remove the entire profile.");
                var promoted = extras[0];
                extras.RemoveAt(0);
                updatedEvidence = evidence with { FileName = promoted.FileName, Xml = promoted.Xml, AdditionalDevices = extras.Count > 0 ? extras : null };
                newPrimary = new Msfs2020NativeDocument(promoted.Xml);
            }
            else
            {
                var idx = extras.FindIndex(e => string.Equals(e.LogicalId, logicalId, StringComparison.Ordinal));
                if (idx < 0)
                    throw new InvalidOperationException("Selected controller was not found in this MSFS 2020 profile.");
                extras.RemoveAt(idx);
                updatedEvidence = evidence with { AdditionalDevices = extras.Count > 0 ? extras : null };
                newPrimary = primaryDoc;
            }
            var updatedProfile = Project(updatedEvidence, newPrimary, profile.ProfileId, profile.Name);
            var remaining = updatedProfile.Devices.ToDictionary(d => d.LogicalId, d => d.LogicalId, StringComparer.Ordinal);
            var label = removedDevice.Identity?.WindowsName ?? logicalId;
            return new(updatedProfile, remaining, $"Remove controller: {label}\nRemoves {label} and its MSFS 2020 XML fragment from this workspace profile.");
        }

        /// <inheritdoc/>
        public ISimNativeEdit CreateRebindEdit(string commandId, string slot, IReadOnlyList<string> canonicalKeys, BindingMode mode, string? logicalDeviceId = null)
        {
            ArgumentNullException.ThrowIfNull(canonicalKeys);
            if (canonicalKeys.Count == 0) throw new ArgumentException("At least one input key is required.", nameof(canonicalKeys));
            if (!Msfs2020CommandCatalog.TryParseCommandId(commandId, out var contextName, out var actionName))
                throw new ArgumentException("Invalid MSFS 2020 command identifier: " + commandId, nameof(commandId));
            var keys = new List<Msfs2020BindingKey>(canonicalKeys.Count);
            var isAxis = false;
            foreach (var key in canonicalKeys)
            {
                if (!Msfs2020InputCodec.TryFromCanonicalKey(key, out var code, out var info))
                    throw new ArgumentException("Unsupported MSFS 2020 input key: " + key, nameof(canonicalKeys));
                if (Msfs2020InputCodec.IsAxis(code, 0)) isAxis = true;
                keys.Add(new(code, info));
            }
            var flag = isAxis ? 4 : mode == BindingMode.Hold ? 1 : 2;
            return new Msfs2020NativeEdit(this, contextName, actionName, slot, keys, flag, logicalDeviceId);
        }

        /// <inheritdoc/>
        public ISimNativeEdit CreateClearEdit(string commandId, string slot, string? logicalDeviceId = null)
        {
            if (!Msfs2020CommandCatalog.TryParseCommandId(commandId, out var contextName, out var actionName))
                throw new ArgumentException("Invalid MSFS 2020 command identifier: " + commandId, nameof(commandId));
            return new Msfs2020NativeEdit(this, contextName, actionName, slot, logicalDeviceId: logicalDeviceId);
        }

        /// <inheritdoc/>
        public string FolderImportDialogTitle => "Choose MSFS 2020 profiles or wgs folder";

        /// <inheritdoc/>
        public string DeployDialogTitle => "Choose MSFS 2020 wgs or Steam remote folder to deploy into";

        /// <inheritdoc/>
        public string? DefaultDeployFolder => DefaultImportFolder;

        /// <inheritdoc/>
        public string RunningProcessName => "FlightSimulator";

        /// <inheritdoc/>
        public GenericDeployPlan PlanDeployment(ProfileDocument profile, string targetFolder) =>
            Msfs2020ContainerDeployer.Plan(this, profile, targetFolder);

        /// <inheritdoc/>
        public GenericDeployResult ExecuteDeployment(GenericDeployPlan plan, string backupRootFolder) =>
            Msfs2020ContainerDeployer.Execute(plan, backupRootFolder);

        /// <inheritdoc/>
        public void RestoreBackup(string backupZipPath, string targetFolder) =>
            Msfs2020ContainerDeployer.Restore(backupZipPath, targetFolder);

        /// <inheritdoc/>
        public string? DefaultImportFolder
        {
            get
            {
                var wgs = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Packages", "Microsoft.FlightSimulator_8wekyb3d8bbwe", "SystemAppData", "wgs");
                return Directory.Exists(wgs) ? wgs : null;
            }
        }

        /// <inheritdoc/>
        public IReadOnlyList<string> DiscoverProfileFiles(string folderPath)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(folderPath);
            if (!Directory.Exists(folderPath)) return [];
            var options = new EnumerationOptions
            {
                RecurseSubdirectories = true,
                IgnoreInaccessible = true,
                AttributesToSkip = FileAttributes.None
            };
            var discovered = new List<string>();
            foreach (var file in Directory.EnumerateFiles(folderPath, "*", options))
            {
                try
                {
                    var info = new FileInfo(file);
                    if (info.Length is 0 or > MaxImportFileBytes) continue;
                    var text = ReadSharedText(file);
                    if (!text.Contains("<Device", StringComparison.Ordinal) || !text.Contains("<Version", StringComparison.Ordinal))
                        continue;
                    _ = new Msfs2020NativeDocument(text);
                    discovered.Add(file);
                }
                catch (Exception error) when (error is InvalidDataException or IOException or UnauthorizedAccessException)
                {
                    // Skip non-profile, locked, or unreadable container files inside wgs folders.
                }
            }
            return discovered;
        }

        /// <inheritdoc/>
        public IReadOnlyList<GenericAxisTuning> ReadAxisTuning(ProfileDocument profile) =>
            new Msfs2020NativeDocument(ReadEvidence(profile).Xml).Axes
                .Select(a => new GenericAxisTuning(
                    a.AxisName,
                    ParseDouble(a.Sensitivity),
                    ParseDouble(a.SensitivityMinus),
                    ParseDouble(a.Neutral),
                    ParseDouble(a.DeadZone),
                    ParseDouble(a.OutDeadZone),
                    ParseDouble(a.ResponseRate, -1)))
                .ToArray();

        /// <inheritdoc/>
        public ISimNativeEdit CreateAxisTuningEdit(GenericAxisTuning tuning)
        {
            ArgumentNullException.ThrowIfNull(tuning);
            var native = new Msfs2020AxisTuning(
                tuning.AxisName.Trim(),
                FormatNumber(tuning.Sensitivity),
                FormatNumber(tuning.SensitivityMinus),
                FormatNumber(tuning.Neutral),
                FormatNumber(tuning.DeadZone),
                FormatNumber(tuning.OutDeadZone),
                FormatNumber(tuning.ResponseRate));
            return new Msfs2020AxisTuningEdit(this, native);
        }

        /// <summary>Updates or adds one MSFS 2020 axis tuning curve while preserving all bindings and unrelated XML nodes.</summary>
        public ProfileDocument SetAxisTuning(ProfileDocument profile, Msfs2020AxisTuning tuning)
        {
            var evidence = ReadEvidence(profile);
            var updatedXml = new Msfs2020NativeDocument(evidence.Xml).SetAxisTuning(tuning);
            return Project(evidence with { Xml = updatedXml }, new(updatedXml));
        }

        /// <summary>Rebinds one MSFS 2020 action slot and re-projects the portable profile while preserving all other XML nodes.</summary>
        public ProfileDocument RebindAction(ProfileDocument profile, string contextName, string actionName, string slot, IReadOnlyList<Msfs2020BindingKey> keys, int flag = 2, string? logicalDeviceId = null) =>
            UpdateDeviceXml(profile, logicalDeviceId, doc => doc.Rebind(contextName, actionName, slot, keys, flag));

        /// <summary>Clears one MSFS 2020 action slot and re-projects the portable profile while preserving all other XML nodes.</summary>
        public ProfileDocument ClearAction(ProfileDocument profile, string contextName, string actionName, string slot, string? logicalDeviceId = null) =>
            UpdateDeviceXml(profile, logicalDeviceId, doc => doc.Clear(contextName, actionName, slot));
        #endregion END Public

        #region BEGIN private helpers
        private Msfs2020NativeEvidence ReadEvidence(ProfileDocument profile) =>
            ReadStrictEvidence<Msfs2020NativeEvidence>(
                profile, SimId, EvidenceKey,
                "Invalid MSFS 2020 profile envelope.",
                "MSFS 2020 native evidence is missing.");

        private ProfileDocument UpdateDeviceXml(ProfileDocument profile, string? logicalDeviceId, Func<Msfs2020NativeDocument, string> mutate)
        {
            var evidence = ReadEvidence(profile);
            if (!string.IsNullOrWhiteSpace(logicalDeviceId) && evidence.AdditionalDevices is { Count: > 0 } extras)
            {
                var idx = -1;
                for (var i = 0; i < extras.Count; i++)
                {
                    if (string.Equals(extras[i].LogicalId, logicalDeviceId, StringComparison.Ordinal)) { idx = i; break; }
                }
                if (idx >= 0)
                {
                    var updatedList = extras.ToArray();
                    updatedList[idx] = updatedList[idx] with { Xml = mutate(new Msfs2020NativeDocument(updatedList[idx].Xml)) };
                    var updatedEvidence = evidence with { AdditionalDevices = updatedList };
                    return Project(updatedEvidence, new Msfs2020NativeDocument(updatedEvidence.Xml), profile.ProfileId, profile.Name);
                }
            }
            var updatedXml = mutate(new Msfs2020NativeDocument(evidence.Xml));
            return Project(evidence with { Xml = updatedXml }, new(updatedXml), profile.ProfileId, profile.Name);
        }

        private static string UniqueFileName(string name, HashSet<string> existing)
        {
            var sanitized = new string(name.Select(ch => Path.GetInvalidFileNameChars().Contains(ch) ? '_' : ch).ToArray()).Trim();
            if (string.IsNullOrWhiteSpace(sanitized)) sanitized = "controller";
            var candidate = sanitized + ".xml";
            var suffix = 2;
            while (!existing.Add(candidate)) candidate = $"{sanitized}_{suffix++}.xml";
            return candidate;
        }

        private ProfileDocument Project(Msfs2020NativeEvidence evidence, Msfs2020NativeDocument document, string? preserveProfileId = null, string? preserveName = null)
        {
            var devices = new List<LogicalDevice> { ProjectDevice(evidence.ContextId, document) };
            foreach (var extra in evidence.AdditionalDevices ?? [])
                devices.Add(ProjectDevice(evidence.ContextId, new Msfs2020NativeDocument(extra.Xml), extra.LogicalId));

            return new ProfileDocument
            {
                SchemaVersion = 1,
                BackendId = SimId,
                BackendVersion = 1,
                ContextId = evidence.ContextId,
                ProfileId = string.IsNullOrWhiteSpace(preserveProfileId)
                    ? "msfs-2020/" + evidence.ContextId + "/" + document.DeviceGuid.Trim('{', '}')
                    : preserveProfileId,
                Name = string.IsNullOrWhiteSpace(preserveName)
                    ? (string.IsNullOrWhiteSpace(document.FriendlyName) ? document.DeviceName : document.FriendlyName)
                    : preserveName,
                Devices = devices,
                Metadata = new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["msfs.version"] = document.Version,
                    ["msfs.fileName"] = evidence.FileName
                },
                NativeData = new Dictionary<string, JsonElement>(StringComparer.Ordinal)
                {
                    [EvidenceKey] = JsonSerializer.SerializeToElement(evidence)
                }
            };
        }

        private static LogicalDevice ProjectDevice(string contextId, Msfs2020NativeDocument document, string? explicitLogicalId = null)
        {
            ushort.TryParse(document.ProductId, NumberStyles.Integer, CultureInfo.InvariantCulture, out var productId);
            var logicalId = explicitLogicalId ?? "msfs:" + document.DeviceGuid.Trim('{', '}').ToLowerInvariant();
            var device = new LogicalDevice
            {
                LogicalId = logicalId,
                ContextId = contextId,
                Identity = new PhysicalDeviceIdentity
                {
                    InstanceId = document.DeviceGuid,
                    WindowsName = document.DeviceName,
                    ProductId = productId,
                    SimSpecificIds = new Dictionary<string, string>(StringComparer.Ordinal)
                    {
                        ["msfs.deviceName"] = document.DeviceName,
                        ["msfs.guid"] = document.DeviceGuid,
                        ["msfs.productId"] = document.ProductId,
                        ["msfs.compositeId"] = document.CompositeId
                    }
                }
            };

            foreach (var binding in document.Bindings)
                AddBinding(device, logicalId, binding);
            return device;
        }

        private static void AddBinding(LogicalDevice device, string logicalId, Msfs2020ActionBinding binding)
        {
            var commandId = Msfs2020CommandCatalog.CommandId(binding.ContextName, binding.ActionName);
            var primaryKey = binding.Keys[^1];
            var modifiers = binding.Keys.Count > 1
                ? binding.Keys.Take(binding.Keys.Count - 1)
                    .Select(key => new Modifier { Source = logicalId, Value = Msfs2020InputCodec.ToCanonicalKey(key.Code, key.Information) })
                    .ToList()
                : new List<Modifier>();
            var extensions = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["msfs.context"] = binding.ContextName,
                ["msfs.action"] = binding.ActionName,
                ["msfs.slot"] = binding.Slot,
                ["msfs.flag"] = binding.Flag
            };
            var canonicalKey = Msfs2020InputCodec.ToCanonicalKey(primaryKey.Code, primaryKey.Information);
            if (Msfs2020InputCodec.IsAxis(primaryKey.Code, binding.Flag))
            {
                device.Axes.Add(new AxisBinding
                {
                    CommandId = commandId,
                    SourceAxis = canonicalKey,
                    Modifiers = modifiers,
                    SimSpecific = extensions
                });
            }
            else
            {
                device.Buttons.Add(new ButtonBinding
                {
                    CommandId = commandId,
                    SourceButton = canonicalKey,
                    Mode = binding.Flag == 1 ? BindingMode.Hold : BindingMode.Press,
                    Modifiers = modifiers,
                    SimSpecific = extensions
                });
            }
        }
        private static double ParseDouble(string text, double fallback = 0) =>
            double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : fallback;

        private static string FormatNumber(double value) =>
            value.ToString("0.##", CultureInfo.InvariantCulture);

        private static string ReadSharedText(string path)
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }
        #endregion END private helpers
    }
}
