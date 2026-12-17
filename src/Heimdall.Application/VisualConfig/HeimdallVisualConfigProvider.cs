using Heimdall.Application.Interfaces;

namespace Heimdall.Application.VisualConfig
{
    /// <summary>Thread-safe provider owning the active immutable visual and rendering configuration.</summary>
    public sealed class HeimdallVisualConfigProvider : IHeimdallVisualConfigProvider
    {
        private readonly Lock _sync = new();
        private readonly HeimdallVisualConfig _baseline;
        private HeimdallVisualConfig _current;

        /// <summary>Creates a provider initialized from the validated built-in visual configuration.</summary>
        public HeimdallVisualConfigProvider() : this(HeimdallVisualConfigLoader.LoadBuiltIn()) { }

        /// <summary>Creates a provider initialized from an explicit validated baseline configuration.</summary>
        public HeimdallVisualConfigProvider(HeimdallVisualConfig baseline)
        {
            HeimdallVisualConfigLoader.Validate(baseline);
            _baseline = baseline;
            _current = baseline;
        }

        #region BEGIN Public
        /// <inheritdoc/>
        public HeimdallVisualConfig Current
        {
            get { lock (_sync) return _current; }
        }

        /// <inheritdoc/>
        public event EventHandler<HeimdallVisualConfig>? Changed;

        /// <inheritdoc/>
        public HeimdallVisualConfig ApplyOverrideJson(string overrideJson)
        {
            var updated = HeimdallVisualConfigLoader.ParseAndApplyOverride(_baseline, overrideJson);
            lock (_sync) _current = updated;
            Changed?.Invoke(this, updated);
            return updated;
        }

        /// <inheritdoc/>
        public HeimdallVisualConfig Reset()
        {
            lock (_sync) _current = _baseline;
            Changed?.Invoke(this, _baseline);
            return _baseline;
        }
        #endregion END Public
    }
}
