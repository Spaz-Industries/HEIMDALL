using System.Globalization;
using System.Xml.Linq;
using Heimdall.Application;
using SkiaSharp;

namespace Heimdall.Rendering
{
    /// <summary>Preserves controller illustration and input anchors while removing obsolete fixed callout furniture.</summary>
    internal static class ReadableKneeboardArtwork
    {
        internal static (string Image, SKRect Crop) Prepare(UiLayerDiagram diagram)
        {
            var root = XDocument.Parse(diagram.Svg).Root!;
            if (diagram.DrawingUnlinked) root.RemoveNodes();
            var images = root.Descendants().Where(x => x.Name.LocalName == "image").ToArray();
            var crop = SKRect.Create(0, 0, (float)diagram.Width, (float)diagram.Height);
            if (images.Length > 0 && diagram.CustomMapping is null)
            {
                var boxes = images.Select(x => SKRect.Create(Number(x, "x"), Number(x, "y"), Number(x, "width"), Number(x, "height"))).Where(x => x.Width > 0 && x.Height > 0).ToArray();
                if (boxes.Length > 0) crop = new(boxes.Min(x => x.Left), boxes.Min(x => x.Top), boxes.Max(x => x.Right), boxes.Max(x => x.Bottom));
            }
            foreach (var node in root.Descendants().ToArray())
            {
                var name = node.Name.LocalName;
                var id = node.Attribute("id")?.Value ?? "";
                if (name == "text" && (id.StartsWith("lbl-", StringComparison.Ordinal) || id.StartsWith("meta-", StringComparison.Ordinal))) node.Remove();
                else if ((name == "line" && ((images.Length > 0 && diagram.CustomMapping is null) || diagram.Controls.Any(c => Near(node, "x1", "y1", c) || Near(node, "x2", "y2", c)))) || node.Attribute("stroke-dasharray") is not null) node.Remove();
                else if (name == "rect" && (diagram.Controls.Any(c => Math.Abs(Number(node, "x") - c.X) < 1 && Math.Abs(Number(node, "y") - c.Y) < 1) ||
                    (Number(node, "width") >= diagram.Width && Number(node, "height") >= diagram.Height))) node.Remove();
            }
            var scale = Math.Min(600 / crop.Width, 2048 / crop.Height);
            var width = Math.Max(1, crop.Width * scale);
            var height = Math.Max(1, crop.Height * scale);
            root.SetAttributeValue("viewBox", string.Create(CultureInfo.InvariantCulture, $"{crop.Left} {crop.Top} {crop.Width} {crop.Height}"));
            root.SetAttributeValue("width", width.ToString(CultureInfo.InvariantCulture)); root.SetAttributeValue("height", height.ToString(CultureInfo.InvariantCulture));
            var bytes = CanonicalSvgRenderer.RenderComplete(root.ToString(), width, height);
            return (Convert.ToBase64String(bytes), crop);
        }
        internal static IReadOnlyDictionary<string, SKPoint> Anchors(UiLayerDiagram diagram)
        {
            var lines = XDocument.Parse(diagram.Svg).Descendants().Where(x => x.Name.LocalName == "line").ToArray();
            return diagram.Controls.ToDictionary(x => x.Control, x => Anchor(lines, x), StringComparer.Ordinal);
        }
        private static SKPoint Anchor(XElement[] lines, HardwareGraphicControl control)
        {
            foreach (var line in lines)
            {
                if (Near(line, "x1", "y1", control)) return new(Number(line, "x2"), Number(line, "y2"));
                if (Near(line, "x2", "y2", control)) return new(Number(line, "x1"), Number(line, "y1"));
            }
            return new((float)(control.X + control.Width / 2), (float)(control.Y + control.Height / 2));
        }
        private static bool Near(XElement line, string x, string y, HardwareGraphicControl c) =>
            Number(line, x) >= c.X - 6 && Number(line, x) <= c.X + c.Width + 6 && Number(line, y) >= c.Y - 16 && Number(line, y) <= c.Y + c.Height + 16;
        private static float Number(XElement element, string name) => float.TryParse(element.Attribute(name)?.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : 0;
    }
}
