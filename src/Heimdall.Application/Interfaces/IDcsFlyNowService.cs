namespace Heimdall.Application.Interfaces
{
    /// <summary>Manages deployed DCS module footprints and the global DCS UI Layer with durable recovery.</summary>
    public interface IDcsFlyNowService
    {
        #region BEGIN Public
        /// <summary>Recovers interrupted copies and returns the persisted active deployment.</summary>
        Task<DcsFlyNowDeployment?> GetActiveAsync(CancellationToken ct = default);
        /// <summary>Recovers interrupted copies and returns the complete two-layer deployment state.</summary>
        Task<DcsFlyNowState> GetStateAsync(CancellationToken ct = default);
        /// <summary>Deploys the selected module while enforcing the legacy single active module rule.</summary>
        Task<DcsFlyNowDeployment> DeployAsync(Guid moduleId, string destination, CancellationToken ct = default);
        /// <summary>Deploys only the selected aircraft module's isolated input and kneeboard files without altering other modules or the global UI Layer.</summary>
        Task<DcsFlyNowState> DeployModuleAsync(Guid moduleId, string destination, CancellationToken ct = default);
        /// <summary>Deletes only the recorded files for one deployed aircraft module, leaving other modules and the UI Layer intact.</summary>
        Task<DcsFlyNowState> ClearModuleAsync(Guid moduleId, CancellationToken ct = default);
        /// <summary>Atomically replaces the global <c>Config/Input/UiLayer/</c> files without altering deployed aircraft modules.</summary>
        Task<DcsFlyNowState> DeployUiLayerAsync(Guid? sourceModuleId, string label, string destination, IReadOnlyDictionary<string, byte[]> files, CancellationToken ct = default);
        /// <summary>Deletes only the recorded global <c>Config/Input/UiLayer/</c> files without altering deployed aircraft modules.</summary>
        Task<DcsFlyNowState> ClearUiLayerAsync(CancellationToken ct = default);
        /// <summary>Deletes all recorded copied files across every deployed module and UI Layer.</summary>
        Task ClearAsync(CancellationToken ct = default);
        #endregion END Public
    }
}
