using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Heimdall.Application.Games;

namespace Heimdall.App.Games
{
    /// <summary>Themed game cards; selecting a card never imports or deploys a profile automatically.</summary>
    public partial class GameSelectionView : UserControl
    {
        private readonly Dictionary<string, (SimulatorDescriptor Simulator, Button Card, TextBlock AccessText)> _cards = new(StringComparer.Ordinal);
        private GameSelectionState _recent = new();
        /// <summary>Builds the selection surface from the default simulator catalog.</summary>
        public GameSelectionView()
        {
            InitializeComponent();
            RegisterSimulators(SimulatorCatalog.Default);
        }
        #region BEGIN Public
        /// <summary>Requests an explicit supported game selection.</summary>
        public event EventHandler<string>? GameRequested;
        /// <summary>Requests reopening the displayed recent workspace.</summary>
        public event EventHandler? ContinueRequested;
        /// <summary>Adds themed cards for registered simulators; repeated registrations are idempotent.</summary>
        public void RegisterSimulators(SimulatorCatalog catalog)
        {
            ArgumentNullException.ThrowIfNull(catalog);
            foreach (var simulator in catalog.All)
            {
                if (_cards.ContainsKey(simulator.BackendId)) continue;
                var (card, accessText) = CreateCard(simulator);
                _cards.Add(simulator.BackendId, (simulator, card, accessText));
                GameCardsGrid.Children.Add(card);
            }
            SetRecent(_recent);
        }
        /// <summary>Updates the recent choice without opening it.</summary>
        public void SetRecent(GameSelectionState recent)
        {
            _recent = recent;
            foreach (var entry in _cards.Values)
                ApplyCard(entry.Simulator, entry.Card, entry.AccessText, recent.BackendId);
            ContinueButton.IsEnabled = EditionAccess.Policy.AllowsSimulator(recent.BackendId);
            RecentText.Text = (_cards.TryGetValue(recent.BackendId, out var entryForRecent)
                ? entryForRecent.Simulator.DisplayName : SimulatorCatalog.Default.DisplayNameFor(recent.BackendId)) +
                (recent.DisplayName.Length == 0 ? " · Choose a profile" : " · " + recent.DisplayName);
        }
        #endregion END Public
        #region BEGIN private helpers
        private (Button Card, TextBlock AccessText) CreateCard(SimulatorDescriptor simulator)
        {
            var layout = new Grid();
            layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(122) });
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto, MinHeight = 34, SharedSizeGroup = "GameTileHeading" });
            layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star), MinHeight = 36 });
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var icon = new Image { Source = ApplicationBranding.SimulatorIcon(simulator.BackendId), Height = 112, Margin = new Thickness(0, 0, 0, 10), Stretch = Stretch.Uniform };
            var heading = new TextBlock { Text = simulator.DisplayName, FontSize = 24, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Top };
            Grid.SetRow(heading, 1);
            var subtitle = new TextBlock { Text = simulator.CardSubtitle, TextWrapping = TextWrapping.Wrap };
            Grid.SetRow(subtitle, 2);
            var accessText = new TextBlock { Text = simulator.CardActionLabel, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Bottom };
            Grid.SetRow(accessText, 3);
            layout.Children.Add(icon);
            layout.Children.Add(heading);
            layout.Children.Add(subtitle);
            layout.Children.Add(accessText);

            var card = new Button { Content = layout, Style = (Style)Resources["GameTile"] };
            AutomationProperties.SetName(card, "Select " + simulator.DisplayName);
            card.Click += (_, _) => RequestSimulator(simulator);

            // Preserve the built-in control names used by UI automation and smoke tests.
            if (SimulatorCatalog.Default.Find(simulator.BackendId) is { } builtIn)
            {
                card.Name = builtIn.TypePrefix + "Card";
                accessText.Name = builtIn.TypePrefix + "AccessText";
                RegisterName(card.Name, card);
                RegisterName(accessText.Name, accessText);
            }
            return (card, accessText);
        }

        private static void ApplyCard(SimulatorDescriptor simulator, Button card, TextBlock accessText, string recentBackendId)
        {
            var allowed = EditionAccess.Policy.AllowsSimulator(simulator.BackendId);
            card.IsEnabled = allowed;
            accessText.Text = allowed ? simulator.CardActionLabel : "Requires Premium";
            card.BorderThickness = recentBackendId == simulator.BackendId ? new Thickness(2) : new Thickness(1);
        }

        private void RequestSimulator(SimulatorDescriptor simulator)
        {
            if (EditionAccess.Policy.AllowsSimulator(simulator.BackendId)) GameRequested?.Invoke(this, simulator.BackendId);
        }

        private void ContinueClicked(object sender, RoutedEventArgs e)
        { if (EditionAccess.Policy.AllowsSimulator(_recent.BackendId)) ContinueRequested?.Invoke(this, EventArgs.Empty); }
        #endregion END private helpers
    }
}
