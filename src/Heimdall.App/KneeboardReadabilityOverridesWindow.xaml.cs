using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Heimdall.Application.VisualConfig;

namespace Heimdall.App
{
    /// <summary>Edits cascading global-device, module, module+device, and per-control kneeboard readability overrides.</summary>
    public partial class KneeboardReadabilityOverridesWindow : Window
    {
        /// <summary>Creates the scoped kneeboard readability override editor, optionally pre-populated for a contextual scope.</summary>
        public KneeboardReadabilityOverridesWindow(string? initialScope = null, string? moduleId = null, string? deviceId = null, string? controlKey = null)
        {
            InitializeComponent();
            ScopeChoice.SelectedIndex = 0;
            SplitChoice.SelectedIndex = 0;
            ContrastChoice.SelectedIndex = 0;
            if (!string.IsNullOrWhiteSpace(initialScope))
                SelectByTag(ScopeChoice, initialScope);
            ModuleBox.Text = moduleId ?? string.Empty;
            DeviceBox.Text = deviceId ?? string.Empty;
            ControlKeyBox.Text = controlKey ?? string.Empty;
            UpdateScopeVisibility();
            LoadExistingValues(initialScope, moduleId, deviceId, controlKey);
            RefreshEntries();
        }

        #region BEGIN Public
        #endregion END Public

        #region BEGIN private helpers
        private void RefreshEntries()
        {
            OverrideList.ItemsSource = KneeboardReadabilityOverrideEditor.ListEntries(AppearanceManager.VisualConfig);
            RemoveButton.IsEnabled = OverrideList.SelectedItem is KneeboardOverrideEntry;
        }

        private void ScopeChanged(object sender, SelectionChangedEventArgs e) => UpdateScopeVisibility();

        private void UpdateScopeVisibility()
        {
            if (ScopeChoice.SelectedItem is not ComboBoxItem { Tag: string scope }) return;
            var isControl = scope == "Control";
            var needsModule = scope is "Module" or "ModuleDevice" or "Control";
            var needsDevice = scope is "Device" or "ModuleDevice" or "Control";
            ModuleLabel.Visibility = ModuleBox.Visibility = needsModule ? Visibility.Visible : Visibility.Collapsed;
            DeviceLabel.Visibility = DeviceBox.Visibility = needsDevice ? Visibility.Visible : Visibility.Collapsed;
            KneeboardFieldsPanel.Visibility = isControl ? Visibility.Collapsed : Visibility.Visible;
            ControlFieldsPanel.Visibility = isControl ? Visibility.Visible : Visibility.Collapsed;
        }

        private void OverrideSelected(object sender, SelectionChangedEventArgs e)
        {
            RemoveButton.IsEnabled = OverrideList.SelectedItem is KneeboardOverrideEntry;
            if (OverrideList.SelectedItem is not KneeboardOverrideEntry entry) return;
            var scopeTag = entry.ControlKey is not null ? "Control"
                : entry.ModuleId is not null && entry.DeviceId is not null ? "ModuleDevice"
                : entry.ModuleId is not null ? "Module" : "Device";
            SelectByTag(ScopeChoice, scopeTag);
            ModuleBox.Text = entry.ModuleId ?? string.Empty;
            DeviceBox.Text = entry.DeviceId ?? string.Empty;
            ControlKeyBox.Text = entry.ControlKey ?? string.Empty;
            LoadExistingValues(scopeTag, entry.ModuleId, entry.DeviceId, entry.ControlKey);
        }

        private void LoadExistingValues(string? scopeTag, string? moduleId, string? deviceId, string? controlKey)
        {
            var kb = AppearanceManager.VisualConfig.Kneeboard;
            if (scopeTag == "Control" && !string.IsNullOrWhiteSpace(controlKey))
            {
                var ctrl = KneeboardReadabilityResolver.ResolveControl(AppearanceManager.VisualConfig, controlKey, null, deviceId, moduleId);
                FontSizeBox.Text = ctrl.FontSize?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
                MinFontSizeBox.Text = ctrl.MinFontSize?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
                ColorBox.Text = ctrl.Color ?? string.Empty;
                SelectByTag(ContrastChoice, FormatOptionalBool(ctrl.DarkCockpitContrast));
                return;
            }
            string? splitMode = null;
            bool? contrast = null;
            if (scopeTag == "ModuleDevice" && moduleId is not null && deviceId is not null &&
                kb.ModuleOverrides?.TryGetValue(moduleId, out var mdMod) == true &&
                mdMod.Devices?.TryGetValue(deviceId, out var mdDev) == true)
            { splitMode = mdDev.SplitMode; contrast = mdDev.DarkCockpitContrast; }
            else if (scopeTag == "Module" && moduleId is not null && kb.ModuleOverrides?.TryGetValue(moduleId, out var mod) == true)
            { splitMode = mod.SplitMode; contrast = mod.DarkCockpitContrast; }
            else if (scopeTag == "Device" && deviceId is not null && kb.DeviceOverrides?.TryGetValue(deviceId, out var dev) == true)
            { splitMode = dev.SplitMode; contrast = dev.DarkCockpitContrast; }
            SelectByTag(SplitChoice, splitMode ?? string.Empty);
            SelectByTag(ContrastChoice, FormatOptionalBool(contrast));
        }

        private static string FormatOptionalBool(bool? value) => value switch
        {
            true => "true",
            false => "false",
            null => string.Empty
        };

        private void SaveClicked(object sender, RoutedEventArgs e)
        {
            if (ScopeChoice.SelectedItem is not ComboBoxItem { Tag: string scope }) return;
            try
            {
                var store = AppearanceManager.VisualConfigStore;
                var existing = store?.ReadOverrideJson();
                var moduleId = scope is "Module" or "ModuleDevice" or "Control" ? ModuleBox.Text : null;
                var deviceId = scope is "Device" or "ModuleDevice" or "Control" ? DeviceBox.Text : null;
                var contrast = ParseOptionalBool((ContrastChoice.SelectedItem as ComboBoxItem)?.Tag as string);
                string updated;
                if (scope == "Control")
                {
                    var control = new ControlReadabilityOverride(
                        ParseOptionalFloat(FontSizeBox.Text, "Font size"),
                        ParseOptionalFloat(MinFontSizeBox.Text, "Min font size"),
                        string.IsNullOrWhiteSpace(ColorBox.Text) ? null : ColorBox.Text.Trim(),
                        contrast);
                    updated = KneeboardReadabilityOverrideEditor.UpsertControlOverride(existing, moduleId, deviceId, ControlKeyBox.Text, control);
                }
                else
                {
                    var splitMode = (SplitChoice.SelectedItem as ComboBoxItem)?.Tag as string;
                    updated = KneeboardReadabilityOverrideEditor.UpsertKneeboardOverride(existing, moduleId, deviceId, splitMode, contrast);
                }
                AppearanceManager.VisualConfigProvider.ApplyOverrideJson(updated);
                store?.SaveOverrideJson(updated);
                RefreshEntries();
                StatusText.Text = "Kneeboard override saved and active.";
            }
            catch (Exception ex) when (ex is ArgumentException or JsonException or IOException or UnauthorizedAccessException)
            {
                StatusText.Text = ex.Message;
            }
        }

        private void RemoveClicked(object sender, RoutedEventArgs e)
        {
            if (OverrideList.SelectedItem is not KneeboardOverrideEntry entry) return;
            try
            {
                var store = AppearanceManager.VisualConfigStore;
                var updated = KneeboardReadabilityOverrideEditor.RemoveOverride(
                    store?.ReadOverrideJson(), entry.ModuleId, entry.DeviceId, entry.ControlKey);
                AppearanceManager.VisualConfigProvider.ApplyOverrideJson(updated);
                store?.SaveOverrideJson(updated);
                RefreshEntries();
                StatusText.Text = "Removed override: " + entry.Display;
            }
            catch (Exception ex) when (ex is ArgumentException or JsonException or IOException or UnauthorizedAccessException)
            {
                StatusText.Text = ex.Message;
            }
        }

        private void CloseClicked(object sender, RoutedEventArgs e) => Close();

        private static bool? ParseOptionalBool(string? tag) => tag switch
        {
            "true" => true,
            "false" => false,
            _ => null
        };

        private static float? ParseOptionalFloat(string? text, string label)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            if (!float.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
                throw new ArgumentException($"{label} must be a valid number.");
            return value;
        }

        private static void SelectByTag(ComboBox box, string tag)
        {
            var match = box.Items.OfType<ComboBoxItem>()
                .FirstOrDefault(item => string.Equals(item.Tag as string, tag, StringComparison.Ordinal));
            if (match is not null) box.SelectedItem = match;
        }
        #endregion END private helpers
    }
}
