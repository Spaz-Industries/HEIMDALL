using System.Windows.Controls;
using Heimdall.Application.Games;

namespace Heimdall.App.Games
{
    /// <summary>Populates and queries simulator-switcher ComboBoxes from <see cref="SimulatorCatalog"/>.</summary>
    internal static class SimulatorPicker
    {
        #region BEGIN Public
        /// <summary>Populates <paramref name="picker"/> with every registered simulator and selects <paramref name="currentBackendId"/>.</summary>
        public static void Populate(ComboBox picker, string currentBackendId, bool applyEditionGating = false, SimulatorCatalog? catalog = null)
        {
            ArgumentNullException.ThrowIfNull(picker);
            var simulators = (catalog ?? SimulatorCatalog.Default).All;
            picker.Items.Clear();
            var selectedIndex = 0;
            for (var index = 0; index < simulators.Count; index++)
            {
                var simulator = simulators[index];
                picker.Items.Add(new ComboBoxItem
                {
                    Content = simulator.DisplayName,
                    Tag = simulator.BackendId,
                    IsEnabled = !applyEditionGating || EditionAccess.Policy.AllowsSimulator(simulator.BackendId)
                });
                if (string.Equals(simulator.BackendId, currentBackendId, StringComparison.Ordinal))
                    selectedIndex = index;
            }
            if (picker.Items.Count > 0) picker.SelectedIndex = selectedIndex;
        }

        /// <summary>Selects the item matching <paramref name="backendId"/> without rebuilding the list.</summary>
        public static void Select(ComboBox picker, string backendId)
        {
            ArgumentNullException.ThrowIfNull(picker);
            for (var index = 0; index < picker.Items.Count; index++)
            {
                if (picker.Items[index] is ComboBoxItem { Tag: string tag } && string.Equals(tag, backendId, StringComparison.Ordinal))
                {
                    picker.SelectedIndex = index;
                    return;
                }
            }
        }

        /// <summary>Gets the selected simulator backend identifier, or null when unselected.</summary>
        public static string? SelectedBackendId(ComboBox picker) =>
            (picker.SelectedItem as ComboBoxItem)?.Tag as string;
        #endregion END Public
    }
}
