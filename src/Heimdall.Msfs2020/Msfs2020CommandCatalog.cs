using System.Globalization;
using Heimdall.Application.Games;
using Heimdall.Domain.MultiSim;

namespace Heimdall.Msfs2020
{
    /// <summary>Command catalog projected from captured MSFS 2020 action names and contexts.</summary>
    public sealed class Msfs2020CommandCatalog : CommandCatalogBase
    {
        private readonly IReadOnlyList<SimCommand> _commands;

        /// <summary>Builds a command catalog from the bindings captured in <paramref name="document"/>.</summary>
        public Msfs2020CommandCatalog(Msfs2020NativeDocument document)
        {
            ArgumentNullException.ThrowIfNull(document);
            _commands = document.Bindings
                .GroupBy(binding => (binding.ContextName, binding.ActionName))
                .Select(group =>
                {
                    var sample = group.First();
                    var isAxis = sample.Keys.Any(key => Msfs2020InputCodec.IsAxis(key.Code, sample.Flag));
                    return new SimCommand
                    {
                        Id = CommandId(sample.ContextName, sample.ActionName),
                        DisplayName = FormatActionName(sample.ActionName),
                        Category = FormatContextName(sample.ContextName),
                        Type = isAxis ? CommandType.Axis : CommandType.Button,
                        Metadata = new Dictionary<string, string>(StringComparer.Ordinal)
                        {
                            ["msfs.context"] = sample.ContextName,
                            ["msfs.action"] = sample.ActionName
                        }
                    };
                })
                .OrderBy(command => command.Category, StringComparer.Ordinal)
                .ThenBy(command => command.DisplayName, StringComparer.Ordinal)
                .ToArray();
        }

        #region BEGIN Public
        /// <inheritdoc/>
        public override string SimId => SimulatorCatalog.Msfs2020.BackendId;

        /// <inheritdoc/>
        public override IReadOnlyList<SimCommand> Commands => _commands;

        /// <summary>Builds a stable scoped command identifier from MSFS context and action names.</summary>
        public static string CommandId(string contextName, string actionName) =>
            $"msfs-2020:{Uri.EscapeDataString(contextName)}:{Uri.EscapeDataString(actionName)}";
        #endregion END Public

        #region BEGIN private helpers
        private static string FormatActionName(string actionName)
        {
            var trimmed = actionName.StartsWith("KEY_", StringComparison.Ordinal) ? actionName["KEY_".Length..] : actionName;
            return ToTitleWords(trimmed);
        }

        private static string FormatContextName(string contextName) => ToTitleWords(contextName);

        private static string ToTitleWords(string token) =>
            string.Join(" ", token.Split('_', StringSplitOptions.RemoveEmptyEntries)
                .Select(part => CultureInfo.InvariantCulture.TextInfo.ToTitleCase(part.ToLowerInvariant())));
        #endregion END private helpers
    }
}
