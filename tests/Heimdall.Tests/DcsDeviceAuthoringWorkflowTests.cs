using System.Text.Json;
using Heimdall.Application;
using Heimdall.Dcs;
using Heimdall.Domain;
using Xunit;

namespace Heimdall.Tests
{
    /// <summary>Verifies pure DCS device-authoring snapshot workflows extracted from presentation code-behind.</summary>
    public sealed class DcsDeviceAuthoringWorkflowTests
    {
        #region BEGIN Public
        /// <summary>ResolvePhysicalGuid prefers explicit PhysicalGuid and falls back to parsing the native DCS filename.</summary>
        [Fact]
        public void ResolvePhysicalGuid_uses_explicit_guid_or_filename_fallback()
        {
            var explicitGuid = Guid.NewGuid();
            var filenameGuid = Guid.NewGuid();
            var explicitDevice = new DcsWorkspaceDevice(Guid.NewGuid(), AssignmentLayer.Module, "Stick.diff.lua", null, null, explicitGuid);
            var parsedDevice = new DcsWorkspaceDevice(Guid.NewGuid(), AssignmentLayer.Module, $"Stick {{{filenameGuid:D}}}.diff.lua", null, null);
            var unlinkedDevice = new DcsWorkspaceDevice(Guid.NewGuid(), AssignmentLayer.Module, "Keyboard.diff.lua", null, null);

            Assert.Equal(explicitGuid, DcsDeviceAuthoringWorkflow.ResolvePhysicalGuid(explicitDevice));
            Assert.Equal(filenameGuid, DcsDeviceAuthoringWorkflow.ResolvePhysicalGuid(parsedDevice));
            Assert.Null(DcsDeviceAuthoringWorkflow.ResolvePhysicalGuid(unlinkedDevice));
        }

        /// <summary>ReadBundledHardware deserializes hardware catalog entries and returns empty when the catalog key is absent.</summary>
        [Fact]
        public void ReadBundledHardware_reads_catalog_or_returns_empty()
        {
            var mfd = CreateBundledHardware("tm-mfd", "TM MFD", ["JOY_BTN1", "JOY_BTN2"]);
            var populated = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["config/ipia-hardware.json"] = JsonSerializer.Serialize(new[] { mfd })
            };

            Assert.Single(DcsDeviceAuthoringWorkflow.ReadBundledHardware(populated));
            Assert.Empty(DcsDeviceAuthoringWorkflow.ReadBundledHardware(new Dictionary<string, string>()));
        }

        /// <summary>MergeBundledHardwareSources refreshes authoritative catalog keys, preserves workspace generic hardware, and does not overwrite custom keys.</summary>
        [Fact]
        public void MergeBundledHardwareSources_updates_catalog_and_retains_generic_hardware()
        {
            var choice = CreateInventoryChoice(null);
            var generic = GenericHardwareLayout.Create(choice.Definition);
            var bundledMfd = CreateBundledHardware("tm-mfd", "TM MFD", ["JOY_BTN1", "JOY_BTN2"]);
            var workspace = CreateEmptyWorkspace(new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["config/ipia-hardware.json"] = JsonSerializer.Serialize(new[] { generic }),
                ["config/ipia-device-map.json"] = """{"old":true}""",
                ["custom/user-note.txt"] = "keep-me"
            });
            var bundledSources = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["config/ipia-hardware.json"] = JsonSerializer.Serialize(new[] { bundledMfd }),
                ["config/ipia-device-map.json"] = """{"updated":true}""",
                ["custom/user-note.txt"] = "do-not-overwrite",
                ["assets/new-file.txt"] = "added"
            };

            var merged = DcsDeviceAuthoringWorkflow.MergeBundledHardwareSources(workspace, bundledSources);
            var mergedHardware = DcsDeviceAuthoringWorkflow.ReadBundledHardware(merged.Sources!);

            Assert.Equal(2, mergedHardware.Length);
            Assert.Contains(mergedHardware, x => x.DeviceId == "tm-mfd");
            Assert.Contains(mergedHardware, x => x.DeviceId == generic.DeviceId);
            Assert.Equal("""{"updated":true}""", merged.Sources!["config/ipia-device-map.json"]);
            Assert.Equal("keep-me", merged.Sources["custom/user-note.txt"]);
            Assert.Equal("added", merged.Sources["assets/new-file.txt"]);
        }

        /// <summary>PinInventoryHardware upserts the hardware entry and backfills missing inventory source keys.</summary>
        [Fact]
        public void PinInventoryHardware_upserts_hardware_and_backfills_missing_sources()
        {
            var mfdV1 = CreateBundledHardware("tm-mfd", "Old MFD", ["JOY_BTN1", "JOY_BTN2"]);
            var mfdV2 = CreateBundledHardware("tm-mfd", "New MFD", ["JOY_BTN1", "JOY_BTN2"]);
            var workspace = CreateEmptyWorkspace(new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["config/ipia-hardware.json"] = JsonSerializer.Serialize(new[] { mfdV1 }),
                ["existing.txt"] = "original"
            });
            var inventorySources = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["existing.txt"] = "ignored",
                ["missing.txt"] = "filled"
            };

            var pinned = DcsDeviceAuthoringWorkflow.PinInventoryHardware(workspace, mfdV2, inventorySources);
            var catalog = DcsDeviceAuthoringWorkflow.ReadBundledHardware(pinned.Sources!);

            Assert.Single(catalog);
            Assert.Equal("New MFD", catalog[0].Label);
            Assert.Equal("original", pinned.Sources!["existing.txt"]);
            Assert.Equal("filled", pinned.Sources["missing.txt"]);
        }

        /// <summary>RequiresArtworkSource returns true for partial bundled drawings or upgrading an uncustomized generic profile.</summary>
        [Fact]
        public void RequiresArtworkSource_distinguishes_exact_partial_and_generic_upgrade()
        {
            var choice = CreateInventoryChoice("tm-mfd");
            var exactBundled = CreateBundledHardware("tm-mfd", "TM MFD", ["JOY_BTN1", "JOY_BTN2"]);
            var partialBundled = CreateBundledHardware("tm-mfd-partial", "Partial MFD", ["JOY_BTN1"]);
            var generic = GenericHardwareLayout.Create(choice.Definition);
            var emptySources = new Dictionary<string, string>(StringComparer.Ordinal);
            var emptyWorkspace = CreateEmptyWorkspace(new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["config/ipia-hardware.json"] = "[]"
            });

            Assert.False(DcsDeviceAuthoringWorkflow.RequiresArtworkSource(emptyWorkspace, choice, exactBundled));
            Assert.True(DcsDeviceAuthoringWorkflow.RequiresArtworkSource(emptyWorkspace, choice, partialBundled));
            Assert.False(DcsDeviceAuthoringWorkflow.RequiresArtworkSource(emptyWorkspace, choice, generic));

            var withGeneric = DcsDeviceAuthoringWorkflow.AddInventoryMembership(emptyWorkspace, choice, AssignmentLayer.Module, generic, emptySources);
            Assert.True(DcsDeviceAuthoringWorkflow.HasUncustomizedGenericProfile(withGeneric, choice));
            Assert.True(DcsDeviceAuthoringWorkflow.RequiresArtworkSource(withGeneric, choice, exactBundled));
            Assert.False(DcsDeviceAuthoringWorkflow.RequiresArtworkSource(withGeneric, choice, generic));
        }

        /// <summary>AddInventoryMembership pins hardware on first scope and preserves pinned catalog when adding a second scope.</summary>
        [Fact]
        public void AddInventoryMembership_adds_first_and_second_scope()
        {
            var choice = CreateInventoryChoice("tm-mfd");
            var bundled = CreateBundledHardware("tm-mfd", "TM MFD", ["JOY_BTN1", "JOY_BTN2"]);
            var inventorySources = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["extra.json"] = "{}"
            };
            var workspace = CreateEmptyWorkspace(new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["config/ipia-hardware.json"] = "[]"
            });

            var firstScope = DcsDeviceAuthoringWorkflow.AddInventoryMembership(workspace, choice, AssignmentLayer.Module, bundled, inventorySources);
            Assert.Single(DcsWorkspaceStructureEditor.Describe(firstScope).Devices);
            Assert.True(firstScope.Sources!.ContainsKey("extra.json"));

            var secondScope = DcsDeviceAuthoringWorkflow.AddInventoryMembership(firstScope, choice, AssignmentLayer.UiLayer, bundled, new Dictionary<string, string>());
            Assert.Equal(2, DcsWorkspaceStructureEditor.Describe(secondScope).Devices.Count);
        }

        /// <summary>AddInventoryWithArtwork and ApplyBundledDrawing apply bundled draw.io artwork for new devices and preserve existing bundled profiles on second scope.</summary>
        [Fact]
        public void AddInventoryWithArtwork_and_ApplyBundledDrawing_apply_and_preserve_artwork()
        {
            var choice = CreateInventoryChoice("tm-mfd");
            var bundled = CreateBundledHardware("tm-mfd", "TM MFD", ["JOY_BTN1", "JOY_BTN2"]);
            var drawio = CreateDrawioXml("btn1");
            var workspace = CreateEmptyWorkspace(new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["config/ipia-hardware.json"] = "[]"
            });

            var added = DcsDeviceAuthoringWorkflow.AddInventoryWithArtwork(
                workspace, choice, AssignmentLayer.Module, bundled, new Dictionary<string, string>(), drawio);
            var profileId = added.Configuration.Profiles.Single().Id;
            Assert.Equal("tm-mfd", added.Configuration.Profiles.Single().DeviceId);
            Assert.NotNull(added.Diagrams.Single(x => x.ProfileId == profileId).CustomMapping);

            // Adding a second scope for an already-bundled unit returns without replacing its pinned artwork.
            var secondScope = DcsDeviceAuthoringWorkflow.AddInventoryWithArtwork(
                added, choice, AssignmentLayer.UiLayer, bundled, new Dictionary<string, string>(), drawio);
            Assert.Equal(2, DcsWorkspaceStructureEditor.Describe(secondScope).Devices.Count);

            // Applying bundled drawing explicitly unlinks if linked and re-applies cleanly.
            var reapplied = DcsDeviceAuthoringWorkflow.ApplyBundledDrawing(added, profileId, choice, bundled, drawio);
            Assert.Equal("tm-mfd", reapplied.Configuration.Profiles.Single().DeviceId);
            Assert.False(reapplied.Diagrams.Single(x => x.ProfileId == profileId).DrawingUnlinked);
        }

        /// <summary>IsMarkerOnlyCustomSwitch and ApplyCustomDrawing handle both marker-only replacement and standard adoption.</summary>
        [Fact]
        public void ApplyCustomDrawing_handles_marker_only_switch_and_standard_adoption()
        {
            var choice = CreateInventoryChoice("tm-mfd");
            var bundled = CreateBundledHardware("tm-mfd", "TM MFD", ["JOY_BTN1", "JOY_BTN2"]);
            var workspace = CreateEmptyWorkspace(new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["config/ipia-hardware.json"] = "[]"
            });
            workspace = DcsDeviceAuthoringWorkflow.AddInventoryMembership(workspace, choice, AssignmentLayer.Module, bundled, new Dictionary<string, string>());
            var profileId = workspace.Configuration.Profiles.Single().Id;
            var currentDiagram = workspace.Diagrams.Single(x => x.ProfileId == profileId);

            var matchingRev = CreateCustomRevision(choice.Definition, "Matching Custom", "1.0", "btn1", "btn2");
            var matchingReview = DcsMappingRevisionReview.Create(currentDiagram, matchingRev);
            Assert.False(DcsDeviceAuthoringWorkflow.IsMarkerOnlyCustomSwitch(choice, matchingReview));

            var standardApplied = DcsDeviceAuthoringWorkflow.ApplyCustomDrawing(workspace, profileId, choice, matchingRev, markerOnlySwitch: false);
            Assert.Equal(matchingRev.Id, standardApplied.Diagrams.Single(x => x.ProfileId == profileId).CustomMapping?.Id);

            var renamedMarkerRev = CreateCustomRevision(choice.Definition, "Renamed Markers", "1.0", "alt1", "alt2");
            var markerReview = DcsMappingRevisionReview.Create(standardApplied.Diagrams.Single(x => x.ProfileId == profileId), renamedMarkerRev);
            Assert.True(DcsDeviceAuthoringWorkflow.IsMarkerOnlyCustomSwitch(choice, markerReview));
            Assert.False(DcsDeviceAuthoringWorkflow.IsMarkerOnlyCustomSwitch(null, markerReview));

            var markerApplied = DcsDeviceAuthoringWorkflow.ApplyCustomDrawing(standardApplied, profileId, choice, renamedMarkerRev, markerOnlySwitch: true);
            Assert.Equal(renamedMarkerRev.Id, markerApplied.Diagrams.Single(x => x.ProfileId == profileId).CustomMapping?.Id);
        }

        /// <summary>BuildGlobalDefaultEdits updates only the target controller's preferred template and review flag.</summary>
        [Fact]
        public void BuildGlobalDefaultEdits_updates_only_target_controller()
        {
            var targetChoice = CreateInventoryChoice("old-drawing");
            var otherChoice = CreateInventoryChoice("other-drawing");
            var candidates = new[]
            {
                new HardwareInventoryCandidate(targetChoice.Instance.PhysicalGuid, targetChoice.Instance, null, false),
                new HardwareInventoryCandidate(otherChoice.Instance.PhysicalGuid, otherChoice.Instance, null, false)
            };

            var setPreferred = DcsDeviceAuthoringWorkflow.BuildGlobalDefaultEdits(candidates, targetChoice.Instance.PhysicalGuid, "tm-mfd");
            Assert.Equal(["tm-mfd"], setPreferred[0].TemplateCandidates);
            Assert.True(setPreferred[0].ReviewMapping);
            Assert.Equal(["other-drawing"], setPreferred[1].TemplateCandidates);
            Assert.False(setPreferred[1].ReviewMapping);

            var cleared = DcsDeviceAuthoringWorkflow.BuildGlobalDefaultEdits(candidates, targetChoice.Instance.PhysicalGuid, null);
            Assert.Empty(cleared[0].TemplateCandidates);
            Assert.True(cleared[0].ReviewMapping);
        }
        #endregion END Public

        #region BEGIN private helpers
        private static DcsEditorWorkspaceSnapshot CreateEmptyWorkspace(Dictionary<string, string> sources)
        {
            var defaults = new DcsSharedUiLayerWorkspace(0, new string('a', 40), new Dictionary<string, string>
            {
                ["assets/shared/ui-layer/functions.json"] = """{"functions":[{"id":"pause","command":"d3001pnilu3001cdnilvd1vpnilvunil","label":"Pause","category":"General"}]}"""
            });
            return DcsNewModuleWorkspaceFactory.Create("F-8E-Crusader", "F-8E Crusader", defaults, sources, true);
        }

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

        private static string CreateDrawioXml(string firstMarker, string secondMarker = "btn2") => $"""
            <mxfile><diagram><mxGraphModel pageWidth="400" pageHeight="400"><root>
            <mxCell id="0"/><mxCell id="1" parent="0"/>
            <mxCell id="canvas" parent="1" vertex="1" style="fillColor=#ffffff;"><mxGeometry width="400" height="400"/></mxCell>
            <mxCell id="label-{firstMarker}" parent="1" vertex="1" value="Button 1"><mxGeometry x="10" y="20" width="120" height="30"/></mxCell>
            <mxCell id="label-{secondMarker}" parent="1" vertex="1" value="Button 2"><mxGeometry x="10" y="60" width="120" height="30"/></mxCell>
            <mxCell id="footer" parent="1" vertex="1" value="Custom"><mxGeometry x="0" y="375" width="400" height="25"/></mxCell>
            </root></mxGraphModel></diagram></mxfile>
            """;

        private static UserMappingRevision CreateCustomRevision(HardwareDefinition definition, string title, string appVersion, string firstMarker, string secondMarker)
        {
            var drawio = CreateDrawioXml(firstMarker, secondMarker);
            var withInputs = DrawioMappingImporter.WithCatalogInputs(drawio, new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [firstMarker] = "JOY_BTN1",
                [secondMarker] = "JOY_BTN2"
            });
            return DrawioMappingImporter.Import(withInputs, definition, title + ".drawio", appVersion);
        }
        #endregion END private helpers
    }
}
