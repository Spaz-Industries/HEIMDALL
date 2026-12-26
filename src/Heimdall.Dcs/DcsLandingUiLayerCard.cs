namespace Heimdall.Dcs
{
    /// <summary>Presentation model for the singular Global DCS UI Layer card on the DCS landing dashboard.</summary>
    /// <param name="Status">Current sync, drift, conflict, or clearing status.</param>
    /// <param name="StatusBadgeText">Short badge label displayed next to the card title.</param>
    /// <param name="SummaryText">Single-line Mode A health, omission, or conflict summary.</param>
    /// <param name="IsDeployed">True when a UI Layer footprint is currently active in Saved Games.</param>
    /// <param name="CanSync">True when the user can trigger Sync UI Layer right now.</param>
    /// <param name="CanClear">True when the user can clear the active UI Layer right now.</param>
    /// <param name="Controllers">Unique controllers across deployed modules contributing to the UI Layer.</param>
    public sealed record DcsLandingUiLayerCard(
        DcsLandingUiLayerStatus Status,
        string StatusBadgeText,
        string SummaryText,
        bool IsDeployed,
        bool CanSync,
        bool CanClear,
        IReadOnlyList<DcsLandingControllerPill> Controllers);
}
