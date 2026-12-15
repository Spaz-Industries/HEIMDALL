using System.Globalization;
using System.Xml.Linq;
using Heimdall.Application;
using SkiaSharp;

namespace Heimdall.Rendering
{
    /// <summary>Preserves the complete controller artwork while replacing authored callouts with one readable label layout.</summary>
    internal static class ReadableKneeboardArtwork
    {
        internal static (string Image, SKRect Bounds) Prepare(UiLayerDiagram diagram)
        {
            var bounds = SKRect.Create(0, 0, (float)diagram.Width, (float)diagram.Height);
            var scale = Math.Min(600 / diagram.Width, 2048 / diagram.Height);
            var width = Math.Max(1, diagram.Width * scale);
            var height = Math.Max(1, diagram.Height * scale);
            var root = XElement.Parse(diagram.Svg);
            if (diagram.DrawingUnlinked) root.RemoveNodes();
            var embeddedArtwork = root.Descendants().Any(node => node.Name.LocalName == "image");
            foreach (var node in root.Descendants().Where(node => IsCallout(node, diagram.Controls, embeddedArtwork)).ToArray()) node.Remove();
            root.SetAttributeValue("viewBox", string.Create(CultureInfo.InvariantCulture, $"0 0 {diagram.Width} {diagram.Height}"));
            root.SetAttributeValue("width", width.ToString(CultureInfo.InvariantCulture));
            root.SetAttributeValue("height", height.ToString(CultureInfo.InvariantCulture));
            var bytes = CanonicalSvgRenderer.RenderComplete(root.ToString(), width, height);
            return (Convert.ToBase64String(bytes), bounds);
        }
        internal static IReadOnlyDictionary<string, SKPoint> Anchors(UiLayerDiagram diagram)
        {
            var lines = XDocument.Parse(diagram.Svg).Descendants().Where(x => x.Name.LocalName is "line" or "polyline")
                .Select(Endpoints).OfType<XElement>().ToArray();
            return diagram.Controls.ToDictionary(x => x.Control, x => Anchor(lines, x), StringComparer.Ordinal);
        }
        private static bool IsCallout(XElement node, IReadOnlyList<HardwareGraphicControl> controls, bool embeddedArtwork)
        {
            var name = node.Name.LocalName;
            var id = node.Attribute("id")?.Value ?? "";
            if (name == "text") return id.StartsWith("lbl-", StringComparison.Ordinal) || id.StartsWith("meta-", StringComparison.Ordinal);
            if (name == "rect") return controls.Any(control => SameBox(node, control));
            if (embeddedArtwork && node.Attribute("stroke-dasharray") is not null && (name is "line" or "polyline")) return true;
            if (name is not ("line" or "polyline")) return false;
            var endpoints = Endpoints(node);
            return endpoints is not null && controls.Any(control => Near(endpoints, "x1", "y1", control) || Near(endpoints, "x2", "y2", control));
        }
        private static bool SameBox(XElement node, HardwareGraphicControl control) =>
            Math.Abs(Number(node, "x") - control.X) + Math.Abs(Number(node, "y") - control.Y) +
            Math.Abs(Number(node, "width") - control.Width) + Math.Abs(Number(node, "height") - control.Height) < 1;
        private static XElement? Endpoints(XElement node)
        {
            if (node.Name.LocalName == "line") return node;
            var points = (node.Attribute("points")?.Value ?? "").Split([' ', ',', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
            if (points.Length < 4) return null;
            return new XElement("line", new XAttribute("x1", points[0]), new XAttribute("y1", points[1]),
                new XAttribute("x2", points[^2]), new XAttribute("y2", points[^1]));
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
