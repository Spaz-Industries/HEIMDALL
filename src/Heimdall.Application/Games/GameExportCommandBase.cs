using Heimdall.Application.Interfaces;

namespace Heimdall.Application.Games
{
    /// <summary>Shares invariant export-command admission, output-write effects, and receipt validation across store-backed sim adapters.</summary>
    public abstract class GameExportCommandBase<TRequest, TPrepared>(GameProfileWorkspaceContextBase context, IWorkspaceInputLifetime input)
        : GameProfileCommandBase<TRequest, TPrepared, ProfileCommandReceipt>(context, input)
    {
        /// <summary>Gets the context that owns the active session and pending-change chrome state.</summary>
        protected GameProfileWorkspaceContextBase ProfileContext => context;
        /// <summary>Gets the unavailability message shown when no saved profile is ready for export.</summary>
        protected virtual string SaveRequiredMessage => "Save the profile before exporting.";
        /// <inheritdoc/>
        protected override WorkspaceOperationKind Kind => WorkspaceOperationKind.Export;
        /// <inheritdoc/>
        protected override WorkspaceAvailability ReadAvailability() =>
            context.Session is null || context.Chrome.Pending ? new(false, SaveRequiredMessage) : new(true, "");
        /// <inheritdoc/>
        protected override ProfileCommandEffects ReadEffects(ProfileCommandReceipt result) => ProfileCommandEffects.OutputWrite;
        /// <inheritdoc/>
        protected override bool IsSuccessful(ProfileCommandReceipt result) => result?.Succeeded == true;
    }
}
