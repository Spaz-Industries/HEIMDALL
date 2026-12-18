using Heimdall.Application.VisualConfig;

namespace Heimdall.Application.Interfaces
{
    /// <summary>Persists optional declarative visual-config JSON overrides for one user-data profile.</summary>
    public interface IVisualConfigStore
    {
        #region BEGIN Public
        /// <summary>Gets the most recent load diagnostic when a profile override fell back to built-in defaults.</summary>
        string? LastError { get; }
        /// <summary>Loads the active configuration, merging any valid profile override onto built-in defaults.</summary>
        HeimdallVisualConfig Load();
        /// <summary>Validates and atomically saves a partial JSON override for the profile.</summary>
        void SaveOverrideJson(string overrideJson);
        /// <summary>Removes any saved profile override so built-in defaults take effect.</summary>
        void ClearOverride();
        #endregion END Public
    }
}
