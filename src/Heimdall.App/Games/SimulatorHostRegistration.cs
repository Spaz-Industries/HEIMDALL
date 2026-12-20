using System.Windows;
using Heimdall.Application.Games;

namespace Heimdall.App.Games
{
    /// <summary>Binds a simulator descriptor to its WPF workspace window factory for shell dispatch.</summary>
    /// <param name="Descriptor">Declarative simulator metadata.</param>
    /// <param name="CreateWindowAsync">Factory creating the owned modal workspace window.</param>
    /// <param name="OfferDcsHardwareSetupAfterClose">Whether closing back to DCS landing should re-check DCS hardware setup.</param>
    internal sealed record SimulatorHostRegistration(
        SimulatorDescriptor Descriptor,
        Func<Window, GameWorkspaceServices, Guid?, Task<GameWorkspaceWindow>> CreateWindowAsync,
        bool OfferDcsHardwareSetupAfterClose = false);
}
