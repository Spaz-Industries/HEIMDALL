using Heimdall.Application;
using Heimdall.Dcs;
using Heimdall.Domain;
using Xunit;

namespace Heimdall.Tests
{
    /// <summary>Verifies unified controller drawing option building, active matching, and generic fallback switching.</summary>
    public sealed class ControllerDrawingCatalogTests
    {
        #region BEGIN Public
        /// <summary>Build combines global default, compatible bundled drawings, custom revisions, and generic controls in deterministic order.</summary>
        [Fact]
        public void Build_lists_global_default_bundled_custom_and_generic_options()
        {
            var choice = CreateInventoryChoice("tm-mfd");
            var bundledMfd = CreateBundledHardware("tm-mfd", "TM MFD", ["JOY_BTN1", "JOY_BTN2"]);
            var incompatible = CreateBundledHardware("other-stick", "Other Stick", ["JOY_BTN99"]);
            var custom = CreateCustomRevision(choice.Definition, "Single MFD, horizontal — F16 MFD 2", "1.0");
            var internalBundled = CreateCustomRevision(choice.Definition, "tm-mfd.drawio", "bundled-artwork");

            var options = ControllerDrawingCatalog.Build(
                choice,
                [incompatible, bundledMfd],
                new Dictionary<string, string>(StringComparer.Ordinal),
                [custom, internalBundled]);

            Assert.Equal(4, options.Count);
            Assert.Equal(ControllerDrawingOptionKind.GlobalDefault, options[0].Kind);
            Assert.Contains("TM MFD", options[0].DisplayLabel, StringComparison.Ordinal);
            Assert.Equal(ControllerDrawingOptionKind.Bundled, options[1].Kind);
            Assert.Equal("[Bundled] TM MFD", options[1].ToString());
            Assert.Equal(ControllerDrawingOptionKind.Custom, options[2].Kind);
            Assert.Equal("[Custom] " + custom.Title, options[2].DisplayLabel);
            Assert.Equal(ControllerDrawingOptionKind.Generic, options[3].Kind);
            Assert.Equal("[Generic] Controls only (no artwork)", options[3].DisplayLabel);
        }

        /// <summary>Build without an inventory unit lists bundled drawings and custom revisions without global default or generic fallback.</summary>
        [Fact]
        public void Build_without_inventory_lists_bundled_and_custom_only()
        {
            var choice = CreateInventoryChoice(null);
            var bundledA = CreateBundledHardware("b-stick", "Beta Stick", ["JOY_BTN1"]);
            var bundledB = CreateBundledHardware("a-stick", "Alpha Stick", ["JOY_BTN1"]);
            var custom = CreateCustomRevision(choice.Definition, "Custom Layout", "1.0");

            var options = ControllerDrawingCatalog.Build(
                null,
                [bundledA, bundledB],
                new Dictionary<string, string>(StringComparer.Ordinal),
                [custom]);

            Assert.Equal(3, options.Count);
            Assert.Equal("[Bundled] Alpha Stick", options[0].DisplayLabel);
            Assert.Equal("[Bundled] Beta Stick", options[1].DisplayLabel);
            Assert.Equal("[Custom] " + custom.Title, options[2].DisplayLabel);
        }

        /// <summary>FindActive and IsAlreadyActive distinguish bundled, custom, generic, global-default, and unlinked diagrams.</summary>
        [Fact]
        public void FindActive_and_IsAlreadyActive_match_each_drawing_kind()
        {
            var choice = CreateInventoryChoice("tm-mfd");
            var bundledMfd = CreateBundledHardware("tm-mfd", "TM MFD", ["JOY_BTN1", "JOY_BTN2"]);
            var custom = CreateCustomRevision(choice.Definition, "My Custom MFD", "1.0");
            var options = ControllerDrawingCatalog.Build(
                choice,
                [bundledMfd],
                new Dictionary<string, string>(StringComparer.Ordinal),
                [custom]);

            var bundledDiagram = bundledMfd.Diagram;
            Assert.Equal(ControllerDrawingOptionKind.Bundled, ControllerDrawingCatalog.FindActive(options, bundledDiagram, "tm-mfd")?.Kind);
            Assert.True(ControllerDrawingCatalog.IsAlreadyActive(options[0], bundledDiagram, "tm-mfd"));
            Assert.True(ControllerDrawingCatalog.IsAlreadyActive(options[1], bundledDiagram, "tm-mfd"));
            Assert.False(ControllerDrawingCatalog.IsAlreadyActive(options[2], bundledDiagram, "tm-mfd"));
            Assert.False(ControllerDrawingCatalog.IsAlreadyActive(options[3], bundledDiagram, "tm-mfd"));

            var customDiagram = bundledDiagram with { CustomMapping = custom };
            Assert.Equal(ControllerDrawingOptionKind.Custom, ControllerDrawingCatalog.FindActive(options, customDiagram, "tm-mfd")?.Kind);
            Assert.True(ControllerDrawingCatalog.IsAlreadyActive(options[2], customDiagram, "tm-mfd"));
            Assert.False(ControllerDrawingCatalog.IsAlreadyActive(options[1], customDiagram, "tm-mfd"));

            var genericDiagram = GenericHardwareLayout.Create(choice.Definition).Diagram;
            Assert.Equal(ControllerDrawingOptionKind.Generic, ControllerDrawingCatalog.FindActive(options, genericDiagram, genericDiagram.Device)?.Kind);
            Assert.True(ControllerDrawingCatalog.IsAlreadyActive(options[3], genericDiagram, genericDiagram.Device));
            Assert.False(ControllerDrawingCatalog.IsAlreadyActive(options[0], genericDiagram, genericDiagram.Device));

            var unlinkedDiagram = bundledDiagram with { DrawingUnlinked = true };
            Assert.Null(ControllerDrawingCatalog.FindActive(options, unlinkedDiagram, "tm-mfd"));
            Assert.False(ControllerDrawingCatalog.IsAlreadyActive(options[1], unlinkedDiagram, "tm-mfd"));
        }

        /// <summary>ApplyGeneric switches a profile diagram to generated generic controls without losing assignments.</summary>
        [Fact]
        public void ApplyGeneric_switches_to_generic_controls_and_preserves_assignments()
        {
            var choice = CreateInventoryChoice("tm-mfd");
            var bundledMfd = CreateBundledHardware("tm-mfd", "TM MFD", ["JOY_BTN1", "JOY_BTN2"]);
            var defaults = new DcsSharedUiLayerWorkspace(0, new string('a', 40), new Dictionary<string, string>
            { ["assets/shared/ui-layer/functions.json"] = """{"functions":[{"id":"pause","command":"d3001pnilu3001cdnilvd1vpnilvunil","label":"Pause","category":"General"}]}""" });
            var workspace = DcsNewModuleWorkspaceFactory.Create("F-8E-Crusader", "F-8E Crusader", defaults,
                new Dictionary<string, string> { ["config/ipia-hardware.json"] = "[]" }, true);
            workspace = DcsInventoryHardwareAuthoring.Add(workspace, choice, AssignmentLayer.Module, bundledMfd);
            var profileId = workspace.Configuration.Profiles.Single().Id;
            var slot = new DcsDraftAssignmentSlot(workspace.Configuration.Module.Id, profileId, AssignmentLayer.Module, BindingSection.Key, "JOY_BTN1", "");
            var assignment = new DcsDraftAssignment(slot, new DcsDraftCommand("d1", "Fire", false, AssignmentLayer.Module));
            workspace = workspace with { Assignments = [assignment] };

            var updated = ControllerDrawingCatalog.ApplyGeneric(workspace, profileId, choice);
            var diagram = updated.Diagrams.Single(x => x.ProfileId == profileId);
            Assert.NotNull(diagram.GenericCapabilities);
            Assert.Null(diagram.CustomMapping);
            Assert.False(diagram.DrawingUnlinked);
            Assert.Single(updated.Assignments);
        }

        /// <summary>Switching between drawings with different marker IDs for the same physical inputs succeeds and preserves assignments and history.</summary>
        [Fact]
        public void ReplaceDrawingWithRevision_switches_between_different_marker_ids_preserving_assignments_and_history()
        {
            var choice = CreateInventoryChoice("tm-mfd");
            var bundledMfd = CreateBundledHardware("tm-mfd", "TM MFD", ["JOY_BTN1", "JOY_BTN2"]);
            var defaults = new DcsSharedUiLayerWorkspace(0, new string('a', 40), new Dictionary<string, string>
            { ["assets/shared/ui-layer/functions.json"] = """{"functions":[{"id":"pause","command":"d3001pnilu3001cdnilvd1vpnilvunil","label":"Pause","category":"General"}]}""" });
            var workspace = DcsNewModuleWorkspaceFactory.Create("F-14B", "F-14B", defaults,
                new Dictionary<string, string> { ["config/ipia-hardware.json"] = "[]" }, true);
            workspace = DcsInventoryHardwareAuthoring.Add(workspace, choice, AssignmentLayer.Module, bundledMfd);
            var profileId = workspace.Configuration.Profiles.Single().Id;
            var slot = new DcsDraftAssignmentSlot(workspace.Configuration.Module.Id, profileId, AssignmentLayer.Module, BindingSection.Key, "JOY_BTN1", "");
            var assignment = new DcsDraftAssignment(slot, new DcsDraftCommand("d1", "Fire", false, AssignmentLayer.Module));
            workspace = workspace with { Assignments = [assignment] };

            var customWithDifferentMarkers = CreateCustomRevisionWithMarker(choice.Definition, "Single MFD", "1.0", "osb-custom-1");
            var withCustom = ControllerDrawingCatalog.ReplaceDrawingWithRevision(workspace, profileId, choice, customWithDifferentMarkers);
            Assert.Equal(customWithDifferentMarkers.Id, withCustom.Diagrams.Single(x => x.ProfileId == profileId).CustomMapping?.Id);
            Assert.Single(withCustom.Assignments);

            var bundledRevision = CreateCustomRevisionWithMarker(choice.Definition, "tm-mfd", "bundled-artwork", "btn1");
            var backToBundled = ControllerDrawingCatalog.ReplaceDrawingWithRevision(withCustom, profileId, choice, bundledRevision);
            var finalDiagram = backToBundled.Diagrams.Single(x => x.ProfileId == profileId);
            Assert.Equal(bundledRevision.Id, finalDiagram.CustomMapping?.Id);
            Assert.Contains(finalDiagram.MappingHistory ?? [], x => x.Id == customWithDifferentMarkers.Id);
            Assert.Single(backToBundled.Assignments);
        }

        /// <summary>Verifies that stale bundled SVGs are not reported as already active so Apply drawing stays enabled.</summary>
        [Fact]
        public void IsAlreadyActive_ReturnsFalse_WhenBundledSvgWasUpdated()
        {
            var choice = CreateInventoryChoice("tm-mfd");
            var updatedBundled = CreateBundledHardware("tm-mfd", "TM MFD", ["JOY_BTN1", "JOY_BTN2"]);
            var options = ControllerDrawingCatalog.Build(choice, [updatedBundled], new Dictionary<string, string>(), []);
            var staleDiagram = updatedBundled.Diagram with
            {
                Svg = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"400\" height=\"400\"><rect width=\"1\" height=\"1\"/></svg>"
            };

            var globalOption = options.Single(x => x.Kind == ControllerDrawingOptionKind.GlobalDefault);
            var bundledOption = options.Single(x => x.Kind == ControllerDrawingOptionKind.Bundled);
            Assert.False(ControllerDrawingCatalog.IsAlreadyActive(globalOption, staleDiagram, "tm-mfd"));
            Assert.False(ControllerDrawingCatalog.IsAlreadyActive(bundledOption, staleDiagram, "tm-mfd"));
            Assert.True(ControllerDrawingCatalog.IsAlreadyActive(globalOption, updatedBundled.Diagram, "tm-mfd"));
            Assert.True(ControllerDrawingCatalog.IsAlreadyActive(bundledOption, updatedBundled.Diagram, "tm-mfd"));
        }

        /// <summary>Verifies that bundled drawing upgrades refresh bundled diagrams while preserving custom and generic layouts.</summary>
        [Fact]
        public void BundledDrawingUpgrade_RefreshesBundledAndBundledArtworkDiagrams_WhilePreservingCustomAndGeneric()
        {
            var choice = CreateInventoryChoice("tm-mfd");
            var updatedBundled = CreateBundledHardware("tm-mfd", "TM MFD", ["JOY_BTN1", "JOY_BTN2"]);
            var oldSvg = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"960\" height=\"720\"><rect width=\"1\" height=\"1\"/></svg>";

            var module = new DcsModule(Guid.NewGuid(), "F-100D", "F-100D");
            var pBundled = new DcsDeviceProfile(Guid.NewGuid(), "tm-mfd", "MFD1", "MFD1", "MFD1.diff.lua");
            var pBundledRev = new DcsDeviceProfile(Guid.NewGuid(), "tm-mfd", "MFD2", "MFD2", "MFD2.diff.lua");
            var pCustom = new DcsDeviceProfile(Guid.NewGuid(), "tm-mfd", "MFD3", "MFD3", "MFD3.diff.lua");
            var pGeneric = new DcsDeviceProfile(Guid.NewGuid(), "generic-1", "GEN", "GEN", "GEN.diff.lua");

            var bundledRev = CreateCustomRevision(choice.Definition, "tm-mfd", "bundled-artwork");
            var customRev = CreateCustomRevision(choice.Definition, "MyCustomMfd", "1.0.0");

            var dBundled = updatedBundled.Diagram with { ProfileId = pBundled.Id, Svg = oldSvg };
            var dBundledRev = updatedBundled.Diagram with { ProfileId = pBundledRev.Id, Svg = oldSvg, CustomMapping = bundledRev };
            var dCustom = updatedBundled.Diagram with { ProfileId = pCustom.Id, Svg = customRev.Svg, CustomMapping = customRev };
            var dGeneric = GenericHardwareLayout.Create(choice.Definition).Diagram with { ProfileId = pGeneric.Id };

            var snapshot = new DcsEditorWorkspaceSnapshot(
                new DcsModuleConfiguration(module, [pBundled, pBundledRev, pCustom, pGeneric], [], [], "test"),
                [], [], [dBundled, dBundledRev, dCustom, dGeneric], [], [], [], new Dictionary<string, string>());

            var upgraded = DcsBundledDrawingUpgrade.Apply(snapshot, [updatedBundled]);
            Assert.NotSame(snapshot, upgraded);

            var outBundled = upgraded.Diagrams.Single(x => x.ProfileId == pBundled.Id);
            Assert.Equal(updatedBundled.Diagram.Svg, outBundled.Svg);
            Assert.Null(outBundled.CustomMapping);

            var outBundledRev = upgraded.Diagrams.Single(x => x.ProfileId == pBundledRev.Id);
            Assert.Equal(updatedBundled.Diagram.Svg, outBundledRev.Svg);
            Assert.Null(outBundledRev.CustomMapping);

            var outCustom = upgraded.Diagrams.Single(x => x.ProfileId == pCustom.Id);
            Assert.Equal(customRev.Svg, outCustom.Svg);
            Assert.Equal(customRev.Id, outCustom.CustomMapping?.Id);

            var outGeneric = upgraded.Diagrams.Single(x => x.ProfileId == pGeneric.Id);
            Assert.Same(dGeneric, outGeneric);

            // Second pass is a no-op (reference-equal, avoids redundant DB writes).
            Assert.Same(upgraded, DcsBundledDrawingUpgrade.Apply(upgraded, [updatedBundled]));
        }
        #endregion END Public

        #region BEGIN private helpers
        private static InventoryHardwareChoice CreateInventoryChoice(string? preferredHardwareId)
        {
            var capabilities = ControllerCapabilityMapper.Map(Enumerable.Range(0, 2).Select(x =>
                new ControllerObject(Guid.Parse("a36d02f0-c9f3-11cf-bfc7-444553540000"), 12u | ((uint)x << 8), "Button " + (x + 1))));
            var definition = new HardwareDefinition(ControllerCapabilityMapper.Fingerprint(capabilities), capabilities);
            var instance = new HardwareInventoryInstance(Guid.NewGuid(), "F16 MFD 2", definition.Id, "F16 MFD 2", "MFD2", true,
                preferredHardwareId is null ? [] : [preferredHardwareId])
            {
                PreferredHardwareId = preferredHardwareId,
                DrawingReviewed = true
            };
            return new InventoryHardwareChoice(instance, definition);
        }

        private static WorkspaceHardware CreateBundledHardware(string id, string label, string[] inputKeys)
        {
            var controls = inputKeys.Select((key, index) =>
                new HardwareGraphicControl("btn" + (index + 1), "Button " + (index + 1), key, 10, 10 + index * 30, 100, 24, false)).ToArray();
            var diagram = new UiLayerDiagram(id, null, $"assets/shared/hardware/svg/{id}.svg", 400, 400, [], [])
            {
                Svg = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"400\" height=\"400\"></svg>",
                Controls = controls
            };
            return new WorkspaceHardware(id, label, "", diagram);
        }

        private static UserMappingRevision CreateCustomRevision(HardwareDefinition definition, string title, string appVersion) =>
            CreateCustomRevisionWithMarker(definition, title, appVersion, "btn1");

        private static UserMappingRevision CreateCustomRevisionWithMarker(HardwareDefinition definition, string title, string appVersion, string markerId)
        {
            var drawio = $"""
                <mxfile><diagram><mxGraphModel pageWidth="400" pageHeight="400"><root>
                <mxCell id="0"/><mxCell id="1" parent="0"/>
                <mxCell id="canvas" parent="1" vertex="1" style="fillColor=#ffffff;"><mxGeometry width="400" height="400"/></mxCell>
                <mxCell id="label-{markerId}" parent="1" vertex="1" value="Button 1"><mxGeometry x="10" y="20" width="120" height="30"/></mxCell>
                <mxCell id="footer" parent="1" vertex="1" value="Custom"><mxGeometry x="0" y="375" width="400" height="25"/></mxCell>
                </root></mxGraphModel></diagram></mxfile>
                """;
            var withInputs = DrawioMappingImporter.WithCatalogInputs(drawio, new Dictionary<string, string>(StringComparer.Ordinal) { [markerId] = "JOY_BTN1" });
            return DrawioMappingImporter.Import(withInputs, definition, title + ".drawio", appVersion);
        }
        #endregion END private helpers
    }
}
