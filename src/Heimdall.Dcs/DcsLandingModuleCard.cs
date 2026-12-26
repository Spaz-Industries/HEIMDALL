using System.Globalization;

namespace Heimdall.Dcs
{
    /// <summary>Presentation model for a single aircraft module card on the DCS landing dashboard.</summary>
    /// <param name="ModuleId">Persisted module workspace identifier.</param>
    /// <param name="DisplayName">Human-readable aircraft display name.</param>
    /// <param name="DcsId">DCS aircraft folder identifier (for example, <c>FA-18C_hornet</c>).</param>
    /// <param name="IsDeployed">True when this aircraft module is currently deployed to Saved Games.</param>
    /// <param name="IsClearing">True when a previous clear operation for this module did not finish.</param>
    /// <param name="KneeboardCount">Number of authored or bundled kneeboard pages in this module.</param>
    /// <param name="Controllers">Physical controllers referenced by this module's profiles.</param>
    public sealed record DcsLandingModuleCard(
        Guid ModuleId,
        string DisplayName,
        string DcsId,
        bool IsDeployed,
        bool IsClearing,
        int KneeboardCount,
        IReadOnlyList<DcsLandingControllerPill> Controllers)
    {
        #region BEGIN Public
        /// <summary>Gets the number of module controllers currently connected.</summary>
        public int ConnectedControllerCount => Controllers.Count(c => c.State != DcsLandingControllerState.Disconnected);

        /// <summary>Gets the total number of physical controllers configured for this module.</summary>
        public int TotalControllerCount => Controllers.Count;

        /// <summary>Gets the concise status pill text for the card header.</summary>
        public string StatusBadgeText => IsClearing ? "Clearing…" : IsDeployed ? "Deployed" : "Saved";

        /// <summary>Gets the compact footer summary showing connected controller ratio and kneeboard count.</summary>
        public string FooterSummary
        {
            get
            {
                var controllerPart = TotalControllerCount == 0
                    ? "No physical controllers"
                    : string.Create(CultureInfo.InvariantCulture, $"{ConnectedControllerCount}/{TotalControllerCount} connected");
                var kneeboardWord = KneeboardCount == 1 ? "kneeboard" : "kneeboards";
                return string.Create(CultureInfo.InvariantCulture, $"{controllerPart} · {KneeboardCount} {kneeboardWord}");
            }
        }
        #endregion END Public
    }
}
