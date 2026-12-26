namespace Heimdall.Dcs
{
    /// <summary>Represents the high-level health and sync status of the singular Global DCS UI Layer card.</summary>
    public enum DcsLandingUiLayerStatus
    {
        /// <summary>No UI Layer deployment is currently active.</summary>
        NotSynced,

        /// <summary>The deployed UI Layer matches the currently connected hardware rig.</summary>
        Synced,

        /// <summary>Connected hardware or deployed modules changed since the last UI Layer sync.</summary>
        NeedsSync,

        /// <summary>Two or more connected controllers declare conflicting UI Layer modifiers or bindings.</summary>
        Conflict,

        /// <summary>A previous UI Layer clear operation did not finish and requires retry.</summary>
        Clearing
    }
}
