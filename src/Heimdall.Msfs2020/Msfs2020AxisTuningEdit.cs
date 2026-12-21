using Heimdall.Application.Interfaces;
using Heimdall.Domain.MultiSim;

namespace Heimdall.Msfs2020
{
    /// <summary>Adapter-owned MSFS 2020 axis-curve edit staged through <see cref="Heimdall.Application.Games.GameProfileSession.ApplyNativeEdit"/>.</summary>
    public sealed class Msfs2020AxisTuningEdit : ISimNativeEdit
    {
        private readonly Msfs2020ProfileBackend _backend;
        private readonly Msfs2020AxisTuning _tuning;

        #region BEGIN Public
        /// <summary>Creates a native edit updating or adding one MSFS 2020 axis curve.</summary>
        public Msfs2020AxisTuningEdit(Msfs2020ProfileBackend backend, Msfs2020AxisTuning tuning)
        {
            ArgumentNullException.ThrowIfNull(backend);
            ArgumentNullException.ThrowIfNull(tuning);
            _backend = backend;
            _tuning = tuning;
        }

        /// <inheritdoc/>
        public string BackendId => _backend.SimId;

        /// <inheritdoc/>
        public ProfileDocument Apply(ProfileDocument profile) => _backend.SetAxisTuning(profile, _tuning);
        #endregion END Public
    }
}
