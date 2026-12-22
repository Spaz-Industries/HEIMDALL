using Heimdall.Application.Interfaces;
using Heimdall.Domain.MultiSim;

namespace Heimdall.Msfs2020
{
    /// <summary>Adapter-owned MSFS 2020 binding mutation staged through <see cref="Heimdall.Application.Games.GameProfileSession.ApplyNativeEdit"/>.</summary>
    public sealed class Msfs2020NativeEdit : ISimNativeEdit
    {
        private readonly Msfs2020ProfileBackend _backend;
        private readonly string _contextName;
        private readonly string _actionName;
        private readonly string _slot;
        private readonly IReadOnlyList<Msfs2020BindingKey>? _keys;
        private readonly int _flag;
        private readonly string? _logicalDeviceId;

        #region BEGIN Public
        /// <summary>Creates an edit that rebinds or clears one MSFS 2020 action slot.</summary>
        public Msfs2020NativeEdit(
            Msfs2020ProfileBackend backend,
            string contextName,
            string actionName,
            string slot,
            IReadOnlyList<Msfs2020BindingKey>? keys = null,
            int flag = 2,
            string? logicalDeviceId = null)
        {
            ArgumentNullException.ThrowIfNull(backend);
            ArgumentException.ThrowIfNullOrWhiteSpace(contextName);
            ArgumentException.ThrowIfNullOrWhiteSpace(actionName);
            ArgumentException.ThrowIfNullOrWhiteSpace(slot);
            _backend = backend;
            _contextName = contextName;
            _actionName = actionName;
            _slot = slot;
            _keys = keys;
            _flag = flag;
            _logicalDeviceId = logicalDeviceId;
        }

        /// <inheritdoc/>
        public string BackendId => _backend.SimId;

        /// <inheritdoc/>
        public ProfileDocument Apply(ProfileDocument profile) =>
            _keys is { Count: > 0 }
                ? _backend.RebindAction(profile, _contextName, _actionName, _slot, _keys, _flag, _logicalDeviceId)
                : _backend.ClearAction(profile, _contextName, _actionName, _slot, _logicalDeviceId);
        #endregion END Public
    }
}
