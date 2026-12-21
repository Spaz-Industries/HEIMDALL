using Heimdall.Domain.MultiSim;

namespace Heimdall.Application.Games
{
    /// <summary>Projects a simulator command catalog and controller bindings into filterable rows.</summary>
    public static class GenericGameCommandFilter
    {
        #region BEGIN Public
        /// <summary>Joins the full simulator command catalog with <paramref name="device"/> bindings so both assigned and unassigned commands are visible.</summary>
        public static IReadOnlyList<GenericGameBindingRow> BuildRows(LogicalDevice? device, IReadOnlyList<SimCommand> catalog)
        {
            ArgumentNullException.ThrowIfNull(catalog);
            var rows = new List<GenericGameBindingRow>();
            var commands = catalog.ToDictionary(c => c.Id, StringComparer.Ordinal);
            var assignedIds = new HashSet<string>(StringComparer.Ordinal);

            if (device is not null)
            {
                foreach (var button in device.Buttons)
                {
                    assignedIds.Add(button.CommandId);
                    var command = commands.GetValueOrDefault(button.CommandId);
                    var isChord = button.Modifiers.Count > 0;
                    var input = isChord
                        ? string.Join(" + ", button.Modifiers.Select(m => m.Value).Append(button.SourceButton))
                        : button.SourceButton;
                    var slot = ReadSlot(button.SimSpecific);
                    rows.Add(new(
                        button.CommandId,
                        command?.Category ?? "",
                        command?.DisplayName ?? button.CommandId,
                        input,
                        isChord ? "Chord" : button.Mode.ToString(),
                        CommandType.Button,
                        true,
                        isChord,
                        slot,
                        button.SourceButton,
                        button.Modifiers.FirstOrDefault()?.Value ?? ""));
                }

                foreach (var axis in device.Axes)
                {
                    assignedIds.Add(axis.CommandId);
                    var command = commands.GetValueOrDefault(axis.CommandId);
                    var slot = ReadSlot(axis.SimSpecific);
                    rows.Add(new(
                        axis.CommandId,
                        command?.Category ?? "",
                        command?.DisplayName ?? axis.CommandId,
                        axis.SourceAxis,
                        "Axis",
                        CommandType.Axis,
                        true,
                        false,
                        slot,
                        axis.SourceAxis,
                        ""));
                }
            }

            foreach (var command in catalog)
            {
                if (assignedIds.Contains(command.Id)) continue;
                rows.Add(new(
                    command.Id,
                    command.Category,
                    command.DisplayName,
                    "",
                    "Unassigned",
                    command.Type,
                    false,
                    false));
            }

            return rows
                .OrderBy(row => row.Context, StringComparer.Ordinal)
                .ThenBy(row => row.Command, StringComparer.Ordinal)
                .ToArray();
        }

        /// <summary>Applies context, input-type, assignment-status, and text search filters.</summary>
        public static IReadOnlyList<GenericGameBindingRow> Apply(
            IReadOnlyList<GenericGameBindingRow> rows,
            string? context,
            string? inputType,
            string? status,
            string? search)
        {
            ArgumentNullException.ThrowIfNull(rows);
            var selectedContext = string.IsNullOrWhiteSpace(context) ? "All" : context;
            var selectedType = string.IsNullOrWhiteSpace(inputType) ? "All types" : inputType;
            var selectedStatus = string.IsNullOrWhiteSpace(status) ? "All" : status;
            var query = (search ?? "").Trim();

            return rows
                .Where(row =>
                    (selectedContext == "All" || string.Equals(row.Context, selectedContext, StringComparison.Ordinal))
                    && MatchesType(row, selectedType)
                    && MatchesStatus(row, selectedStatus)
                    && MatchesQuery(row, query))
                .ToArray();
        }
        #endregion END Public

        #region BEGIN private helpers
        private static bool MatchesType(GenericGameBindingRow row, string selectedType) => selectedType switch
        {
            "Buttons" => row.Type == CommandType.Button,
            "Axes" => row.Type == CommandType.Axis,
            "Chords" => row.IsChord,
            _ => true
        };

        private static bool MatchesStatus(GenericGameBindingRow row, string selectedStatus) => selectedStatus switch
        {
            "Assigned" => row.IsAssigned,
            "Unassigned" => !row.IsAssigned,
            _ => true
        };

        private static bool MatchesQuery(GenericGameBindingRow row, string query) =>
            query.Length == 0
            || row.Command.Contains(query, StringComparison.OrdinalIgnoreCase)
            || row.CommandId.Contains(query, StringComparison.OrdinalIgnoreCase)
            || row.Input.Contains(query, StringComparison.OrdinalIgnoreCase)
            || row.Context.Contains(query, StringComparison.OrdinalIgnoreCase);

        private static string ReadSlot(Dictionary<string, object>? extensions)
        {
            if (extensions is null) return "Primary";
            if (extensions.TryGetValue("slot", out var direct) && direct is not null) return direct.ToString() ?? "Primary";
            foreach (var (key, value) in extensions)
                if (key.EndsWith(".slot", StringComparison.Ordinal) && value is not null) return value.ToString() ?? "Primary";
            return "Primary";
        }
        #endregion END private helpers
    }
}
