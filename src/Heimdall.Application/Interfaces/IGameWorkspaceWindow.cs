using Heimdall.Application.Games;

namespace Heimdall.Application.Interfaces
{
    /// <summary>Common identity and cross-navigation contract implemented by every simulator workspace window.</summary>
    public interface IGameWorkspaceWindow
    {
        #region BEGIN Public
        /// <summary>Gets the registered simulator descriptor owned by this workspace window.</summary>
        SimulatorDescriptor Simulator { get; }
        /// <summary>Gets the user-facing simulator display name derived from <see cref="Simulator"/>.</summary>
        string GameName { get; }
        /// <summary>Gets the backend identifier of another simulator requested before this workspace closed, if any.</summary>
        string? RequestedGame { get; }
        #endregion END Public
    }
}
