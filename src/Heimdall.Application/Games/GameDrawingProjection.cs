namespace Heimdall.Application.Games
{
    /// <summary>Assembles base-layer controller diagram composites from native per-control label projections.</summary>
    public static class GameDrawingProjection
    {
        #region BEGIN Public
        /// <summary>Builds a base-layer kneeboard composite by projecting distinct label texts for each control in <paramref name="diagram"/>.</summary>
        public static KneeboardComposite CreateComposite(
            string title,
            string subtitle,
            UiLayerDiagram diagram,
            Func<HardwareGraphicControl, IEnumerable<string>> labelsForControl,
            IReadOnlyDictionary<string, string>? categories = null)
        {
            ArgumentNullException.ThrowIfNull(diagram);
            ArgumentNullException.ThrowIfNull(labelsForControl);
            var labels = diagram.Controls.ToDictionary(
                control => control.Control,
                control => (IReadOnlyList<KneeboardLabelVariant>)labelsForControl(control)
                    .Distinct(StringComparer.Ordinal)
                    .Select(text => new KneeboardLabelVariant(text, KneeboardStateColors.Base, AssignmentLayer.Module, ""))
                    .ToArray(),
                StringComparer.Ordinal);
            return new KneeboardComposite(
                title,
                subtitle,
                labels,
                categories ?? new Dictionary<string, string>(StringComparer.Ordinal),
                []);
        }
        #endregion END Public
    }
}
