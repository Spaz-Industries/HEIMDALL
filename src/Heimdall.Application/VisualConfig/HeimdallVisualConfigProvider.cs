using Heimdall.Application.Interfaces;

namespace Heimdall.Application.VisualConfig
{
    /// <summary>Thread-safe provider owning the active immutable visual and rendering configuration with coherent, non-reentrant-safe notification ordering.</summary>
    public sealed class HeimdallVisualConfigProvider : IHeimdallVisualConfigProvider
    {
        private readonly Lock _sync = new();
        private readonly HeimdallVisualConfig _baseline;
        private HeimdallVisualConfig _current;
        private long _version;
        private long _lastNotifiedVersion;
        private bool _notifying;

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
            CommitAndNotify(updated);
            return updated;
        }

        /// <inheritdoc/>
        public HeimdallVisualConfig Reset()
        {
            CommitAndNotify(_baseline);
            return _baseline;
        }
        #endregion END Public

        #region BEGIN private helpers
        private void CommitAndNotify(HeimdallVisualConfig next)
        {
            lock (_sync)
            {
                _current = next;
                _version++;
                if (_notifying) return;
                _notifying = true;
            }

            try
            {
                while (true)
                {
                    HeimdallVisualConfig snapshot;
                    lock (_sync)
                    {
                        if (_lastNotifiedVersion == _version)
                        {
                            _notifying = false;
                            return;
                        }
                        snapshot = _current;
                        _lastNotifiedVersion = _version;
                    }
                    Changed?.Invoke(this, snapshot);
                }
            }
            catch
            {
                lock (_sync) _notifying = false;
                throw;
            }
        }
        #endregion END private helpers
    }
}
