namespace Heimdall.Application.Interfaces
{
    /// <summary>Optional backend capability for discovering multiple native controller profile files inside a simulator folder.</summary>
    public interface IGenericFolderImporter
    {
        #region BEGIN Public
        /// <summary>Gets the folder picker dialog title shown when importing a directory of profiles.</summary>
        string FolderImportDialogTitle { get; }

        /// <summary>Gets an optional default folder to pre-select in the folder picker when it exists on disk.</summary>
        string? DefaultImportFolder => null;

        /// <summary>Discovers importable native profile files under <paramref name="folderPath"/>.</summary>
        IReadOnlyList<string> DiscoverProfileFiles(string folderPath);
        #endregion END Public
    }
}
