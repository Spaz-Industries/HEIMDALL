using System.Text;
using System.Text.Json;
using Heimdall.Application.Interfaces;
using Heimdall.Application.VisualConfig;

namespace Heimdall.Infrastructure
{
    /// <summary>Reads and atomically saves profile-local declarative visual-config overrides without risking startup failure.</summary>
    public sealed class FileVisualConfigStore : IVisualConfigStore
    {
        private const string FileName = "visual-config.json";
        private readonly string _path;

        /// <summary>Creates a visual configuration store rooted in one HEIMDALL user-data directory.</summary>
        public FileVisualConfigStore(string dataDirectory)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);
            _path = Path.Combine(Path.GetFullPath(dataDirectory), FileName);
        }

        #region BEGIN Public
        /// <inheritdoc/>
        public string? LastError { get; private set; }

        /// <inheritdoc/>
        public HeimdallVisualConfig Load()
        {
            var builtIn = HeimdallVisualConfigLoader.LoadBuiltIn();
            if (!File.Exists(_path))
            {
                LastError = null;
                return builtIn;
            }
            try
            {
                var json = File.ReadAllText(_path, Encoding.UTF8);
                var merged = HeimdallVisualConfigLoader.ParseAndApplyOverride(builtIn, json);
                LastError = null;
                return merged;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or JsonException)
            {
                LastError = "Visual configuration override could not be loaded; using built-in defaults. " + ex.Message;
                return builtIn;
            }
        }

        /// <inheritdoc/>
        public string? ReadOverrideJson() => File.Exists(_path) ? File.ReadAllText(_path, Encoding.UTF8) : null;

        /// <inheritdoc/>
        public void SaveOverrideJson(string overrideJson)
        {
            _ = HeimdallVisualConfigLoader.ParseAndApplyOverride(HeimdallVisualConfigLoader.LoadBuiltIn(), overrideJson);
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            var temporary = _path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            File.WriteAllText(temporary, overrideJson, Encoding.UTF8);
            File.Move(temporary, _path, true);
            LastError = null;
        }

        /// <inheritdoc/>
        public void ClearOverride()
        {
            if (File.Exists(_path))
                File.Delete(_path);
            LastError = null;
        }
        #endregion END Public
    }
}
