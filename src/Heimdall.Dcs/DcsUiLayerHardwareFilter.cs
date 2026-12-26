using System.Text;
using Heimdall.Application;
using Heimdall.Domain;

namespace Heimdall.Dcs
{
    /// <summary>Composes a hardware-aware DCS <c>Config/Input/UiLayer/</c> payload for currently connected controllers.</summary>
    public static class DcsUiLayerHardwareFilter
    {
        private const string UiLayerPrefix = "Config/Input/UiLayer/";
        private const string ModifiersPath = "Config/Input/UiLayer/modifiers.lua";
        private const string JoystickPrefix = "Config/Input/UiLayer/joystick/";
        private static readonly Guid SyntheticProfileId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

        #region BEGIN Public
        /// <summary>Extracts only <c>Config/Input/UiLayer/</c> entries from a full module Lua payload.</summary>
        public static IReadOnlyDictionary<string, byte[]> ExtractUiLayerFiles(IReadOnlyDictionary<string, byte[]> payload)
        {
            ArgumentNullException.ThrowIfNull(payload);
            return payload
                .Where(pair => pair.Key.StartsWith(UiLayerPrefix, StringComparison.OrdinalIgnoreCase))
                .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>Filters disconnected-device modifiers and diffs, transitively prunes dependent reformer bindings, and detects connected conflicts.</summary>
        /// <param name="sources">Ordered UI Layer sources (e.g., from deployed aircraft modules or shared defaults).</param>
        /// <param name="connectedPhysicalGuids">Currently connected DirectInput physical instance GUIDs.</param>
        /// <returns>Composed UI Layer files and full diagnostic summary of omitted items and collisions.</returns>
        public static DcsUiLayerCompositionResult Compose(
            IReadOnlyList<DcsUiLayerSource> sources,
            IReadOnlySet<Guid> connectedPhysicalGuids)
        {
            ArgumentNullException.ThrowIfNull(sources);
            ArgumentNullException.ThrowIfNull(connectedPhysicalGuids);

            var activeModifiers = new Dictionary<string, (DcsModifier Modifier, string Source)>(StringComparer.OrdinalIgnoreCase);
            var omittedModifiers = new List<DcsUiLayerOmittedModifier>();
            var collisions = new List<DcsUiLayerCollision>();
            var hasModifierFile = false;

            foreach (var source in sources)
            {
                ArgumentNullException.ThrowIfNull(source);
                if (!source.Files.TryGetValue(ModifiersPath, out var modifierBytes)) continue;
                hasModifierFile = true;
                CollectModifiers(source.SourceLabel, modifierBytes, connectedPhysicalGuids, activeModifiers, omittedModifiers, collisions);
            }

            var omittedModifierNames = omittedModifiers
                .Select(m => m.Name)
                .Where(name => !activeModifiers.ContainsKey(name))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var includedDevices = new List<string>();
            var omittedDevices = new List<string>();
            var prunedBindings = new List<DcsUiLayerPrunedBinding>();
            var outputFiles = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            var profileSources = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            foreach (var source in sources)
            {
                CollectProfiles(source, connectedPhysicalGuids, omittedModifierNames, outputFiles, profileSources,
                    includedDevices, omittedDevices, prunedBindings, collisions);
            }

            if (hasModifierFile || activeModifiers.Count > 0)
            {
                var lua = DcsSnapshotLuaPayloadRenderer.WriteModifiers(activeModifiers.Values.Select(x => x.Modifier));
                outputFiles[ModifiersPath] = Encoding.UTF8.GetBytes(lua);
            }

            return new DcsUiLayerCompositionResult(
                outputFiles,
                includedDevices.Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.Ordinal).ToArray(),
                omittedDevices.Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.Ordinal).ToArray(),
                omittedModifiers,
                prunedBindings,
                collisions);
        }
        #endregion END Public

        #region BEGIN private helpers
        private static void CollectModifiers(
            string sourceLabel,
            byte[] modifierBytes,
            IReadOnlySet<Guid> connectedPhysicalGuids,
            Dictionary<string, (DcsModifier Modifier, string Source)> activeModifiers,
            List<DcsUiLayerOmittedModifier> omittedModifiers,
            List<DcsUiLayerCollision> collisions)
        {
            var parsed = DcsLuaParser.ParseModifiers(Encoding.UTF8.GetString(modifierBytes));
            foreach (var modifier in parsed)
            {
                if (TryGetDisconnectedGuid(modifier.Device, connectedPhysicalGuids, out var disconnectedGuid))
                {
                    omittedModifiers.Add(new(modifier.Name, modifier.Device, disconnectedGuid, sourceLabel));
                    continue;
                }
                if (!activeModifiers.TryGetValue(modifier.Name, out var existing))
                {
                    activeModifiers[modifier.Name] = (modifier, sourceLabel);
                    continue;
                }
                if (!SameModifier(existing.Modifier, modifier))
                {
                    collisions.Add(new(
                        "Modifier",
                        modifier.Name,
                        existing.Source,
                        DescribeModifier(existing.Modifier),
                        sourceLabel,
                        DescribeModifier(modifier)));
                }
            }
        }

        private static void CollectProfiles(
            DcsUiLayerSource source,
            IReadOnlySet<Guid> connectedPhysicalGuids,
            HashSet<string> omittedModifierNames,
            Dictionary<string, byte[]> outputFiles,
            Dictionary<string, string> profileSources,
            List<string> includedDevices,
            List<string> omittedDevices,
            List<DcsUiLayerPrunedBinding> prunedBindings,
            List<DcsUiLayerCollision> collisions)
        {
            foreach (var (path, bytes) in source.Files.OrderBy(x => x.Key, StringComparer.Ordinal))
            {
                if (string.Equals(path, ModifiersPath, StringComparison.OrdinalIgnoreCase)) continue;
                if (!path.StartsWith(UiLayerPrefix, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("UI Layer filter only accepts Config/Input/UiLayer/ paths: " + path);
                if (path.StartsWith(JoystickPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    var fileName = Path.GetFileName(path);
                    if (DcsPhysicalIdentity.FromFileName(fileName) is { } guid && !connectedPhysicalGuids.Contains(guid))
                    {
                        omittedDevices.Add(path);
                        continue;
                    }
                }
                var filtered = PruneBindings(path, bytes, omittedModifierNames, prunedBindings);
                if (!outputFiles.TryGetValue(path, out var existingBytes))
                {
                    outputFiles[path] = filtered;
                    profileSources[path] = source.SourceLabel;
                    includedDevices.Add(path);
                    continue;
                }
                if (existingBytes.SequenceEqual(filtered)) continue;
                outputFiles[path] = MergeProfiles(path, profileSources[path], existingBytes, source.SourceLabel, filtered, collisions);
            }
        }

        private static byte[] PruneBindings(
            string path,
            byte[] bytes,
            HashSet<string> omittedModifierNames,
            List<DcsUiLayerPrunedBinding> prunedBindings)
        {
            if (omittedModifierNames.Count == 0 || !path.EndsWith(".diff.lua", StringComparison.OrdinalIgnoreCase))
                return bytes;
            var bindings = DcsLuaParser.ParseProfile(Encoding.UTF8.GetString(bytes), SyntheticProfileId);
            var kept = new List<DcsBinding>(bindings.Count);
            var removedAny = false;
            foreach (var binding in bindings)
            {
                if (binding.Disposition != BindingDisposition.Removed)
                {
                    var missing = binding.Reformers.Where(omittedModifierNames.Contains).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                    if (missing.Length > 0)
                    {
                        prunedBindings.Add(new(path, binding.CommandName, binding.InputKey, missing));
                        removedAny = true;
                        continue;
                    }
                }
                kept.Add(binding);
            }
            return removedAny ? Encoding.UTF8.GetBytes(DcsModuleLuaProfileRenderer.Write(kept)) : bytes;
        }

        private static byte[] MergeProfiles(
            string path,
            string firstSource,
            byte[] firstBytes,
            string secondSource,
            byte[] secondBytes,
            List<DcsUiLayerCollision> collisions)
        {
            var firstBindings = DcsLuaParser.ParseProfile(Encoding.UTF8.GetString(firstBytes), SyntheticProfileId);
            var secondBindings = DcsLuaParser.ParseProfile(Encoding.UTF8.GetString(secondBytes), SyntheticProfileId);
            var merged = new List<DcsBinding>(firstBindings);
            var activeSlots = firstBindings
                .Where(b => b.Disposition != BindingDisposition.Removed)
                .ToDictionary(SlotKey, b => b, StringComparer.OrdinalIgnoreCase);

            foreach (var binding in secondBindings)
            {
                if (binding.Disposition == BindingDisposition.Removed) continue;
                var key = SlotKey(binding);
                if (!activeSlots.TryGetValue(key, out var existing))
                {
                    activeSlots[key] = binding;
                    merged.Add(binding);
                    continue;
                }
                if (!string.Equals(existing.CommandId, binding.CommandId, StringComparison.Ordinal))
                {
                    collisions.Add(new(
                        "Binding",
                        path + " · " + binding.InputKey,
                        firstSource,
                        existing.CommandName,
                        secondSource,
                        binding.CommandName));
                }
            }
            return Encoding.UTF8.GetBytes(DcsModuleLuaProfileRenderer.Write(merged));
        }

        private static bool TryGetDisconnectedGuid(string device, IReadOnlySet<Guid> connectedPhysicalGuids, out Guid guid)
        {
            if (IsSystemDevice(device))
            {
                guid = Guid.Empty;
                return false;
            }
            if (DcsPhysicalIdentity.FromFileName(device + ".diff.lua") is { } parsed && !connectedPhysicalGuids.Contains(parsed))
            {
                guid = parsed;
                return true;
            }
            guid = Guid.Empty;
            return false;
        }

        private static bool IsSystemDevice(string device) =>
            device.Equals("Keyboard", StringComparison.OrdinalIgnoreCase) ||
            device.Equals("Mouse", StringComparison.OrdinalIgnoreCase) ||
            device.Equals("TrackIR", StringComparison.OrdinalIgnoreCase);

        private static bool SameModifier(DcsModifier a, DcsModifier b) =>
            string.Equals(a.Device, b.Device, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(a.Key, b.Key, StringComparison.OrdinalIgnoreCase) &&
            a.Mode == b.Mode;

        private static string DescribeModifier(DcsModifier modifier) =>
            $"{modifier.Device} [{modifier.Key}, {modifier.Mode}]";

        private static string SlotKey(DcsBinding binding) =>
            binding.Section + "\u001f" + binding.InputKey + "\u001f" +
            string.Join("+", binding.Reformers.Order(StringComparer.OrdinalIgnoreCase));
        #endregion END private helpers
    }
}
