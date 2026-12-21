using System.Windows;
using System.Windows.Controls;

namespace Heimdall.App.Games
{
    /// <summary>Shared DCS-style live input test Events log panel reused across all simulator workspaces.</summary>
    public sealed class InputTestEventsPanel : UserControl
    {
        private readonly Button _clearButton = new() { Content = "Clear log", Padding = new Thickness(10, 3, 10, 3), Margin = new Thickness(8, 0, 6, 0) };
        private readonly Button _copyButton = new() { Content = "Copy events", Padding = new Thickness(10, 3, 10, 3) };
        private readonly TextBox _eventsBox = new()
        {
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        private string _lastSample = "";

        #region BEGIN Public
        /// <summary>Creates the themed live input Events panel.</summary>
        public InputTestEventsPanel()
        {
            var root = new DockPanel();
            var header = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
            var title = new TextBlock { Text = "Events", FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            if (TryFindResource("AppLabel") is Style labelStyle) title.Style = labelStyle;
            if (TryFindResource("ToolbarActionButton") is Style buttonStyle)
            {
                _clearButton.Style = buttonStyle;
                _copyButton.Style = buttonStyle;
            }
            if (TryFindResource("AppTextBox") is Style boxStyle) _eventsBox.Style = boxStyle;

            _clearButton.Click += (_, _) => Clear();
            _copyButton.Click += (_, _) => CopyEvents();

            header.Children.Add(title);
            header.Children.Add(_clearButton);
            header.Children.Add(_copyButton);
            DockPanel.SetDock(header, Dock.Top);
            root.Children.Add(header);
            root.Children.Add(_eventsBox);
            Content = root;
        }

        /// <summary>Updates the live events display from a hardware input feedback snapshot.</summary>
        public void UpdateSample(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            if (string.Equals(text, _lastSample, StringComparison.Ordinal)) return;
            _lastSample = text;
            _eventsBox.Text = text;
            _eventsBox.ScrollToEnd();
        }

        /// <summary>Clears the displayed events log.</summary>
        public void Clear()
        {
            _lastSample = "";
            _eventsBox.Text = "";
        }
        #endregion END Public

        #region BEGIN private helpers
        private void CopyEvents()
        {
            if (!string.IsNullOrEmpty(_eventsBox.Text))
                Clipboard.SetText(_eventsBox.Text);
        }
        #endregion END private helpers
    }
}
