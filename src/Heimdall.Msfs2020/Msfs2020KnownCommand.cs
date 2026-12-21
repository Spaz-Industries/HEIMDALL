using Heimdall.Domain.MultiSim;

namespace Heimdall.Msfs2020
{
    /// <summary>One canonical MSFS 2020 master-palette action definition.</summary>
    public sealed record Msfs2020KnownCommand(string ContextName, string ActionName, CommandType Type);
}
