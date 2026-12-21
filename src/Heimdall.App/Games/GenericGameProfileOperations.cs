using Heimdall.App.Games.Profiles;
using Heimdall.Application.Games;
using Heimdall.Application.Interfaces;

namespace Heimdall.App.Games
{
    /// <summary>Generic store-backed save and discard operations for any <see cref="GenericGameWorkspaceContext"/>.</summary>
    internal sealed class GenericGameProfileOperations(
        GenericGameWorkspaceContext context,
        Action onSaved,
        Action onDiscarded)
        : GameStoreProfileOperationsBase(context, () => context.Services.Store, new DelegateInputLifetime(() => { }))
    {
        #region BEGIN Public
        /// <inheritdoc/>
        protected override string CandidateName => context.Session?.Name ?? base.CandidateName;
        /// <inheritdoc/>
        protected override string UnsaveableMessage => $"This {context.Module.Descriptor.DisplayName} workspace cannot currently be saved.";
        /// <inheritdoc/>
        protected override string SavedMessage => $"{context.Module.Descriptor.DisplayName} profile saved.";
        /// <inheritdoc/>
        protected override string DiscardedMessage => "Draft changes discarded.";
        /// <inheritdoc/>
        protected override void RestoreSaved(IWorkspaceOperationLease lease)
        {
            base.RestoreSaved(lease);
            if (context.Revision is null) context.Session = null;
        }
        /// <inheritdoc/>
        protected override void RefreshAfterPersistence(WorkspaceOperationKind completed)
        {
            if (completed == WorkspaceOperationKind.Discard) onDiscarded();
            else onSaved();
        }
        #endregion END Public
    }
}
