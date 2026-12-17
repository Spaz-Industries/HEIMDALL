using System.Collections.Concurrent;
using Heimdall.Application.VisualConfig;
using SkiaSharp;
using Svg.Skia.TypefaceProviders;

namespace Heimdall.Rendering
{
    /// <summary>Provides cached pinned rendering fonts, SVG typeface providers and glyph-support verification from declarative typography config.</summary>
    internal static class PinnedFontCatalog
    {
        private static readonly ConcurrentDictionary<string, SKTypeface> Typefaces = new(StringComparer.Ordinal);

        internal static SKTypeface Bold => BoldFor(HeimdallVisualConfigLoader.LoadBuiltIn().Typography);
        internal static SKTypeface Regular => RegularFor(HeimdallVisualConfigLoader.LoadBuiltIn().Typography);

        internal static SKTypeface BoldFor(TypographyVisualConfig typography) =>
            Typefaces.GetOrAdd(typography.BoldFontResource, LoadTypeface);

        internal static SKTypeface RegularFor(TypographyVisualConfig typography) =>
            Typefaces.GetOrAdd(typography.RegularFontResource, LoadTypeface);

        internal static bool HasUnsupportedGlyph(SKFont font, string text) =>
            font.GetGlyphs(text).Any(glyph => glyph == 0);

        internal static void EnsureSupportedGlyphs(SKFont font, string text, string errorMessage)
        {
            if (HasUnsupportedGlyph(font, text))
                throw new InvalidDataException(errorMessage);
        }

        internal static CustomTypefaceProvider CreateSvgRegularProvider(TypographyVisualConfig? typography = null)
        {
            var resolved = typography ?? HeimdallVisualConfigLoader.LoadBuiltIn().Typography;
            return CreateSvgProvider(resolved.RegularFontResource, resolved.SvgFamilyAliases);
        }

        internal static CustomTypefaceProvider CreateSvgBoldProvider(TypographyVisualConfig? typography = null)
        {
            var resolved = typography ?? HeimdallVisualConfigLoader.LoadBuiltIn().Typography;
            return CreateSvgProvider(resolved.BoldFontResource, resolved.SvgFamilyAliases);
        }

        private static SKTypeface LoadTypeface(string resource)
        {
            using var stream = typeof(PinnedFontCatalog).Assembly.GetManifestResourceStream(resource)
                ?? throw new InvalidDataException("The pinned font is missing.");
            return SKTypeface.FromStream(stream)
                ?? throw new InvalidDataException("The pinned font is invalid.");
        }

        private static CustomTypefaceProvider CreateSvgProvider(string resource, IReadOnlyList<string> aliases)
        {
            using var stream = typeof(PinnedFontCatalog).Assembly.GetManifestResourceStream(resource)
                ?? throw new InvalidDataException("The pinned font is missing.");
            var provider = new CustomTypefaceProvider(stream);
            if (provider.Typeface is null)
            {
                provider.Dispose();
                throw new InvalidDataException("The pinned font could not be loaded.");
            }
            foreach (var alias in aliases)
                provider.FamilyAliases.Add(alias);
            return provider;
        }
    }
}
