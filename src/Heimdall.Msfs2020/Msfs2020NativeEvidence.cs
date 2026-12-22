namespace Heimdall.Msfs2020
{
    /// <summary>Pins original MSFS 2020 XML fragment text and source filenames inside the portable profile.</summary>
    internal sealed record Msfs2020NativeEvidence(
        string ContextId,
        string FileName,
        string Xml,
        IReadOnlyList<Msfs2020ExtraDevice>? AdditionalDevices = null);
}
