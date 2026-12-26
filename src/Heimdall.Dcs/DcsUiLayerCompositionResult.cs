namespace Heimdall.Dcs
{
    /// <summary>Deterministic result of hardware-aware DCS UI Layer composition.</summary>
    /// <param name="Files">Composed <c>Config/Input/UiLayer/</c> paths and UTF-8 Lua bytes ready for deployment.</param>
    /// <param name="IncludedDevices">Retained UI Layer profile paths (connected joysticks and system devices).</param>
    /// <param name="OmittedDevices">Omitted joystick profile paths belonging to disconnected controllers.</param>
    /// <param name="OmittedModifiers">Modifiers omitted because their owning controller is disconnected.</param>
    /// <param name="PrunedBindings">Bindings on connected devices transitively pruned because they depended on an omitted modifier.</param>
    /// <param name="Collisions">Connected-source conflicts that block deployment until resolved.</param>
    public sealed record DcsUiLayerCompositionResult(
        IReadOnlyDictionary<string, byte[]> Files,
        IReadOnlyList<string> IncludedDevices,
        IReadOnlyList<string> OmittedDevices,
        IReadOnlyList<DcsUiLayerOmittedModifier> OmittedModifiers,
        IReadOnlyList<DcsUiLayerPrunedBinding> PrunedBindings,
        IReadOnlyList<DcsUiLayerCollision> Collisions)
    {
        #region BEGIN Public
        /// <summary>Gets whether any connected-source modifier or binding conflicts were detected.</summary>
        public bool HasCollisions => Collisions.Count > 0;

        /// <summary>Gets whether the composed UI Layer has no collisions and produced deployable files.</summary>
        public bool IsDeployable => !HasCollisions && Files.Count > 0;
        #endregion END Public
    }
}
