using Heimdall.Domain.MultiSim;

namespace Heimdall.Application.Games
{
    /// <summary>Tabular command-binding row projected for generic simulator workspaces.</summary>
    public sealed record GenericGameBindingRow(
        string CommandId,
        string Context,
        string Command,
        string Input,
        string Mode,
        CommandType Type,
        bool IsAssigned,
        bool IsChord,
        string Slot = "",
        string PrimaryKey = "",
        string ModifierKey = "");
}
