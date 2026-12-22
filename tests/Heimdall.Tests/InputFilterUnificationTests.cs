using Heimdall.Application.Games;
using Heimdall.Domain.MultiSim;
using Heimdall.EliteDangerous;
using Xunit;

namespace Heimdall.Tests
{
    /// <summary>Verifies shared live input event filtering and capability-driven Chords command filtering.</summary>
    public sealed class InputFilterUnificationTests
    {
        #region BEGIN Public
        /// <summary>InputTestEventFilter filters Buttons, Axes, Both, and toggles numeric axis values while keeping device headers.</summary>
        [Fact]
        public void Input_test_event_filter_handles_buttons_axes_both_and_axis_values()
        {
            const string sample = """
                Ava [R] Viper
                f77212b0-00a8-11f1-8001-444553540000
                JOY_BTN1 · Pressed
                JOY_RX · Axis 0.000 (0.0%)
                JOY_SLIDER1 · Axis 1.000 (100.0%)
                """;

            var bothWithValues = InputTestEventFilter.Filter(sample, InputTestEventKind.Both, showAxisValues: true);
            Assert.Contains("JOY_BTN1 · Pressed", bothWithValues, StringComparison.Ordinal);
            Assert.Contains("JOY_RX · Axis 0.000 (0.0%)", bothWithValues, StringComparison.Ordinal);

            var bothNoValues = InputTestEventFilter.Filter(sample, InputTestEventKind.Both, showAxisValues: false);
            Assert.Contains("JOY_BTN1 · Pressed", bothNoValues, StringComparison.Ordinal);
            Assert.Contains("JOY_RX · Axis", bothNoValues, StringComparison.Ordinal);
            Assert.DoesNotContain("0.000", bothNoValues, StringComparison.Ordinal);

            var buttonsOnly = InputTestEventFilter.Filter(sample, InputTestEventKind.Buttons, showAxisValues: true);
            Assert.Contains("Ava [R] Viper", buttonsOnly, StringComparison.Ordinal);
            Assert.Contains("JOY_BTN1 · Pressed", buttonsOnly, StringComparison.Ordinal);
            Assert.DoesNotContain("JOY_RX", buttonsOnly, StringComparison.Ordinal);

            var axesOnly = InputTestEventFilter.Filter(sample, InputTestEventKind.Axes, showAxisValues: true);
            Assert.Contains("Ava [R] Viper", axesOnly, StringComparison.Ordinal);
            Assert.DoesNotContain("JOY_BTN1", axesOnly, StringComparison.Ordinal);
            Assert.Contains("JOY_SLIDER1 · Axis 1.000 (100.0%)", axesOnly, StringComparison.Ordinal);

            Assert.Equal("", InputTestEventFilter.Filter("   ", InputTestEventKind.Both, true));
        }

        /// <summary>GameCommandBrowser ChordsOnly filter matches only commands with chord/modifier assignments.</summary>
        [Fact]
        public void Shared_command_browser_filters_chords_only_accurately()
        {
            var singleCmd = new SimCommand { Id = "cmd.single", DisplayName = "Fire", Category = "Weapons", Type = CommandType.Button };
            var chordCmd = new SimCommand { Id = "cmd.chord", DisplayName = "Eject", Category = "Systems", Type = CommandType.Button };
            var entries = new[]
            {
                new GameCommandEntry(singleCmd, "Flight", "Weapons", [CommandType.Button], ["dev1"]) { HasChords = false },
                new GameCommandEntry(chordCmd, "Flight", "Systems", [CommandType.Button], ["dev1"]) { HasChords = true }
            };

            Assert.Equal(2, GameCommandBrowser.Filter(entries, new GameCommandQuery()).Count);
            var chords = GameCommandBrowser.Filter(entries, new GameCommandQuery(ChordsOnly: true));
            Assert.Equal("cmd.chord", Assert.Single(chords).Command.Id);
            Assert.Contains(EliteCommandBrowser.InputTypes, x => x.ChordsOnly && x.Label == "Chords");
        }
        #endregion END Public
    }
}
