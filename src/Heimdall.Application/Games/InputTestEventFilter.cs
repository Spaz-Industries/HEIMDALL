namespace Heimdall.Application.Games
{
    /// <summary>Shared live input event filter reused by DCS and all other simulator workspaces.</summary>
    public static class InputTestEventFilter
    {
        #region BEGIN Public
        /// <summary>Returns whether <paramref name="entry"/> passes the transition and axis visibility filters.</summary>
        public static bool ShouldInclude(InputTestLogEntry entry, InputTestEventKind kind, bool showAxisValues)
        {
            ArgumentNullException.ThrowIfNull(entry);
            if (string.Equals(entry.Transition, "Position", StringComparison.Ordinal))
                return showAxisValues;
            return kind switch
            {
                InputTestEventKind.Press => string.Equals(entry.Transition, "Press", StringComparison.Ordinal),
                InputTestEventKind.Release => string.Equals(entry.Transition, "Release", StringComparison.Ordinal),
                _ => true
            };
        }

        /// <summary>Filters <paramref name="entries"/> in display order using the shared transition and axis rules.</summary>
        public static IReadOnlyList<InputTestLogEntry> Filter(IEnumerable<InputTestLogEntry> entries,
            InputTestEventKind kind, bool showAxisValues)
        {
            ArgumentNullException.ThrowIfNull(entries);
            return entries.Where(entry => ShouldInclude(entry, kind, showAxisValues)).ToArray();
        }
        #endregion END Public
    }
}
