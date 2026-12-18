using System.Text.Json;
using System.Text.Json.Nodes;

namespace Heimdall.Application.VisualConfig
{
    /// <summary>Edits and lists declarative device, module, module+device, and control kneeboard overrides in visual-config JSON.</summary>
    public static class KneeboardReadabilityOverrideEditor
    {
        private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

        #region BEGIN Public
        /// <summary>Lists every active scoped kneeboard override in deterministic display order.</summary>
        public static IReadOnlyList<KneeboardOverrideEntry> ListEntries(HeimdallVisualConfig config)
        {
            ArgumentNullException.ThrowIfNull(config);
            var entries = new List<KneeboardOverrideEntry>();
            var kb = config.Kneeboard;
            AddControlEntries(entries, "Global Control", null, null, kb.ControlOverrides);
            AddDeviceEntries(entries, null, kb.DeviceOverrides);
            if (kb.ModuleOverrides is not null)
            {
                foreach (var (moduleId, mod) in kb.ModuleOverrides.OrderBy(x => x.Key, StringComparer.OrdinalIgnoreCase))
                {
                    if (mod.SplitMode is not null || mod.DarkCockpitContrast is not null)
                        entries.Add(new("Module", moduleId, null, null, FormatKneeboard(moduleId, mod.SplitMode, mod.DarkCockpitContrast)));
                    AddControlEntries(entries, $"Module Control ({moduleId})", moduleId, null, mod.Controls);
                    AddDeviceEntries(entries, moduleId, mod.Devices);
                }
            }
            return entries;
        }

        /// <summary>Creates or updates a device, module, or module+device kneeboard override and validates the resulting config.</summary>
        public static string UpsertKneeboardOverride(
            string? existingOverrideJson,
            string? moduleId,
            string? deviceId,
            string? splitMode,
            bool? darkCockpitContrast)
        {
            moduleId = Normalize(moduleId);
            deviceId = Normalize(deviceId);
            splitMode = Normalize(splitMode);
            if (moduleId is null && deviceId is null)
                throw new ArgumentException("Specify a Device ID, a Module ID, or both.");
            if (splitMode is null && darkCockpitContrast is null)
                throw new ArgumentException("Choose at least one override (Split layout or Dark cockpit contrast).");

            var root = ParseRoot(existingOverrideJson);
            var target = NavigateScopeObject(root, moduleId, deviceId, create: true)!;
            SetOrRemove(target, "SplitMode", splitMode is null ? null : JsonValue.Create(splitMode));
            SetOrRemove(target, "DarkCockpitContrast", darkCockpitContrast is null ? null : JsonValue.Create(darkCockpitContrast.Value));
            return ValidateAndSerialize(root);
        }

        /// <summary>Creates or updates a per-control override at global, device, module, or module+device scope.</summary>
        public static string UpsertControlOverride(
            string? existingOverrideJson,
            string? moduleId,
            string? deviceId,
            string controlKey,
            ControlReadabilityOverride value)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(controlKey);
            ArgumentNullException.ThrowIfNull(value);
            if (value.FontSize is null && value.MinFontSize is null && value.Color is null && value.DarkCockpitContrast is null)
                throw new ArgumentException("Specify at least one control override (Font size, Min font size, Color, or Contrast).");

            var root = ParseRoot(existingOverrideJson);
            var controls = NavigateControlsObject(root, Normalize(moduleId), Normalize(deviceId), create: true)!;
            var node = new JsonObject();
            if (value.FontSize is { } fontSize) node["FontSize"] = fontSize;
            if (value.MinFontSize is { } minSize) node["MinFontSize"] = minSize;
            if (!string.IsNullOrWhiteSpace(value.Color)) node["Color"] = value.Color.Trim();
            if (value.DarkCockpitContrast is { } contrast) node["DarkCockpitContrast"] = contrast;
            controls[controlKey.Trim()] = node;
            return ValidateAndSerialize(root);
        }

        /// <summary>Removes one scoped device, module, module+device, or control override and prunes empty parent containers.</summary>
        public static string RemoveOverride(string? existingOverrideJson, string? moduleId, string? deviceId, string? controlKey)
        {
            var root = ParseRoot(existingOverrideJson);
            moduleId = Normalize(moduleId);
            deviceId = Normalize(deviceId);
            controlKey = Normalize(controlKey);

            if (controlKey is not null)
            {
                var controls = NavigateControlsObject(root, moduleId, deviceId, create: false);
                controls?.Remove(controlKey);
            }
            else if (moduleId is not null && deviceId is not null)
            {
                var devices = GetChild(GetChild(GetChild(root, "Kneeboard"), "ModuleOverrides"), moduleId) is { } mod
                    ? GetChild(mod, "Devices") : null;
                devices?.Remove(deviceId);
            }
            else if (moduleId is not null)
            {
                var mod = GetChild(GetChild(GetChild(root, "Kneeboard"), "ModuleOverrides"), moduleId);
                if (mod is not null)
                {
                    mod.Remove("SplitMode");
                    mod.Remove("DarkCockpitContrast");
                    if (mod.Count == 0) GetChild(GetChild(root, "Kneeboard"), "ModuleOverrides")?.Remove(moduleId);
                }
            }
            else if (deviceId is not null)
            {
                var dev = GetChild(GetChild(GetChild(root, "Kneeboard"), "DeviceOverrides"), deviceId);
                if (dev is not null)
                {
                    dev.Remove("SplitMode");
                    dev.Remove("DarkCockpitContrast");
                    if (dev.Count == 0) GetChild(GetChild(root, "Kneeboard"), "DeviceOverrides")?.Remove(deviceId);
                }
            }

            PruneEmptyObjects(root);
            return ValidateAndSerialize(root);
        }
        #endregion END Public

        #region BEGIN private helpers
        private static void AddDeviceEntries(List<KneeboardOverrideEntry> entries, string? moduleId,
            IReadOnlyDictionary<string, KneeboardReadabilityOverride>? devices)
        {
            if (devices is null) return;
            foreach (var (deviceId, dev) in devices.OrderBy(x => x.Key, StringComparer.OrdinalIgnoreCase))
            {
                var scope = moduleId is null ? "Device" : $"Module+Device ({moduleId})";
                if (dev.SplitMode is not null || dev.DarkCockpitContrast is not null)
                    entries.Add(new(scope, moduleId, deviceId, null, FormatKneeboard(deviceId, dev.SplitMode, dev.DarkCockpitContrast)));
                var controlScope = moduleId is null ? $"Device Control ({deviceId})" : $"Control ({moduleId} / {deviceId})";
                AddControlEntries(entries, controlScope, moduleId, deviceId, dev.Controls);
            }
        }

        private static void AddControlEntries(List<KneeboardOverrideEntry> entries, string scope, string? moduleId, string? deviceId,
            IReadOnlyDictionary<string, ControlReadabilityOverride>? controls)
        {
            if (controls is null) return;
            foreach (var (key, ctrl) in controls.OrderBy(x => x.Key, StringComparer.OrdinalIgnoreCase))
            {
                var parts = new List<string>();
                if (ctrl.FontSize is { } fs) parts.Add($"Size={fs}");
                if (ctrl.MinFontSize is { } ms) parts.Add($"Min={ms}");
                if (ctrl.Color is { } col) parts.Add($"Color={col}");
                if (ctrl.DarkCockpitContrast is { } dc) parts.Add($"Contrast={(dc ? "On" : "Off")}");
                entries.Add(new(scope, moduleId, deviceId, key, $"{key} ({string.Join(", ", parts)})"));
            }
        }

        private static string FormatKneeboard(string label, string? splitMode, bool? contrast)
        {
            var parts = new List<string>();
            if (splitMode is not null) parts.Add($"Split={splitMode}");
            if (contrast is { } dc) parts.Add($"Contrast={(dc ? "On" : "Off")}");
            return $"{label} ({string.Join(", ", parts)})";
        }

        private static JsonObject ParseRoot(string? json) =>
            string.IsNullOrWhiteSpace(json)
                ? new JsonObject()
                : JsonNode.Parse(json) as JsonObject
                    ?? throw new ArgumentException("Visual configuration override must be a JSON object.", nameof(json));

        private static JsonObject? NavigateScopeObject(JsonObject root, string? moduleId, string? deviceId, bool create)
        {
            var kb = EnsureChild(root, "Kneeboard", create);
            if (kb is null) return null;
            if (moduleId is not null)
            {
                var mod = EnsureChild(EnsureChild(kb, "ModuleOverrides", create), moduleId, create);
                return deviceId is null ? mod : EnsureChild(EnsureChild(mod, "Devices", create), deviceId, create);
            }
            return EnsureChild(EnsureChild(kb, "DeviceOverrides", create), deviceId!, create);
        }

        private static JsonObject? NavigateControlsObject(JsonObject root, string? moduleId, string? deviceId, bool create)
        {
            if (moduleId is null && deviceId is null)
                return EnsureChild(EnsureChild(root, "Kneeboard", create), "ControlOverrides", create);
            var scope = NavigateScopeObject(root, moduleId, deviceId, create);
            return EnsureChild(scope, "Controls", create);
        }

        private static JsonObject? EnsureChild(JsonObject? parent, string key, bool create)
        {
            if (parent is null) return null;
            if (parent[key] is JsonObject existing) return existing;
            if (!create) return null;
            var created = new JsonObject();
            parent[key] = created;
            return created;
        }

        private static JsonObject? GetChild(JsonObject? parent, string key) => parent?[key] as JsonObject;

        private static void SetOrRemove(JsonObject target, string key, JsonNode? value)
        {
            if (value is null) target.Remove(key);
            else target[key] = value;
        }

        private static void PruneEmptyObjects(JsonObject obj)
        {
            foreach (var key in obj.Select(x => x.Key).ToArray())
            {
                if (obj[key] is JsonObject child)
                {
                    PruneEmptyObjects(child);
                    if (child.Count == 0) obj.Remove(key);
                }
            }
        }

        private static string ValidateAndSerialize(JsonObject root)
        {
            var json = root.ToJsonString(Indented);
            _ = HeimdallVisualConfigLoader.ParseAndApplyOverride(HeimdallVisualConfigLoader.LoadBuiltIn(), json);
            return json;
        }

        private static string? Normalize(string? value) =>
            string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        #endregion END private helpers
    }
}
