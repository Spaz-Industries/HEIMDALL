namespace Heimdall.Msfs2020
{
    /// <summary>One native MSFS 2020 input keycode and its captured human-readable Information attribute.</summary>
    /// <param name="Code">Zero-based button, POV, or axis numeric code.</param>
    /// <param name="Information">Captured Information label emitted by MSFS 2020.</param>
    public sealed record Msfs2020BindingKey(int Code, string Information);
}
