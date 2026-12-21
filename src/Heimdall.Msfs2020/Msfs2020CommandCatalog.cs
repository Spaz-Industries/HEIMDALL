using System.Globalization;
using Heimdall.Application.Games;
using Heimdall.Domain.MultiSim;

namespace Heimdall.Msfs2020
{
    /// <summary>Command catalog projected from captured MSFS 2020 action names and contexts.</summary>
    public sealed class Msfs2020CommandCatalog : CommandCatalogBase
    {
        private readonly IReadOnlyList<SimCommand> _commands;

        /// <summary>Builds a command catalog merging the MSFS 2020 master palette with bindings captured in <paramref name="document"/>.</summary>
        public Msfs2020CommandCatalog(Msfs2020NativeDocument document)
        {
            ArgumentNullException.ThrowIfNull(document);
            var merged = new Dictionary<(string Context, string Action), (CommandType Type, bool Known)>();
            foreach (var known in Msfs2020KnownCommands.All)
                merged[(known.ContextName, known.ActionName)] = (known.Type, true);

            foreach (var group in document.Bindings.GroupBy(binding => (binding.ContextName, binding.ActionName)))
            {
                var sample = group.First();
                var isAxis = sample.Keys.Any(key => Msfs2020InputCodec.IsAxis(key.Code, sample.Flag));
                var known = merged.TryGetValue(group.Key, out var existing) && existing.Known;
                merged[group.Key] = (isAxis ? CommandType.Axis : CommandType.Button, known);
            }

            _commands = merged
                .Select(entry => new SimCommand
                {
                    Id = CommandId(entry.Key.Context, entry.Key.Action),
                    DisplayName = FormatActionName(entry.Key.Action),
                    Category = FormatContextName(entry.Key.Context),
                    Type = entry.Value.Type,
                    Metadata = new Dictionary<string, string>(StringComparer.Ordinal)
                    {
                        ["msfs.context"] = entry.Key.Context,
                        ["msfs.action"] = entry.Key.Action,
                        ["msfs.known"] = entry.Value.Known ? "true" : "false"
                    }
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

        /// <summary>Parses a scoped MSFS 2020 command identifier back into its native context and action names.</summary>
        public static bool TryParseCommandId(string commandId, out string contextName, out string actionName)
        {
            contextName = "";
            actionName = "";
            if (string.IsNullOrWhiteSpace(commandId) || !commandId.StartsWith("msfs-2020:", StringComparison.Ordinal))
                return false;
            var rest = commandId["msfs-2020:".Length..];
            var separator = rest.IndexOf(':');
            if (separator <= 0 || separator >= rest.Length - 1) return false;
            contextName = Uri.UnescapeDataString(rest[..separator]);
            actionName = Uri.UnescapeDataString(rest[(separator + 1)..]);
            return contextName.Length > 0 && actionName.Length > 0;
        }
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
