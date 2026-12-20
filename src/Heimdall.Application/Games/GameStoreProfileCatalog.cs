using Heimdall.Application.Interfaces;

namespace Heimdall.Application.Games
{
    /// <summary>Shares backend-scoped profile listing, unique-name validation, and recent-selection updates for store-backed simulators.</summary>
    public static class GameStoreProfileCatalog
    {
        #region BEGIN Public
        /// <summary>Returns all stored profile entries belonging to one simulator backend.</summary>
        public static GameWorkspaceEntry[] ListEntries(IGameWorkspaceStore store, string backendId)
        {
            ArgumentNullException.ThrowIfNull(store);
            ArgumentException.ThrowIfNullOrWhiteSpace(backendId);
            return store.List().Where(entry => string.Equals(entry.BackendId, backendId, StringComparison.Ordinal)).ToArray();
        }

        /// <summary>Validates a configuration name and rejects case-insensitive duplicates within the same simulator backend.</summary>
        public static void RequireUniqueName(
            IGameWorkspaceStore store,
            string backendId,
            string name,
            string duplicateMessage,
            Guid? exceptId = null)
        {
            ArgumentNullException.ThrowIfNull(store);
            ArgumentException.ThrowIfNullOrWhiteSpace(backendId);
            ArgumentException.ThrowIfNullOrWhiteSpace(duplicateMessage);
            GameConfigurationName.Validate(name);
            if (store.List().Any(entry => entry.Id != exceptId &&
                string.Equals(entry.BackendId, backendId, StringComparison.Ordinal) &&
                string.Equals(entry.Name, name, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException(duplicateMessage);
        }

        /// <summary>Allocates a unique display name by appending a numeric suffix when the base name already exists.</summary>
        public static string UniqueImportName(IGameWorkspaceStore store, string baseName, string? backendId = null)
        {
            ArgumentNullException.ThrowIfNull(store);
            ArgumentException.ThrowIfNullOrWhiteSpace(baseName);
            var used = (backendId is null ? store.List() : ListEntries(store, backendId))
                .Select(entry => entry.Name)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var candidate = baseName;
            var suffix = 2;
            while (used.Contains(candidate))
                candidate = baseName + " " + suffix++;
            return candidate;
        }

        /// <summary>Builds the updated recent-selection record for a saved or unsaved simulator workspace.</summary>
        public static GameSelectionState WithRecentSelection(
            GameSelectionState current,
            string backendId,
            Guid? workspaceId,
            string displayName)
        {
            ArgumentNullException.ThrowIfNull(current);
            ArgumentException.ThrowIfNullOrWhiteSpace(backendId);
            return current with
            {
                BackendId = backendId,
                WorkspaceId = workspaceId,
                DisplayName = displayName ?? ""
            };
        }
        #endregion END Public
    }
}
