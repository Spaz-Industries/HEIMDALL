using System.Globalization;
using System.Xml.Linq;
using Heimdall.Application;
using SkiaSharp;

namespace Heimdall.Rendering
{
    /// <summary>Grows and paginates illustrated callouts at a fixed readable final-page font size.</summary>
    public static class ReadableKneeboardRenderer
    {
        private static readonly XNamespace Ns = "http://www.w3.org/2000/svg";
        #region BEGIN Public
        /// <summary>Builds complete inspectable sheets, repeating the controller beside every assigned function.</summary>
        public static IReadOnlyList<string> BuildPages(UiLayerDiagram diagram, KneeboardComposite page)
        {
            ArgumentNullException.ThrowIfNull(diagram); ArgumentNullException.ThrowIfNull(page);
            var typography = page.Typography ?? KneeboardTypography.Default; typography.Validate();
            return KneeboardLayerPages.Split(page).SelectMany(layer => BuildIllustratedPages(diagram, layer)).ToArray();
        }
        /// <summary>Rasterizes the same illustrated sheets used by the preview and export.</summary>
        public static IReadOnlyList<byte[]> Render(UiLayerDiagram diagram, KneeboardComposite page) =>
            BuildPages(diagram, page).Select(svg => CanonicalSvgRenderer.RenderComplete(svg, 1200, 1600)).ToArray();
        #endregion END Public
        #region BEGIN private helpers
        private static string[] BuildIllustratedPages(UiLayerDiagram diagram, KneeboardComposite page)
        {
            var typography = page.Typography ?? KneeboardTypography.Default; typography.Validate();
            diagram = DeviceArtworkProjection.Create(diagram);
            var artwork = ReadableKneeboardArtwork.Prepare(diagram);
            var anchors = ReadableKneeboardArtwork.Anchors(diagram);
            using var typeface = GenericKneeboardRenderer.Typeface();
            using var font = new SKFont(typeface, (float)typography.LabelSize);
            using var headerFont = new SKFont(typeface, 18);
            foreach (var value in page.Labels.Values.SelectMany(x => x.Select(v => v.Text)).Concat([page.Title, diagram.Title]))
                if (font.GetGlyphs(value).Any(x => x == 0)) throw new InvalidDataException("Kneeboard text contains a glyph absent from the pinned font: " + value);
            var spacing = (font.Metrics.Descent - font.Metrics.Ascent) * typography.LineSpacing;
            var banks = new List<(HardwareGraphicControl Control, KneeboardLabelVariant Variant, string[] Lines, string[] Header, double Height, SKPoint Anchor)>[] { [], [] };
            foreach (var control in diagram.Controls.OrderBy(x => x.Y).ThenBy(x => x.X))
            {
                if (!page.Labels.TryGetValue(control.Control, out var variants)) continue;
                var anchor = anchors[control.Control];
                var bank = control.X + control.Width / 2 < diagram.Width / 2 ? 0 : 1;
                foreach (var variant in variants)
                {
                    var lines = GenericKneeboardRenderer.Wrap(variant.Text, font, 276);
                    var chord = variant.ModifierChord.Length == 0 ? "Base" : page.Legend.FirstOrDefault(x => x.Layer == variant.Scope && x.Chord == variant.ModifierChord)?.Label ?? variant.ModifierChord;
                    var header = GenericKneeboardRenderer.Wrap(AssignmentInputLabel.ForUnassignedCallout(control.InputKey, "") + " / " +
                        (variant.Scope == AssignmentLayer.UiLayer ? "UI" : "Aircraft") + " / " + chord, headerFont, 276).ToArray();
                    var headerHeight = 18 + header.Length * 23;
                    var capacity = Math.Max(1, (int)Math.Floor(Math.Max(spacing, 1210 - headerHeight) / spacing));
                    foreach (var chunk in lines.Chunk(capacity))
                        banks[bank].Add((control, variant, chunk, header, headerHeight + 24 + chunk.Length * spacing, anchor));
                }
            }
            var sheets = new List<XElement>();
            var indices = new int[2];
            do
            {
                var svg = Start(diagram, page, sheets.Count + 1);
                for (var bank = 0; bank < 2; bank++)
                {
                    var y = 190d;
                    while (indices[bank] < banks[bank].Count)
                    {
                        var item = banks[bank][indices[bank]];
                        if (y + item.Height > 1515 && y > 190) break;
                        var x = bank == 0 ? 24d : 866d;
                        svg.Add(Callout(item.Control, item.Variant, item.Lines, item.Header, x, y, item.Height, typography.LabelSize, spacing, bank));
                        var fit = Math.Min(500 / artwork.Crop.Width, 1080 / artwork.Crop.Height);
                        var left = 350 + (500 - artwork.Crop.Width * fit) / 2;
                        var top = 300 + (1080 - artwork.Crop.Height * fit) / 2;
                        var ax = Math.Clamp(left + (item.Anchor.X - artwork.Crop.Left) * fit, 350, 850);
                        var ay = Math.Clamp(top + (item.Anchor.Y - artwork.Crop.Top) * fit, 300, 1380);
                        svg.Add(new XElement(Ns + "line", new XAttribute("x1", bank == 0 ? 334 : 866), new XAttribute("y1", F(y + item.Height / 2)),
                            new XAttribute("data-anchor-x", F(item.Anchor.X)), new XAttribute("data-anchor-y", F(item.Anchor.Y)),
                            new XAttribute("x2", F(ax)), new XAttribute("y2", F(ay)), new XAttribute("stroke", KneeboardStateColors.Resolve(item.Variant.Scope, item.Variant.ModifierChord, item.Variant.Color)), new XAttribute("stroke-width", 2)));
                        svg.Add(new XElement(Ns + "circle", new XAttribute("data-anchor-x", F(item.Anchor.X)), new XAttribute("data-anchor-y", F(item.Anchor.Y)),
                            new XAttribute("cx", F(ax)), new XAttribute("cy", F(ay)), new XAttribute("r", 5), new XAttribute("fill", KneeboardStateColors.Resolve(item.Variant.Scope, item.Variant.ModifierChord, item.Variant.Color))));
                        y += item.Height + 14; indices[bank]++;
                    }
                }
                Illustrate(svg, artwork);
                sheets.Add(svg);
            } while (indices[0] < banks[0].Count || indices[1] < banks[1].Count);
            foreach (var (svg, index) in sheets.Select((svg, index) => (svg, index)))
                svg.Add(Text($"{index + 1} / {sheets.Count} - Full controller functions", 36, 1565, 20));
            return sheets.Select(x => x.ToString(SaveOptions.DisableFormatting)).ToArray();
        }
        private static XElement Start(UiLayerDiagram diagram, KneeboardComposite page, int index)
        {
            var root = new XElement(Ns + "svg", new XAttribute("width", 1200), new XAttribute("height", 1600), new XAttribute("viewBox", "0 0 1200 1600"),
                new XElement(Ns + "rect", new XAttribute("width", 1200), new XAttribute("height", 1600), new XAttribute("fill", KneeboardStateColors.ReferenceBackground)));
            using var face = GenericKneeboardRenderer.Typeface(); using var font = new SKFont(face, 30);
            var title = GenericKneeboardRenderer.Wrap(page.Title, font, 1120);
            root.Add(Text(title[0], 36, 55, 30));
            if (title.Count > 1) root.Add(Text(title[1], 36, 93, 30));
            root.Add(Text(diagram.Title + " - " + page.Kicker + " - sheet " + index, 36, 140, 20));
            return root;
        }
        private static void Illustrate(XElement svg, (string Image, SKRect Crop) artwork)
        {
            var nodes = svg.Descendants().Where(x => x.Attribute("data-anchor-x") is not null).ToArray();
            var points = nodes.Select(x => new SKPoint(Math.Clamp(float.Parse(x.Attribute("data-anchor-x")!.Value, CultureInfo.InvariantCulture), artwork.Crop.Left, artwork.Crop.Right),
                Math.Clamp(float.Parse(x.Attribute("data-anchor-y")!.Value, CultureInfo.InvariantCulture), artwork.Crop.Top, artwork.Crop.Bottom))).ToArray();
            var crop = artwork.Crop;
            if (points.Length > 0)
            {
                var width = Math.Min(crop.Width, Math.Max(crop.Width * 0.65f, points.Max(x => x.X) - points.Min(x => x.X) + 80));
                var height = Math.Min(crop.Height, Math.Max(crop.Height * 0.5f, points.Max(x => x.Y) - points.Min(x => x.Y) + 80));
                var left = Math.Clamp((points.Min(x => x.X) + points.Max(x => x.X) - width) / 2, crop.Left, crop.Right - width);
                var top = Math.Clamp((points.Min(x => x.Y) + points.Max(x => x.Y) - height) / 2, crop.Top, crop.Bottom - height);
                crop = SKRect.Create(left, top, width, height);
            }
            var fit = Math.Min(500 / crop.Width, 1080 / crop.Height);
            var targetX = 350 + (500 - crop.Width * fit) / 2;
            var targetY = 300 + (1080 - crop.Height * fit) / 2;
            svg.Elements().First().AddAfterSelf(new XElement(Ns + "svg", new XAttribute("x", F(targetX)), new XAttribute("y", F(targetY)),
                new XAttribute("width", F(crop.Width * fit)), new XAttribute("height", F(crop.Height * fit)),
                new XAttribute("viewBox", $"{F(crop.Left)} {F(crop.Top)} {F(crop.Width)} {F(crop.Height)}"),
                new XElement(Ns + "image", new XAttribute("href", "data:image/png;base64," + artwork.Image),
                    new XAttribute("x", F(artwork.Crop.Left)), new XAttribute("y", F(artwork.Crop.Top)),
                    new XAttribute("width", F(artwork.Crop.Width)), new XAttribute("height", F(artwork.Crop.Height)))));
            for (var i = 0; i < nodes.Length; i++)
            {
                var line = nodes[i].Name.LocalName == "line";
                nodes[i].SetAttributeValue(line ? "x2" : "cx", F(targetX + (points[i].X - crop.Left) * fit));
                nodes[i].SetAttributeValue(line ? "y2" : "cy", F(targetY + (points[i].Y - crop.Top) * fit));
            }
        }
        private static XElement Callout(HardwareGraphicControl control, KneeboardLabelVariant variant, string[] lines, string[] header, double x, double y, double height, double size, double spacing, int bank)
        {
            var group = new XElement(Ns + "g", new XAttribute("data-callout", control.Control), new XAttribute("data-bank", bank), new XAttribute("data-scope", variant.Scope), new XAttribute("data-chord", variant.ModifierChord), new XAttribute("data-full-label", variant.Text));
            group.Add(new XElement(Ns + "rect", new XAttribute("x", F(x)), new XAttribute("y", F(y)), new XAttribute("width", 310), new XAttribute("height", F(height)),
                new XAttribute("fill", KneeboardStateColors.ReferenceBackground), new XAttribute("stroke", "#94a3b8")));
            group.Add(new XElement(Ns + "rect", new XAttribute("x", F(x)), new XAttribute("y", F(y)), new XAttribute("width", 6), new XAttribute("height", F(height)), new XAttribute("fill", KneeboardStateColors.Resolve(variant.Scope, variant.ModifierChord, variant.Color))));
            for (var i = 0; i < header.Length; i++) group.Add(Text(header[i], x + 16, y + 24 + i * 23, 18));
            for (var i = 0; i < lines.Length; i++)
            {
                var text = Text(lines[i], x + 16, y + 18 + header.Length * 23 + size + i * spacing, size);
                text.SetAttributeValue("data-function", "true"); group.Add(text);
            }
            return group;
        }
        private static XElement Text(string value, double x, double y, double size) => new(Ns + "text", new XAttribute("x", F(x)), new XAttribute("y", F(y)),
            new XAttribute("font-size", F(size)), new XAttribute("font-family", "DejaVu Sans"), new XAttribute("font-weight", KneeboardTypography.LabelWeight), new XAttribute("fill", KneeboardStateColors.ReferenceText), value);
        private static string F(double value) => value.ToString(CultureInfo.InvariantCulture);
        #endregion END private helpers
    }
}
