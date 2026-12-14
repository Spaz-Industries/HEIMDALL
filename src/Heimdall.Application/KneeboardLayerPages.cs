namespace Heimdall.Application
{
    /// <summary>Shares the optional scope/modifier page split across illustrated and generic reference layouts.</summary>
    public static class KneeboardLayerPages
    {
        #region BEGIN Public
        /// <summary>Partitions current functions without changing assignments, colors or physical control identities.</summary>
        public static IReadOnlyList<KneeboardComposite> Split(KneeboardComposite page)
        {
            ArgumentNullException.ThrowIfNull(page);
            var typography = page.Typography ?? KneeboardTypography.Default;
            var groups = page.Labels.Values.SelectMany(x => x).Select(x => (x.Scope, x.ModifierChord)).Distinct().ToArray();
            if (!typography.SeparateLayers || groups.Length < 2) return [page];
            return groups.OrderBy(x => x.Scope).ThenBy(x => x.ModifierChord, StringComparer.Ordinal).Select(group => page with
            {
                Kicker = page.Kicker + " / " + group.Scope + " / " + (group.ModifierChord.Length == 0 ? "Base" : group.ModifierChord),
                Labels = page.Labels.ToDictionary(x => x.Key,
                    x => (IReadOnlyList<KneeboardLabelVariant>)x.Value.Where(v => v.Scope == group.Scope && v.ModifierChord == group.ModifierChord).ToArray())
            }).ToArray();
        }
        #endregion END Public
    }
}
