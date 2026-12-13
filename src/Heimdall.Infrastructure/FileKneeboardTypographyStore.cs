using System.Text.Json;
using Heimdall.Application;

namespace Heimdall.Infrastructure
{

    /// <summary>Stores one shared kneeboard typography profile using atomic file replacement.</summary>
    public sealed class FileKneeboardTypographyStore
    {
        private readonly string _path;
        private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };
        /// <summary>Loads preferences from the active HEIMDALL data profile.</summary>
        public FileKneeboardTypographyStore(string profileDirectory)
        {
            _path = Path.Combine(profileDirectory, "kneeboard-typography.json");
            try
            {
                if (!File.Exists(_path)) return;
                var value = JsonSerializer.Deserialize<KneeboardTypography>(File.ReadAllText(_path)) ?? throw new JsonException("Empty typography.");
                value.Validate();
                Current = value;
            }
            catch (Exception ex) when (Recoverable(ex)) { LastError = "Unable to load kneeboard typography; using defaults. " + ex.Message; }
        }
        #region BEGIN Public
        /// <summary>Last successfully saved preferences.</summary>
        public KneeboardTypography Current { get; private set; } = KneeboardTypography.Default;
        /// <summary>Last load or save error for display to the user.</summary>
        public string? LastError { get; private set; }
        /// <summary>Validates and saves; failed writes retain the effective previous settings.</summary>
        public bool TrySave(KneeboardTypography value)
        {
            var temporary = _path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                value.Validate();
                Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
                File.WriteAllText(temporary, JsonSerializer.Serialize(value, Options));
                File.Move(temporary, _path, true);
                Current = value;
                LastError = null;
                return true;
            }
            catch (Exception ex) when (Recoverable(ex)) { LastError = "Unable to save kneeboard typography. " + ex.Message; return false; }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
        #endregion END Public
        #region BEGIN private helpers
        private static bool Recoverable(Exception ex) => ex is IOException or UnauthorizedAccessException or JsonException or ArgumentException;
        #endregion END private helpers
    }
}
