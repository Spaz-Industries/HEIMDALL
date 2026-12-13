using System.Text.Json;

namespace Heimdall.Application
{
    /// <summary>Resolves manufacturer-backed default captions without changing physical keys or personal labels.</summary>
    public static class HardwareControlDefaultLabels
    {
        private static readonly Dictionary<string, (string InputKey, string Label, string LegacyLabel)> Defaults = Load();
        #region BEGIN Public
        /// <summary>Replaces only native-key placeholders and known old defaults on exact catalog marker/input pairs.</summary>
        public static string Resolve(HardwareGraphicControl control)
        {
            ArgumentNullException.ThrowIfNull(control);
            if (!Defaults.TryGetValue(control.Control, out var entry) || control.InputKey != entry.InputKey)
                return control.Label;
            return control.Label == control.InputKey || control.Label == entry.LegacyLabel
                ? entry.Label : control.Label;
        }
        #endregion END Public
        #region BEGIN private helpers
        private static Dictionary<string, (string InputKey, string Label, string LegacyLabel)> Load()
        {
            using var stream = typeof(HardwareControlDefaultLabels).Assembly.GetManifestResourceStream(
                "Heimdall.Application.HardwareDefaults.winctrl-pto2.json")!;
            using var document = JsonDocument.Parse(stream);
            return document.RootElement.GetProperty("controls").EnumerateObject().ToDictionary(row => row.Name,
                row => (row.Value.GetProperty("inputKey").GetString()!, row.Value.GetProperty("label").GetString()!,
                    row.Value.GetProperty("legacyLabel").GetString()!), StringComparer.Ordinal);
        }
        #endregion END private helpers
    }
}
