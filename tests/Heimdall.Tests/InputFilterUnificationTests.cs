using Heimdall.Application;
using Heimdall.Application.Games;
using Heimdall.Domain.MultiSim;
using Heimdall.EliteDangerous;
using Xunit;

namespace Heimdall.Tests
{
    /// <summary>Verifies unified live input event filtering, command resolution, and chord command filtering.</summary>
    public sealed class InputFilterUnificationTests
    {
        #region BEGIN Public
        /// <summary>Live event filter matches DCS Press/Release/Both and Show axis values semantics.</summary>
        [Fact]
        public void InputTestEventFilter_matches_dcs_transition_and_axis_rules()
        {
            var guid = Guid.Parse("11111111-1111-1111-1111-111111111111");
            var now = new DateTime(2026, 12, 21, 16, 0, 0, DateTimeKind.Local);
            var entries = new[]
            {
                new InputTestLogEntry(now, guid, "JOY_BTN1", "Press", 1.0, "Base", "Fire Primary"),
                new InputTestLogEntry(now, guid, "JOY_BTN1", "Release", 0.0, "Base", "Fire Primary"),
                new InputTestLogEntry(now, guid, "JOY_X", "Position", 0.75, "Base", "Roll Axis")
            };

            var bothNoAxis = InputTestEventFilter.Filter(entries, InputTestEventKind.Both, showAxisValues: false);
            Assert.Equal(2, bothNoAxis.Count);
            Assert.DoesNotContain(bothNoAxis, e => e.Transition == "Position");

            var bothWithAxis = InputTestEventFilter.Filter(entries, InputTestEventKind.Both, showAxisValues: true);
            Assert.Equal(3, bothWithAxis.Count);

            var pressOnly = InputTestEventFilter.Filter(entries, InputTestEventKind.Press, showAxisValues: false);
            Assert.Single(pressOnly);
            Assert.Equal("Press", pressOnly[0].Transition);

            var releaseOnly = InputTestEventFilter.Filter(entries, InputTestEventKind.Release, showAxisValues: false);
            Assert.Single(releaseOnly);
            Assert.Equal("Release", releaseOnly[0].Transition);
        }

        /// <summary>InputActivityText.SampleEntries emits structured DCS-format log rows with resolved command names.</summary>
        [Fact]
        public void InputActivityText_SampleEntries_resolves_bound_commands_and_transitions()
        {
            var guid = Guid.Parse("22222222-2222-2222-2222-222222222222");
            var activity = new InputActivityText("Viper TQS", guid);
            static string Resolver(string key) => key switch
            {
                "JOY_BTN1" => "Deploy Heat Sink",
                "JOY_X" => "Throttle Axis",
                _ => ""
            };

            // Initial neutral baseline should not emit events
            var baseline = activity.SampleEntries(new Dictionary<string, double> { ["JOY_BTN1"] = 0, ["JOY_BTN2"] = 0, ["JOY_X"] = 0.5 }, Resolver);
            Assert.Empty(baseline);

            // Press bound button + move bound axis + press unbound button
            var pressed = activity.SampleEntries(new Dictionary<string, double> { ["JOY_BTN1"] = 1, ["JOY_BTN2"] = 1, ["JOY_X"] = 0.8 }, Resolver);
            Assert.Equal(3, pressed.Count);
            var btn1 = Assert.Single(pressed, e => e.InputKey == "JOY_BTN1");
            Assert.Equal("Press", btn1.Transition);
            Assert.Equal("Deploy Heat Sink", btn1.Commands);
            Assert.Contains("→ Deploy Heat Sink", btn1.Display, StringComparison.Ordinal);

            var btn2 = Assert.Single(pressed, e => e.InputKey == "JOY_BTN2");
            Assert.Equal("Press", btn2.Transition);
            Assert.Equal("Unassigned", btn2.Commands);

            var axis = Assert.Single(pressed, e => e.InputKey == "JOY_X");
            Assert.Equal("Position", axis.Transition);
            Assert.Equal("Throttle Axis", axis.Commands);

            // Release bound button
            var released = activity.SampleEntries(new Dictionary<string, double> { ["JOY_BTN1"] = 0, ["JOY_BTN2"] = 1, ["JOY_X"] = 0.8 }, Resolver);
            var rel = Assert.Single(released);
            Assert.Equal("Release", rel.Transition);
            Assert.Equal("Deploy Heat Sink", rel.Commands);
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

        /// <summary>GameInputEventResolver separates base bindings from chorded bindings using live pressed modifier keys.</summary>
        [Fact]
        public void GameInputEventResolver_resolves_base_vs_chorded_commands_from_held_modifiers()
        {
            var backend = new Heimdall.Msfs2020.Msfs2020ProfileBackend();
            const string xml = """
                <Version Num="3134"/>
                <FriendlyName PlatformAvailability="15">F14 Stick</FriendlyName>
                <Device DeviceName="VKBSim Gunfighter F14" GUID="{2D5CEC70-5189-11F1-8001-444553540000}" ProductID="100" CompositeID="0">
                    <Context ContextName="PLANE">
                        <Action ActionName="KEY_AILERON_TRIM_LEFT" Flag="2">
                            <Primary><KEY Information="Joystick Button 12">11</KEY></Primary>
                        </Action>
                        <Action ActionName="KEY_RUDDER_TRIM_LEFT" Flag="2">
                            <Secondary>
                                <KEY Information="Joystick Button 7">6</KEY>
                                <KEY Information="Joystick Button 12">11</KEY>
                            </Secondary>
                        </Action>
                    </Context>
                </Device>
                """;
            var profile = backend.Import("default", new Dictionary<string, string> { ["f14.xml"] = xml });
            var catalog = backend.GetCatalog(profile);
            var ids = new[] { profile.Devices[0].LogicalId };

            // Pressing JOY_BTN12 alone resolves ONLY Aileron Trim Left under Base
            var (baseMod, baseCmd) = GameInputEventResolver.Resolve(profile, catalog, ids, "JOY_BTN12", ["JOY_BTN12"]);
            Assert.Equal("Base", baseMod);
            Assert.Equal("Aileron Trim Left", baseCmd);

            // Pressing JOY_BTN7 alone reports it as a Chord modifier
            var (modSelf, modCmd) = GameInputEventResolver.Resolve(profile, catalog, ids, "JOY_BTN7", ["JOY_BTN7"]);
            Assert.Equal("Base", modSelf);
            Assert.Equal("Chord modifier", modCmd);

            // Pressing JOY_BTN12 while holding JOY_BTN7 resolves ONLY Rudder Trim Left under active JOY_BTN7
            var (chordMod, chordCmd) = GameInputEventResolver.Resolve(profile, catalog, ids, "JOY_BTN12", ["JOY_BTN7", "JOY_BTN12"]);
            Assert.Equal("JOY_BTN7", chordMod);
            Assert.Equal("Rudder Trim Left", chordCmd);

            // Empty input or unknown device returns Base + empty
            Assert.Equal(("Base", ""), GameInputEventResolver.Resolve(profile, catalog, ids, "", []));
            Assert.Equal(("Base", ""), GameInputEventResolver.Resolve(profile, catalog, ["missing"], "JOY_BTN12", ["JOY_BTN12"]));
        }
        #endregion END Public
    }
}
