namespace Heimdall.Dcs
{
    /// <summary>Records one UI Layer binding transitively pruned because it referenced an omitted disconnected-device modifier.</summary>
    /// <param name="ProfilePath">DCS-relative <c>.diff.lua</c> path from which the binding was pruned.</param>
    /// <param name="CommandName">Bound command name.</param>
    /// <param name="InputKey">Physical input key on the connected device.</param>
    /// <param name="MissingModifiers">Omitted modifier names referenced by the binding's reformers.</param>
    public sealed record DcsUiLayerPrunedBinding(string ProfilePath, string CommandName, string InputKey, IReadOnlyList<string> MissingModifiers);
}
