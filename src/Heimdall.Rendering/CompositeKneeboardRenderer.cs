using System.Globalization;
using System.Security;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using Heimdall.Application;
using Heimdall.Application.VisualConfig;
using SkiaSharp;

namespace Heimdall.Rendering
{
    /// <summary>Builds one DCS-Common-style device PNG from staged Module and UI Layer assignments.</summary>
    public static class CompositeKneeboardRenderer
    {
        #region BEGIN Public
        /// <summary>Renders the combined device page to a 1200 by 1600 PNG without writing a repository.</summary>
        /// <param name="diagram">Stored draw.io-generated device SVG.</param>
        /// <param name="page">Current labels, authored page title and modifier legend.</param>
        /// <param name="footer">Preview footer, or empty when exporting an authored page.</param>
        /// <returns>The complete rendered PNG.</returns>
        public static byte[] Render(UiLayerDiagram diagram, KneeboardComposite page,
                                    string footer = "HEIMDALL • current draft preview", bool transparent = false, double artworkOpacity = 1,
                                    HeimdallVisualConfig? visualConfig = null, string? deviceId = null, string? moduleId = null)
        {
            ArgumentNullException.ThrowIfNull(diagram);
            ArgumentNullException.ThrowIfNull(page);
            var effectiveDevice = deviceId ?? diagram.Device;
            var config = KneeboardReadabilityResolver.ResolveKneeboard(
                visualConfig ?? HeimdallVisualConfigLoader.ResolveCurrent(), effectiveDevice, moduleId);
            page = KneeboardContrastPalette.ApplyScoped(page, diagram, config, effectiveDevice, moduleId);
            if (diagram.GenericCapabilities is not null && diagram.CustomMapping is null)
                return GenericKneeboardRenderer.RenderPages(diagram, page, footer, transparent: transparent, visualConfig: config)[0];
            diagram = DeviceArtworkProjection.Create(diagram);
            ValidateGlyphs(page, footer, config.Typography);
            var device = CanonicalSvgRenderer.RenderCompleteScaled(
                PreviewArtwork.Prepare(GraphicWithoutDynamicText(diagram.DrawingUnlinked ? EmptyDrawing(diagram) : diagram.Svg), artworkOpacity), diagram.Width, diagram.Height,
                Math.Min(2, (int)Math.Floor(4096 / Math.Max(diagram.Width, diagram.Height))));
            using var deviceImage = RasterImageDecoder.Decode(device, "Could not decode the authored device image.");
            var deviceSvg = BuildDeviceSvg(diagram, page, config, effectiveDevice, moduleId);
            return RenderViewport(deviceImage, deviceSvg, diagram, page, footer, transparent, config,
                new SKRect(0, 0, (float)diagram.Width, (float)diagram.Height));
        }
        /// <summary>Renders one full page or two zoomed split pages according to the resolved Kneeboard.SplitMode.</summary>
        /// <param name="diagram">Stored draw.io-generated device SVG.</param>
        /// <param name="page">Current labels, authored page title and modifier legend.</param>
        /// <param name="footer">Preview footer, or empty when exporting an authored page.</param>
        /// <param name="transparent">Whether to keep the page background transparent.</param>
        /// <param name="artworkOpacity">Preview-only hardware graphic opacity.</param>
        /// <param name="visualConfig">Optional visual configuration override; defaults to active config.</param>
        /// <param name="deviceId">Optional device identifier for scoped device/control overrides.</param>
        /// <param name="moduleId">Optional module identifier for scoped module/control overrides.</param>
        /// <returns>One or more rendered PNG pages.</returns>
        public static IReadOnlyList<byte[]> RenderPages(UiLayerDiagram diagram, KneeboardComposite page,
                                                        string footer = "HEIMDALL • current draft preview", bool transparent = false,
                                                        double artworkOpacity = 1, HeimdallVisualConfig? visualConfig = null,
                                                        string? deviceId = null, string? moduleId = null)
        {
            ArgumentNullException.ThrowIfNull(diagram);
            ArgumentNullException.ThrowIfNull(page);
            var effectiveDevice = deviceId ?? diagram.Device;
            var config = KneeboardReadabilityResolver.ResolveKneeboard(
                visualConfig ?? HeimdallVisualConfigLoader.ResolveCurrent(), effectiveDevice, moduleId);
            var kb = config.Kneeboard;
            if (kb.SplitMode == "Single" || (diagram.GenericCapabilities is not null && diagram.CustomMapping is null))
                return [Render(diagram, page, footer, transparent, artworkOpacity, config, effectiveDevice, moduleId)];
            page = KneeboardContrastPalette.ApplyScoped(page, diagram, config, effectiveDevice, moduleId);
            diagram = DeviceArtworkProjection.Create(diagram);
            var (first, second) = SplitViewports((float)diagram.Width, (float)diagram.Height, kb);
            var page1 = page with { Kicker = AppendPart(page.Kicker, "1/2") };
            var page2 = page with { Kicker = AppendPart(page.Kicker, "2/2") };
            ValidateGlyphs(page1, footer, config.Typography);
            ValidateGlyphs(page2, footer, config.Typography);
            var scale = Math.Max(1, Math.Min(3, (int)Math.Floor(4096 / Math.Max(diagram.Width, diagram.Height))));
            var device = CanonicalSvgRenderer.RenderCompleteScaled(
                PreviewArtwork.Prepare(GraphicWithoutDynamicText(diagram.DrawingUnlinked ? EmptyDrawing(diagram) : diagram.Svg), artworkOpacity),
                diagram.Width, diagram.Height, scale);
            using var deviceImage = RasterImageDecoder.Decode(device, "Could not decode the authored device image.");
            var deviceSvg = BuildDeviceSvg(diagram, page, config, effectiveDevice, moduleId);
            return [
                RenderViewport(deviceImage, deviceSvg, diagram, page1, footer, transparent, config, first),
                RenderViewport(deviceImage, deviceSvg, diagram, page2, footer, transparent, config, second)
            ];
        }
        /// <summary>Builds the final-style page SVG for inspection and deterministic tests.</summary>
        /// <param name="diagram">Stored draw.io-generated device SVG.</param>
        /// <param name="page">Current combined labels and legend.</param>
        /// <param name="footer">Preview footer, or empty to retain only the authored SVG footer.</param>
        /// <param name="visualConfig">Optional visual configuration override; defaults to built-in config.</param>
        /// <returns>One complete SVG page with device image and modifier legend.</returns>
        public static string BuildPageSvg(UiLayerDiagram diagram, KneeboardComposite page,
                                          string footer = "HEIMDALL • current draft preview",
                                          HeimdallVisualConfig? visualConfig = null,
                                          string? deviceId = null, string? moduleId = null)
        {
            ArgumentNullException.ThrowIfNull(diagram);
            ArgumentNullException.ThrowIfNull(page);
            var effectiveDevice = deviceId ?? diagram.Device;
            var config = KneeboardReadabilityResolver.ResolveKneeboard(
                visualConfig ?? HeimdallVisualConfigLoader.ResolveCurrent(), effectiveDevice, moduleId);
            page = KneeboardContrastPalette.ApplyScoped(page, diagram, config, effectiveDevice, moduleId);
            var kb = config.Kneeboard;
            var typo = config.Typography;
            if (diagram.GenericCapabilities is not null && diagram.CustomMapping is null)
                return GenericKneeboardRenderer.BuildPages(diagram, page, footer, visualConfig: config)[0];
            diagram = DeviceArtworkProjection.Create(diagram);
            var device = BuildDeviceSvg(diagram, page, config, effectiveDevice, moduleId);
            var png = CanonicalSvgRenderer.RenderCompleteScaled(
                device, diagram.Width, diagram.Height,
                Math.Min(2, (int)Math.Floor(4096 / Math.Max(diagram.Width, diagram.Height))));
            var encoded = Convert.ToBase64String(png);
            var legend = BuildLegend(page.Legend, config);
            var hardwareHeight = page.Legend.Count > 0 ? 1170 : 1350;
            return $"""
             <svg xmlns="http://www.w3.org/2000/svg" width="{kb.CanvasWidth}" height="{kb.CanvasHeight}" viewBox="0 0 {kb.CanvasWidth} {kb.CanvasHeight}">
               <desc>Current HEIMDALL device kneeboard: {Escape(diagram.Title)}</desc>
               <rect width="{kb.CanvasWidth}" height="{kb.CanvasHeight}" fill="{Escape(kb.BackgroundColor)}"/>
               <rect width="{kb.CanvasWidth}" height="16" fill="#46d8ff"/>
               <text x="54" y="80" font-family="Arial,sans-serif" font-size="{typo.KneeboardTitleSize.ToString(CultureInfo.InvariantCulture)}" font-weight="700" fill="{Escape(kb.TitleColor)}">{Escape(page.Title)}</text>
               <text x="56" y="126" font-family="Arial,sans-serif" font-size="{typo.KneeboardKickerSize.ToString(CultureInfo.InvariantCulture)}" font-weight="700" fill="{Escape(kb.KickerColor)}">{Escape(page.Kicker)}</text>
               <image href="data:image/png;base64,{encoded}" x="35" y="155" width="1130" height="{hardwareHeight}" preserveAspectRatio="xMidYMid meet"/>
             {legend}
              {(footer.Length == 0 ? "" : $"<text x=\"54\" y=\"1570\" font-family=\"Arial,sans-serif\" font-size=\"{typo.KneeboardFooterSize.ToString(CultureInfo.InvariantCulture)}\" fill=\"{Escape(kb.FooterColor)}\">{Escape(footer)}</text>")}
             </svg>
             """;
        }
        /// <summary>Substitutes every staged callout variant into the authored hardware SVG.</summary>
        /// <param name="diagram">Stored draw.io-generated device SVG.</param>
        /// <param name="page">Combined device labels.</param>
        /// <param name="visualConfig">Optional visual configuration override; defaults to built-in config.</param>
        /// <returns>Hardware SVG with current colored labels.</returns>
        public static string BuildDeviceSvg(UiLayerDiagram diagram, KneeboardComposite page, HeimdallVisualConfig? visualConfig = null,
            string? deviceId = null, string? moduleId = null)
        {
            ArgumentNullException.ThrowIfNull(diagram);
            ArgumentNullException.ThrowIfNull(page);
            var effectiveDevice = deviceId ?? diagram.Device;
            var config = KneeboardReadabilityResolver.ResolveKneeboard(
                visualConfig ?? HeimdallVisualConfigLoader.ResolveCurrent(), effectiveDevice, moduleId);
            page = KneeboardContrastPalette.ApplyScoped(page, diagram, config, effectiveDevice, moduleId);
            var typo = config.Typography;
            if (diagram.DrawingUnlinked) return EmptyDrawing(diagram);
            diagram = DeviceArtworkProjection.Create(diagram);
            using var reader = XmlReader.Create(new StringReader(diagram.Svg), new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                MaxCharactersInDocument = 4_000_000
            });
            var root = XDocument.Load(reader, LoadOptions.PreserveWhitespace);
            foreach (var label in root.Descendants().Where(x => x.Name.LocalName == "text"))
            {
                var id = label.Attribute("id")?.Value;
                if (id?.StartsWith("lbl-", StringComparison.Ordinal) == true) ApplyControlLabel(label, id, page);
                else if (id?.StartsWith("meta-", StringComparison.Ordinal) == true) ApplyCategoryLabel(label, id, page);
            }
            var labels = new Dictionary<string, XElement>(StringComparer.Ordinal);
            foreach (var element in root.Descendants())
                if (element.Attribute("id")?.Value is { } id &&
                    (id.StartsWith("lbl-", StringComparison.Ordinal) || id.StartsWith("meta-", StringComparison.Ordinal)))
                    labels.TryAdd(id, element);
            var typeface = page.Labels.Count > 0 || page.CategoryLabels.Count > 0 ? PinnedFontCatalog.BoldFor(typo) : null;
            foreach (var control in diagram.Controls)
            {
                if (labels.TryGetValue("lbl-" + control.Control, out var label) && label.Value.Length > 0)
                {
                    if (!double.IsFinite(control.LabelTopInset) || control.LabelTopInset < 0 || control.LabelTopInset >= control.Height - 2)
                        throw new InvalidDataException("Control assignment label inset is outside its callout: " + control.Control);
                    var labelArea = control with { Y = control.Y + control.LabelTopInset, Height = control.Height - control.LabelTopInset };
                    var stacked = label.Attribute("data-ipia-text-layout")?.Value == "stacked";
                    if (stacked)
                        FitStackedCallout(label, labelArea, page.Labels[control.Control], typeface!, typo);
                    else FitCallout(label, labelArea, page.Labels[control.Control], typeface!, typo);
                    ApplyControlFontOverride(label, labelArea, stacked, typeface!, KneeboardReadabilityResolver.ResolveControl(
                        config, control.Control, control.InputKey, effectiveDevice, moduleId));
                }
            }
            FitCategories(labels, diagram, page, typeface!, typo);
            return root.ToString(SaveOptions.DisableFormatting);
        }
        #endregion END Public
        #region BEGIN private helpers
        private static string EmptyDrawing(UiLayerDiagram diagram) =>
            "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 " + diagram.Width.ToString(CultureInfo.InvariantCulture) + " " +
            diagram.Height.ToString(CultureInfo.InvariantCulture) + "\"></svg>";

        private static void ApplyControlLabel(XElement label, string id, KneeboardComposite page)
        {
            var control = id["lbl-".Length..];
            page.Labels.TryGetValue(control, out var variants);
            label.SetAttributeValue("opacity", KneeboardStateColors.TextOpacity.ToString(CultureInfo.InvariantCulture));
            if (label.Attribute("data-ipia-text-layout")?.Value == "stacked")
            {
                label.RemoveNodes();
                if (variants?.Count > 0) label.Value = "Pending layout";
                return;
            }
            label.RemoveNodes();
            if (label.Attribute("data-ipia-text-layout") is null)
                label.SetAttributeValue("font-size", variants?.Count > 1 ? "13" : "16");
            label.SetAttributeValue("font-weight", "700");
            if (variants is null || variants.Count == 0)
                return;
            var x = label.Attribute("x")?.Value ?? "0";
            if (variants.Count == 1)
            {
                var variant = variants[0];
                // DCS-Common retains the SVG's native fill for an unmodified base label.
                if (variant.Color != "#ffffff" || variant.Scope != AssignmentLayer.Module ||
                    variant.ModifierChord.Length > 0)
                    label.SetAttributeValue("fill", variant.Color);
                var lines = WrapLabel(variant.Text);
                if (lines.Count == 1)
                    label.Value = lines[0];
                else
                    for (var i = 0; i < lines.Count; i++)
                        label.Add(new XElement(label.Name.Namespace + "tspan", new XAttribute("x", x),
                                               new XAttribute("dy", i == 0 ? -8 : 16),
                                               new XAttribute("font-size", 16),
                                               new XAttribute("font-weight", "700"), lines[i]));
                return;
            }
            for (var i = 0; i < variants.Count; i++)
            {
                var variant = variants[i];
                var span = new XElement(label.Name.Namespace + "tspan", new XAttribute("x", x),
                                        new XAttribute("dy", i == 0 ? -(variants.Count - 1) * 8 : 16),
                                        new XAttribute("font-size", 13), new XAttribute("font-weight", "700"),
                                        new XAttribute("data-full-label", variant.Text), variant.Text);
                if (variant.Color != "#ffffff" || variant.Scope != AssignmentLayer.Module ||
                    variant.ModifierChord.Length > 0)
                    span.SetAttributeValue("fill", variant.Color);
                label.Add(span);
            }
        }
        private static void ApplyCategoryLabel(XElement label, string id, KneeboardComposite page)
        {
            if (label.Attribute("data-ipia-text-layout") is not null)
            {
                label.RemoveNodes();
                label.Value = page.CategoryLabels.GetValueOrDefault(id["meta-".Length..]) ?? "";
                return;
            }
            label.RemoveNodes();
            label.SetAttributeValue("font-size", "16");
            label.SetAttributeValue("font-weight", "700");
            var value = page.CategoryLabels.GetValueOrDefault(id["meta-".Length..]) ?? "";
            var lines = WrapLabel(value, 16);
            if (value.Length == 0)
                return;
            var x = label.Attribute("x")?.Value ?? "0";
            if (lines.Count == 1)
                label.Value = lines[0];
            else
                for (var i = 0; i < lines.Count; i++)
                    label.Add(new XElement(label.Name.Namespace + "tspan", new XAttribute("x", x),
                                           new XAttribute("dy", i == 0 ? -8 : 16),
                                           new XAttribute("font-size", 16),
                                           new XAttribute("font-weight", "700"), lines[i]));
        }
        private static void FitCategories(IReadOnlyDictionary<string, XElement> labels, UiLayerDiagram diagram,
                                          KneeboardComposite page, SKTypeface typeface, TypographyVisualConfig typo)
        {
            foreach (var (name, text) in page.CategoryLabels.Where(x => x.Value.Length > 0))
            {
                var label = labels.GetValueOrDefault("meta-" + name);
                var box = label?.ElementsBeforeSelf().LastOrDefault(x => x.Name.LocalName == "rect");
                if (label is null || box is null) continue;
                var bounds = new float[4];
                var keys = new[] { "x", "y", "width", "height" };
                if (keys.Where((key, i) => !float.TryParse(box.Attribute(key)?.Value, NumberStyles.Float,
                    CultureInfo.InvariantCulture, out bounds[i]) || !float.IsFinite(bounds[i])).Any()) continue;
                var area = SKRect.Create(bounds[0], bounds[1], bounds[2], bounds[3]);
                var choices = new List<SKRect> { area };
                var obstructed = false;
                foreach (var control in diagram.Controls.Where(x => page.Labels.TryGetValue(x.Control, out var values) && values.Count > 0))
                {
                    var obstacle = SKRect.Create((float)control.X - 2, (float)control.Y - 2,
                        (float)control.Width + 4, (float)control.Height + 4);
                    var next = new List<SKRect>();
                    foreach (var choice in choices)
                    {
                        if (!choice.IntersectsWith(obstacle)) { next.Add(choice); continue; }
                        obstructed = true;
                        next.Add(new(choice.Left, choice.Top, Math.Min(choice.Right, obstacle.Left), choice.Bottom));
                        next.Add(new(Math.Max(choice.Left, obstacle.Right), choice.Top, choice.Right, choice.Bottom));
                        next.Add(new(choice.Left, choice.Top, choice.Right, Math.Min(choice.Bottom, obstacle.Top)));
                        next.Add(new(choice.Left, Math.Max(choice.Top, obstacle.Bottom), choice.Right, choice.Bottom));
                    }
                    choices = next.Where(x => x.Width > 4 && x.Height > 2).ToList();
                }
                if (!obstructed && label.Attribute("data-ipia-text-layout") is null) continue;
                if (choices.Count == 0)
                    throw new InvalidDataException("Category has no space outside control labels: " + name);
                var fitted = choices.OrderByDescending(x => x.Width * x.Height).First();
                var categoryControl = new HardwareGraphicControl(name, name, "", fitted.Left, fitted.Top, fitted.Width, fitted.Height);
                IReadOnlyList<KneeboardLabelVariant> variants = [new(text, "#ffffff", AssignmentLayer.Module, "")];
                if (label.Attribute("data-ipia-text-layout")?.Value == "stacked")
                    FitStackedCallout(label, categoryControl, variants, typeface, typo);
                else FitCallout(label, categoryControl, variants, typeface, typo);
            }
        }
        private static void FitCallout(XElement label, HardwareGraphicControl control,
                                       IReadOnlyList<KneeboardLabelVariant> variants, SKTypeface typeface, TypographyVisualConfig typo)
        {
            if (!double.IsFinite(control.Width) || !double.IsFinite(control.Height) || control.Width <= 4 || control.Height <= 2)
                throw new InvalidDataException("Authored callout has no usable text area: " + control.Control);
            var fallback = variants.Count > 1 ? Math.Min(13f, typo.CalloutFallbackSize) : typo.CalloutFallbackSize;
            using var font = new SKFont(typeface, AuthoredFontSize(label, fallback, typo));
            var available = (float)control.Width - 4;
            var lines = new List<(string Text, KneeboardLabelVariant Variant)>();
            float spacing;
            while (true)
            {
                lines.Clear();
                foreach (var variant in variants)
                {
                    var current = "";
                    foreach (var word in variant.Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
                    {
                        var proposed = current.Length == 0 ? word : current + " " + word;
                        if (current.Length > 0 && font.MeasureText(proposed) > available)
                        {
                            lines.Add((current, variant));
                            current = word;
                        }
                        else current = proposed;
                    }
                    lines.Add((current, variant));
                }
                spacing = font.Metrics.Descent - font.Metrics.Ascent;
                if (lines.Count * spacing <= control.Height - 2 && lines.All(x => font.MeasureText(x.Text) <= available)) break;
                if (font.Size <= 0.5f)
                    throw new InvalidDataException("Control label is too long for its authored callout: " + control.Control);
                font.Size -= 0.25f;
            }
            var x = label.Attribute("text-anchor")?.Value switch
            {
                "middle" => control.X + control.Width / 2,
                "end" => control.X + control.Width - 2,
                _ => control.X + 2
            };
            var y = control.Y + control.Height / 2 - (font.Metrics.Ascent + font.Metrics.Descent) / 2;
            var originalFill = label.Attribute("fill")?.Value ?? "#ffffff";
            label.RemoveNodes();
            label.SetAttributeValue("x", x.ToString(CultureInfo.InvariantCulture));
            label.SetAttributeValue("y", y.ToString(CultureInfo.InvariantCulture));
            for (var i = 0; i < lines.Count; i++)
            {
                var (text, variant) = lines[i];
                var fill = variant.Color == "#ffffff" && variant.Scope == AssignmentLayer.Module && variant.ModifierChord.Length == 0
                    ? originalFill : variant.Color;
                label.Add(new XElement(label.Name.Namespace + "tspan", new XAttribute("x", x.ToString(CultureInfo.InvariantCulture)),
                    new XAttribute("dy", (i == 0 ? -(lines.Count - 1) * spacing / 2 : spacing).ToString(CultureInfo.InvariantCulture)),
                    new XAttribute("font-size", font.Size.ToString(CultureInfo.InvariantCulture)), new XAttribute("fill", fill),
                    new XAttribute("data-full-label", variant.Text), text));
            }
        }
        private static void FitStackedCallout(XElement label, HardwareGraphicControl control,
                                              IReadOnlyList<KneeboardLabelVariant> variants, SKTypeface typeface, TypographyVisualConfig typo)
        {
            if (!double.IsFinite(control.Width) || !double.IsFinite(control.Height) || control.Width <= 4 || control.Height <= 2)
                throw new InvalidDataException("Authored stacked callout has no usable text area: " + control.Control);
            using var font = new SKFont(typeface, AuthoredFontSize(label, typo.CalloutFallbackSize, typo));
            var columns = variants.Select(v => v.Text.EnumerateRunes().Select(r => r.ToString()).ToArray()).ToArray();
            var columnWidth = (float)(control.Width - 4) / variants.Count;
            float spacing;
            while (true)
            {
                spacing = font.Metrics.Descent - font.Metrics.Ascent;
                if (columns.All(column => column.Length * spacing <= control.Height - 4 &&
                    column.All(character => font.MeasureText(character) <= columnWidth - 2))) break;
                if (font.Size <= 4)
                    throw new InvalidDataException("Stacked label needs a larger callout: " + control.Control);
                font.Size -= 0.25f;
            }
            label.SetAttributeValue(XNamespace.Xml + "space", "preserve");
            var native = label.Attribute("fill")?.Value ?? "#111111";
            label.RemoveNodes();
            label.SetAttributeValue("text-anchor", "middle");
            for (var column = 0; column < variants.Count; column++)
            {
                var variant = variants[column];
                var color = variant.Color == "#ffffff" && variant.Scope == AssignmentLayer.Module && variant.ModifierChord.Length == 0
                    ? native : variant.Color;
                var x = control.X + 2 + columnWidth * (column + 0.5);
                for (var row = 0; row < columns[column].Length; row++)
                    label.Add(new XElement(label.Name.Namespace + "tspan",
                        new XAttribute("x", x.ToString(CultureInfo.InvariantCulture)),
                        new XAttribute("y", (control.Y + 2 - font.Metrics.Ascent + row * spacing).ToString(CultureInfo.InvariantCulture)),
                        new XAttribute("font-size", font.Size.ToString(CultureInfo.InvariantCulture)),
                        new XAttribute("fill", color), new XAttribute("data-full-label", variant.Text),
                        columns[column][row]));
            }
        }
        private static float AuthoredFontSize(XElement label, float fallback, TypographyVisualConfig typo) =>
            label.Attribute("data-ipia-text-layout") is not null &&
            float.TryParse(label.Attribute("font-size")?.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var size) &&
            float.IsFinite(size) && size >= typo.CalloutMinSize && size <= typo.CalloutMaxSize ? size : fallback;
        private static void ValidateGlyphs(KneeboardComposite page, string footer, TypographyVisualConfig typo)
        {
            using var font = new SKFont(PinnedFontCatalog.BoldFor(typo), typo.CalloutFallbackSize);
            var values = new[] { page.Title, page.Kicker, footer }
                         .Concat(page.Legend.Select(x => x.Label))
                         .Concat(page.Labels.Values.SelectMany(x => x.Select(y => y.Text)))
                         .Concat(page.CategoryLabels.Values);
            foreach (var value in values)
                PinnedFontCatalog.EnsureSupportedGlyphs(font, value,
                    "Kneeboard text contains a glyph absent from the pinned font: " + value);
        }
        private static string GraphicWithoutDynamicText(string svg)
        {
            var source = XDocument.Parse(svg);
            foreach (var label in source.Descendants().Where(x => x.Name.LocalName == "text" &&
                        (x.Attribute("id")?.Value.StartsWith("lbl-", StringComparison.Ordinal) == true ||
                         x.Attribute("id")?.Value.StartsWith("meta-", StringComparison.Ordinal) == true)).ToArray())
                label.Remove();
            return source.ToString(SaveOptions.DisableFormatting);
        }
        private static void PaintLegend(SKCanvas canvas, IReadOnlyList<KneeboardModifierLegend> legend, KneeboardVisualConfig kb)
        {
            if (legend.Count == 0)
                return;
            var bounds = new SKRect(kb.LegendX, kb.LegendY, kb.LegendX + kb.LegendWidth, kb.LegendY + 36 + legend.Count * kb.LegendRowHeight);
            using (var background = new SKPaint { Color = SKColor.Parse(kb.LegendBackgroundColor) })
                canvas.DrawRoundRect(bounds, kb.LegendCornerRadius, kb.LegendCornerRadius, background);
            using (var border = new SKPaint
            {
                Color = SKColor.Parse(kb.LegendBorderColor),
                Style = SKPaintStyle.Stroke,
                StrokeWidth = 1.5f
            })
                canvas.DrawRoundRect(bounds, kb.LegendCornerRadius, kb.LegendCornerRadius, border);
            for (var i = 0; i < legend.Count; i++)
                using (var swatch = new SKPaint { Color = SKColor.Parse(legend[i].Color) })
                    canvas.DrawRoundRect(new SKRect(kb.LegendX + 12, kb.LegendY + 32 + i * kb.LegendRowHeight,
                        kb.LegendX + 26, kb.LegendY + 46 + i * kb.LegendRowHeight), 2, 2, swatch);
        }
        private static void PaintPageText(SKCanvas canvas, KneeboardComposite page, string footer, HeimdallVisualConfig config)
        {
            var kb = config.Kneeboard;
            var typo = config.Typography;
            var typeface = PinnedFontCatalog.BoldFor(typo);
            Write(page.Title, 54, 80, typo.KneeboardTitleSize, SKColor.Parse(kb.TitleColor));
            Write(page.Kicker, 56, 126, typo.KneeboardKickerSize, SKColor.Parse(kb.KickerColor));
            if (page.Legend.Count > 0)
            {
                Write("SHIFT / MODIFIER", kb.LegendX + 12, kb.LegendY + 22, typo.KneeboardLegendHeadingSize, SKColor.Parse(kb.LegendHeadingColor));
                for (var i = 0; i < page.Legend.Count; i++)
                    Write(page.Legend[i].Label, kb.LegendX + 34, kb.LegendY + 44 + i * kb.LegendRowHeight,
                        LegendFontSize(page.Legend[i].Label, typo), SKColor.Parse(kb.LegendItemColor));
            }
            if (footer.Length > 0)
                Write(footer, 54, 1570, typo.KneeboardFooterSize, SKColor.Parse(kb.FooterColor));
            void Write(string value, float x, float y, float size, SKColor color)
            {
                using var font = new SKFont(typeface, size);
                PinnedFontCatalog.EnsureSupportedGlyphs(font, value,
                    "Kneeboard text contains a glyph absent from the pinned font: " + value);
                using var paint = new SKPaint { IsAntialias = true, Color = color };
                canvas.DrawText(value, x, y, SKTextAlign.Left, font, paint);
            }
        }
        private static void PaintLabels(SKCanvas canvas, string svg, KneeboardComposite page, TypographyVisualConfig typo)
        {
            var source = XDocument.Parse(svg);
            var typeface = PinnedFontCatalog.BoldFor(typo);
            foreach (var control in page.Labels.Keys)
            {
                var label = source.Descendants().FirstOrDefault(x => x.Attribute("id")?.Value == "lbl-" + control);
                if (label is not null && label.Value.Length > 0)
                    PaintText(label, "callout");
            }
            foreach (var name in page.CategoryLabels.Keys)
            {
                var label = source.Descendants().FirstOrDefault(x => x.Attribute("id")?.Value == "meta-" + name);
                if (label is not null && label.Value.Length > 0)
                    PaintText(label, "category");
            }

            void PaintText(XElement label, string kind)
            {
                var x = Position(label, "x", kind);
                var y = Position(label, "y", kind);
                var alignment = label.Attribute("text-anchor")?.Value switch
                {
                    "middle" => SKTextAlign.Center,
                    "end" => SKTextAlign.Right,
                    _ => SKTextAlign.Left
                };
                var spans = label.Elements().Where(element => element.Name.LocalName == "tspan").ToArray();
                if (spans.Length == 0)
                {
                    Draw(label.Value, x, y, Size(label, typo.CalloutFallbackSize),
                         label.Attribute("fill")?.Value ?? "#ffffff");
                    return;
                }
                foreach (var span in spans)
                {
                    x = span.Attribute("x") is null ? x : Position(span, "x", kind);
                    y = span.Attribute("y") is not null ? Position(span, "y", kind) : y + Position(span, "dy", kind);
                    Draw(span.Value, x, y, Size(span, typo.CalloutFallbackSize),
                         span.Attribute("fill")?.Value ?? label.Attribute("fill")?.Value ?? "#ffffff");
                }

                void Draw(string value, float textX, float textY, float size, string color)
                {
                    using var font = new SKFont(typeface, size);
                    PinnedFontCatalog.EnsureSupportedGlyphs(font, value,
                        "Kneeboard text contains a glyph absent from the pinned font: " + value);
                    using var paint = new SKPaint
                    {
                        IsAntialias = true,
                        Color = SKColor.TryParse(color, out var parsed)
                                                                ? parsed : SKColors.White
                    };
                    canvas.DrawText(value, textX, textY, alignment, font, paint);
                }
            }
            static float Position(XElement element, string attribute, string kind) =>
                float.TryParse(element.Attribute(attribute)?.Value, NumberStyles.Float,
                               CultureInfo.InvariantCulture, out var position)
                    ? position
                    : throw new InvalidDataException("Authored " + kind + " has no usable " + attribute + " position.");
            static float Size(XElement element, float fallback) =>
                float.TryParse(element.Attribute("font-size")?.Value, NumberStyles.Float,
                               CultureInfo.InvariantCulture, out var size) && size > 0 ? size : fallback;
        }
        private static List<string> WrapLabel(string value, int max = 18)
        {
            var words = value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            var lines = new List<string>();
            foreach (var word in words)
            {
                if (lines.Count == 0 || lines[^1].Length + 1 + word.Length > max)
                    lines.Add(word);
                else
                    lines[^1] += " " + word;
            }
            if (lines.Count <= 2)
                return lines.Count == 0 ? [""] : lines;
            var tail = string.Join(" ", lines.Skip(1));
            return [lines[0], tail[..Math.Min(max - 3, tail.Length)].TrimEnd() + "..."];
        }
        private static string BuildLegend(IReadOnlyList<KneeboardModifierLegend> legend, HeimdallVisualConfig config)
        {
            if (legend.Count == 0)
                return "";
            var kb = config.Kneeboard;
            var typo = config.Typography;
            var result = new StringBuilder();
            var height = 36 + legend.Count * kb.LegendRowHeight;
            result.Append(
                CultureInfo.InvariantCulture,
                $"<g data-modifier-legend=\"true\"><rect x=\"{kb.LegendX}\" y=\"{kb.LegendY}\" width=\"{kb.LegendWidth}\" height=\"{height}\" rx=\"{kb.LegendCornerRadius}\" fill=\"{Escape(kb.LegendBackgroundColor)}\" stroke=\"{Escape(kb.LegendBorderColor)}\" stroke-width=\"1.5\"/><text x=\"{kb.LegendX + 12}\" y=\"{kb.LegendY + 22}\" font-family=\"Arial,sans-serif\" font-size=\"{typo.KneeboardLegendHeadingSize}\" font-weight=\"700\" fill=\"{Escape(kb.LegendHeadingColor)}\">SHIFT / MODIFIER</text>");
            for (var i = 0; i < legend.Count; i++)
            {
                var y = kb.LegendY + 32 + i * kb.LegendRowHeight;
                result.Append(
                    CultureInfo.InvariantCulture,
                    $"<rect x=\"{kb.LegendX + 12}\" y=\"{y}\" width=\"14\" height=\"14\" rx=\"2\" fill=\"{Escape(legend[i].Color)}\"/>");
                result.Append(
                    CultureInfo.InvariantCulture,
                    $"<text x=\"{kb.LegendX + 34}\" y=\"{y + 12}\" font-family=\"Arial,sans-serif\" font-size=\"{LegendFontSize(legend[i].Label, typo)}\" fill=\"{Escape(kb.LegendItemColor)}\">{Escape(legend[i].Label)}</text>");
            }
            return result.Append("</g>").ToString();
        }
        private static float LegendFontSize(string value, TypographyVisualConfig typo)
        {
            using var font = new SKFont(PinnedFontCatalog.BoldFor(typo), typo.KneeboardLegendItemSize);
            var width = font.MeasureText(value);
            return width > 1040 ? typo.KneeboardLegendItemSize * 1040 / width : typo.KneeboardLegendItemSize;
        }
        private static string Escape(string value) => SecurityElement.Escape(value) ?? "";
        private static void ApplyControlFontOverride(XElement label, HardwareGraphicControl labelArea, bool stacked,
            SKTypeface typeface, ControlReadabilityOverride controlOverride)
        {
            if (controlOverride.FontSize is null && controlOverride.MinFontSize is null) return;
            float? appliedSize = null;
            foreach (var element in label.DescendantsAndSelf().Where(x => x.Name.LocalName is "text" or "tspan"))
            {
                if (controlOverride.FontSize is { } explicitSize)
                {
                    element.SetAttributeValue("font-size", explicitSize.ToString(CultureInfo.InvariantCulture));
                    appliedSize = explicitSize;
                    continue;
                }
                if (controlOverride.MinFontSize is { } floor &&
                    float.TryParse(element.Attribute("font-size")?.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var current) &&
                    current < floor)
                {
                    element.SetAttributeValue("font-size", floor.ToString(CultureInfo.InvariantCulture));
                    appliedSize = floor;
                }
            }
            if (appliedSize is not { } effectiveSize) return;
            var spans = label.Elements().Where(x => x.Name.LocalName == "tspan").ToArray();
            if (spans.Length <= 1) return;
            using var font = new SKFont(typeface, effectiveSize);
            var spacing = font.Metrics.Descent - font.Metrics.Ascent;
            if (stacked)
            {
                ReflowStackedSpans(spans, labelArea.Y + 2 - font.Metrics.Ascent, spacing);
                return;
            }
            var y = labelArea.Y + labelArea.Height / 2 - (font.Metrics.Ascent + font.Metrics.Descent) / 2;
            label.SetAttributeValue("y", y.ToString(CultureInfo.InvariantCulture));
            for (var i = 0; i < spans.Length; i++)
                spans[i].SetAttributeValue("dy", (i == 0 ? -(spans.Length - 1) * spacing / 2 : spacing).ToString(CultureInfo.InvariantCulture));
        }
        private static void ReflowStackedSpans(XElement[] spans, double topBaseline, float spacing)
        {
            string? currentColumnX = null;
            var row = 0;
            foreach (var span in spans)
            {
                var colX = span.Attribute("x")?.Value;
                if (!string.Equals(colX, currentColumnX, StringComparison.Ordinal))
                {
                    currentColumnX = colX;
                    row = 0;
                }
                span.SetAttributeValue("y", (topBaseline + row * spacing).ToString(CultureInfo.InvariantCulture));
                row++;
            }
        }
        private static string AppendPart(string kicker, string part) =>
            string.IsNullOrWhiteSpace(kicker) ? part : kicker + " · " + part;
        private static (SKRect First, SKRect Second) SplitViewports(float width, float height, KneeboardVisualConfig kb)
        {
            var leftRight = kb.SplitMode == "LeftRight" ||
                (kb.SplitMode == "AutoSplit" && width / height >= kb.SplitLandscapeAspectRatio);
            if (leftRight)
            {
                var half = 0.5f + kb.SplitLeftRightOverlap / 2f;
                return (new SKRect(0, 0, width * half, height), new SKRect(width * (1f - half), 0, width, height));
            }
            var vertical = 0.5f + kb.SplitTopBottomOverlap;
            return (new SKRect(0, 0, width, height * vertical), new SKRect(0, height * (1f - vertical), width, height));
        }
        private static byte[] RenderViewport(SKImage deviceImage, string deviceSvg, UiLayerDiagram diagram,
            KneeboardComposite page, string footer, bool transparent, HeimdallVisualConfig config, SKRect viewport)
        {
            var kb = config.Kneeboard;
            using var surface = SKSurface.Create(new SKImageInfo(kb.CanvasWidth, kb.CanvasHeight)) ??
                                throw new InvalidDataException("Could not allocate kneeboard surface.");
            var canvas = surface.Canvas;
            canvas.Clear(transparent ? SKColors.Transparent : SKColor.Parse(kb.BackgroundColor));
            using (var stripe = new SKPaint { Color = SKColor.Parse("#46d8ff") })
                canvas.DrawRect(0, 0, kb.CanvasWidth, 16, stripe);
            var areaHeight = page.Legend.Count > 0 ? 1170f : 1350f;
            var scale = Math.Min(1130f / viewport.Width, areaHeight / viewport.Height);
            var fittedWidth = viewport.Width * scale;
            var fittedHeight = viewport.Height * scale;
            var bounds = new SKRect(35 + (1130 - fittedWidth) / 2, 155 + (areaHeight - fittedHeight) / 2,
                                    35 + (1130 + fittedWidth) / 2, 155 + (areaHeight + fittedHeight) / 2);
            var imgScaleX = deviceImage.Width / (float)diagram.Width;
            var imgScaleY = deviceImage.Height / (float)diagram.Height;
            var srcRect = new SKRect(viewport.Left * imgScaleX, viewport.Top * imgScaleY,
                                     viewport.Right * imgScaleX, viewport.Bottom * imgScaleY);
            canvas.DrawImage(deviceImage, srcRect, bounds, new SKSamplingOptions(SKFilterMode.Linear));
            PaintLegend(canvas, page.Legend, kb);
            PaintPageText(canvas, page, footer, config);
            canvas.Save();
            canvas.ClipRect(bounds);
            canvas.Translate(bounds.Left - viewport.Left * scale, bounds.Top - viewport.Top * scale);
            canvas.Scale(scale, scale);
            PaintLabels(canvas, deviceSvg, page, config.Typography);
            canvas.Restore();
            using var image = surface.Snapshot();
            using var png = image.Encode(SKEncodedImageFormat.Png, 100);
            return png.ToArray();
        }
        #endregion END private helpers
    }
}
