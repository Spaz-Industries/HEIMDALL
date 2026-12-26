using Heimdall.Application;
using Heimdall.Application.VisualConfig;
using Heimdall.Rendering;
using SkiaSharp;
using Xunit;

namespace Heimdall.Tests
{
    /// <summary>Verifies Option 1 zoomed split kneeboard rendering and High-Contrast Dark Cockpit palette overrides.</summary>
    [Collection("VisualConfigProvider")]
    public sealed class KneeboardSplitAndContrastTests
    {
        #region BEGIN Public
        /// <summary>Validation enforces allowed SplitMode values and finite aspect/overlap bounds.</summary>
        [Theory]
        [InlineData("""{"Kneeboard":{"SplitMode":"Diagonal"}}""")]
        [InlineData("""{"Kneeboard":{"SplitLandscapeAspectRatio":0.1}}""")]
        [InlineData("""{"Kneeboard":{"SplitTopBottomOverlap":-0.1}}""")]
        [InlineData("""{"Kneeboard":{"SplitLeftRightOverlap":0.6}}""")]
        public void VisualConfig_rejects_invalid_split_settings(string overrideJson)
        {
            var baseline = HeimdallVisualConfigLoader.LoadBuiltIn();
            Assert.Throws<ArgumentException>(() => HeimdallVisualConfigLoader.ParseAndApplyOverride(baseline, overrideJson));
        }

        /// <summary>ResolveCurrent follows the registered active provider and reverts to built-in defaults when cleared.</summary>
        [Fact]
        public void ResolveCurrent_uses_registered_provider_until_cleared()
        {
            var provider = new HeimdallVisualConfigProvider();
            provider.ApplyOverrideJson("""{"Kneeboard":{"SplitMode":"AutoSplit","DarkCockpitContrast":true}}""");
            try
            {
                HeimdallVisualConfigLoader.SetActiveProvider(provider);
                var current = HeimdallVisualConfigLoader.ResolveCurrent();
                Assert.Equal("AutoSplit", current.Kneeboard.SplitMode);
                Assert.True(current.Kneeboard.DarkCockpitContrast);
            }
            finally
            {
                HeimdallVisualConfigLoader.SetActiveProvider(null);
            }
            Assert.Equal("Single", HeimdallVisualConfigLoader.ResolveCurrent().Kneeboard.SplitMode);
        }

        /// <summary>AutoSplit emits two distinct zoomed pages for both portrait (Top/Bottom) and landscape (Left/Right) diagrams.</summary>
        [Fact]
        public void RenderPages_splits_portrait_and_landscape_diagrams_and_brightens_dark_cockpit_colors()
        {
            var autoSplit = HeimdallVisualConfigLoader.ParseAndApplyOverride(HeimdallVisualConfigLoader.LoadBuiltIn(), """
                {
                  "Kneeboard": {
                    "SplitMode": "AutoSplit",
                    "DarkCockpitContrast": true
                  }
                }
                """);

            var portrait = CreateDiagram(600, 1200, "#ff0000", "#00ff00");
            var landscape = CreateDiagram(1200, 600, "#ff0000", "#00ff00");
            var page = new KneeboardComposite(
                "Viper TQS", "Weapons and Engine",
                new Dictionary<string, IReadOnlyList<KneeboardLabelVariant>>(StringComparer.Ordinal)
                {
                    ["btn1"] = [new("Fire", "#007ACC", AssignmentLayer.Module, "")],
                    ["btn2"] = [new("Jettison", "#dc2626", AssignmentLayer.Module, "SHIFT")]
                },
                new Dictionary<string, string>(StringComparer.Ordinal),
                [new("Base", "#007ACC"), new("SHIFT", "#dc2626")]);

            var singlePages = CompositeKneeboardRenderer.RenderPages(portrait, page, "Footer",
                visualConfig: HeimdallVisualConfigLoader.LoadBuiltIn());
            Assert.Single(singlePages);

            var portraitPages = CompositeKneeboardRenderer.RenderPages(portrait, page, "Footer", visualConfig: autoSplit);
            Assert.Equal(2, portraitPages.Count);
            Assert.NotEqual(portraitPages[0], portraitPages[1]);

            var landscapePages = DeviceKneeboardPages.Render(landscape, page, "Footer", visualConfig: autoSplit);
            Assert.Equal(2, landscapePages.Count);
            Assert.NotEqual(landscapePages[0], landscapePages[1]);

            // Verify dark-cockpit high-contrast swatch (#007ACC -> #66d9ff) is rendered in the legend on page 1.
            using var bitmap = SKBitmap.Decode(portraitPages[0]);
            Assert.Equal(SKColor.Parse("#66d9ff"), bitmap.GetPixel(72, 1388));
            Assert.Equal(SKColor.Parse("#ff6b6b"), bitmap.GetPixel(72, 1416));
        }

        /// <summary>MergeOverrideJson preserves unrelated user overrides when Preferences updates kneeboard split and contrast.</summary>
        [Fact]
        public void MergeOverrideJson_preserves_existing_overrides_and_store_reads_raw_json()
        {
            var fresh = HeimdallVisualConfigLoader.MergeOverrideJson(null, """{"Kneeboard":{"SplitMode":"AutoSplit","DarkCockpitContrast":true}}""");
            var merged = HeimdallVisualConfigLoader.MergeOverrideJson(
                """{"Typography":{"KneeboardTitleSize":48}}""",
                """{"Kneeboard":{"SplitMode":"TopBottom","DarkCockpitContrast":true}}""");

            var parsedFresh = HeimdallVisualConfigLoader.ParseAndApplyOverride(HeimdallVisualConfigLoader.LoadBuiltIn(), fresh);
            Assert.Equal("AutoSplit", parsedFresh.Kneeboard.SplitMode);
            Assert.True(parsedFresh.Kneeboard.DarkCockpitContrast);

            var parsedMerged = HeimdallVisualConfigLoader.ParseAndApplyOverride(HeimdallVisualConfigLoader.LoadBuiltIn(), merged);
            Assert.Equal(48f, parsedMerged.Typography.KneeboardTitleSize);
            Assert.Equal("TopBottom", parsedMerged.Kneeboard.SplitMode);
            Assert.True(parsedMerged.Kneeboard.DarkCockpitContrast);

            var root = Path.Combine(Path.GetTempPath(), "heimdall-merge-store-" + Guid.NewGuid().ToString("N"));
            try
            {
                var store = new Heimdall.Infrastructure.FileVisualConfigStore(root);
                Assert.Null(store.ReadOverrideJson());
                store.SaveOverrideJson(merged);
                Assert.Equal(merged, store.ReadOverrideJson());
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }
        #endregion END Public

        #region BEGIN private helpers
        private static UiLayerDiagram CreateDiagram(double width, double height, string firstFill, string secondFill)
        {
            var halfW = width / 2;
            var halfH = height / 2;
            var svg = width >= height
                ? $"""
                  <svg xmlns="http://www.w3.org/2000/svg" width="{width}" height="{height}" viewBox="0 0 {width} {height}">
                    <rect x="0" y="0" width="{halfW}" height="{height}" fill="{firstFill}"/>
                    <rect x="{halfW}" y="0" width="{halfW}" height="{height}" fill="{secondFill}"/>
                    <text id="lbl-btn1" x="20" y="40" font-size="16" fill="#000000">BTN1</text>
                    <text id="lbl-btn2" x="{halfW + 20}" y="40" font-size="16" fill="#000000">BTN2</text>
                  </svg>
                  """
                : $"""
                  <svg xmlns="http://www.w3.org/2000/svg" width="{width}" height="{height}" viewBox="0 0 {width} {height}">
                    <rect x="0" y="0" width="{width}" height="{halfH}" fill="{firstFill}"/>
                    <rect x="0" y="{halfH}" width="{width}" height="{halfH}" fill="{secondFill}"/>
                    <text id="lbl-btn1" x="20" y="40" font-size="16" fill="#000000">BTN1</text>
                    <text id="lbl-btn2" x="20" y="{halfH + 40}" font-size="16" fill="#000000">BTN2</text>
                  </svg>
                  """;
            return new UiLayerDiagram("Test Device", null, "test.svg", width, height, [], [])
            {
                Svg = svg,
                Controls = [
                    new HardwareGraphicControl("btn1", "JOY_BTN1", "Button 1", 10, 10, 180, 40, false),
                    new HardwareGraphicControl("btn2", "JOY_BTN2", "Button 2", width >= height ? halfW + 10 : 10, width >= height ? 10 : halfH + 10, 180, 40, false)
                ]
            };
        }
        #endregion END private helpers
    }
}
