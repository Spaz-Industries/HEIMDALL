namespace Heimdall.Application.Games
{
    /// <summary>Pure line filter for live DirectInput activity snapshots matching DCS's Events panel.</summary>
    public static class InputTestEventFilter
    {
        #region BEGIN Public
        /// <summary>Filters <paramref name="rawSnapshot"/> by <paramref name="kind"/> and optionally strips numeric axis values.</summary>
        public static string Filter(string rawSnapshot, InputTestEventKind kind, bool showAxisValues)
        {
            if (string.IsNullOrWhiteSpace(rawSnapshot)) return "";
            var output = new List<string>();
            foreach (var rawLine in rawSnapshot.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
            {
                var line = rawLine.TrimEnd();
                var isButton = IsButtonLine(line);
                var isAxis = !isButton && IsAxisLine(line);

                if (isButton && kind == InputTestEventKind.Axes) continue;
                if (isAxis && kind == InputTestEventKind.Buttons) continue;

                output.Add(isAxis && !showAxisValues ? StripAxisValue(line) : line);
            }
            return string.Join(Environment.NewLine, output);
        }
        #endregion END Public

        #region BEGIN private helpers
        private static bool IsButtonLine(string line) =>
            line.StartsWith("JOY_BTN", StringComparison.OrdinalIgnoreCase);

        private static bool IsAxisLine(string line) =>
            line.StartsWith("JOY_", StringComparison.OrdinalIgnoreCase)
            || line.Contains("· Axis", StringComparison.OrdinalIgnoreCase);

        private static string StripAxisValue(string line)
        {
            var marker = line.IndexOf("· Axis", StringComparison.OrdinalIgnoreCase);
            return marker >= 0 ? line[..(marker + "· Axis".Length)] : line;
        }
        #endregion END private helpers
    }
}
