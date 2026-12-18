using System.Collections.Frozen;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Heimdall.Application.Interfaces;

namespace Heimdall.Application.VisualConfig
{
    /// <summary>Loads, merges and validates the declarative HEIMDALL visual and rendering configuration.</summary>
    public static class HeimdallVisualConfigLoader
    {
        private const string BuiltInResource = "Heimdall.Application.VisualConfig.heimdall-visual-config.v1.json";
        private static readonly JsonSerializerOptions StrictOptions = new()
        {
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            MaxDepth = 8
        };
        private static readonly Lazy<HeimdallVisualConfig> BuiltIn = new(LoadEmbeddedBuiltIn);
        private static IHeimdallVisualConfigProvider? _activeProvider;

        #region BEGIN Public
        /// <summary>Maximum allowed UTF-8 byte length for visual configuration JSON documents.</summary>
        public const int MaximumJsonBytes = 65536;

        /// <summary>Returns the cached, validated built-in visual configuration.</summary>
        public static HeimdallVisualConfig LoadBuiltIn() => BuiltIn.Value;

        /// <summary>Returns the active provider's configuration when registered, or built-in defaults otherwise.</summary>
        public static HeimdallVisualConfig ResolveCurrent() => _activeProvider?.Current ?? BuiltIn.Value;

        /// <summary>Registers or clears the application-wide visual configuration provider.</summary>
        public static void SetActiveProvider(IHeimdallVisualConfigProvider? provider) => _activeProvider = provider;

        /// <summary>Parses and validates a complete visual configuration JSON document.</summary>
        public static HeimdallVisualConfig Parse(string json)
        {
            CheckJson(json);
            var config = JsonSerializer.Deserialize<HeimdallVisualConfig>(json, StrictOptions)
                ?? throw new ArgumentException("Visual configuration JSON is empty.", nameof(json));
            Validate(config);
            return Freeze(config);
        }

        /// <summary>Deep-merges a partial JSON override onto a baseline configuration and validates the result.</summary>
        public static HeimdallVisualConfig ParseAndApplyOverride(HeimdallVisualConfig baseline, string overrideJson)
        {
            ArgumentNullException.ThrowIfNull(baseline);
            CheckJson(overrideJson);
            var baseNode = JsonSerializer.SerializeToNode(baseline)!.AsObject();
            var patchNode = JsonNode.Parse(overrideJson) as JsonObject
                ?? throw new ArgumentException("Visual configuration override must be a JSON object.", nameof(overrideJson));
            MergeObjects(baseNode, patchNode);
            return Parse(baseNode.ToJsonString());
        }

        /// <summary>Merges a new partial JSON patch into an optional existing partial override JSON while validating against built-in defaults.</summary>
        public static string MergeOverrideJson(string? existingOverrideJson, string patchJson)
        {
            CheckJson(patchJson);
            var patchNode = JsonNode.Parse(patchJson) as JsonObject
                ?? throw new ArgumentException("Visual configuration override must be a JSON object.", nameof(patchJson));
            JsonObject merged;
            if (!string.IsNullOrWhiteSpace(existingOverrideJson))
            {
                CheckJson(existingOverrideJson);
                merged = JsonNode.Parse(existingOverrideJson) as JsonObject
                    ?? throw new ArgumentException("Visual configuration override must be a JSON object.", nameof(existingOverrideJson));
                MergeObjects(merged, patchNode);
            }
            else
            {
                merged = patchNode;
            }
            var result = merged.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
            _ = ParseAndApplyOverride(LoadBuiltIn(), result);
            return result;
        }

        /// <summary>Validates schema version, color tokens, typography sizes, canvas geometry and UI readability bounds.</summary>
        public static void Validate(HeimdallVisualConfig config)
        {
            ArgumentNullException.ThrowIfNull(config);
            if (config.SchemaVersion != 1)
                throw new ArgumentException("Unsupported visual configuration schema version.", nameof(config));
            ValidateCallouts(config.Callouts);
            ValidateTypography(config.Typography);
            ValidateKneeboard(config.Kneeboard);
            ValidateReferenceSheet(config.ReferenceSheet);
            ValidateUiAppearance(config.UiAppearance);
        }
        #endregion END Public

        #region BEGIN private helpers
        private static HeimdallVisualConfig LoadEmbeddedBuiltIn()
        {
            using var stream = typeof(HeimdallVisualConfigLoader).Assembly.GetManifestResourceStream(BuiltInResource)
                ?? throw new InvalidDataException("Built-in visual configuration resource is missing.");
            using var reader = new StreamReader(stream, Encoding.UTF8);
            return Parse(reader.ReadToEnd());
        }

        private static HeimdallVisualConfig Freeze(HeimdallVisualConfig config) => config with
        {
            Callouts = config.Callouts with
            {
                ModuleShifts = Array.AsReadOnly(config.Callouts.ModuleShifts.ToArray()),
                UiShifts = Array.AsReadOnly(config.Callouts.UiShifts.ToArray())
            },
            Typography = config.Typography with
            {
                SvgFamilyAliases = Array.AsReadOnly(config.Typography.SvgFamilyAliases.ToArray())
            },
            Kneeboard = config.Kneeboard with
            {
                SummaryAccents = config.Kneeboard.SummaryAccents.ToFrozenDictionary(StringComparer.Ordinal),
                DeviceOverrides = FreezeDevices(config.Kneeboard.DeviceOverrides),
                ModuleOverrides = FreezeModules(config.Kneeboard.ModuleOverrides),
                ControlOverrides = FreezeControls(config.Kneeboard.ControlOverrides)
            },
            ReferenceSheet = config.ReferenceSheet with
            {
                Papers = config.ReferenceSheet.Papers.ToFrozenDictionary(StringComparer.Ordinal)
            }
        };

        private static void ValidateCallouts(CalloutVisualConfig callouts)
        {
            ArgumentNullException.ThrowIfNull(callouts);
            RequireColors(callouts.Base, callouts.UiBase, callouts.UnusedModifier, callouts.Unassigned, callouts.Inactive);
            RequireRange(callouts.TextOpacity, 0, 1, "Callouts.TextOpacity");
            RequireRange(callouts.UnassignedOpacity, 0, 1, "Callouts.UnassignedOpacity");
            RequireNonEmptyColors(callouts.ModuleShifts, "Callouts.ModuleShifts");
            RequireNonEmptyColors(callouts.UiShifts, "Callouts.UiShifts");
        }

        private static void ValidateTypography(TypographyVisualConfig typography)
        {
            ArgumentNullException.ThrowIfNull(typography);
            ArgumentException.ThrowIfNullOrWhiteSpace(typography.BoldFontResource);
            ArgumentException.ThrowIfNullOrWhiteSpace(typography.RegularFontResource);
            if (typography.SvgFamilyAliases is null || typography.SvgFamilyAliases.Count == 0 ||
                typography.SvgFamilyAliases.Any(string.IsNullOrWhiteSpace))
                throw new ArgumentException("Typography.SvgFamilyAliases must contain at least one non-empty family name.");
            RequirePositiveSizes(
                typography.KneeboardTitleSize, typography.KneeboardKickerSize, typography.KneeboardFooterSize,
                typography.KneeboardLegendHeadingSize, typography.KneeboardLegendItemSize,
                typography.GenericTitleSize, typography.GenericBodySize,
                typography.CalloutMinSize, typography.CalloutMaxSize, typography.CalloutFallbackSize,
                typography.ReferenceHeadingSize, typography.ReferenceBodySize);
            if (typography.CalloutMinSize > typography.CalloutFallbackSize || typography.CalloutFallbackSize > typography.CalloutMaxSize)
                throw new ArgumentException("Callout font sizes must satisfy CalloutMinSize <= CalloutFallbackSize <= CalloutMaxSize.");
        }

        private static void ValidateKneeboard(KneeboardVisualConfig kneeboard)
        {
            ArgumentNullException.ThrowIfNull(kneeboard);
            if (kneeboard.CanvasWidth is <= 0 or > 4096 || kneeboard.CanvasHeight is <= 0 or > 4096)
                throw new ArgumentException("Kneeboard canvas dimensions must be between 1 and 4096 pixels.");
            RequireColors(kneeboard.BackgroundColor, kneeboard.TitleColor, kneeboard.KickerColor, kneeboard.FooterColor,
                kneeboard.GenericFooterColor, kneeboard.LegendBackgroundColor, kneeboard.LegendBorderColor,
                kneeboard.LegendHeadingColor, kneeboard.LegendItemColor);
            RequirePositiveSizes(kneeboard.LegendWidth, kneeboard.LegendRowHeight);
            if (!float.IsFinite(kneeboard.LegendX) || kneeboard.LegendX < 0 ||
                !float.IsFinite(kneeboard.LegendY) || kneeboard.LegendY < 0 ||
                !float.IsFinite(kneeboard.LegendCornerRadius) || kneeboard.LegendCornerRadius < 0)
                throw new ArgumentException("Kneeboard legend geometry must be finite and non-negative.");
            if (kneeboard.SummaryAccents is null || !kneeboard.SummaryAccents.ContainsKey("default"))
                throw new ArgumentException("Kneeboard.SummaryAccents must include a 'default' accent.");
            ValidateSplitSettings(kneeboard.SplitMode, kneeboard.SplitLandscapeAspectRatio,
                kneeboard.SplitTopBottomOverlap, kneeboard.SplitLeftRightOverlap);
            ValidateDeviceOverrides(kneeboard.DeviceOverrides);
            ValidateModuleOverrides(kneeboard.ModuleOverrides);
            ValidateControlOverrides(kneeboard.ControlOverrides);
            foreach (var (name, accent) in kneeboard.SummaryAccents)
            {
                ArgumentException.ThrowIfNullOrWhiteSpace(name);
                ArgumentNullException.ThrowIfNull(accent);
                RequireColors(accent.Fill, accent.Stroke);
            }
        }

        private static FrozenDictionary<string, ControlReadabilityOverride>? FreezeControls(
            IReadOnlyDictionary<string, ControlReadabilityOverride>? controls) =>
            controls?.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

        private static FrozenDictionary<string, KneeboardReadabilityOverride>? FreezeDevices(
            IReadOnlyDictionary<string, KneeboardReadabilityOverride>? devices) =>
            devices?.ToFrozenDictionary(
                pair => pair.Key,
                pair => pair.Value with { Controls = FreezeControls(pair.Value.Controls) },
                StringComparer.OrdinalIgnoreCase);

        private static FrozenDictionary<string, ModuleKneeboardOverride>? FreezeModules(
            IReadOnlyDictionary<string, ModuleKneeboardOverride>? modules) =>
            modules?.ToFrozenDictionary(
                pair => pair.Key,
                pair => pair.Value with
                {
                    Devices = FreezeDevices(pair.Value.Devices),
                    Controls = FreezeControls(pair.Value.Controls)
                },
                StringComparer.OrdinalIgnoreCase);

        private static void ValidateSplitSettings(string? splitMode, float? aspect, float? tbOverlap, float? lrOverlap)
        {
            if (splitMode is not null && splitMode is not ("Single" or "AutoSplit" or "TopBottom" or "LeftRight"))
                throw new ArgumentException("Kneeboard.SplitMode must be Single, AutoSplit, TopBottom, or LeftRight.");
            if (aspect is { } ratio)
                RequireRange(ratio, 0.2, 5.0, "Kneeboard.SplitLandscapeAspectRatio");
            if (tbOverlap is { } tb)
                RequireRange(tb, 0, 0.4, "Kneeboard.SplitTopBottomOverlap");
            if (lrOverlap is { } lr)
                RequireRange(lr, 0, 0.4, "Kneeboard.SplitLeftRightOverlap");
        }

        private static void ValidateDeviceOverrides(IReadOnlyDictionary<string, KneeboardReadabilityOverride>? devices)
        {
            if (devices is null) return;
            foreach (var (deviceId, item) in devices)
            {
                ArgumentException.ThrowIfNullOrWhiteSpace(deviceId);
                ArgumentNullException.ThrowIfNull(item);
                ValidateSplitSettings(item.SplitMode, item.SplitLandscapeAspectRatio, item.SplitTopBottomOverlap, item.SplitLeftRightOverlap);
                ValidateControlOverrides(item.Controls);
            }
        }

        private static void ValidateModuleOverrides(IReadOnlyDictionary<string, ModuleKneeboardOverride>? modules)
        {
            if (modules is null) return;
            foreach (var (moduleId, item) in modules)
            {
                ArgumentException.ThrowIfNullOrWhiteSpace(moduleId);
                ArgumentNullException.ThrowIfNull(item);
                ValidateSplitSettings(item.SplitMode, item.SplitLandscapeAspectRatio, item.SplitTopBottomOverlap, item.SplitLeftRightOverlap);
                ValidateDeviceOverrides(item.Devices);
                ValidateControlOverrides(item.Controls);
            }
        }

        private static void ValidateControlOverrides(IReadOnlyDictionary<string, ControlReadabilityOverride>? controls)
        {
            if (controls is null) return;
            foreach (var (controlKey, item) in controls)
            {
                ArgumentException.ThrowIfNullOrWhiteSpace(controlKey);
                ArgumentNullException.ThrowIfNull(item);
                if (item.FontSize is { } fontSize)
                    RequireRange(fontSize, 6, 72, "Control.FontSize");
                if (item.MinFontSize is { } minSize)
                    RequireRange(minSize, 6, 72, "Control.MinFontSize");
                if (item.FontSize is { } explicitSize && item.MinFontSize is { } floor && floor > explicitSize)
                    throw new ArgumentException("Control.MinFontSize cannot exceed Control.FontSize.");
                if (item.Color is not null)
                    _ = AppearanceColors.Parse(item.Color);
            }
        }

        private static void ValidateReferenceSheet(ReferenceSheetVisualConfig sheet)
        {
            ArgumentNullException.ThrowIfNull(sheet);
            RequirePositiveSizes(sheet.Margin, sheet.HeaderLineHeight, sheet.RowLineHeight, sheet.LeftColumnRatio, sheet.RightColumnRatio);
            if (sheet.MaxPages is <= 0 or > 256)
                throw new ArgumentException("ReferenceSheet.MaxPages must be between 1 and 256.");
            if (Math.Abs(sheet.LeftColumnRatio + sheet.RightColumnRatio - 1f) > 0.01f)
                throw new ArgumentException("ReferenceSheet column ratios must sum to 1.0.");
            if (sheet.Papers is null || sheet.Papers.Count == 0)
                throw new ArgumentException("ReferenceSheet.Papers must define at least one paper size.");
            foreach (var (name, paper) in sheet.Papers)
            {
                ArgumentException.ThrowIfNullOrWhiteSpace(name);
                ArgumentNullException.ThrowIfNull(paper);
                RequirePositiveSizes(paper.Width, paper.Height);
            }
        }

        private static void ValidateUiAppearance(UiAppearanceVisualConfig ui)
        {
            ArgumentNullException.ThrowIfNull(ui);
            if (!Enum.TryParse<AppearanceTheme>(ui.DefaultTheme, out _) ||
                !Enum.TryParse<AppearanceTheme>(ui.FreeEditionTheme, out _))
                throw new ArgumentException("UiAppearance theme names must match a defined AppearanceTheme.");
            RequireRange(ui.MaxPhotoOpacity, 0, 1, "UiAppearance.MaxPhotoOpacity");
            RequireRange(ui.MinimumContrastRatio, 1, 21, "UiAppearance.MinimumContrastRatio");
            RequireRange(ui.DefaultControlOpacity, 0, 1, "UiAppearance.DefaultControlOpacity");
            RequireRange(ui.DefaultPanelOpacity, 0, 1, "UiAppearance.DefaultPanelOpacity");
            RequireRange(ui.DefaultArtworkOpacity, 0, 1, "UiAppearance.DefaultArtworkOpacity");
        }

        private static void CheckJson(string json)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(json);
            if (Encoding.UTF8.GetByteCount(json) > MaximumJsonBytes)
                throw new ArgumentException("Visual configuration JSON exceeds 64 KiB.", nameof(json));
            using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 8 });
            CheckDuplicates(document.RootElement);
        }

        private static void CheckDuplicates(JsonElement element)
        {
            if (element.ValueKind != JsonValueKind.Object) return;
            var keys = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in element.EnumerateObject())
            {
                if (!keys.Add(property.Name))
                    throw new ArgumentException("Duplicate visual configuration property: " + property.Name);
                CheckDuplicates(property.Value);
            }
        }

        private static void MergeObjects(JsonObject target, JsonObject patch)
        {
            foreach (var (key, value) in patch)
            {
                if (value is JsonObject patchChild && target[key] is JsonObject targetChild)
                    MergeObjects(targetChild, patchChild);
                else
                    target[key] = value?.DeepClone();
            }
        }

        private static void RequireColors(params string[] colors)
        {
            foreach (var color in colors) _ = AppearanceColors.Parse(color);
        }

        private static void RequireNonEmptyColors(IReadOnlyList<string> colors, string name)
        {
            if (colors is null || colors.Count == 0)
                throw new ArgumentException(name + " must contain at least one #RRGGBB color.");
            foreach (var color in colors) _ = AppearanceColors.Parse(color);
        }

        private static void RequirePositiveSizes(params float[] values)
        {
            foreach (var value in values)
                if (!float.IsFinite(value) || value <= 0)
                    throw new ArgumentException("Visual configuration sizes and dimensions must be finite and positive.");
        }

        private static void RequireRange(double value, double min, double max, string name)
        {
            if (!double.IsFinite(value) || value < min || value > max)
                throw new ArgumentException($"{name} must be between {min} and {max}.");
        }
        #endregion END private helpers
    }
}
