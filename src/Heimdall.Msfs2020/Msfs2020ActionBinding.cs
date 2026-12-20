namespace Heimdall.Msfs2020
{
    /// <summary>One captured MSFS 2020 action binding slot (Primary or Secondary) with one or more chord keys.</summary>
    public sealed record Msfs2020ActionBinding(
        string ContextName,
        string ActionName,
        int Flag,
        string Slot,
        IReadOnlyList<Msfs2020BindingKey> Keys);
}
