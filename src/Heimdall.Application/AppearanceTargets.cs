using Heimdall.Application.Games;

namespace Heimdall.Application
{
    /// <summary>Stable appearance identities, independent of translated captions and module names.</summary>
    public static class AppearanceTargets
    {
        #region BEGIN Public
        /// <summary>Gets every supported window, dialog and workspace view.</summary>
        public static IReadOnlyDictionary<string, string> All { get; } = BuildAll();
        /// <summary>Resolves a view override, then its owning window, then the application default.</summary>
        public static AppearanceSettings Resolve(AppearanceSettings settings, string target, string? parent = null)
        {
            if (settings.Backgrounds?.TryGetValue(target, out var selected) == true) return selected.Apply(settings);
            if (parent is not null && settings.Backgrounds?.TryGetValue(parent, out selected) == true) return selected.Apply(settings);
            return settings;
        }
        /// <summary>Enumerates managed image references that must survive a successful save.</summary>
        public static IEnumerable<string> Images(AppearanceSettings settings) =>
            new[] { settings.Image }.Concat(settings.Backgrounds?.Values.Select(x => x.Image) ?? []).OfType<string>().Distinct(StringComparer.Ordinal);
        #endregion END Public

        #region BEGIN private helpers
        private static System.Collections.ObjectModel.ReadOnlyDictionary<string, string> BuildAll()
        {
            var targets = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["MainWindow"] = "Main / modules",
                ["GameSelectionView"] = "Game selection"
            };
            foreach (var simulator in SimulatorCatalog.Default.All)
                targets[simulator.WorkspaceWindowKey] = simulator.WorkspaceWindowTitle;
            targets["NewModuleWindow"] = "New module";
            targets["SharedUiLayerWorkspaceWindow"] = "Shared UI layer workspace";
            targets["SettingsWindow"] = "Settings";
            targets["AppearanceWindow"] = "Appearance preview";
            targets["HardwareInventoryWindow"] = "Hardware inventory / setup";
            targets["UserMappingsWindow"] = "Hardware drawings";
            targets["MappingRevisionReviewWindow"] = "Drawing adoption / rollback review";
            targets["SavedGamesImportWindow"] = "Saved Games import";
            targets["CommandImportReviewWindow"] = "Command import review";
            targets["IntegrationImportReviewWindow"] = "Integration instructions review";
            targets["CommandUsageWindow"] = "Command usage";
            targets["AxisTuningWindow"] = "Axis tuning";
            targets["AxisDefaultsReviewWindow"] = "Axis defaults review";
            targets["UserDataProfileWindow"] = "Profiles / reset";
            targets["UserDataRecoveryWindow"] = "Data / recovery";
            targets["SupportReportWindow"] = "Support report";
            targets["WorkflowHelpWindow"] = "Help";
            targets["TrainingWindow"] = "Training";
            targets["BrowseWindow"] = "Open / save / folder browser";
            targets["NewFolderDialog"] = "New folder";
            targets["MessageDialog"] = "Messages / confirmations";
            targets["ChangeLabelDialog"] = "Change label";
            targets["SearchReplaceDialog"] = "Search / replace labels";
            targets["CurrentKneeboardDialog"] = "Current kneeboard";
            targets["PagePreviewDialog"] = "Page preview";
            targets["DevicesView"] = "Workspace — Devices";
            targets["ModifiersView"] = "Workspace — Modifiers";
            targets["CommandsView"] = "Workspace — Commands";
            targets["AssignmentsView"] = "Workspace — Assignments";
            targets["PagesView"] = "Workspace — Pages";
            targets["InputTestView"] = "Workspace — Input Testing";
            targets["KneeboardsView"] = "Workspace — Kneeboards";
            targets["DocumentationView"] = "Workspace — Documentation";
            return new System.Collections.ObjectModel.ReadOnlyDictionary<string, string>(targets);
        }
        #endregion END private helpers
    }
}
