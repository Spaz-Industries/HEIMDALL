using System.Globalization;
using System.Xml.Linq;
using Heimdall.Application;
using SkiaSharp;

namespace Heimdall.Rendering
{

    /// <summary>Fits labels in final-page pixels and flags overflow for readable continuation pages.</summary>
    internal static class ReadableCalloutLayout
    {
        internal static void Apply(XElement label, HardwareGraphicControl control,
            IReadOnlyList<KneeboardLabelVariant> variants, KneeboardTypography typography, double scale, SKTypeface typeface)
        {
            typography.Validate();
            using var font = new SKFont(typeface, (float)(typography.PreferredSize / scale));
            var minimum = (float)(typography.MinimumSize / scale);
            var width = (float)control.Width - 4;
            List<(string Text, string Color)> lines;
            float spacing;
            while (true)
            {
                lines = Wrap(variants, font, width);
                spacing = (font.Metrics.Descent - font.Metrics.Ascent) * (float)typography.LineSpacing;
                if (lines.Count * spacing <= control.Height - 2 && lines.All(x => font.MeasureText(x.Text) <= width)) break;
                if (font.Size <= minimum)
                {
                    label.RemoveNodes();
                    label.SetAttributeValue("data-kneeboard-overflow", "true");
                    // A short physical input reference ties artwork to its continuation entry when space permits.
                    var marker = AssignmentInputLabel.ForUnassignedCallout(control.InputKey, "").Split(" - ", StringSplitOptions.None)[0];
                    if (font.MeasureText(marker) <= width && spacing <= control.Height - 2)
                        Add(label, control, [(marker, variants[0].Color)], font, spacing);
                    return;
                }
                font.Size = Math.Max(minimum, font.Size - 0.5f);
            }
            label.RemoveNodes();
            Add(label, control, lines, font, spacing);
        }

        private static List<(string Text, string Color)> Wrap(IReadOnlyList<KneeboardLabelVariant> variants, SKFont font, float width)
        {
            var lines = new List<(string, string)>();
            foreach (var variant in variants)
            {
                var current = "";
                foreach (var word in variant.Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
                {
                    var next = current.Length == 0 ? word : current + " " + word;
                    if (current.Length > 0 && font.MeasureText(next) > width) { lines.Add((current, variant.Color)); current = word; }
                    else current = next;
                }
                lines.Add((current, variant.Color));
            }
            return lines;
        }

        private static void Add(XElement label, HardwareGraphicControl control, List<(string Text, string Color)> lines, SKFont font, float spacing)
        {
            var x = control.X + control.Width / 2;
            var y = control.Y + control.Height / 2 - (font.Metrics.Ascent + font.Metrics.Descent) / 2 - (lines.Count - 1) * spacing / 2;
            label.SetAttributeValue("text-anchor", "middle");
            label.SetAttributeValue("x", x.ToString(CultureInfo.InvariantCulture));
            label.SetAttributeValue("y", y.ToString(CultureInfo.InvariantCulture));
            for (var i = 0; i < lines.Count; i++)
                label.Add(new XElement(label.Name.Namespace + "tspan",
                    new XAttribute("x", x.ToString(CultureInfo.InvariantCulture)),
                    new XAttribute("y", (y + i * spacing).ToString(CultureInfo.InvariantCulture)),
                    new XAttribute("font-size", font.Size.ToString(CultureInfo.InvariantCulture)),
                    new XAttribute("fill", lines[i].Color), lines[i].Text));
        }
    }
}
