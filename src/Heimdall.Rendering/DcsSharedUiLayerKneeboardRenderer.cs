using Heimdall.Application;

namespace Heimdall.Rendering
{
    /// <summary>Renders independent shared-default device pages from a frozen module-neutral projection.</summary>
    public static class DcsSharedUiLayerKneeboardRenderer
    {
        #region BEGIN Public
        /// <summary>Renders every pinned shared joystick graphic with current UI assignments and modifier legends.</summary>
        /// <param name="projection">Portable shared output projection.</param>
        /// <returns>Independent PNG paths and bytes.</returns>
        public static IReadOnlyDictionary<string, byte[]> Generate(DcsEditorWorkspaceSnapshot projection)
        {
            var result = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
            foreach (var diagram in projection.Diagrams)
            {
                var page = DcsKneeboardDraftProjection.CreateCombined(projection, diagram, projection.Assignments, projection.Labels)
                    with { Kicker = "SHARED DEFAULT UI LAYER", Typography = KneeboardTypography.FromWorkspace(projection) };
                var pages = DeviceKneeboardPages.Render(diagram, page);
                for (var i = 0; i < pages.Count; i++)
                    result.Add("KNEEBOARD/UiLayer/" + diagram.ProfileId.ToString("N") +
                        (i == 0 ? "" : "-" + (i + 1).ToString("D3", System.Globalization.CultureInfo.InvariantCulture)) + ".png", pages[i]);
            }
            return result;
        }
        #endregion END Public
    }
}
