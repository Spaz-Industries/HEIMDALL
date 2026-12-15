using System.Globalization;
using System.Xml.Linq;
using Heimdall.Application;
using SkiaSharp;

namespace Heimdall.Rendering
{
    /// <summary>Preserves the full authored controller canvas and its existing callouts and input anchors.</summary>
    internal static class ReadableKneeboardArtwork
    {
        internal static (string Image, SKRect Bounds) Prepare(UiLayerDiagram diagram, KneeboardComposite page)
        {
            var bounds = SKRect.Create(0, 0, (float)diagram.Width, (float)diagram.Height);
            var scale = Math.Min(600 / diagram.Width, 2048 / diagram.Height);
            var width = Math.Max(1, diagram.Width * scale);
            var height = Math.Max(1, diagram.Height * scale);
            var root = XElement.Parse(CompositeKneeboardRenderer.BuildDeviceSvg(diagram, page));
            root.SetAttributeValue("viewBox", string.Create(CultureInfo.InvariantCulture, $"0 0 {diagram.Width} {diagram.Height}"));
            root.SetAttributeValue("width", width.ToString(CultureInfo.InvariantCulture));
            root.SetAttributeValue("height", height.ToString(CultureInfo.InvariantCulture));
            var bytes = CanonicalSvgRenderer.RenderComplete(root.ToString(), width, height);
            return (Convert.ToBase64String(bytes), bounds);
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
