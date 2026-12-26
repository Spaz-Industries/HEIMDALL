using Heimdall.Application;
using Heimdall.Application.VisualConfig;
using Heimdall.Rendering;
using SkiaSharp;
using Xunit;

namespace Heimdall.Tests
{
    /// <summary>Verifies Heimdall.Rendering consumers honor declarative HeimdallVisualConfig overrides.</summary>
    [Collection("VisualConfigProvider")]
    public sealed class RenderingVisualConfigTests
    {
        #region BEGIN Public
        /// <summary>CompositeKneeboardRenderer applies visualConfig background, legend colors and typography sizes to both SVG and PNG.</summary>
        [Fact]
        public void CompositeKneeboardRenderer_applies_visual_config_to_svg_and_png()
        {
            var custom = HeimdallVisualConfigLoader.ParseAndApplyOverride(HeimdallVisualConfigLoader.LoadBuiltIn(), """
                {
                  "Kneeboard": {
                    "BackgroundColor": "#102030",
                    "TitleColor": "#ffeeaa",
                    "KickerColor": "#33ddff",
                    "LegendBackgroundColor": "#182838"
                  },
                  "Typography": {
                    "KneeboardTitleSize": 48,
                    "KneeboardKickerSize": 22
                  }
                }
                """);

            const string svg = """
                <svg xmlns="http://www.w3.org/2000/svg" width="400" height="300" viewBox="0 0 400 300">
                  <rect width="400" height="300" fill="#ffffff"/>
                  <text id="lbl-btn1" x="20" y="40" font-size="16" fill="#000000">BTN1</text>
                </svg>
                """;
            var diagram = new UiLayerDiagram("Test Stick", null, "test.svg", 400, 300, [], [])
            {
                Svg = svg,
                Controls = [new HardwareGraphicControl("btn1", "JOY_BTN1", "Button 1", 10, 10, 180, 40, false)]
            };
            var page = new KneeboardComposite(
                "Custom Title", "Custom Kicker",
                new Dictionary<string, IReadOnlyList<KneeboardLabelVariant>>(StringComparer.Ordinal)
                {
                    ["btn1"] = [new("Fire", "#007ACC", AssignmentLayer.Module, "")]
                },
                new Dictionary<string, string>(StringComparer.Ordinal),
                [new("SHIFT = JOY_BTN2", "#dc2626")]);

            var pageSvg = CompositeKneeboardRenderer.BuildPageSvg(diagram, page, "Footer", custom);
            Assert.Contains("fill=\"#102030\"", pageSvg, StringComparison.Ordinal);
            Assert.Contains("fill=\"#ffeeaa\"", pageSvg, StringComparison.Ordinal);
            Assert.Contains("fill=\"#33ddff\"", pageSvg, StringComparison.Ordinal);
            Assert.Contains("fill=\"#182838\"", pageSvg, StringComparison.Ordinal);
            Assert.Contains("font-size=\"48\"", pageSvg, StringComparison.Ordinal);
            Assert.Contains("font-size=\"22\"", pageSvg, StringComparison.Ordinal);

            var png = CompositeKneeboardRenderer.Render(diagram, page, "Footer", visualConfig: custom);
            using var bitmap = SKBitmap.Decode(png);
            Assert.Equal(SKColor.Parse("#102030"), bitmap.GetPixel(10, 200));
        }

        /// <summary>ReferenceSheetRenderer honors custom paper definitions and page caps from HeimdallVisualConfig.</summary>
        [Fact]
        public void ReferenceSheetRenderer_honors_custom_paper_and_max_pages_from_visual_config()
        {
            var custom = HeimdallVisualConfigLoader.ParseAndApplyOverride(HeimdallVisualConfigLoader.LoadBuiltIn(), """
                {
                  "ReferenceSheet": {
                    "Papers": {
                      "A5": { "Width": 420, "Height": 595 }
                    }
                  }
                }
                """);

            var content = new ReferenceSheetContent("Test Profile", "Stick", "Flight",
                [new("Pitch", "JOY_Y", "Axis")]);
            var doc = ReferenceSheetRenderer.Render(content, new("A5", false, false), visualConfig: custom);
            Assert.Single(doc.PngPages);
            using var bitmap = SKBitmap.Decode(doc.PngPages[0]);
            Assert.Equal(840, bitmap.Width);
            Assert.Equal(1190, bitmap.Height);
        }
        #endregion END Public
    }
}
