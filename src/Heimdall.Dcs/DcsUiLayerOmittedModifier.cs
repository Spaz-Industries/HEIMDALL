namespace Heimdall.Dcs
{
    /// <summary>Records one UI Layer modifier omitted because its owning physical controller is disconnected.</summary>
    /// <param name="Name">DCS modifier name.</param>
    /// <param name="Device">Native DCS device string from <c>modifiers.lua</c>.</param>
    /// <param name="PhysicalGuid">Disconnected DirectInput physical instance GUID.</param>
    /// <param name="SourceLabel">Originating module or source label.</param>
    public sealed record DcsUiLayerOmittedModifier(string Name, string Device, Guid PhysicalGuid, string SourceLabel);
}
