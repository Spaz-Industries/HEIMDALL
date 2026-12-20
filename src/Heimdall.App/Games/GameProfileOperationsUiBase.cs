using System.Windows;
using System.Windows.Controls;
using Heimdall.App.Games.Profiles;
using Heimdall.Application;
using Heimdall.Application.Games;
using Heimdall.Application.Interfaces;
using Microsoft.Win32;

namespace Heimdall.App.Games
{
    /// <summary>Shares profile-picker reloading, recent-selection persistence, configuration-name prompts, and file/folder pickers across store-backed sim operations.</summary>
    internal abstract class GameProfileOperationsUiBase(
        GameProfileAppWorkspaceContextBase context,
        Window owner,
        string backendId,
        Action stopLiveInput)
    {
        #region BEGIN Public
        /// <summary>Supplies an optional unattended configuration-name prompt for tests.</summary>
        internal Func<string, string, string?>? ConfigurationNamePicker { get; set; }

        /// <summary>Confirms and deletes the currently open saved profile revision from the local store without touching exported game files.</summary>
        internal static bool DeleteSavedProfile(
            GameProfileAppWorkspaceContextBase context,
            Window owner,
            string backendId,
            string gameName,
            Action stopLiveInput,
            Action afterDeleted)
        {
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(owner);
            if (context.Session is not { } session || context.Revision is not { } revision) return false;
            var confirmed = ThemeMessageBox.Show(
                owner,
                $"Delete HEIMDALL configuration \"{session.Name}\"? Pending edits will also be discarded. Exported {gameName} files remain in place.",
                "Delete configuration",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning,
                MessageBoxResult.No) == MessageBoxResult.Yes;
            if (!confirmed) return false;
            stopLiveInput();
            context.Services.Store.Delete(session.Id, revision);
            var recent = context.Services.Recent();
            if (recent.BackendId == backendId && recent.WorkspaceId == session.Id)
                context.Services.Remember(GameStoreProfileCatalog.WithRecentSelection(recent, backendId, null, ""));
            context.Session = null;
            context.Revision = null;
            afterDeleted();
            return true;
        }
        #endregion END Public

        /// <summary>Gets the shared workspace context.</summary>
        protected GameProfileAppWorkspaceContextBase BaseContext => context;
        /// <summary>Gets the owning window.</summary>
        protected Window Owner => owner;
        /// <summary>Gets the simulator backend identifier.</summary>
        protected string BackendId => backendId;
        /// <summary>Gets the live-input teardown adapter passed to profile commands.</summary>
        protected IWorkspaceInputLifetime Input => new DelegateInputLifetime(stopLiveInput);
        /// <summary>Stops any active live input or identification session.</summary>
        protected void StopInput() => stopLiveInput();

        /// <summary>Reloads backend-scoped saved profile entries and selects the active or requested profile.</summary>
        protected void ReloadProfileChoices(ComboBox picker, Guid? selectedId = null) => WithRefreshing(() =>
        {
            var entries = GameStoreProfileCatalog.ListEntries(context.Services.Store, backendId);
            var targetId = selectedId ?? context.Session?.Id;
            picker.ItemsSource = entries;
            picker.SelectedItem = entries.FirstOrDefault(entry => entry.Id == targetId);
        });

        /// <summary>Persists the open session as the recent selection, optionally requiring a persisted store revision.</summary>
        protected void RememberCurrentProfile(bool requirePersistedRevision = false)
        {
            if (context.Session is null || (requirePersistedRevision && context.Revision is null)) return;
            context.Services.Remember(GameStoreProfileCatalog.WithRecentSelection(
                context.Services.Recent(), backendId, context.Session.Id, context.Session.Name));
        }

        /// <summary>Clears the recent workspace ID for an unsaved imported session.</summary>
        protected void RememberUnsavedProfile() =>
            context.Services.Remember(GameStoreProfileCatalog.WithRecentSelection(
                context.Services.Recent(), backendId, null, ""));

        /// <summary>Validates a configuration name and rejects case-insensitive duplicates in the current backend.</summary>
        protected void RequireUniqueName(string name, string duplicateMessage, Guid? exceptId = null) =>
            GameStoreProfileCatalog.RequireUniqueName(context.Services.Store, backendId, name, duplicateMessage, exceptId);

        /// <summary>Prompts the user (or test override) for a configuration name.</summary>
        protected string? ChooseConfigurationName(string action, string initial)
        {
            if (ConfigurationNamePicker is not null) return ConfigurationNamePicker(action, initial);
            var dialog = new GameConfigurationNameWindow(owner, action, initial);
            return dialog.ShowDialog() == true ? dialog.ConfigurationName : null;
        }

        /// <summary>Shows a native file open dialog parented to the workspace window.</summary>
        protected string? PickOpenFile(string title, string filter, string? initialDirectory = null)
        {
            var dialog = new OpenFileDialog { Title = title, Filter = filter };
            if (!string.IsNullOrWhiteSpace(initialDirectory)) dialog.InitialDirectory = initialDirectory;
            return dialog.ShowDialog(owner) == true ? dialog.FileName : null;
        }

        /// <summary>Shows a native folder picker dialog parented to the workspace window.</summary>
        protected string? PickFolder(string title, string? initialDirectory = null)
        {
            var dialog = new OpenFolderDialog { Title = title };
            if (!string.IsNullOrWhiteSpace(initialDirectory)) dialog.InitialDirectory = initialDirectory;
            return dialog.ShowDialog(owner) == true ? dialog.FolderName : null;
        }

        /// <summary>Executes UI updates while temporarily suppressing user-change handlers on the workspace context.</summary>
        protected void WithRefreshing(Action action) => context.WithRefreshing(action);
    }
}
