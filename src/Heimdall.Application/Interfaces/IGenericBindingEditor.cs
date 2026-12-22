using Heimdall.Domain.MultiSim;

namespace Heimdall.Application.Interfaces
{
    /// <summary>Optional backend capability enabling interactive command rebinding and clearing in generic simulator workspaces.</summary>
    public interface IGenericBindingEditor
    {
        #region BEGIN Public
        /// <summary>Gets the native binding slot names supported by this simulator (for example Primary and Secondary).</summary>
        IReadOnlyList<string> AvailableSlots { get; }

        /// <summary>Creates a validated native edit that binds <paramref name="commandId"/> in <paramref name="slot"/> to <paramref name="canonicalKeys"/>.</summary>
        ISimNativeEdit CreateRebindEdit(string commandId, string slot, IReadOnlyList<string> canonicalKeys, BindingMode mode, string? logicalDeviceId = null);

        /// <summary>Creates a validated native edit that clears <paramref name="commandId"/> from <paramref name="slot"/>.</summary>
        ISimNativeEdit CreateClearEdit(string commandId, string slot, string? logicalDeviceId = null);
        #endregion END Public
    }
}
