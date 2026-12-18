namespace Heimdall.Application.VisualConfig
{
    /// <summary>Summarizes one configured global-device, module, module+device, or control kneeboard override for UI listing.</summary>
    public sealed record KneeboardOverrideEntry(
        string Scope,
        string? ModuleId,
        string? DeviceId,
        string? ControlKey,
        string Summary)
    {
        #region BEGIN Public
        /// <summary>Formats a concise single-line label for list controls.</summary>
        public string Display => $"{Scope}: {Summary}";
        #endregion END Public
    }
}
