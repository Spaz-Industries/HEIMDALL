namespace Heimdall.Dcs
{
    /// <summary>Complete state snapshot for the DCS landing page card dashboard.</summary>
    /// <param name="Destination">Configured DCS Saved Games destination path, or empty when unset.</param>
    /// <param name="UiLayer">Singular global DCS UI Layer hero card state.</param>
    /// <param name="Modules">Ordered list of saved aircraft module cards.</param>
    public sealed record DcsLandingDashboardState(
        string Destination,
        DcsLandingUiLayerCard UiLayer,
        IReadOnlyList<DcsLandingModuleCard> Modules)
    {
        #region BEGIN Public
        /// <summary>Gets the count of currently deployed aircraft modules.</summary>
        public int DeployedCount => Modules.Count(m => m.IsDeployed);

        /// <summary>Gets the total number of saved aircraft modules.</summary>
        public int TotalModuleCount => Modules.Count;

        /// <summary>Gets whether any aircraft module or the global UI Layer is currently deployed.</summary>
        public bool HasAnyDeployment => DeployedCount > 0 || UiLayer.IsDeployed;
        #endregion END Public
    }
}
