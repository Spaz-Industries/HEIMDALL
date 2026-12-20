using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Heimdall.Application.Games;

namespace Heimdall.App.Games
{
    /// <summary>Themed game cards; selecting a card never imports or deploys a profile automatically.</summary>
    public partial class GameSelectionView : UserControl
    {
        private readonly Dictionary<string, (Button Card, TextBlock AccessText)> _dynamicCards = new(StringComparer.Ordinal);
        private GameSelectionState _recent = new();
        /// <summary>Builds the selection surface.</summary>
        public GameSelectionView() { InitializeComponent(); SetRecent(new()); }
        #region BEGIN Public
        /// <summary>Requests an explicit supported game selection.</summary>
        public event EventHandler<string>? GameRequested;
        /// <summary>Requests reopening the displayed recent workspace.</summary>
        public event EventHandler? ContinueRequested;
        /// <summary>Adds themed cards for any additional simulators registered in <paramref name="catalog"/> beyond the four built-in tiles.</summary>
        public void RegisterSimulators(SimulatorCatalog catalog)
        {
            ArgumentNullException.ThrowIfNull(catalog);
            foreach (var simulator in catalog.All)
            {
                if (IsBuiltInCard(simulator.BackendId) || _dynamicCards.ContainsKey(simulator.BackendId)) continue;
                var (card, accessText) = CreateDynamicCard(simulator);
                _dynamicCards[simulator.BackendId] = (card, accessText);
                GameCardsGrid.Children.Add(card);
            }
            SetRecent(_recent);
        }
        /// <summary>Updates the recent choice without opening it.</summary>
        public void SetRecent(GameSelectionState recent)
        {
            _recent = recent;
            ApplyCard(EliteCard, EliteAccessText, SimulatorCatalog.EliteDangerous.BackendId, recent.BackendId);
            ApplyCard(SquadronsCard, SquadronsAccessText, SimulatorCatalog.Squadrons.BackendId, recent.BackendId);
            ApplyCard(WarThunderCard, WarThunderAccessText, SimulatorCatalog.WarThunder.BackendId, recent.BackendId);
            foreach (var (backendId, entry) in _dynamicCards)
                ApplyCard(entry.Card, entry.AccessText, backendId, recent.BackendId);
            DcsCard.BorderThickness = recent.BackendId == SimulatorCatalog.Dcs.BackendId ? new Thickness(2) : new Thickness(1);
            ContinueButton.IsEnabled = EditionAccess.Policy.AllowsSimulator(recent.BackendId);
            RecentText.Text = SimulatorCatalog.Default.DisplayNameFor(recent.BackendId) +
                (recent.DisplayName.Length == 0 ? " · Choose a profile" : " · " + recent.DisplayName);
        }
        #endregion END Public
        #region BEGIN private helpers
        private static bool IsBuiltInCard(string backendId) =>
            backendId == SimulatorCatalog.Dcs.BackendId
            || backendId == SimulatorCatalog.EliteDangerous.BackendId
            || backendId == SimulatorCatalog.Squadrons.BackendId
            || backendId == SimulatorCatalog.WarThunder.BackendId;

        private (Button Card, TextBlock AccessText) CreateDynamicCard(SimulatorDescriptor simulator)
        {
            var layout = new Grid();
            layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(96) });
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto, MinHeight = 34, SharedSizeGroup = "GameTileHeading" });
            layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star), MinHeight = 36 });
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var heading = new TextBlock { Text = simulator.DisplayName, FontSize = 24, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Top };
            Grid.SetRow(heading, 1);
            var subtitle = new TextBlock { Text = simulator.CardSubtitle, TextWrapping = TextWrapping.Wrap };
            Grid.SetRow(subtitle, 2);
            var accessText = new TextBlock { Text = simulator.CardActionLabel, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Bottom };
            Grid.SetRow(accessText, 3);
            layout.Children.Add(heading);
            layout.Children.Add(subtitle);
            layout.Children.Add(accessText);

            var card = new Button { Content = layout, Style = (Style)Resources["GameTile"] };
            AutomationProperties.SetName(card, "Select " + simulator.DisplayName);
            card.Click += (_, _) => RequestSimulator(simulator);
            return (card, accessText);
        }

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
