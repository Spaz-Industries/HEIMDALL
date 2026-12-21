using System.Globalization;
using System.Text.Json;
using Heimdall.Application;
using Heimdall.Application.Games;
using Heimdall.Application.Interfaces;
using Heimdall.Domain.MultiSim;

namespace Heimdall.Msfs2020
{
    /// <summary>Native Microsoft Flight Simulator 2020 profile backend preserving XML fragments losslessly.</summary>
    public sealed class Msfs2020ProfileBackend : SimProfileBackendBase, IGenericBindingEditor, IGenericAxisTuningEditor, IGenericFolderImporter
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
                return new(new Dictionary<string, string>(StringComparer.Ordinal) { [evidence.FileName] = evidence.Xml }, []);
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
        public ISimNativeEdit CreateRebindEdit(string commandId, string slot, IReadOnlyList<string> canonicalKeys, BindingMode mode)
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
            return new Msfs2020NativeEdit(this, contextName, actionName, slot, keys, flag);
        }

        /// <inheritdoc/>
        public ISimNativeEdit CreateClearEdit(string commandId, string slot)
        {
            if (!Msfs2020CommandCatalog.TryParseCommandId(commandId, out var contextName, out var actionName))
                throw new ArgumentException("Invalid MSFS 2020 command identifier: " + commandId, nameof(commandId));
            return new Msfs2020NativeEdit(this, contextName, actionName, slot);
        }

        /// <inheritdoc/>
        public string FolderImportDialogTitle => "Choose MSFS 2020 profiles or wgs folder";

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
        public ProfileDocument RebindAction(ProfileDocument profile, string contextName, string actionName, string slot, IReadOnlyList<Msfs2020BindingKey> keys, int flag = 2)
        {
            var evidence = ReadEvidence(profile);
            var updatedXml = new Msfs2020NativeDocument(evidence.Xml).Rebind(contextName, actionName, slot, keys, flag);
            return Project(evidence with { Xml = updatedXml }, new(updatedXml));
        }

        /// <summary>Clears one MSFS 2020 action slot and re-projects the portable profile while preserving all other XML nodes.</summary>
        public ProfileDocument ClearAction(ProfileDocument profile, string contextName, string actionName, string slot)
        {
            var evidence = ReadEvidence(profile);
            var updatedXml = new Msfs2020NativeDocument(evidence.Xml).Clear(contextName, actionName, slot);
            return Project(evidence with { Xml = updatedXml }, new(updatedXml));
        }
        #endregion END Public

        #region BEGIN private helpers
        private Msfs2020NativeEvidence ReadEvidence(ProfileDocument profile) =>
            ReadStrictEvidence<Msfs2020NativeEvidence>(
                profile, SimId, EvidenceKey,
                "Invalid MSFS 2020 profile envelope.",
                "MSFS 2020 native evidence is missing.");

        private ProfileDocument Project(Msfs2020NativeEvidence evidence, Msfs2020NativeDocument document)
        {
            ushort.TryParse(document.ProductId, NumberStyles.Integer, CultureInfo.InvariantCulture, out var productId);
            var logicalId = "msfs:" + document.DeviceGuid.Trim('{', '}').ToLowerInvariant();
            var device = new LogicalDevice
            {
                LogicalId = logicalId,
                ContextId = evidence.ContextId,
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

            return new ProfileDocument
            {
                SchemaVersion = 1,
                BackendId = SimId,
                BackendVersion = 1,
                ContextId = evidence.ContextId,
                ProfileId = "msfs-2020/" + evidence.ContextId + "/" + document.DeviceGuid.Trim('{', '}'),
                Name = string.IsNullOrWhiteSpace(document.FriendlyName) ? document.DeviceName : document.FriendlyName,
                Devices = [device],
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
