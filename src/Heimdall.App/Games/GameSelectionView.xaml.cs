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
            ApplyCard(EliteCard, EliteAccessText, "elite-dangerous", recent.BackendId);
            ApplyCard(SquadronsCard, SquadronsAccessText, "star-wars-squadrons", recent.BackendId);
            ApplyCard(WarThunderCard, WarThunderAccessText, "war-thunder", recent.BackendId);
            DcsCard.BorderThickness = recent.BackendId == "dcs" ? new Thickness(2) : new Thickness(1);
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

        private void RequestSimulator(string backendId)
        {
            if (EditionAccess.Policy.AllowsSimulator(backendId)) GameRequested?.Invoke(this, backendId);
        }

        private void DcsClicked(object sender, RoutedEventArgs e) => GameRequested?.Invoke(this, "dcs");
        private void EliteClicked(object sender, RoutedEventArgs e) => RequestSimulator("elite-dangerous");
        private void SquadronsClicked(object sender, RoutedEventArgs e) => RequestSimulator("star-wars-squadrons");
        private void WarThunderClicked(object sender, RoutedEventArgs e) => RequestSimulator("war-thunder");
        private void ContinueClicked(object sender, RoutedEventArgs e)
        { if (EditionAccess.Policy.AllowsSimulator(_recent.BackendId)) ContinueRequested?.Invoke(this, EventArgs.Empty); }
        #endregion END private helpers
    }
}
