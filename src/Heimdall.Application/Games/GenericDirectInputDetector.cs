namespace Heimdall.Application.Games
{
    /// <summary>Stateless detector that identifies the first newly activated button or moved axis between DirectInput samples.</summary>
    public static class GenericDirectInputDetector
    {
        private const double ButtonThreshold = 0.5;
        private const double AxisDeltaThreshold = 0.15;

        #region BEGIN Public
        /// <summary>Returns the canonical input key that transitioned to active or moved beyond threshold, or null if idle.</summary>
        public static string? DetectActivatedInput(
            IReadOnlyDictionary<string, double> baseline,
            IReadOnlyDictionary<string, double> current)
        {
            ArgumentNullException.ThrowIfNull(baseline);
            ArgumentNullException.ThrowIfNull(current);

            foreach (var (key, value) in current)
            {
                if (!IsButtonOrPov(key)) continue;
                var previous = baseline.GetValueOrDefault(key);
                if (value >= ButtonThreshold && previous < ButtonThreshold)
                    return key;
            }

            string? movedAxis = null;
            var maxDelta = AxisDeltaThreshold;
            foreach (var (key, value) in current)
            {
                if (IsButtonOrPov(key)) continue;
                if (!baseline.TryGetValue(key, out var previous)) continue;
                var delta = Math.Abs(value - previous);
                if (delta > maxDelta)
                {
                    maxDelta = delta;
                    movedAxis = key;
                }
            }
            return movedAxis;
        }
        #endregion END Public

        #region BEGIN private helpers
        private static bool IsButtonOrPov(string key) =>
            key.StartsWith("JOY_BTN", StringComparison.Ordinal);
        #endregion END private helpers
    }
}
