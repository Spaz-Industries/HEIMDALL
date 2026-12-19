using Heimdall.Application;

namespace Heimdall.Dcs
{
    /// <summary>Represents one unified drawing candidate (global default, bundled, custom, or generic) for a controller.</summary>
    public sealed record ControllerDrawingOption(
        ControllerDrawingOptionKind Kind,
        string Key,
        string DisplayLabel,
        WorkspaceHardware? BundledHardware = null,
        UserMappingRevision? CustomRevision = null)
    {
        #region BEGIN Public
        /// <summary>Returns the user-facing display label.</summary>
        public override string ToString() => DisplayLabel;
        #endregion END Public
    }
}
