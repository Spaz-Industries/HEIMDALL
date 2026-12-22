using System.Windows;
using System.Windows.Controls;
using Heimdall.Application.Games;

namespace Heimdall.App.Games
{
    /// <summary>Shared DCS-style live input test Events log panel reused across all simulator workspaces.</summary>
    public sealed class InputTestEventsPanel : UserControl
    {
        private readonly Button _clearButton = new() { Content = "Clear log", Padding = new Thickness(10, 3, 10, 3), Margin = new Thickness(8, 0, 6, 0) };
        private readonly Button _copyButton = new() { Content = "Copy events", Padding = new Thickness(10, 3, 10, 3), Margin = new Thickness(0, 0, 6, 0) };
        private readonly ComboBox _kindPicker = new() { Width = 88, Margin = new Thickness(0, 0, 8, 0), ItemsSource = new[] { "Both", "Buttons", "Axes" }, SelectedIndex = 0, ToolTip = "Filter live input events by Buttons, Axes, or Both." };
        private readonly CheckBox _showAxisValues = new() { Content = "Show axis values", IsChecked = true, VerticalAlignment = VerticalAlignment.Center };
        private readonly TextBox _eventsBox = new()
        {
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        private string _rawSample = "";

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
            if (TryFindResource("AppComboBox") is Style comboStyle) _kindPicker.Style = comboStyle;
            if (TryFindResource("AppCheckBox") is Style checkStyle) _showAxisValues.Style = checkStyle;
            if (TryFindResource("AppTextBox") is Style boxStyle) _eventsBox.Style = boxStyle;

            _clearButton.Click += (_, _) => Clear();
            _copyButton.Click += (_, _) => CopyEvents();
            _kindPicker.SelectionChanged += (_, _) => RenderFiltered();
            _showAxisValues.Checked += (_, _) => RenderFiltered();
            _showAxisValues.Unchecked += (_, _) => RenderFiltered();

            header.Children.Add(title);
            header.Children.Add(_clearButton);
            header.Children.Add(_copyButton);
            header.Children.Add(_kindPicker);
            header.Children.Add(_showAxisValues);
            DockPanel.SetDock(header, Dock.Top);
            root.Children.Add(header);
            root.Children.Add(_eventsBox);
            Content = root;
        }

        /// <summary>Updates the live events display from a hardware input feedback snapshot.</summary>
        public void UpdateSample(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            if (string.Equals(text, _rawSample, StringComparison.Ordinal)) return;
            _rawSample = text;
            RenderFiltered();
        }

        /// <summary>Clears the displayed events log.</summary>
        public void Clear()
        {
            _rawSample = "";
            _eventsBox.Text = "";
        }
        #endregion END Public

        #region BEGIN private helpers
        private void RenderFiltered()
        {
            var kind = _kindPicker.SelectedIndex switch
            {
                1 => InputTestEventKind.Buttons,
                2 => InputTestEventKind.Axes,
                _ => InputTestEventKind.Both
            };
            _eventsBox.Text = InputTestEventFilter.Filter(_rawSample, kind, _showAxisValues.IsChecked != false);
            _eventsBox.ScrollToEnd();
        }

        private void CopyEvents()
        {
            if (!string.IsNullOrEmpty(_eventsBox.Text))
                Clipboard.SetText(_eventsBox.Text);
        }
        #endregion END private helpers
    }
}
