using Heimdall.Domain.MultiSim;

namespace Heimdall.Application.Games
{
    /// <summary>Adapter-supplied display facts. Native records and format-specific metadata stay in the adapter.</summary>
    public sealed record GameCommandEntry(SimCommand Command, string Section, string Category,
        IReadOnlyCollection<CommandType> InputTypes, IReadOnlyCollection<string> AssignedControllers)
    {
        #region BEGIN Public
        /// <summary>Gets whether native assignments exist, including system inputs without a joystick owner.</summary>
        public bool HasAssignments { get; init; } = AssignedControllers.Count > 0;
        /// <summary>Gets whether any native assignment for this command uses a multi-input chord or modifier.</summary>
        public bool HasChords { get; init; }
        #endregion END Public
    }
}
