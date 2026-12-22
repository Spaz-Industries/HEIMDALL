namespace Heimdall.Application.VisualConfig
{
    /// <summary>Resolves cascading kneeboard readability settings from global, device, module, and control overrides.</summary>
    public static class KneeboardReadabilityResolver
    {
        #region BEGIN Public
        /// <summary>Resolves effective kneeboard layout and contrast settings in order: global &lt; module &lt; device &lt; module+device.</summary>
        public static HeimdallVisualConfig ResolveKneeboard(HeimdallVisualConfig config, string? deviceId = null, string? moduleId = null)
        {
            ArgumentNullException.ThrowIfNull(config);
            var kb = config.Kneeboard;
            var hasModule = TryGet(kb.ModuleOverrides, moduleId, out var moduleOverride);
            if (hasModule)
                kb = ApplyModule(kb, moduleOverride);
            if (TryGet(kb.DeviceOverrides, deviceId, out var deviceOverride))
                kb = ApplyDevice(kb, deviceOverride);
            if (hasModule && TryGet(moduleOverride.Devices, deviceId, out var moduleDeviceOverride))
                kb = ApplyDevice(kb, moduleDeviceOverride);
            return ReferenceEquals(kb, config.Kneeboard) ? config : config with { Kneeboard = kb };
        }

        /// <summary>Resolves effective per-control overrides in order: global &lt; module &lt; device &lt; module+device (controlId beats inputKey at each level).</summary>
        public static ControlReadabilityOverride ResolveControl(
            HeimdallVisualConfig config,
            string? controlId,
            string? inputKey = null,
            string? deviceId = null,
            string? moduleId = null)
        {
            ArgumentNullException.ThrowIfNull(config);
            var kb = config.Kneeboard;
            var resolved = new ControlReadabilityOverride();
            resolved = MergeLayer(resolved, kb.ControlOverrides, controlId, inputKey);
            var hasModule = TryGet(kb.ModuleOverrides, moduleId, out var moduleOverride);
            if (hasModule)
                resolved = MergeLayer(resolved, moduleOverride.Controls, controlId, inputKey);
            if (TryGet(kb.DeviceOverrides, deviceId, out var deviceOverride))
                resolved = MergeLayer(resolved, deviceOverride.Controls, controlId, inputKey);
            if (hasModule && TryGet(moduleOverride.Devices, deviceId, out var moduleDeviceOverride))
                resolved = MergeLayer(resolved, moduleDeviceOverride.Controls, controlId, inputKey);
            return resolved;
        }
        #endregion END Public

        #region BEGIN private helpers
        private static KneeboardVisualConfig ApplyDevice(KneeboardVisualConfig kb, KneeboardReadabilityOverride patch) =>
            ApplyPatch(kb, patch.SplitMode, patch.SplitLandscapeAspectRatio, patch.SplitTopBottomOverlap, patch.SplitLeftRightOverlap, patch.DarkCockpitContrast);

        private static KneeboardVisualConfig ApplyModule(KneeboardVisualConfig kb, ModuleKneeboardOverride patch) =>
            ApplyPatch(kb, patch.SplitMode, patch.SplitLandscapeAspectRatio, patch.SplitTopBottomOverlap, patch.SplitLeftRightOverlap, patch.DarkCockpitContrast);

        private static KneeboardVisualConfig ApplyPatch(
            KneeboardVisualConfig kb,
            string? splitMode,
            float? splitLandscapeAspectRatio,
            float? splitTopBottomOverlap,
            float? splitLeftRightOverlap,
            bool? darkCockpitContrast) => kb with
        {
            SplitMode = splitMode ?? kb.SplitMode,
            SplitLandscapeAspectRatio = splitLandscapeAspectRatio ?? kb.SplitLandscapeAspectRatio,
            SplitTopBottomOverlap = splitTopBottomOverlap ?? kb.SplitTopBottomOverlap,
            SplitLeftRightOverlap = splitLeftRightOverlap ?? kb.SplitLeftRightOverlap,
            DarkCockpitContrast = darkCockpitContrast ?? kb.DarkCockpitContrast
        };

        private static ControlReadabilityOverride MergeLayer(
            ControlReadabilityOverride current,
            IReadOnlyDictionary<string, ControlReadabilityOverride>? map,
            string? controlId,
            string? inputKey)
        {
            if (map is null) return current;
            if (TryGet(map, inputKey, out var byInput))
                current = MergeControl(current, byInput);
            if (TryGet(map, controlId, out var byControl))
                current = MergeControl(current, byControl);
            return current;
        }

        private static ControlReadabilityOverride MergeControl(ControlReadabilityOverride current, ControlReadabilityOverride patch) => new(
            patch.FontSize ?? current.FontSize,
            patch.MinFontSize ?? current.MinFontSize,
            patch.Color ?? current.Color,
            patch.DarkCockpitContrast ?? current.DarkCockpitContrast);

        private static bool TryGet<T>(IReadOnlyDictionary<string, T>? map, string? key, out T value)
        {
            if (map is not null && !string.IsNullOrWhiteSpace(key) && map.TryGetValue(key, out var found))
            {
                value = found;
                return true;
            }
            value = default!;
            return false;
        }
        #endregion END private helpers
    }
}
