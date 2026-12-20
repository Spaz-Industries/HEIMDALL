using System.Windows;
using System.Windows.Controls;
using Heimdall.Application.Games;

namespace Heimdall.App.Games
{
    /// <summary>Themed game cards; selecting a card never imports or deploys a profile automatically.</summary>
    public partial class GameSelectionView : UserControl
    {
        private GameSelectionState _recent = new();
        /// <summary>Builds the selection surface.</summary>
        public GameSelectionView() { InitializeComponent(); SetRecent(new()); }
        #region BEGIN Public
        /// <summary>Requests an explicit supported game selection.</summary>
        public event EventHandler<string>? GameRequested;
        /// <summary>Requests reopening the displayed recent workspace.</summary>
        public event EventHandler? ContinueRequested;
        /// <summary>Updates the recent choice without opening it.</summary>
        public void SetRecent(GameSelectionState recent)
        {
            _recent = recent;
            ApplyCard(EliteCard, EliteAccessText, SimulatorCatalog.EliteDangerous.BackendId, recent.BackendId);
            ApplyCard(SquadronsCard, SquadronsAccessText, SimulatorCatalog.Squadrons.BackendId, recent.BackendId);
            ApplyCard(WarThunderCard, WarThunderAccessText, SimulatorCatalog.WarThunder.BackendId, recent.BackendId);
            DcsCard.BorderThickness = recent.BackendId == SimulatorCatalog.Dcs.BackendId ? new Thickness(2) : new Thickness(1);
            ContinueButton.IsEnabled = EditionAccess.Policy.AllowsSimulator(recent.BackendId);
            RecentText.Text = SimulatorCatalog.Default.DisplayNameFor(recent.BackendId) +
                (recent.DisplayName.Length == 0 ? " · Choose a profile" : " · " + recent.DisplayName);
        }
        #endregion END Public
        #region BEGIN private helpers
        private static void ApplyCard(Button card, TextBlock accessText, string backendId, string recentBackendId)
        {
            var allowed = EditionAccess.Policy.AllowsSimulator(backendId);
            card.IsEnabled = allowed;
            accessText.Text = allowed ? "Select controls profile →" : "Requires Premium";
            card.BorderThickness = recentBackendId == backendId ? new Thickness(2) : new Thickness(1);
        }

        private void RequestSimulator(SimulatorDescriptor simulator)
        {
            if (EditionAccess.Policy.AllowsSimulator(simulator.BackendId)) GameRequested?.Invoke(this, simulator.BackendId);
        }

        private void DcsClicked(object sender, RoutedEventArgs e) => GameRequested?.Invoke(this, SimulatorCatalog.Dcs.BackendId);
        private void EliteClicked(object sender, RoutedEventArgs e) => RequestSimulator(SimulatorCatalog.EliteDangerous);
        private void SquadronsClicked(object sender, RoutedEventArgs e) => RequestSimulator(SimulatorCatalog.Squadrons);
        private void WarThunderClicked(object sender, RoutedEventArgs e) => RequestSimulator(SimulatorCatalog.WarThunder);
        private void ContinueClicked(object sender, RoutedEventArgs e)
        { if (EditionAccess.Policy.AllowsSimulator(_recent.BackendId)) ContinueRequested?.Invoke(this, EventArgs.Empty); }
        #endregion END private helpers
    }
}
