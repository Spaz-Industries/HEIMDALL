namespace Heimdall.Msfs2020
{
    /// <summary>Pins an additional MSFS 2020 controller XML fragment inside a multi-controller workspace profile.</summary>
    internal sealed record Msfs2020ExtraDevice(string LogicalId, string FileName, string Xml);
}
