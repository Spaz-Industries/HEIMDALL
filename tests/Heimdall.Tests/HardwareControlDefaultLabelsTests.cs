using System.Text.Json;
using Heimdall.Application;
using Heimdall.Dcs;
using Xunit;

namespace Heimdall.Tests
{
    /// <summary>Checks manufacturer captions, exact PTO2 identity matching, and preservation of personal labels.</summary>
    public sealed class HardwareControlDefaultLabelsTests
    {
        #region BEGIN Public
        /// <summary>Corrects both native placeholders and the former bundled defaults using the same catalog.</summary>
        [Theory]
        [InlineData(5, "Flaps upper position", "FLAP - AUTO")]
        [InlineData(6, "Flaps auto", "FLAP - HALF")]
        [InlineData(8, "Landing gear upper auxiliary input", "LDG/TAXI LIGHT - ON")]
        [InlineData(9, "Landing gear lower auxiliary input", "LDG/TAXI LIGHT - OFF")]
        [InlineData(10, "Probe extend", "ANTI SKID - ON")]
        [InlineData(11, "Probe retract", "ANTI SKID - OFF")]
        [InlineData(14, "Emergency jettison upper position", "PROBE - EXTEND")]
        [InlineData(16, "Emergency jettison lower position", "PROBE - EMERG EXTD")]
        [InlineData(22, "Jet Button", "SELECT JETT - PUSH")]
        [InlineData(38, "EBrake 1", "EMERG/PARK BRK")]
        public void Resolves_manufacturer_default_for_existing_and_new_controls(int number, string legacy, string expected)
        {
            var control = new HardwareGraphicControl("pto2-button-" + number, "JOY_BTN" + number, "JOY_BTN" + number, 0, 0, 200, 25);
            Assert.Equal(expected, HardwareControlDefaultLabels.Resolve(control));
            Assert.Equal(expected, HardwareControlDefaultLabels.Resolve(control with { Label = legacy }));
            Assert.Equal("BTN_" + number + " - " + expected,
                AssignmentInputLabel.ForUnassignedCallout(control.InputKey, HardwareControlDefaultLabels.Resolve(control)));
        }

        /// <summary>All 41 physical inputs have captions without changing the native keys.</summary>
        [Fact]
        public void Covers_all_41_buttons_and_preserves_custom_and_unrelated_labels()
        {
            for (var number = 1; number <= 41; number++)
            {
                var key = "JOY_BTN" + number;
                var control = new HardwareGraphicControl("pto2-button-" + number, key, key, 0, 0, 200, 25);
                Assert.NotEqual(key, HardwareControlDefaultLabels.Resolve(control));
                Assert.Equal("My aircraft function", HardwareControlDefaultLabels.Resolve(control with { Label = "My aircraft function" }));
                Assert.Equal(key, control.InputKey);
            }
            var other = new HardwareGraphicControl("other-button-7", "JOY_BTN7", "JOY_BTN7", 0, 0, 200, 25);
            Assert.Equal(other.Label, HardwareControlDefaultLabels.Resolve(other));
            Assert.Equal(other.Label, HardwareControlDefaultLabels.Resolve(other with { Control = "pto2-button-42" }));
            Assert.Equal(other.Label, HardwareControlDefaultLabels.Resolve(other with { Control = "pto2-button-6" }));
            Assert.Throws<ArgumentNullException>(() => HardwareControlDefaultLabels.Resolve(null!));
        }

        /// <summary>The packaged built-in catalog exposes the corrected defaults without a source checkout.</summary>
        [Fact]
        public async Task Built_in_catalog_uses_manufacturer_defaults()
        {
            var sources = await BundledHardwareTestFixture.LoadAsync();
            var catalog = JsonSerializer.Deserialize<WorkspaceHardware[]>(sources["config/ipia-hardware.json"])!;
            var drawing = Assert.Single(catalog, x => x.DeviceId == "winctrl-pto2").Diagram;
            Assert.Equal(41, drawing.Controls.Count);
            Assert.Equal("LDG/TAXI LIGHT - ON", Assert.Single(drawing.Controls, x => x.InputKey == "JOY_BTN8").Label);
            Assert.Equal("ANTI SKID - ON", Assert.Single(drawing.Controls, x => x.InputKey == "JOY_BTN10").Label);
            Assert.Equal("PROBE - EMERG EXTD", Assert.Single(drawing.Controls, x => x.InputKey == "JOY_BTN16").Label);
        }
        #endregion END Public
    }
}
