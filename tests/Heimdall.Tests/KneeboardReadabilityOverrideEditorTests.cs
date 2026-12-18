using Heimdall.Application.VisualConfig;
using Xunit;

namespace Heimdall.Tests
{
    /// <summary>Verifies KneeboardReadabilityOverrideEditor upsert, listing, removal, pruning, and input validation.</summary>
    public sealed class KneeboardReadabilityOverrideEditorTests
    {
        #region BEGIN Public
        /// <summary>Upserts device, module, module+device, and control overrides, lists them cleanly, and prunes on removal.</summary>
        [Fact]
        public void Upserts_lists_and_removes_all_scoped_override_levels()
        {
            string? json = null;
            json = KneeboardReadabilityOverrideEditor.UpsertKneeboardOverride(json, null, "viper-tqs", "TopBottom", true);
            json = KneeboardReadabilityOverrideEditor.UpsertKneeboardOverride(json, "FA-18C_hornet", null, "AutoSplit", null);
            json = KneeboardReadabilityOverrideEditor.UpsertKneeboardOverride(json, "FA-18C_hornet", "tm-mfd", "Single", false);
            json = KneeboardReadabilityOverrideEditor.UpsertControlOverride(json, null, null, "JOY_BTN1", new(20, 14, "#66d9ff", true));
            json = KneeboardReadabilityOverrideEditor.UpsertControlOverride(json, null, "viper-tqs", "btn27", new(null, 18, "#ff6b6b", null));
            json = KneeboardReadabilityOverrideEditor.UpsertControlOverride(json, "FA-18C_hornet", "tm-mfd", "osb1", new(22, null, null, false));

            var config = HeimdallVisualConfigLoader.ParseAndApplyOverride(HeimdallVisualConfigLoader.LoadBuiltIn(), json);
            var entries = KneeboardReadabilityOverrideEditor.ListEntries(config);
            Assert.Equal(6, entries.Count);
            Assert.Contains(entries, e => e.Scope == "Device" && e.DeviceId == "viper-tqs" && e.Display.Contains("TopBottom", StringComparison.Ordinal));
            Assert.Contains(entries, e => e.Scope == "Module" && e.ModuleId == "FA-18C_hornet");
            Assert.Contains(entries, e => e.Scope.StartsWith("Module+Device", StringComparison.Ordinal) && e.DeviceId == "tm-mfd");
            Assert.Contains(entries, e => e.ControlKey == "JOY_BTN1" && e.Display.Contains("#66d9ff", StringComparison.Ordinal));
            Assert.Contains(entries, e => e.ControlKey == "btn27");
            Assert.Contains(entries, e => e.ControlKey == "osb1");

            // Remove all entries one by one and confirm empty parent containers are pruned cleanly.
            json = KneeboardReadabilityOverrideEditor.RemoveOverride(json, null, null, "JOY_BTN1");
            json = KneeboardReadabilityOverrideEditor.RemoveOverride(json, null, "viper-tqs", "btn27");
            json = KneeboardReadabilityOverrideEditor.RemoveOverride(json, "FA-18C_hornet", "tm-mfd", "osb1");
            json = KneeboardReadabilityOverrideEditor.RemoveOverride(json, "FA-18C_hornet", "tm-mfd", null);
            json = KneeboardReadabilityOverrideEditor.RemoveOverride(json, "FA-18C_hornet", null, null);
            json = KneeboardReadabilityOverrideEditor.RemoveOverride(json, null, "viper-tqs", null);

            var cleared = HeimdallVisualConfigLoader.ParseAndApplyOverride(HeimdallVisualConfigLoader.LoadBuiltIn(), json);
            Assert.Empty(KneeboardReadabilityOverrideEditor.ListEntries(cleared));
        }

        /// <summary>Rejects missing scope identifiers, empty override payloads, and out-of-contract values.</summary>
        [Fact]
        public void Rejects_missing_scope_or_empty_or_invalid_overrides()
        {
            Assert.Throws<ArgumentException>(() => KneeboardReadabilityOverrideEditor.UpsertKneeboardOverride(null, null, null, "AutoSplit", null));
            Assert.Throws<ArgumentException>(() => KneeboardReadabilityOverrideEditor.UpsertKneeboardOverride(null, null, "viper-tqs", null, null));
            Assert.Throws<ArgumentException>(() => KneeboardReadabilityOverrideEditor.UpsertKneeboardOverride(null, null, "viper-tqs", "Invalid", null));
            Assert.Throws<ArgumentException>(() => KneeboardReadabilityOverrideEditor.UpsertControlOverride(null, null, null, " ", new(16)));
            Assert.Throws<ArgumentException>(() => KneeboardReadabilityOverrideEditor.UpsertControlOverride(null, null, null, "btn1", new()));
            Assert.Throws<ArgumentException>(() => KneeboardReadabilityOverrideEditor.UpsertControlOverride(null, null, null, "btn1", new(Color: "not-hex")));
        }
        #endregion END Public
    }
}
