using Heimdall.Application.Interfaces;
using Heimdall.Domain.MultiSim;

namespace Heimdall.Application.Games
{
    /// <summary>Resolves active chord modifiers and matching bound commands for a live physical input event.</summary>
    public static class GameInputEventResolver
    {
        #region BEGIN Public
        /// <summary>Evaluates currently pressed physical keys against <paramref name="profile"/> bindings for <paramref name="inputKey"/>.</summary>
        public static (string ActiveModifiers, string Commands) Resolve(
            ProfileDocument profile,
            ICommandCatalog catalog,
            IReadOnlyCollection<string> deviceLogicalIds,
            string inputKey,
            IReadOnlyCollection<string> pressedKeys)
        {
            ArgumentNullException.ThrowIfNull(profile);
            ArgumentNullException.ThrowIfNull(catalog);
            ArgumentNullException.ThrowIfNull(deviceLogicalIds);
            ArgumentNullException.ThrowIfNull(pressedKeys);
            if (string.IsNullOrWhiteSpace(inputKey) || deviceLogicalIds.Count == 0)
                return ("Base", "");

            var devices = profile.Devices.Where(d => deviceLogicalIds.Contains(d.LogicalId)).ToArray();
            if (devices.Length == 0) return ("Base", "");

            var declaredModifiers = CollectDeclaredModifiers(devices);
            var activeMods = ActiveModifiersFor(declaredModifiers, inputKey, pressedKeys);
            var activeModifierText = activeMods.Length == 0 ? "Base" : string.Join(" + ", activeMods);
            var commands = CollectMatchingCommands(devices, catalog, inputKey, activeMods);

            if (commands.Count == 0 && declaredModifiers.Any(m => DcsInputKey.SamePhysicalInput(m, inputKey)))
                return (activeModifierText, "Chord modifier");

            return (activeModifierText, string.Join(" | ", commands));
        }
        #endregion END Public

        #region BEGIN private helpers
        private static string[] ActiveModifiersFor(string[] declaredModifiers, string inputKey, IReadOnlyCollection<string> pressedKeys) =>
            pressedKeys
                .Where(k => !DcsInputKey.SamePhysicalInput(k, inputKey) && declaredModifiers.Any(m => DcsInputKey.SamePhysicalInput(m, k)))
                .Distinct(StringComparer.Ordinal)
                .OrderBy(k => k, StringComparer.Ordinal)
                .ToArray();

        private static List<string> CollectMatchingCommands(LogicalDevice[] devices, ICommandCatalog catalog, string inputKey, string[] activeMods)
        {
            var commands = new List<string>();
            foreach (var device in devices)
            {
                AddMatchingCommands(commands, device.Buttons.Select(b => (b.SourceButton, b.CommandId, (IReadOnlyList<Modifier>)b.Modifiers)), catalog, inputKey, activeMods);
                AddMatchingCommands(commands, device.Axes.Select(a => (a.SourceAxis, a.CommandId, (IReadOnlyList<Modifier>)a.Modifiers)), catalog, inputKey, activeMods);
            }
            return commands;
        }

        private static void AddMatchingCommands(
            List<string> commands,
            IEnumerable<(string Source, string CommandId, IReadOnlyList<Modifier> Modifiers)> bindings,
            ICommandCatalog catalog,
            string inputKey,
            string[] activeMods)
        {
            foreach (var (source, commandId, modifiers) in bindings)
            {
                if (!DcsInputKey.SamePhysicalInput(source, inputKey) || !ModifiersMatch(modifiers, activeMods)) continue;
                var name = catalog.Find(commandId)?.DisplayName ?? commandId;
                if (!commands.Contains(name, StringComparer.Ordinal)) commands.Add(name);
            }
        }

        private static string[] CollectDeclaredModifiers(LogicalDevice[] devices)
        {
            var keys = new List<string>();
            foreach (var device in devices)
            {
                foreach (var mod in device.Buttons.SelectMany(b => b.Modifiers).Concat(device.Axes.SelectMany(a => a.Modifiers)))
                {
                    var key = ModifierKey(mod);
                    if (!string.IsNullOrWhiteSpace(key) && !keys.Any(existing => DcsInputKey.SamePhysicalInput(existing, key)))
                        keys.Add(key);
                }
            }
            return [.. keys];
        }

        private static bool ModifiersMatch(IReadOnlyList<Modifier> required, string[] activeMods)
        {
            var reqKeys = required.Select(ModifierKey).Where(k => !string.IsNullOrWhiteSpace(k)).ToArray();
            if (reqKeys.Length != activeMods.Length) return false;
            return reqKeys.All(req => activeMods.Any(active => DcsInputKey.SamePhysicalInput(req, active)));
        }

        private static string ModifierKey(Modifier modifier) =>
            string.IsNullOrWhiteSpace(modifier.Value) ? modifier.Source : modifier.Value;
        #endregion END private helpers
    }
}
