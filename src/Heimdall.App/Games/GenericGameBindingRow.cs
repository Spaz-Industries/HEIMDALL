namespace Heimdall.App.Games
{
    /// <summary>Tabular command-binding row displayed in <see cref="GenericGameWorkspaceWindow"/>.</summary>
    internal sealed record GenericGameBindingRow(string Context, string Command, string Input, string Mode);
}
