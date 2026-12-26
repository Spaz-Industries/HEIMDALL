namespace Heimdall.Application
{
    /// <summary>Two-layer Fly Now! deployment state separating installed aircraft modules from the global DCS UI Layer.</summary>
    /// <param name="Destination">Active DCS Saved Games instance folder shared by deployed entries, or null when empty.</param>
    /// <param name="Modules">Independently deployed aircraft module footprints.</param>
    /// <param name="ActiveUiLayer">Optional global <c>Config/Input/UiLayer/</c> deployment.</param>
    public sealed record DcsFlyNowState(
        string? Destination,
        IReadOnlyList<DcsFlyNowDeployment> Modules,
        DcsFlyNowUiLayerDeployment? ActiveUiLayer)
    {
        #region BEGIN Public
        /// <summary>Gets an empty deployment state with no installed modules or active UI Layer.</summary>
        public static DcsFlyNowState Empty { get; } = new(null, [], null);

        /// <summary>Gets whether no aircraft modules and no UI Layer are currently deployed.</summary>
        public bool IsEmpty => Modules.Count == 0 && ActiveUiLayer is null;
        #endregion END Public
    }
}
