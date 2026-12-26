namespace Heimdall.Dcs
{
    /// <summary>One named source of <c>Config/Input/UiLayer/</c> Lua files participating in hardware-aware composition.</summary>
    /// <param name="SourceLabel">Human-readable origin label (e.g. module display name).</param>
    /// <param name="Files">DCS-relative <c>Config/Input/UiLayer/</c> paths and UTF-8 Lua bytes.</param>
    public sealed record DcsUiLayerSource(string SourceLabel, IReadOnlyDictionary<string, byte[]> Files);
}
