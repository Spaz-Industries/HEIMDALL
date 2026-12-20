namespace Heimdall.Application.Interfaces
{
    /// <summary>Common cross-navigation contract implemented by every simulator workspace window.</summary>
    public interface IGameWorkspaceWindow
    {
        #region BEGIN Public
        /// <summary>Gets the backend identifier of another simulator requested before this workspace closed, if any.</summary>
        string? RequestedGame { get; }
        #endregion END Public
    }
}
