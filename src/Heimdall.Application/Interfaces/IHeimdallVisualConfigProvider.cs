using Heimdall.Application.VisualConfig;

namespace Heimdall.Application.Interfaces
{
    /// <summary>Provides the active immutable visual and rendering configuration and notifies subscribers on updates.</summary>
    public interface IHeimdallVisualConfigProvider
    {
        #region BEGIN Public
        /// <summary>Gets the active validated visual configuration snapshot.</summary>
        HeimdallVisualConfig Current { get; }
        /// <summary>Raised after the active visual configuration changes.</summary>
        event EventHandler<HeimdallVisualConfig>? Changed;
        /// <summary>Applies a validated partial JSON override onto the built-in default configuration.</summary>
        HeimdallVisualConfig ApplyOverrideJson(string overrideJson);
        /// <summary>Restores the built-in default configuration.</summary>
        HeimdallVisualConfig Reset();
        #endregion END Public
    }
}
