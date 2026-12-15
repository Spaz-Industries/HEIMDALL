using System.Xml.Linq;
using Heimdall.Application;
using Heimdall.Rendering;
using Heimdall.Dcs;
using System.Text.Json;
using Xunit;

namespace Heimdall.Tests
{
    /// <summary>Protects visible full functions, fixed font size, illustrated pagination and nonoverlapping callouts.</summary>
    public sealed class ReadableKneeboardRendererTests
    {
        #region BEGIN Public
        /// <summary>Even the reported 19/16 setting preserves full visible functions without button-only replacements.</summary>
        [Theory]
        [InlineData(19, 16, 2)]
        [InlineData(32, 22, 41)]
        [InlineData(60, 30, 80)]
        public void Every_assigned_function_remains_visible_on_illustrated_pages(double preferred, double minimum, int count)
        {
            var (diagram, page) = Fixture(count, new(preferred, minimum, 1.2));
            var pages = ReadableKneeboardRenderer.BuildPages(diagram, page);
            var roots = pages.Select(XDocument.Parse).ToArray();
            Assert.All(roots, root =>
            {
                Assert.Contains(root.Descendants(), x => x.Name.LocalName == "image");
                Assert.Contains(root.Descendants(), x => x.Attribute("fill")?.Value == KneeboardStateColors.ReferenceBackground);
                var boxes = root.Descendants().Where(x => x.Attribute("data-callout") is not null).ToArray();
                foreach (var box in boxes)
                {
                    var texts = box.Descendants().Where(x => x.Attribute("data-function") is not null).ToArray();
                    Assert.NotEmpty(texts);
                    Assert.All(texts, text => Assert.Equal(Math.Max(24, preferred), (double)text.Attribute("font-size")!));
                }
                foreach (var bank in boxes.GroupBy(x => x.Attribute("data-bank")!.Value))
                {
                    var bounds = bank.Select(x => x.Element(x.Name.Namespace + "rect")!).OrderBy(x => (double)x.Attribute("y")!).ToArray();
                    for (var i = 1; i < bounds.Length; i++)
                        Assert.True((double)bounds[i - 1].Attribute("y")! + (double)bounds[i - 1].Attribute("height")! < (double)bounds[i].Attribute("y")!);
                }
            });
            for (var i = 0; i < count; i++)
                Assert.Contains(roots.SelectMany(x => x.Descendants()), x => x.Attribute("data-full-label")?.Value == "Assigned controller function " + i);
            Assert.DoesNotContain("data-kneeboard-overflow", string.Join("", pages), StringComparison.Ordinal);
        }

        /// <summary>Oversized individual assignments split with their controller and never truncate text.</summary>
        [Fact]
        public void Long_functions_and_shifted_variants_keep_all_text_and_colors()
        {
            var (diagram, page) = Fixture(1, new(60, 22, 2));
            var text = string.Join(" ", Enumerable.Range(0, 400).Select(x => "Function" + x));
            page = page with { Labels = new Dictionary<string, IReadOnlyList<KneeboardLabelVariant>>
            {
                ["c0"] = [new(text, KneeboardStateColors.ModuleShifts[0], AssignmentLayer.Module, "Shift")]
            } };
            var pages = ReadableKneeboardRenderer.BuildPages(diagram, page);
            Assert.True(pages.Count > 1);
            var visible = string.Concat(pages.Select(XDocument.Parse).SelectMany(x => x.Descendants()).Where(x => x.Attribute("data-function") is not null).Select(x => x.Value));
            Assert.Equal(text, visible);
            Assert.All(pages, svg => Assert.Contains(KneeboardStateColors.ModuleShifts[0], svg, StringComparison.Ordinal));
        }
        /// <summary>Real PTO2 artwork retains every full assignment with visible connectors and reproducible PNGs.</summary>
        [Fact]
        public async Task Bundled_pto2_renders_complete_illustrated_sheets()
        {
            var sources = await BundledHardwareTestFixture.LoadAsync();
            var catalog = JsonSerializer.Deserialize<WorkspaceHardware[]>(sources["config/ipia-hardware.json"])!;
            var diagram = Assert.Single(catalog, x => x.DeviceId == "winctrl-pto2").Diagram;
            var labels = diagram.Controls.ToDictionary(x => x.Control, x => (IReadOnlyList<KneeboardLabelVariant>)[new(HardwareControlDefaultLabels.Resolve(x), KneeboardStateColors.Base, AssignmentLayer.Module, "")]);
            var page = new KneeboardComposite("F-8E Crusader / PTO2", "Actual bundled controller", labels, new Dictionary<string, string>(), []) { Typography = new(32, 22, 1.2) };
            var sourcesSvg = ReadableKneeboardRenderer.BuildPages(diagram, page);
            var rendered = DeviceKneeboardPages.Render(diagram, page);
            Assert.Equal(sourcesSvg.Count, rendered.Count);
            Assert.True(rendered.Count > 1);
            Assert.All(sourcesSvg, source =>
            {
                var artwork = Assert.Single(XDocument.Parse(source).Root!.Elements(), x => x.Name.LocalName == "svg");
                Assert.Equal(FormattableString.Invariant($"0 0 {diagram.Width} {diagram.Height}"), artwork.Attribute("viewBox")!.Value);
                var embedded = Assert.Single(artwork.Elements());
                using var bitmap = SkiaSharp.SKBitmap.Decode(Convert.FromBase64String(embedded.Attribute("href")!.Value.Split(',')[1]));
                Assert.Equal(SkiaSharp.SKColor.Parse("#0f172a"), bitmap.GetPixel(200, 365));
            });
            foreach (var control in diagram.Controls)
                Assert.Contains(sourcesSvg.Select(XDocument.Parse).SelectMany(x => x.Descendants()), x => x.Attribute("data-callout")?.Value == control.Control);
            if (Environment.GetEnvironmentVariable("HEIMDALL_READABILITY_OUTPUT") is { Length: > 0 } folder)
            {
                Directory.CreateDirectory(folder);
                for (var index = 0; index < rendered.Count; index++)
                    File.WriteAllBytes(Path.Combine(folder, "pto2-" + (index + 1) + ".png"), rendered[index]);
            }
        }
        /// <summary>Separating layers keeps the full controller context on every base and shifted sheet.</summary>
        [Fact]
        public void Layers_can_be_split_into_independent_illustrated_sheets()
        {
            var (diagram, page) = Fixture(1, new(32, 22, 1.2, true));
            page = page with { Labels = new Dictionary<string, IReadOnlyList<KneeboardLabelVariant>>
            {
                ["c0"] = [new("Base action", KneeboardStateColors.Base, AssignmentLayer.Module, ""), new("Shifted action", KneeboardStateColors.ModuleShifts[0], AssignmentLayer.Module, "Shift")]
            } };
            var pages = ReadableKneeboardRenderer.BuildPages(diagram, page);
            Assert.Equal(2, pages.Count);
            Assert.All(pages, source =>
            {
                var xml = XDocument.Parse(source);
                Assert.Contains(xml.Descendants(), x => x.Name.LocalName == "image");
                Assert.Single(xml.Descendants().Where(x => x.Attribute("data-chord") is not null).Select(x => x.Attribute("data-chord")!.Value).Distinct());
            });
        }
        /// <summary>The same layer option also separates image-free controller references.</summary>
        [Fact]
        public void Generic_sheets_use_the_shared_layer_partition()
        {
            var diagram = GenericHardwareLayout.Create(GenericHardwareFixture.Definition()).Diagram;
            var control = diagram.Controls[0];
            var page = new KneeboardComposite("Generic", "Controls", new Dictionary<string, IReadOnlyList<KneeboardLabelVariant>>
            {
                [control.Control] = [new("Base action", KneeboardStateColors.Base, AssignmentLayer.Module, ""), new("Shift action", KneeboardStateColors.ModuleShifts[0], AssignmentLayer.Module, "Shift")]
            }, new Dictionary<string, string>(), []) { Typography = new(32, 22, 1.2, true) };
            var sheets = GenericKneeboardRenderer.BuildPages(diagram, page);
            Assert.Contains(sheets, svg => svg.Contains("Base action", StringComparison.Ordinal));
            Assert.Contains(sheets, svg => svg.Contains("Shift action", StringComparison.Ordinal));
            Assert.DoesNotContain(sheets, svg => svg.Contains("Base action", StringComparison.Ordinal) && svg.Contains("Shift action", StringComparison.Ordinal));
        }
        /// <summary>Shifted callouts retain the physical modifier description from the shared legend.</summary>
        [Fact]
        public void Modifier_physical_identity_stays_on_its_callout()
        {
            var (diagram, page) = Fixture(1, new(32, 22, 1.2));
            page = page with
            {
                Labels = new Dictionary<string, IReadOnlyList<KneeboardLabelVariant>> { ["c0"] = [new("Shifted function", KneeboardStateColors.ModuleShifts[0], AssignmentLayer.Module, "Shift")] },
                Legend = [new("Shift - Stick BTN_5 (Hold)", KneeboardStateColors.ModuleShifts[0], AssignmentLayer.Module, "Shift")]
            };
            var document = XDocument.Parse(Assert.Single(ReadableKneeboardRenderer.BuildPages(diagram, page)));
            var text = string.Concat(document.Descendants().Where(x => x.Name.LocalName == "text").Select(x => x.Value));
            Assert.Contains("Stick BTN_5 (Hold)", text, StringComparison.Ordinal);
            Assert.Contains("Shifted function", text, StringComparison.Ordinal);
        }
        /// <summary>A controller that fits one readable sheet does not also emit a legacy overview.</summary>
        [Fact]
        public void One_readable_layout_is_emitted_without_an_extra_legacy_page()
        {
            var (diagram, page) = Fixture(2, new(32, 22, 1.2));
            var bytes = Assert.Single(DeviceKneeboardPages.Render(diagram, page));
            using var bitmap = SkiaSharp.SKBitmap.Decode(bytes);
            Assert.Equal(SkiaSharp.SKColors.White, bitmap.GetPixel(0, 0));
        }
        /// <summary>Every page retains the complete controller artwork without obsolete callouts behind the new ones.</summary>
        [Fact]
        public void Artwork_is_complete_without_legacy_callouts_or_input_zoom()
        {
            var (diagram, page) = Fixture(41, new(60, 22, 1.2));
            diagram = diagram with { Svg = "<svg xmlns='http://www.w3.org/2000/svg' width='1000' height='800' viewBox='0 0 1000 800'><rect width='1000' height='800' fill='#123456'/><rect x='0' y='0' width='100' height='12' fill='red'/><line x1='0' y1='0' x2='1000' y2='800' stroke='blue' stroke-dasharray='4 2'/><circle cx='990' cy='790' r='9' fill='yellow'/><text id='lbl-c0' x='0' y='10'>Old</text></svg>" };
            var pages = ReadableKneeboardRenderer.BuildPages(diagram, page);
            Assert.True(pages.Count > 1);
            var expectedSvg = XElement.Parse("<svg xmlns='http://www.w3.org/2000/svg' width='600' height='480' viewBox='0 0 1000 800'><rect width='1000' height='800' fill='#123456'/><circle cx='990' cy='790' r='9' fill='yellow'/></svg>");
            var expected = CanonicalSvgRenderer.RenderComplete(expectedSvg.ToString(), 600, 480);
            Assert.All(pages, source =>
            {
                var root = XDocument.Parse(source).Root!;
                var artwork = Assert.Single(root.Elements(), x => x.Name.LocalName == "svg");
                Assert.Equal("0 0 1000 800", artwork.Attribute("viewBox")!.Value);
                Assert.Equal(1.25, (double)artwork.Attribute("width")! / (double)artwork.Attribute("height")!);
                var image = Assert.Single(artwork.Elements());
                var bytes = Convert.FromBase64String(image.Attribute("href")!.Value.Split(',')[1]);
                Assert.Equal(expected, bytes);
                using var bitmap = SkiaSharp.SKBitmap.Decode(bytes);
                Assert.Equal(SkiaSharp.SKColors.Yellow, bitmap.GetPixel(594, 474));
                Assert.Equal(SkiaSharp.SKColor.Parse("#123456"), bitmap.GetPixel(5, 5));
            });
        }
        /// <summary>Consumers sorting filenames see the unchanged original before its function supplements.</summary>
        [Fact]
        public void Original_filename_sorts_before_supplemental_pages()
        {
            var paths = Enumerable.Range(0, 12).Select(index => DcsKneeboardPageLocator.OutputPath("KNEEBOARD/Device.png", index)).ToArray();
            Assert.Equal("KNEEBOARD/Device.png", paths[0]);
            Assert.Equal("KNEEBOARD/Device_002.png", paths[1]);
            Assert.Equal(paths, paths.Order(StringComparer.Ordinal));
            Assert.Throws<ArgumentOutOfRangeException>(() => DcsKneeboardPageLocator.OutputPath("Device.png", -1));
        }
        /// <summary>Both polyline directions retain the physical anchor when legacy connectors are replaced.</summary>
        [Theory]
        [InlineData("500,400 250,200 50,12")]
        [InlineData("50,12 250,200 500,400")]
        public void Polyline_connectors_keep_the_physical_input_endpoint(string points)
        {
            var (diagram, page) = Fixture(1, new(32, 22, 1.2));
            diagram = diagram with { Svg = "<svg xmlns='http://www.w3.org/2000/svg' width='1000' height='800'><polyline points='' /><polyline points='" + points + "' stroke='blue'/></svg>" };
            var root = XDocument.Parse(Assert.Single(ReadableKneeboardRenderer.BuildPages(diagram, page)));
            var connector = Assert.Single(root.Descendants(), x => x.Name.LocalName == "line" && x.Attribute("data-anchor-x") is not null);
            Assert.Equal("500", connector.Attribute("data-anchor-x")!.Value);
            Assert.Equal("400", connector.Attribute("data-anchor-y")!.Value);
            var image = Assert.Single(root.Descendants(), x => x.Name.LocalName == "image");
            using var bitmap = SkiaSharp.SKBitmap.Decode(Convert.FromBase64String(image.Attribute("href")!.Value.Split(',')[1]));
            Assert.Equal(0, bitmap.GetPixel(150, 120).Alpha);
        }
        #endregion END Public
        #region BEGIN private helpers
        private static (UiLayerDiagram, KneeboardComposite) Fixture(int count, KneeboardTypography typography)
        {
            var controls = Enumerable.Range(0, count).Select(i => new HardwareGraphicControl("c" + i, "Button " + i, "JOY_BTN" + (i + 1), i % 2 == 0 ? 0 : 900, i * 10, 100, 12)).ToArray();
            var svg = "<svg xmlns='http://www.w3.org/2000/svg' width='1000' height='800'><rect x='250' y='250' width='500' height='400' fill='gray'/></svg>";
            var diagram = new UiLayerDiagram("Actual controller", null, "device.svg", 1000, 800, [], []) { Svg = svg, Controls = controls };
            var labels = controls.Select((c, i) => (c.Control, Variants: (IReadOnlyList<KneeboardLabelVariant>)[new("Assigned controller function " + i, KneeboardStateColors.Base, AssignmentLayer.Module, "")])).ToDictionary(x => x.Control, x => x.Variants);
            return (diagram, new("Actual controller", "", labels, new Dictionary<string, string>(), []) { Typography = typography });
        }
        #endregion END private helpers
    }
}
