using System.Text.Json;

namespace Heimdall.Application
{

    /// <summary>Controller-label sizes in pixels on the final 1200 by 1600 kneeboard, independent of artwork coordinates.</summary>
    /// <param name="PreferredSize">Desired final-page text size.</param>
    /// <param name="MinimumSize">Smallest permitted final-page text size before using a continuation page.</param>
    /// <param name="LineSpacing">Line-height multiplier for wrapped text.</param>
    public sealed record KneeboardTypography(double PreferredSize = 28, double MinimumSize = 22, double LineSpacing = 1.2)
    {
        #region BEGIN Public
        /// <summary>Single default for artwork labels and readable continuation tables.</summary>
        public static KneeboardTypography Default { get; } = new();
        /// <summary>Snapshot source key used to reproduce the selected typography without machine-local settings.</summary>
        public const string SourceKey = "config/kneeboard-typography.json";
        /// <summary>Rejects invalid or impractical dimensions before rendering or saving.</summary>
        public void Validate()
        {
            if (!double.IsFinite(PreferredSize) || !double.IsFinite(MinimumSize) || !double.IsFinite(LineSpacing) ||
                MinimumSize < 16 || PreferredSize < MinimumSize || PreferredSize > 60 || LineSpacing < 1 || LineSpacing > 2)
                throw new ArgumentOutOfRangeException(nameof(PreferredSize), "Choose sizes from 16 to 60, minimum no greater than preferred, and spacing from 1 to 2.");
        }
        /// <summary>Reads pinned typography, falling back for older snapshots without this source.</summary>
        public static KneeboardTypography FromWorkspace(DcsEditorWorkspaceSnapshot workspace)
        {
            var value = workspace.Sources?.TryGetValue(SourceKey, out var json) == true
                ? JsonSerializer.Deserialize<KneeboardTypography>(json) ?? throw new InvalidDataException("Empty kneeboard typography.") : Default;
            value.Validate();
            return value;
        }
        /// <summary>Pins current profile preferences into portable package inputs without changing saved assignments.</summary>
        public DcsEditorWorkspaceSnapshot Pin(DcsEditorWorkspaceSnapshot workspace)
        {
            Validate();
            var sources = workspace.Sources?.ToDictionary(x => x.Key, x => x.Value, StringComparer.Ordinal) ?? new(StringComparer.Ordinal);
            sources[SourceKey] = JsonSerializer.Serialize(this);
            return workspace with { Sources = sources };
        }
        #endregion END Public
    }
}
