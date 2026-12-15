using SkiaSharp;
using Svg.Skia;
using Svg.Skia.TypefaceProviders;

namespace Heimdall.Rendering
{
    /// <summary>Provides cached pinned rendering fonts, SVG typeface providers and glyph-support verification.</summary>
    internal static class PinnedFontCatalog
    {
        private const string BoldResource = "Heimdall.Rendering.Fonts.DejaVuSans-HEIMDALL.ttf";
        private const string RegularResource = "Heimdall.Rendering.Fonts.DejaVuSans-HEIMDALL-Regular.ttf";
        private static readonly Lazy<SKTypeface> BoldTypeface = new(() => LoadTypeface(BoldResource));
        private static readonly Lazy<SKTypeface> RegularTypeface = new(() => LoadTypeface(RegularResource));

        internal static SKTypeface Bold => BoldTypeface.Value;
        internal static SKTypeface Regular => RegularTypeface.Value;

        internal static bool HasUnsupportedGlyph(SKFont font, string text) =>
            font.GetGlyphs(text).Any(glyph => glyph == 0);

        internal static void EnsureSupportedGlyphs(SKFont font, string text, string errorMessage)
        {
            if (HasUnsupportedGlyph(font, text))
                throw new InvalidDataException(errorMessage);
        }

        internal static CustomTypefaceProvider CreateSvgRegularProvider() => CreateSvgProvider(RegularResource);
        internal static CustomTypefaceProvider CreateSvgBoldProvider() => CreateSvgProvider(BoldResource);

        private static SKTypeface LoadTypeface(string resource)
        {
            using var stream = typeof(PinnedFontCatalog).Assembly.GetManifestResourceStream(resource)
                ?? throw new InvalidDataException("The pinned font is missing.");
            return SKTypeface.FromStream(stream)
                ?? throw new InvalidDataException("The pinned font is invalid.");
        }

        private static CustomTypefaceProvider CreateSvgProvider(string resource)
        {
            using var stream = typeof(PinnedFontCatalog).Assembly.GetManifestResourceStream(resource)
                ?? throw new InvalidDataException("The pinned font is missing.");
            var provider = new CustomTypefaceProvider(stream);
            if (provider.Typeface is null)
            {
                provider.Dispose();
                throw new InvalidDataException("The pinned font could not be loaded.");
            }
            provider.FamilyAliases.Add("DejaVu Sans");
            provider.FamilyAliases.Add("Arial");
            provider.FamilyAliases.Add("sans-serif");
            return provider;
        }
    }
}
