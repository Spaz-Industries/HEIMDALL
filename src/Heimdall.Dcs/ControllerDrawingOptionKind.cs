namespace Heimdall.Dcs
{
    /// <summary>Identifies the source category of one selectable controller drawing option.</summary>
    public enum ControllerDrawingOptionKind
    {
        /// <summary>Uses the physical unit's saved global inventory drawing preference.</summary>
        GlobalDefault,
        /// <summary>Uses a bundled shared hardware drawing shipped with HEIMDALL.</summary>
        Bundled,
        /// <summary>Uses a user-imported custom drawing revision.</summary>
        Custom,
        /// <summary>Uses generated generic controls with no hardware artwork.</summary>
        Generic
    }
}
