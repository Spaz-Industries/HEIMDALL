namespace Heimdall.Dcs
{
    /// <summary>Records a conflict between two connected UI Layer sources that requires user resolution.</summary>
    /// <param name="Kind">Conflict category (e.g. <c>Modifier</c> or <c>Binding</c>).</param>
    /// <param name="Key">Conflicting modifier name or binding slot key.</param>
    /// <param name="FirstSource">First source label.</param>
    /// <param name="FirstDetail">First source definition summary.</param>
    /// <param name="SecondSource">Second source label.</param>
    /// <param name="SecondDetail">Second source definition summary.</param>
    public sealed record DcsUiLayerCollision(string Kind, string Key, string FirstSource, string FirstDetail, string SecondSource, string SecondDetail);
}
