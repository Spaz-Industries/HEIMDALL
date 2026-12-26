namespace Heimdall.Dcs
{
    /// <summary>Compact controller status chip displayed on a DCS module card or the global UI Layer card.</summary>
    /// <param name="DisplayName">Human-readable controller name derived from its DCS profile filename.</param>
    /// <param name="PhysicalGuid">DirectInput physical instance GUID for live connection matching.</param>
    /// <param name="State">Connection or conflict state for this controller.</param>
    /// <param name="IsOmittedFromUiLayer">True when this pill is on the UI Layer card and omitted due to being disconnected.</param>
    public sealed record DcsLandingControllerPill(
        string DisplayName,
        Guid PhysicalGuid,
        DcsLandingControllerState State,
        bool IsOmittedFromUiLayer = false)
    {
        #region BEGIN Public
        /// <summary>Gets the concise label displayed inside the pill.</summary>
        public string BadgeLabel => State switch
        {
            DcsLandingControllerState.Conflict => $"{DisplayName} (conflict)",
            DcsLandingControllerState.Disconnected when IsOmittedFromUiLayer => $"{DisplayName} · omitted",
            _ => DisplayName
        };
        #endregion END Public
    }
}
