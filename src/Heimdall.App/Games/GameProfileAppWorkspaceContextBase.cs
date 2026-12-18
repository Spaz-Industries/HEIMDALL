using Heimdall.Application.Games;
using Heimdall.Application.Interfaces;
using System.Windows.Threading;

namespace Heimdall.App.Games
{
    /// <summary>Shares WPF dispatcher scheduling, shared workspace services, and connected-controller readiness across store-backed sim contexts.</summary>
    internal abstract class GameProfileAppWorkspaceContextBase(GameWorkspaceServices services, IWorkspaceScheduler? scheduler = null)
        : GameProfileWorkspaceContextBase(scheduler ?? new DispatcherWorkspaceScheduler(Dispatcher.CurrentDispatcher))
    {
        #region BEGIN Public
        internal GameWorkspaceServices Services { get; } = services;
        #endregion END Public

        /// <summary>Reports whether the currently selected controller lacks a ready connected physical device.</summary>
        protected bool IsSelectedControllerUnavailable => Services.Inventory is not null &&
            State.Selection.ControllerId is { } id &&
            !GameInputReadiness.Ready(Session?.HardwarePin(id), Services.CurrentDevices);

        /// <inheritdoc/>
        protected override bool SelectionReadOnly => IsSelectedControllerUnavailable;
    }
}
