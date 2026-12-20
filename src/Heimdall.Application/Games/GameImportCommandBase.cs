using Heimdall.Application.Interfaces;

namespace Heimdall.Application.Games
{
    /// <summary>Shares invariant import-command admission, recovery, and completion semantics across multi-sim adapters.</summary>
    public abstract class GameImportCommandBase<TRequest, TPrepared, TResult>(IGameWorkspaceContext context, IWorkspaceInputLifetime input)
        : GameProfileCommandBase<TRequest, TPrepared, TResult>(context, input)
    {
        /// <inheritdoc/>
        protected override bool CanRecoverWorkspace => true;
        /// <inheritdoc/>
        protected override WorkspaceOperationKind Kind => WorkspaceOperationKind.Import;
        /// <inheritdoc/>
        protected override WorkspaceAvailability ReadAvailability() => new(true, "");
        /// <inheritdoc/>
        protected override ProfileCommandEffects ReadEffects(TResult result) => ProfileCommandEffects.None;
        /// <inheritdoc/>
        protected override bool IsSuccessful(TResult result) => result is not null;
    }
}
