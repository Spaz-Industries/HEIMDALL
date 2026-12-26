namespace Heimdall.Dcs
{
    /// <summary>Represents the live hardware connection and conflict state of a controller pill on the DCS landing dashboard.</summary>
    public enum DcsLandingControllerState
    {
        /// <summary>The controller is currently connected and active.</summary>
        Connected,

        /// <summary>The controller is currently disconnected (and omitted from Mode A UI Layer sync).</summary>
        Disconnected,

        /// <summary>The controller is connected but participates in a UI Layer modifier or binding conflict.</summary>
        Conflict
    }
}
