using System.Globalization;
using System.Text;
using Heimdall.Dcs;
using Heimdall.Domain;
using Xunit;

namespace Heimdall.Tests
{
    /// <summary>Verifies Mode A hardware-aware UI Layer filtering, transitive reformer pruning, and collision detection.</summary>
    public sealed class DcsUiLayerHardwareFilterTests
    {
        private static readonly Guid Ab9Guid = Guid.Parse("11111111-1111-1111-1111-111111111111");
        private static readonly Guid SidestickGuid = Guid.Parse("22222222-2222-2222-2222-222222222222");
        private static readonly Guid ThrottleGuid = Guid.Parse("33333333-3333-3333-3333-333333333333");

        private static readonly string Ab9Device = $"MOZA AB9 {{{Ab9Guid:D}}}";
        private static readonly string SidestickDevice = $"F16 Sidestick {{{SidestickGuid:D}}}";
        private static readonly string ThrottleDevice = $"Viper TQS {{{ThrottleGuid:D}}}";

        #region BEGIN Public
        /// <summary>Omits disconnected stick modifiers and diffs, transitively prunes dependent bindings on connected devices, and preserves valid bindings.</summary>
        [Fact]
        public void Compose_omits_disconnected_stick_and_transitively_prunes_dependent_reformer_bindings()
        {
            var hornetSource = new DcsUiLayerSource("F/A-18C", new Dictionary<string, byte[]>
            {
                ["Config/Input/UiLayer/modifiers.lua"] = ModifiersLua(
                    new DcsModifier("LAlt", "Keyboard", "LAlt", ModifierMode.Hold),
                    new DcsModifier("AB9_SHIFT", Ab9Device, "JOY_BTN4", ModifierMode.Hold)),
                [$"Config/Input/UiLayer/joystick/{Ab9Device}.diff.lua"] = DiffLua(
                    new DcsBinding(Ab9Guid, BindingSection.Key, "d216", "recenter VR Headset", BindingDisposition.Added, "JOY_BTN1", ["AB9_SHIFT"], null)),
                [$"Config/Input/UiLayer/joystick/{ThrottleDevice}.diff.lua"] = DiffLua(
                    new DcsBinding(ThrottleGuid, BindingSection.Key, "d2604", "VR Zoom", BindingDisposition.Added, "JOY_BTN10", [], null),
                    new DcsBinding(ThrottleGuid, BindingSection.Key, "d2605", "VR Spyglass", BindingDisposition.Added, "JOY_BTN11", ["F16_SHIFT"], null))
            });

            var viperSource = new DcsUiLayerSource("F-16C", new Dictionary<string, byte[]>
            {
                ["Config/Input/UiLayer/modifiers.lua"] = ModifiersLua(
                    new DcsModifier("LAlt", "Keyboard", "LAlt", ModifierMode.Hold),
                    new DcsModifier("F16_SHIFT", SidestickDevice, "JOY_BTN3", ModifierMode.Hold)),
                [$"Config/Input/UiLayer/joystick/{SidestickDevice}.diff.lua"] = DiffLua(
                    new DcsBinding(SidestickGuid, BindingSection.Key, "d216", "recenter VR Headset", BindingDisposition.Added, "JOY_BTN2", ["F16_SHIFT"], null))
            });

            // Only AB9 + Throttle are plugged in; F-16 Sidestick is disconnected.
            var result = DcsUiLayerHardwareFilter.Compose([hornetSource, viperSource], new HashSet<Guid> { Ab9Guid, ThrottleGuid });

            Assert.True(result.IsDeployable);
            Assert.False(result.HasCollisions);
            Assert.Contains($"Config/Input/UiLayer/joystick/{Ab9Device}.diff.lua", result.IncludedDevices);
            Assert.Contains($"Config/Input/UiLayer/joystick/{ThrottleDevice}.diff.lua", result.IncludedDevices);
            Assert.Equal([$"Config/Input/UiLayer/joystick/{SidestickDevice}.diff.lua"], result.OmittedDevices);

            var omittedMod = Assert.Single(result.OmittedModifiers);
            Assert.Equal("F16_SHIFT", omittedMod.Name);
            Assert.Equal(SidestickGuid, omittedMod.PhysicalGuid);
            Assert.Equal("F-16C", omittedMod.SourceLabel);

            var pruned = Assert.Single(result.PrunedBindings);
            Assert.Equal("VR Spyglass", pruned.CommandName);
            Assert.Equal("JOY_BTN11", pruned.InputKey);
            Assert.Equal(["F16_SHIFT"], pruned.MissingModifiers);

            // Emitted modifiers.lua contains LAlt + AB9_SHIFT only (no F16_SHIFT)
            var emittedMods = DcsLuaParser.ParseModifiers(Encoding.UTF8.GetString(result.Files["Config/Input/UiLayer/modifiers.lua"]));
            Assert.Equal(["AB9_SHIFT", "LAlt"], emittedMods.Select(m => m.Name).Order(StringComparer.Ordinal).ToArray());

            // Emitted Throttle diff keeps VR Zoom and pruned VR Spyglass
            var throttleBindings = DcsLuaParser.ParseProfile(
                Encoding.UTF8.GetString(result.Files[$"Config/Input/UiLayer/joystick/{ThrottleDevice}.diff.lua"]), ThrottleGuid);
            var remaining = Assert.Single(throttleBindings);
            Assert.Equal("VR Zoom", remaining.CommandName);
        }

        /// <summary>When two connected controllers define the same modifier name differently, Compose flags a Modifier collision and blocks deployment.</summary>
        [Fact]
        public void Compose_detects_modifier_name_collision_only_when_both_owning_controllers_are_connected()
        {
            var hornetSource = new DcsUiLayerSource("F/A-18C", new Dictionary<string, byte[]>
            {
                ["Config/Input/UiLayer/modifiers.lua"] = ModifiersLua(
                    new DcsModifier("MOD_1", Ab9Device, "JOY_BTN4", ModifierMode.Hold))
            });
            var viperSource = new DcsUiLayerSource("F-16C", new Dictionary<string, byte[]>
            {
                ["Config/Input/UiLayer/modifiers.lua"] = ModifiersLua(
                    new DcsModifier("MOD_1", SidestickDevice, "JOY_BTN3", ModifierMode.Hold))
            });

            // Both connected -> collision!
            var bothConnected = DcsUiLayerHardwareFilter.Compose([hornetSource, viperSource], new HashSet<Guid> { Ab9Guid, SidestickGuid });
            Assert.True(bothConnected.HasCollisions);
            Assert.False(bothConnected.IsDeployable);
            var collision = Assert.Single(bothConnected.Collisions);
            Assert.Equal("Modifier", collision.Kind);
            Assert.Equal("MOD_1", collision.Key);
            Assert.Equal("F/A-18C", collision.FirstSource);
            Assert.Equal("F-16C", collision.SecondSource);

            // Only AB9 connected -> sidestick modifier omitted, no collision!
            var onlyAb9 = DcsUiLayerHardwareFilter.Compose([hornetSource, viperSource], new HashSet<Guid> { Ab9Guid });
            Assert.False(onlyAb9.HasCollisions);
            Assert.True(onlyAb9.IsDeployable);
            var mods = DcsLuaParser.ParseModifiers(Encoding.UTF8.GetString(onlyAb9.Files["Config/Input/UiLayer/modifiers.lua"]));
            Assert.Equal(Ab9Device, Assert.Single(mods).Device);
        }

        /// <summary>Connected profiles merge non-conflicting bindings across sources and flag same-slot binding collisions.</summary>
        [Fact]
        public void Compose_merges_distinct_throttle_bindings_and_flags_same_slot_binding_collisions()
        {
            var throttlePath = $"Config/Input/UiLayer/joystick/{ThrottleDevice}.diff.lua";
            var sourceA = new DcsUiLayerSource("F/A-18C", new Dictionary<string, byte[]>
            {
                [throttlePath] = DiffLua(
                    new DcsBinding(ThrottleGuid, BindingSection.Key, "d2604", "VR Zoom", BindingDisposition.Added, "JOY_BTN10", [], null))
            });
            var sourceBNonConflicting = new DcsUiLayerSource("F-16C", new Dictionary<string, byte[]>
            {
                [throttlePath] = DiffLua(
                    new DcsBinding(ThrottleGuid, BindingSection.Key, "d216", "recenter VR Headset", BindingDisposition.Added, "JOY_BTN12", [], null))
            });
            var sourceBConflicting = new DcsUiLayerSource("F-16C", new Dictionary<string, byte[]>
            {
                [throttlePath] = DiffLua(
                    new DcsBinding(ThrottleGuid, BindingSection.Key, "d9999", "Pause", BindingDisposition.Added, "JOY_BTN10", [], null))
            });

            var merged = DcsUiLayerHardwareFilter.Compose([sourceA, sourceBNonConflicting], new HashSet<Guid> { ThrottleGuid });
            Assert.True(merged.IsDeployable);
            var mergedBindings = DcsLuaParser.ParseProfile(Encoding.UTF8.GetString(merged.Files[throttlePath]), ThrottleGuid);
            Assert.Equal(2, mergedBindings.Count);

            var conflicted = DcsUiLayerHardwareFilter.Compose([sourceA, sourceBConflicting], new HashSet<Guid> { ThrottleGuid });
            Assert.True(conflicted.HasCollisions);
            Assert.False(conflicted.IsDeployable);
            var bindingCollision = Assert.Single(conflicted.Collisions);
            Assert.Equal("Binding", bindingCollision.Kind);
            Assert.Contains("JOY_BTN10", bindingCollision.Key, StringComparison.Ordinal);
        }

        /// <summary>System devices (Keyboard, Mouse, TrackIR) and keyboard diffs remain intact even with zero joysticks connected.</summary>
        [Fact]
        public void Compose_preserves_system_devices_when_no_joysticks_are_connected()
        {
            var source = new DcsUiLayerSource("Shared", new Dictionary<string, byte[]>
            {
                ["Config/Input/UiLayer/modifiers.lua"] = ModifiersLua(
                    new DcsModifier("LAlt", "Keyboard", "LAlt", ModifierMode.Hold),
                    new DcsModifier("MouseBtn", "Mouse", "MOUSE_BTN4", ModifierMode.Hold),
                    new DcsModifier("HeadMod", "TrackIR", "TRACKIR_BTN1", ModifierMode.Hold)),
                ["Config/Input/UiLayer/keyboard/Keyboard.diff.lua"] = DiffLua(
                    new DcsBinding(Ab9Guid, BindingSection.Key, "d216", "recenter VR Headset", BindingDisposition.Added, "Num5", ["LAlt"], null))
            });

            var result = DcsUiLayerHardwareFilter.Compose([source], new HashSet<Guid>());
            Assert.True(result.IsDeployable);
            Assert.Empty(result.OmittedModifiers);
            Assert.Empty(result.OmittedDevices);
            Assert.Contains("Config/Input/UiLayer/keyboard/Keyboard.diff.lua", result.IncludedDevices);
            var mods = DcsLuaParser.ParseModifiers(Encoding.UTF8.GetString(result.Files["Config/Input/UiLayer/modifiers.lua"]));
            Assert.Equal(3, mods.Count);
        }

        /// <summary>ExtractUiLayerFiles filters out aircraft files and Compose rejects non-UiLayer paths.</summary>
        [Fact]
        public void ExtractUiLayerFiles_and_path_validation_enforce_ui_layer_scope()
        {
            var fullPayload = new Dictionary<string, byte[]>
            {
                ["Config/Input/FA-18C_hornet/modifiers.lua"] = [1],
                ["KNEEBOARD/FA-18C_hornet/01.png"] = [2],
                ["Config/Input/UiLayer/modifiers.lua"] = ModifiersLua(new DcsModifier("LAlt", "Keyboard", "LAlt", ModifierMode.Hold))
            };
            var extracted = DcsUiLayerHardwareFilter.ExtractUiLayerFiles(fullPayload);
            Assert.Equal(["Config/Input/UiLayer/modifiers.lua"], extracted.Keys.ToArray());

            var badSource = new DcsUiLayerSource("Bad", new Dictionary<string, byte[]>
            {
                ["Config/Input/FA-18C_hornet/modifiers.lua"] = [1]
            });
            Assert.Throws<InvalidDataException>(() => DcsUiLayerHardwareFilter.Compose([badSource], new HashSet<Guid>()));
        }
        #endregion END Public

        #region BEGIN private helpers
        private static byte[] ModifiersLua(params DcsModifier[] modifiers)
        {
            var sb = new StringBuilder("local modifiers = {\n");
            foreach (var m in modifiers)
                sb.Append(CultureInfo.InvariantCulture, $"  [\"{m.Name}\"] = {{ [\"device\"] = \"{m.Device}\", [\"key\"] = \"{m.Key}\", [\"switch\"] = {(m.Mode == ModifierMode.Toggle ? "true" : "false")} }},\n");
            sb.Append("}\nreturn modifiers\n");
            return Encoding.UTF8.GetBytes(sb.ToString());
        }

        private static byte[] DiffLua(params DcsBinding[] bindings)
        {
            var sb = new StringBuilder("local diff = {\n  [\"keyDiffs\"] = {\n");
            foreach (var b in bindings)
            {
                var reformers = b.Reformers.Count == 0
                    ? ""
                    : ", [\"reformers\"] = { " + string.Join(", ", b.Reformers.Select((r, i) => $"[{i + 1}] = \"{r}\"")) + " }";
                sb.Append(CultureInfo.InvariantCulture, $"    [\"{b.CommandId}\"] = {{ [\"added\"] = {{ [1] = {{ [\"key\"] = \"{b.InputKey}\"{reformers} }} }}, [\"name\"] = \"{b.CommandName}\" }},\n");
            }
            sb.Append("  },\n}\nreturn diff\n");
            return Encoding.UTF8.GetBytes(sb.ToString());
        }
        #endregion END private helpers
    }
}
