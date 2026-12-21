using Heimdall.Application;
using Heimdall.Application.Games;
using Heimdall.Application.Interfaces;
using Heimdall.Domain.MultiSim;
using Heimdall.Msfs2020;
using Heimdall.TestSupport;
using Xunit;

namespace Heimdall.Tests
{
    /// <summary>Verifies MSFS 2020 XML-fragment parsing, lossless round-trip, input codec, editing, validation, and diagram projection.</summary>
    public sealed class Msfs2020BackendTests
    {
        #region BEGIN Public
        /// <summary>Real captured MSFS 2020 Warthog profile imports, validates, resolves by GUID, projects bindings, and exports losslessly.</summary>
        [Fact]
        public void Real_captured_warthog_profile_imports_validates_and_exports_losslessly()
        {
            var xml = File.ReadAllText(FixturePath());
            var backend = new Msfs2020ProfileBackend();
            var profile = backend.Import("aircraft", new Dictionary<string, string> { ["inputprofile_0867589184"] = xml });

            Assert.Equal("msfs-2020", profile.BackendId);
            Assert.Equal("Joystick - HOTAS Warthog profile DUNE", profile.Name);
            var device = Assert.Single(profile.Devices);
            Assert.Equal("{51FA39B0-CB32-11ED-800A-444553540000}", device.Identity!.InstanceId);
            Assert.Equal("Joystick - HOTAS Warthog", device.Identity.WindowsName);
            Assert.Equal((ushort)1026, device.Identity.ProductId);

            Assert.Equal(2, device.Axes.Count);
            Assert.Contains(device.Axes, axis => axis.SourceAxis == "JOY_X" && axis.CommandId == Msfs2020CommandCatalog.CommandId("SURFACES", "KEY_AXIS_AILERONS_SET"));
            Assert.Contains(device.Axes, axis => axis.SourceAxis == "JOY_Y" && axis.CommandId == Msfs2020CommandCatalog.CommandId("SURFACES", "KEY_AXIS_ELEVATOR_SET"));

            Assert.Contains(device.Buttons, btn => btn.SourceButton == "JOY_BTN_POV1_U" && btn.Mode == BindingMode.Hold);
            Assert.Contains(device.Buttons, btn => btn.SourceButton == "JOY_BTN_POV1_L" && btn.Mode == BindingMode.Press);
            var chord = Assert.Single(device.Buttons, btn => btn.CommandId == Msfs2020CommandCatalog.CommandId("SMART_CAMERA", "KEY_SMART_CAMERA_NEXT"));
            Assert.Equal("JOY_BTN12", chord.SourceButton);
            Assert.Equal("JOY_BTN1", Assert.Single(chord.Modifiers).Value);

            var catalog = backend.GetCatalog(profile);
            Assert.Equal("msfs-2020", catalog.SimId);
            Assert.True(catalog.Commands.Count >= Msfs2020KnownCommands.All.Count);
            Assert.Equal("Flaps Incr", catalog.Find(Msfs2020CommandCatalog.CommandId("PLANE", "KEY_FLAPS_INCR"))?.DisplayName);
            Assert.NotNull(catalog.Find(Msfs2020CommandCatalog.CommandId("AUTOPILOT", "KEY_AP_MASTER")));

            var validation = backend.Validate(profile, backend.ValidationDefinition);
            Assert.True(validation.IsValid);

            var exported = backend.Export(profile);
            Assert.Empty(exported.Diagnostics);
            Assert.Equal(xml, exported.Files["inputprofile_0867589184"]);

            var resolved = backend.ResolveDevice(device.Identity, [new PhysicalDeviceIdentity { InstanceId = "{51FA39B0-CB32-11ED-800A-444553540000}" }]);
            Assert.Equal("resolved", resolved.Status);
            Assert.Equal("disconnected", backend.ResolveDevice(device.Identity, []).Status);
        }

        /// <summary>RebindAction and ClearAction preserve Axes tuning and unrelated bindings across XML fragment serialization.</summary>
        [Fact]
        public void Rebind_and_clear_preserve_axes_tuning_and_unrelated_bindings()
        {
            var xml = File.ReadAllText(FixturePath());
            var backend = new Msfs2020ProfileBackend();
            var profile = backend.Import("aircraft", new Dictionary<string, string> { ["warthog.xml"] = xml });

            var rebound = backend.RebindAction(profile, "PLANE", "KEY_FLAPS_INCR", "Primary", [new(4, "Joystick Button 5")]);
            var docAfterRebind = new Msfs2020NativeDocument(backend.Export(rebound).Files["warthog.xml"]);
            Assert.Equal(2, docAfterRebind.Axes.Count);
            Assert.Equal("-50", docAfterRebind.Axes[0].Sensitivity);
            Assert.Equal(4, Assert.Single(docAfterRebind.Bindings, b => b.ActionName == "KEY_FLAPS_INCR").Keys[0].Code);

            var withSecondary = backend.RebindAction(rebound, "CUSTOM_CTX", "KEY_CUSTOM_ACT", "Secondary", [new(1, "Joystick Button 2")], flag: 1);
            var docWithSecondary = new Msfs2020NativeDocument(backend.Export(withSecondary).Files["warthog.xml"]);
            Assert.Contains(docWithSecondary.Bindings, b => b.ContextName == "CUSTOM_CTX" && b.Slot == "Secondary" && b.Flag == 1);

            var cleared = backend.ClearAction(withSecondary, "CUSTOM_CTX", "KEY_CUSTOM_ACT", "Secondary");
            var docAfterClear = new Msfs2020NativeDocument(backend.Export(cleared).Files["warthog.xml"]);
            Assert.DoesNotContain(docAfterClear.Bindings, b => b.ContextName == "CUSTOM_CTX");
        }

        /// <summary>Msfs2020InputCodec maps buttons, POVs, axes, and unknown keycodes bidirectionally.</summary>
        [Fact]
        public void Input_codec_maps_buttons_povs_axes_and_fallbacks()
        {
            Assert.Equal("JOY_BTN1", Msfs2020InputCodec.ToCanonicalKey(0, "Joystick Button 1"));
            Assert.Equal("JOY_BTN12", Msfs2020InputCodec.ToCanonicalKey(11, "Joystick Button 12"));
            Assert.Equal("JOY_BTN_POV1_U", Msfs2020InputCodec.ToCanonicalKey(256, "Joystick Pov Up"));
            Assert.Equal("JOY_BTN_POV1_R", Msfs2020InputCodec.ToCanonicalKey(257, "Joystick Pov Right"));
            Assert.Equal("JOY_BTN_POV1_D", Msfs2020InputCodec.ToCanonicalKey(258, "Joystick Pov Down"));
            Assert.Equal("JOY_BTN_POV1_L", Msfs2020InputCodec.ToCanonicalKey(259, "JoystickPov Left"));
            Assert.Equal("JOY_X", Msfs2020InputCodec.ToCanonicalKey(1026, "Joystick L-Axis X "));
            Assert.Equal("JOY_Y", Msfs2020InputCodec.ToCanonicalKey(1042, "Joystick L-Axis Y "));
            Assert.Equal("Custom Slider", Msfs2020InputCodec.ToCanonicalKey(9999, " Custom Slider "));
            Assert.Equal("MSFS_KEY_9999", Msfs2020InputCodec.ToCanonicalKey(9999, ""));

            Assert.True(Msfs2020InputCodec.IsAxis(1026, 2));
            Assert.True(Msfs2020InputCodec.IsAxis(9999, 4));
            Assert.False(Msfs2020InputCodec.IsAxis(11, 2));

            Assert.True(Msfs2020InputCodec.TryFromCanonicalKey("JOY_BTN12", out var btnCode, out var btnInfo));
            Assert.Equal(11, btnCode);
            Assert.Equal("Joystick Button 12", btnInfo);

            foreach (var (key, expectedCode) in new[] { ("JOY_BTN_POV1_U", 256), ("JOY_BTN_POV1_R", 257), ("JOY_BTN_POV1_D", 258), ("JOY_BTN_POV1_L", 259), ("JOY_X", 1026), ("JOY_Y", 1042) })
            {
                Assert.True(Msfs2020InputCodec.TryFromCanonicalKey(key, out var code, out _));
                Assert.Equal(expectedCode, code);
            }
            Assert.False(Msfs2020InputCodec.TryFromCanonicalKey("UNKNOWN_KEY", out var unknownCode, out _));
            Assert.Equal(-1, unknownCode);
        }

        /// <summary>Msfs2020DrawingProjection projects button, chord, and axis labels with optional context filtering.</summary>
        [Fact]
        public void Drawing_projection_labels_controls_and_filters_by_context()
        {
            var xml = File.ReadAllText(FixturePath());
            var backend = new Msfs2020ProfileBackend();
            var profile = backend.Import("aircraft", new Dictionary<string, string> { ["warthog.xml"] = xml });
            var catalog = backend.GetCatalog(profile);
            var diagram = new UiLayerDiagram("Warthog", null, "warthog.svg", 100, 100, [], [])
            {
                Controls =
                [
                    new HardwareGraphicControl("btn12", "Button 12", "JOY_BTN12", 0, 0, 10, 10),
                    new HardwareGraphicControl("axis-x", "X", "JOY_X", 20, 0, 10, 10, true)
                ]
            };

            var all = Msfs2020DrawingProjection.Diagram("Warthog", diagram, profile, catalog);
            Assert.Contains(all.Labels["btn12"], v => v.Text == "Smart Camera Next [Chord]");
            Assert.Contains(all.Labels["axis-x"], v => v.Text == "Axis Ailerons Set");

            var surfacesOnly = Msfs2020DrawingProjection.Diagram("Warthog", diagram, profile, catalog, "SURFACES");
            Assert.Empty(surfacesOnly.Labels["btn12"]);
            Assert.Single(surfacesOnly.Labels["axis-x"]);

            var emptyProfile = new ProfileDocument { BackendId = "msfs-2020", ContextId = "aircraft", ProfileId = "p", Name = "Empty" };
            var emptyDiagram = Msfs2020DrawingProjection.Diagram("Warthog", diagram, emptyProfile, catalog);
            Assert.Empty(emptyDiagram.Labels["btn12"]);
        }

        /// <summary>Malformed XML, missing elements, bad slots, and tampered envelopes fail closed.</summary>
        [Fact]
        public void Invalid_inputs_and_malformed_xml_fail_closed()
        {
            var backend = new Msfs2020ProfileBackend();
            Assert.Throws<InvalidDataException>(() => backend.Import("aircraft", new Dictionary<string, string>()));
            Assert.Throws<InvalidDataException>(() => new Msfs2020NativeDocument("<not-closed"));
            Assert.Throws<InvalidDataException>(() => new Msfs2020NativeDocument("<FriendlyName>A</FriendlyName><Device DeviceName=\"D\" GUID=\"{1}\" />"));
            Assert.Equal("D", new Msfs2020NativeDocument("<Version Num=\"1\"/><Device DeviceName=\"D\" GUID=\"{1}\" />").FriendlyName);
            Assert.Throws<InvalidDataException>(() => new Msfs2020NativeDocument("<Version Num=\"1\"/><FriendlyName>A</FriendlyName>"));
            Assert.Throws<InvalidDataException>(() => new Msfs2020NativeDocument("<Version Num=\"1\"/><FriendlyName>A</FriendlyName><Device GUID=\"{1}\" />"));
            Assert.Throws<InvalidDataException>(() => new Msfs2020NativeDocument("<Version Num=\"1\"/><FriendlyName>A</FriendlyName><Device DeviceName=\"D\" GUID=\"{1}\"><Context ContextName=\"C\"><Action ActionName=\"A\"><Primary><KEY>bad</KEY></Primary></Action></Context></Device>"));

            var doc = new Msfs2020NativeDocument("<Version Num=\"1\"/><FriendlyName>A</FriendlyName><Device DeviceName=\"D\" GUID=\"{1}\" />");
            Assert.Empty(doc.Axes);
            Assert.Throws<ArgumentException>(() => doc.Rebind("C", "A", "Tertiary", [new(0, "B1")]));
            Assert.Throws<ArgumentException>(() => doc.Rebind("C", "A", "Primary", []));
            Assert.Throws<ArgumentException>(() => doc.Clear("C", "A", "Tertiary"));

            var badProfile = new ProfileDocument { BackendId = "msfs-2020", ContextId = "aircraft", ProfileId = "p", Name = "Bad" };
            var blocked = backend.Export(badProfile);
            Assert.Empty(blocked.Files);
            Assert.NotEmpty(blocked.Diagnostics);
            Assert.Throws<InvalidOperationException>(() => backend.GetCatalog(badProfile));
        }

        /// <summary>GenericGameCommandFilter projects assigned and unassigned master-palette commands and filters accurately.</summary>
        [Fact]
        public void Master_palette_and_command_filters_cover_context_type_status_and_search()
        {
            var xml = File.ReadAllText(FixturePath());
            var backend = new Msfs2020ProfileBackend();
            var profile = backend.Import("aircraft", new Dictionary<string, string> { ["warthog.xml"] = xml });
            var catalog = backend.GetCatalog(profile);
            var rows = GenericGameCommandFilter.BuildRows(profile.Devices[0], catalog.Commands);

            Assert.Equal(catalog.Commands.Count, rows.Count);
            Assert.Equal(27, GenericGameCommandFilter.Apply(rows, "All", "All types", "Assigned", "").Count);
            Assert.Equal(catalog.Commands.Count - 27, GenericGameCommandFilter.Apply(rows, "All", "All types", "Unassigned", "").Count);

            var assignedButtons = GenericGameCommandFilter.Apply(rows, "All", "Buttons", "Assigned", "");
            Assert.Equal(25, assignedButtons.Count);
            Assert.Contains(assignedButtons, r => r.IsChord);

            var chordsOnly = GenericGameCommandFilter.Apply(rows, "All", "Chords", "Assigned", "");
            Assert.Equal(2, chordsOnly.Count);

            var assignedAxes = GenericGameCommandFilter.Apply(rows, "Surfaces", "Axes", "Assigned", "");
            Assert.Equal(2, assignedAxes.Count);

            var autopilotUnassigned = GenericGameCommandFilter.Apply(rows, "Autopilot", "All types", "Unassigned", "master");
            Assert.Contains(autopilotUnassigned, r => r.Command == "Ap Master" && !r.IsAssigned);
        }

        /// <summary>IGenericBindingEditor stages button, chord, axis, secondary-slot, and clear edits through GameProfileSession with full discard/rename support.</summary>
        [Fact]
        public void Generic_binding_editor_stages_rebind_chord_axis_clear_and_rename_through_session()
        {
            var xml = File.ReadAllText(FixturePath());
            var backend = new Msfs2020ProfileBackend();
            var profile = backend.Import("aircraft", new Dictionary<string, string> { ["warthog.xml"] = xml });
            var workspace = new GameWorkspace(1, Guid.NewGuid(), profile.Name, profile, new());
            using var issuer = new OwnerLicenseTestIssuer();
            var session = new GameProfileSession(backend, workspace, issuer.Policy, [], () => []);

            var editor = backend;
            Assert.Equal(["Primary", "Secondary"], editor.AvailableSlots);

            var apMasterId = Msfs2020CommandCatalog.CommandId("AUTOPILOT", "KEY_AP_MASTER");
            Assert.True(Msfs2020CommandCatalog.TryParseCommandId(apMasterId, out var parsedCtx, out var parsedAct));
            Assert.Equal("AUTOPILOT", parsedCtx);
            Assert.Equal("KEY_AP_MASTER", parsedAct);
            Assert.False(Msfs2020CommandCatalog.TryParseCommandId("invalid", out _, out _));

            // Assign unassigned master-palette command as a chord in Primary slot
            session.ApplyNativeEdit(editor.CreateRebindEdit(apMasterId, "Primary", ["JOY_BTN1", "JOY_BTN5"], BindingMode.Hold));
            Assert.True(session.HasChanges);
            var boundAp = Assert.Single(session.Snapshot.Profile.Devices[0].Buttons, b => b.CommandId == apMasterId);
            Assert.Equal("JOY_BTN5", boundAp.SourceButton);
            Assert.Equal("JOY_BTN1", Assert.Single(boundAp.Modifiers).Value);
            Assert.Equal(BindingMode.Hold, boundAp.Mode);

            // Assign an axis command to JOY_Z in Secondary slot
            var throttleId = Msfs2020CommandCatalog.CommandId("ENGINES", "KEY_AXIS_THROTTLE_SET");
            session.ApplyNativeEdit(editor.CreateRebindEdit(throttleId, "Secondary", ["JOY_Z"], BindingMode.Press));
            Assert.Contains(session.Snapshot.Profile.Devices[0].Axes, a => a.CommandId == throttleId && a.SourceAxis == "JOY_Z");

            // Clear the newly added binding
            session.ApplyNativeEdit(editor.CreateClearEdit(apMasterId, "Primary"));
            Assert.DoesNotContain(session.Snapshot.Profile.Devices[0].Buttons, b => b.CommandId == apMasterId);

            // Rename and discard
            session.Rename("Warthog Custom");
            Assert.Equal("Warthog Custom", session.Name);
            session.Discard();
            Assert.False(session.HasChanges);
            Assert.Equal(profile.Name, session.Name);

            // Error guards
            Assert.Throws<ArgumentException>(() => editor.CreateRebindEdit(apMasterId, "Primary", [], BindingMode.Press));
            Assert.Throws<ArgumentException>(() => editor.CreateRebindEdit("bad", "Primary", ["JOY_BTN1"], BindingMode.Press));
            Assert.Throws<ArgumentException>(() => editor.CreateRebindEdit(apMasterId, "Primary", ["UNKNOWN_KEY"], BindingMode.Press));
            Assert.Throws<ArgumentException>(() => editor.CreateClearEdit("bad", "Primary"));
        }

        /// <summary>Axis curve editing preserves MSFS AxisSensitivy spelling and bindings, and wgs folder discovery finds extensionless XML profiles.</summary>
        [Fact]
        public void Axis_tuning_editor_and_wgs_folder_discovery_work_end_to_end()
        {
            var xml = File.ReadAllText(FixturePath());
            var backend = new Msfs2020ProfileBackend();
            var profile = backend.Import("aircraft", new Dictionary<string, string> { ["warthog.xml"] = xml });
            var workspace = new GameWorkspace(1, Guid.NewGuid(), profile.Name, profile, new());
            using var issuer = new OwnerLicenseTestIssuer();
            var session = new GameProfileSession(backend, workspace, issuer.Policy, [], () => []);

            var initialCurves = backend.ReadAxisTuning(session.Snapshot.Profile);
            Assert.Equal(2, initialCurves.Count);
            Assert.Equal(-50, initialCurves[0].Sensitivity);
            Assert.Equal(2, initialCurves[0].DeadZone);

            // Update existing X axis and add a new Z axis through GameProfileSession
            session.ApplyNativeEdit(backend.CreateAxisTuningEdit(new GenericAxisTuning("X", -25, -30, 0, 5, 1, 80)));
            session.ApplyNativeEdit(backend.CreateAxisTuningEdit(new GenericAxisTuning("Z", 10, 10, 0, 3, 0, -1)));
            Assert.True(session.HasChanges);

            var updatedCurves = backend.ReadAxisTuning(session.Snapshot.Profile);
            Assert.Equal(3, updatedCurves.Count);
            var updatedX = Assert.Single(updatedCurves, a => a.AxisName == "X");
            Assert.Equal(-25, updatedX.Sensitivity);
            Assert.Equal(-30, updatedX.SensitivityMinus);
            Assert.Equal(5, updatedX.DeadZone);
            Assert.Equal(80, updatedX.ResponseRate);

            var exportedXml = backend.Export(session.Snapshot.Profile).Files["warthog.xml"];
            Assert.Contains("AxisSensitivy=\"-25\"", exportedXml, StringComparison.Ordinal);
            Assert.Contains("AxisName=\"Z\"", exportedXml, StringComparison.Ordinal);
            Assert.Contains("KEY_FLAPS_INCR", exportedXml, StringComparison.Ordinal);

            // Discover profiles inside a nested Microsoft Store wgs-style directory
            var tempRoot = Path.Combine(Path.GetTempPath(), "heimdall-msfs-wgs-" + Guid.NewGuid().ToString("N"));
            try
            {
                var nested = Path.Combine(tempRoot, "000901F4", "AABBCC");
                Directory.CreateDirectory(nested);
                var profileFile = Path.Combine(nested, "95DEA1ED156A498B819771FB5E619855");
                File.WriteAllText(profileFile, xml);
                File.WriteAllText(Path.Combine(nested, "container.12"), "not xml");
                File.WriteAllText(Path.Combine(tempRoot, "broken.xml"), "<Device><FriendlyName>bad");

                var discovered = backend.DiscoverProfileFiles(tempRoot);
                Assert.Equal([profileFile], discovered);
                Assert.Empty(backend.DiscoverProfileFiles(Path.Combine(tempRoot, "missing")));
            }
            finally
            {
                if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true);
            }
        }

        /// <summary>GenericDirectInputDetector identifies newly pressed buttons, POVs, and axis movements while ignoring held buttons and jitter.</summary>
        [Fact]
        public void DirectInput_capture_detector_identifies_buttons_povs_and_axis_movement()
        {
            var baseline = new Dictionary<string, double>(StringComparer.Ordinal)
            {
                ["JOY_BTN1"] = 1.0,
                ["JOY_BTN5"] = 0.0,
                ["JOY_BTN_POV1_U"] = 0.0,
                ["JOY_X"] = 0.5,
                ["JOY_Y"] = 0.5
            };

            // Held button + tiny axis jitter -> idle
            var idle = new Dictionary<string, double>(baseline, StringComparer.Ordinal) { ["JOY_X"] = 0.52 };
            Assert.Null(GenericDirectInputDetector.DetectActivatedInput(baseline, idle));

            // New button press edge -> JOY_BTN5
            var btnPress = new Dictionary<string, double>(baseline, StringComparer.Ordinal) { ["JOY_BTN5"] = 1.0 };
            Assert.Equal("JOY_BTN5", GenericDirectInputDetector.DetectActivatedInput(baseline, btnPress));

            // POV direction press -> JOY_BTN_POV1_U
            var povPress = new Dictionary<string, double>(baseline, StringComparer.Ordinal) { ["JOY_BTN_POV1_U"] = 1.0 };
            Assert.Equal("JOY_BTN_POV1_U", GenericDirectInputDetector.DetectActivatedInput(baseline, povPress));

            // Significant axis move -> JOY_Y
            var axisMove = new Dictionary<string, double>(baseline, StringComparer.Ordinal) { ["JOY_Y"] = 0.9 };
            Assert.Equal("JOY_Y", GenericDirectInputDetector.DetectActivatedInput(baseline, axisMove));
        }

        /// <summary>GenericAxisKeyMapper maps canonical DirectInput axis keys to curve axis names.</summary>
        [Fact]
        public void Axis_key_mapper_maps_all_standard_axes_and_preserves_unknown()
        {
            Assert.Equal("X", GenericAxisKeyMapper.ToCurveAxisName("JOY_X"));
            Assert.Equal("Y", GenericAxisKeyMapper.ToCurveAxisName("JOY_Y"));
            Assert.Equal("Z", GenericAxisKeyMapper.ToCurveAxisName("JOY_Z"));
            Assert.Equal("RX", GenericAxisKeyMapper.ToCurveAxisName("JOY_RX"));
            Assert.Equal("RY", GenericAxisKeyMapper.ToCurveAxisName("JOY_RY"));
            Assert.Equal("RZ", GenericAxisKeyMapper.ToCurveAxisName("JOY_RZ"));
            Assert.Equal("Slider X", GenericAxisKeyMapper.ToCurveAxisName("JOY_SLIDER1"));
            Assert.Equal("Slider Y", GenericAxisKeyMapper.ToCurveAxisName("JOY_SLIDER2"));
            Assert.Equal("CUSTOM", GenericAxisKeyMapper.ToCurveAxisName("CUSTOM"));
        }
        #endregion END Public

        #region BEGIN private helpers
        private static string FixturePath() =>
            Path.Combine(AppContext.BaseDirectory, "Fixtures", "Msfs2020", "warthog-dune.xml");
        #endregion END private helpers
    }
}
