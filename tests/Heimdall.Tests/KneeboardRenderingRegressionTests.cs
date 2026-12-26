using System.Globalization;
using System.Xml.Linq;
using Heimdall.Application;
using Heimdall.Application.VisualConfig;
using Heimdall.Domain;
using Heimdall.Rendering;
using SkiaSharp;
using Xunit;

namespace Heimdall.Tests
{
    /// <summary>Deterministic render regressions for kneeboard typography, split viewports, scoped contrast, and override layout.</summary>
    [Collection("VisualConfigProvider")]
    public sealed class KneeboardRenderingRegressionTests
    {
        #region BEGIN Public
        /// <summary>BuildDeviceSvg honors CalloutMinSize, CalloutMaxSize, and CalloutFallbackSize from TypographyVisualConfig.</summary>
        [Fact]
        public void BuildDeviceSvg_honors_centralized_callout_typography_bounds_and_fallback()
        {
            var custom = HeimdallVisualConfigLoader.ParseAndApplyOverride(HeimdallVisualConfigLoader.LoadBuiltIn(), """
                {
                  "Typography": {
                    "CalloutMinSize": 18,
                    "CalloutFallbackSize": 22,
                    "CalloutMaxSize": 30
                  }
                }
                """);

            const string svg = """
                <svg xmlns="http://www.w3.org/2000/svg" width="400" height="200" viewBox="0 0 400 200">
                  <rect width="400" height="200" fill="#06101d"/>
                  <text id="lbl-small" x="20" y="40" font-size="12" data-ipia-text-layout="fit" fill="#ffffff">OLD</text>
                  <text id="lbl-valid" x="20" y="120" font-size="26" data-ipia-text-layout="fit" fill="#ffffff">OLD</text>
                </svg>
                """;
            var diagram = new UiLayerDiagram("Test Device", null, "test.svg", 400, 200, [], [])
            {
                Svg = svg,
                Controls = [
                    new HardwareGraphicControl("small", "Small", "JOY_BTN1", 10, 10, 360, 60, false),
                    new HardwareGraphicControl("valid", "Valid", "JOY_BTN2", 10, 90, 360, 60, false)
                ]
            };
            var page = new KneeboardComposite(
                "Test", "Typography",
                new Dictionary<string, IReadOnlyList<KneeboardLabelVariant>>(StringComparer.Ordinal)
                {
                    ["small"] = [new("Fire", "#007ACC", AssignmentLayer.Module, "")],
                    ["valid"] = [new("Master Arm", "#007ACC", AssignmentLayer.Module, "")]
                },
                new Dictionary<string, string>(StringComparer.Ordinal),
                []);

            var parsed = XDocument.Parse(CompositeKneeboardRenderer.BuildDeviceSvg(diagram, page, custom));
            var smallSpan = Assert.Single(parsed.Descendants().Single(x => x.Attribute("id")?.Value == "lbl-small").Elements());
            var validSpan = Assert.Single(parsed.Descendants().Single(x => x.Attribute("id")?.Value == "lbl-valid").Elements());

            // 12 < CalloutMinSize (18) -> falls back to CalloutFallbackSize (22)
            Assert.Equal("22", smallSpan.Attribute("font-size")?.Value);
            // 26 is within [18, 30] -> preserved
            Assert.Equal("26", validSpan.Attribute("font-size")?.Value);
        }

        /// <summary>Control FontSize and MinFontSize overrides reflow multi-line dy and stacked y spacing to prevent vertical overlap.</summary>
        [Fact]
        public void Control_font_overrides_reflow_multiline_and_stacked_spacing_without_vertical_overlap()
        {
            var config = HeimdallVisualConfigLoader.ParseAndApplyOverride(HeimdallVisualConfigLoader.LoadBuiltIn(), """
                {
                  "Kneeboard": {
                    "ControlOverrides": {
                      "multi": { "MinFontSize": 20 },
                      "stack": { "FontSize": 18 }
                    }
                  }
                }
                """);

            const string svg = """
                <svg xmlns="http://www.w3.org/2000/svg" width="400" height="300" viewBox="0 0 400 300">
                  <rect width="400" height="300" fill="#06101d"/>
                  <text id="lbl-multi" x="100" y="40" text-anchor="middle" fill="#ffffff">OLD</text>
                  <text id="lbl-stack" x="320" y="40" data-ipia-text-layout="stacked" fill="#ffffff">OLD</text>
                </svg>
                """;
            var diagram = new UiLayerDiagram("Test Device", null, "test.svg", 400, 300, [], [])
            {
                Svg = svg,
                Controls = [
                    new HardwareGraphicControl("multi", "Multi", "JOY_BTN1", 10, 10, 140, 28, false),
                    new HardwareGraphicControl("stack", "Stack", "JOY_BTN2", 260, 10, 60, 80, false)
                ]
            };
            var page = new KneeboardComposite(
                "Test", "Reflow",
                new Dictionary<string, IReadOnlyList<KneeboardLabelVariant>>(StringComparer.Ordinal)
                {
                    ["multi"] = [new("Very Long Multi Line Command Label", "#007ACC", AssignmentLayer.Module, "")],
                    ["stack"] = [new("ABCD", "#007ACC", AssignmentLayer.Module, "")]
                },
                new Dictionary<string, string>(StringComparer.Ordinal),
                []);

            var parsed = XDocument.Parse(CompositeKneeboardRenderer.BuildDeviceSvg(diagram, page, config));
            using var stream = typeof(CompositeKneeboardRenderer).Assembly
                .GetManifestResourceStream("Heimdall.Rendering.Fonts.DejaVuSans-HEIMDALL.ttf");
            using var typeface = SKTypeface.FromStream(stream!);

            // Multi-line callout: subsequent dy values must be >= overridden 20pt line height
            var multiSpans = parsed.Descendants().Single(x => x.Attribute("id")?.Value == "lbl-multi").Elements().ToArray();
            Assert.True(multiSpans.Length > 1);
            using var multiFont = new SKFont(typeface, 20f);
            var expectedMultiSpacing = multiFont.Metrics.Descent - multiFont.Metrics.Ascent;
            foreach (var span in multiSpans.Skip(1))
            {
                Assert.Equal("20", span.Attribute("font-size")?.Value);
                var dy = float.Parse(span.Attribute("dy")!.Value, CultureInfo.InvariantCulture);
                Assert.True(dy >= expectedMultiSpacing - 0.05f, $"Expected dy >= {expectedMultiSpacing}, got {dy}");
            }

            // Stacked callout: consecutive character y deltas must be >= overridden 18pt line height
            var stackSpans = parsed.Descendants().Single(x => x.Attribute("id")?.Value == "lbl-stack").Elements().ToArray();
            Assert.Equal(4, stackSpans.Length);
            using var stackFont = new SKFont(typeface, 18f);
            var expectedStackSpacing = stackFont.Metrics.Descent - stackFont.Metrics.Ascent;
            for (var i = 1; i < stackSpans.Length; i++)
            {
                Assert.Equal("18", stackSpans[i].Attribute("font-size")?.Value);
                var prevY = float.Parse(stackSpans[i - 1].Attribute("y")!.Value, CultureInfo.InvariantCulture);
                var currY = float.Parse(stackSpans[i].Attribute("y")!.Value, CultureInfo.InvariantCulture);
                Assert.True(currY - prevY >= expectedStackSpacing - 0.05f,
                    $"Expected stacked y step >= {expectedStackSpacing}, got {currY - prevY}");
            }
        }

        /// <summary>Device- and module-scoped DarkCockpitContrast applies consistently in BuildDeviceSvg and BuildPageSvg.</summary>
        [Fact]
        public void BuildDeviceSvg_and_BuildPageSvg_honor_scoped_dark_cockpit_contrast()
        {
            var config = HeimdallVisualConfigLoader.ParseAndApplyOverride(HeimdallVisualConfigLoader.LoadBuiltIn(), """
                {
                  "Kneeboard": {
                    "DarkCockpitContrast": false,
                    "ModuleOverrides": {
                      "FA-18C_hornet": {
                        "DarkCockpitContrast": true
                      }
                    }
                  }
                }
                """);

            const string svg = """
                <svg xmlns="http://www.w3.org/2000/svg" width="400" height="200" viewBox="0 0 400 200">
                  <rect width="400" height="200" fill="#06101d"/>
                  <text id="lbl-btn1" x="20" y="40" font-size="16" fill="#ffffff">OLD</text>
                </svg>
                """;
            var diagram = new UiLayerDiagram("viper-tqs", null, "tqs.svg", 400, 200, [], [])
            {
                Svg = svg,
                Controls = [new HardwareGraphicControl("btn1", "Button 1", "JOY_BTN1", 10, 10, 180, 40, false)]
            };
            var page = new KneeboardComposite(
                "Viper TQS", "Weapons",
                new Dictionary<string, IReadOnlyList<KneeboardLabelVariant>>(StringComparer.Ordinal)
                {
                    ["btn1"] = [new("Fire", "#007ACC", AssignmentLayer.Module, "")]
                },
                new Dictionary<string, string>(StringComparer.Ordinal),
                [new("SHIFT", "#dc2626")]);

            var deviceSvg = CompositeKneeboardRenderer.BuildDeviceSvg(diagram, page, config, "viper-tqs", "FA-18C_hornet");
            Assert.Contains("fill=\"#66d9ff\"", deviceSvg, StringComparison.Ordinal);

            var pageSvg = CompositeKneeboardRenderer.BuildPageSvg(diagram, page, "Footer", config, "viper-tqs", "FA-18C_hornet");
            Assert.Contains("fill=\"#ff6b6b\"", pageSvg, StringComparison.Ordinal);
        }

        /// <summary>DeviceKneeboardPages.Render applies scoped dark-cockpit contrast and control overrides to generic devices identically to CompositeKneeboardRenderer.Render.</summary>
        [Fact]
        public void DeviceKneeboardPages_applies_scoped_contrast_to_generic_devices_matching_composite_render()
        {
            var config = HeimdallVisualConfigLoader.ParseAndApplyOverride(HeimdallVisualConfigLoader.LoadBuiltIn(), """
                {
                  "Kneeboard": {
                    "DarkCockpitContrast": false,
                    "DeviceOverrides": {
                      "generic-stick": {
                        "DarkCockpitContrast": true,
                        "Controls": {
                          "JOY_BTN1": { "Color": "#00ffaa" }
                        }
                      }
                    }
                  }
                }
                """);

            var capabilities = ControllerCapabilityMapper.Map(Enumerable.Range(0, 2).Select(x =>
                new ControllerObject(Guid.Parse("a36d02f0-c9f3-11cf-bfc7-444553540000"), 12u | ((uint)x << 8), "Button " + (x + 1))));
            var definition = new HardwareDefinition(ControllerCapabilityMapper.Fingerprint(capabilities), capabilities);
            var labels = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["JOY_BTN1"] = "Trigger",
                ["JOY_BTN2"] = "Pickle"
            };
            var diagram = GenericHardwareLayout.Create(definition, labels).Diagram;
            var btn1Control = diagram.Controls.Single(x => x.InputKey == "JOY_BTN1").Control;
            var btn2Control = diagram.Controls.Single(x => x.InputKey == "JOY_BTN2").Control;
            var page = new KneeboardComposite(
                "Generic Stick", "Flight",
                new Dictionary<string, IReadOnlyList<KneeboardLabelVariant>>(StringComparer.Ordinal)
                {
                    [btn1Control] = [new("Gun Trigger", "#007ACC", AssignmentLayer.Module, "")],
                    [btn2Control] = [new("Weapon Release", "#dc2626", AssignmentLayer.Module, "SHIFT")]
                },
                new Dictionary<string, string>(StringComparer.Ordinal),
                [new("SHIFT", "#dc2626")]);

            var fromDevicePages = Assert.Single(DeviceKneeboardPages.Render(
                diagram, page, "Footer", visualConfig: config, deviceId: "generic-stick"));
            var fromComposite = CompositeKneeboardRenderer.Render(
                diagram, page, "Footer", visualConfig: config, deviceId: "generic-stick");
            var baseline = Assert.Single(DeviceKneeboardPages.Render(
                diagram, page, "Footer", visualConfig: HeimdallVisualConfigLoader.LoadBuiltIn(), deviceId: "generic-stick"));

            Assert.Equal(fromComposite, fromDevicePages);
            Assert.NotEqual(baseline, fromDevicePages);
        }

        /// <summary>Explicit LeftRight and TopBottom split modes produce distinct zoomed halves and clip viewport content cleanly.</summary>
        [Theory]
        [InlineData("TopBottom")]
        [InlineData("LeftRight")]
        public void Split_modes_isolate_distinct_halves_and_preserve_canvas_chrome(string splitMode)
        {
            var config = HeimdallVisualConfigLoader.ParseAndApplyOverride(HeimdallVisualConfigLoader.LoadBuiltIn(),
                "{\"Kneeboard\":{\"SplitMode\":\"" + splitMode + "\"}}");
            var horizontal = splitMode == "LeftRight";
            var svg = horizontal
                ? """
                  <svg xmlns="http://www.w3.org/2000/svg" width="1000" height="500" viewBox="0 0 1000 500">
                    <rect x="0" y="0" width="500" height="500" fill="#aa1111"/>
                    <rect x="500" y="0" width="500" height="500" fill="#11aa11"/>
                    <text id="lbl-btn1" x="60" y="60" font-size="16" fill="#ffffff">BTN1</text>
                  </svg>
                  """
                : """
                  <svg xmlns="http://www.w3.org/2000/svg" width="500" height="1000" viewBox="0 0 500 1000">
                    <rect x="0" y="0" width="500" height="500" fill="#aa1111"/>
                    <rect x="0" y="500" width="500" height="500" fill="#11aa11"/>
                    <text id="lbl-btn1" x="60" y="60" font-size="16" fill="#ffffff">BTN1</text>
                  </svg>
                  """;
            var diagram = new UiLayerDiagram("Split Device", null, "split.svg", horizontal ? 1000 : 500, horizontal ? 500 : 1000, [], [])
            {
                Svg = svg,
                Controls = [new HardwareGraphicControl("btn1", "Button 1", "JOY_BTN1", 20, 20, 160, 40, false)]
            };
            var page = new KneeboardComposite(
                "Split Device", "Weapons",
                new Dictionary<string, IReadOnlyList<KneeboardLabelVariant>>(StringComparer.Ordinal)
                {
                    ["btn1"] = [new("Fire", "#007ACC", AssignmentLayer.Module, "")]
                },
                new Dictionary<string, string>(StringComparer.Ordinal),
                []);

            var pages = CompositeKneeboardRenderer.RenderPages(diagram, page, "Footer", visualConfig: config);
            Assert.Equal(2, pages.Count);
            using var first = SKBitmap.Decode(pages[0]);
            using var second = SKBitmap.Decode(pages[1]);

            Assert.Equal(1200, first.Width);
            Assert.Equal(1600, first.Height);
            Assert.Equal(1200, second.Width);
            Assert.Equal(1600, second.Height);
            // Header stripe remains intact at top of both split pages
            Assert.Equal(SKColor.Parse("#46d8ff"), first.GetPixel(600, 8));
            Assert.Equal(SKColor.Parse("#46d8ff"), second.GetPixel(600, 8));
            // Distinct primary regions rendered on page 1 vs page 2
            Assert.NotEqual(first.GetPixel(600, 800), second.GetPixel(600, 800));
        }

        /// <summary>DcsSnapshotSummaryKneeboardRenderer honors the active visual config provider when no explicit visualConfig is passed.</summary>
        [Fact]
        public void Summary_renderer_uses_active_visual_config_provider_by_default()
        {
            var provider = new HeimdallVisualConfigProvider();
            provider.ApplyOverrideJson("""
                {
                  "Kneeboard": {
                    "SummaryAccents": {
                      "blue": { "Fill": "#224466", "Stroke": "#88ccff" }
                    }
                  }
                }
                """);

            var moduleId = Guid.NewGuid();
            var configuration = new DcsModuleConfiguration(
                new DcsModule(moduleId, "TEST", "Test Module"),
                [], [], [], "fixture");
            var summaryPage = new KneeboardPage(
                Guid.NewGuid(), moduleId, null, KneeboardPageKind.Summary, "00-OVERVIEW", "Overview", [], 0);
            var workspace = new DcsEditorWorkspaceSnapshot(
                configuration,
                [summaryPage],
                [],
                [],
                [],
                [],
                [],
                new Dictionary<string, string>(StringComparer.Ordinal),
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["config/kneeboard.json"] = """{"summaryPages":[{"type":"summary","file":"00-OVERVIEW","title":"OVERVIEW","kicker":"DEVICES","items":[{"key":"STICK","text":"Flight controls","accent":"blue"}]}]}"""
                });

            try
            {
                HeimdallVisualConfigLoader.SetActiveProvider(provider);
                var rendered = Assert.Single(DcsSnapshotSummaryKneeboardRenderer.Generate(workspace)).Value;
                using var bitmap = SKBitmap.Decode(rendered);
                Assert.Equal(SKColor.Parse("#224466"), bitmap.GetPixel(400, 300));
            }
            finally
            {
                HeimdallVisualConfigLoader.SetActiveProvider(null);
            }
        }
        #endregion END Public
    }
}
