using System.Windows;
using System.Windows.Controls;
using Heimdall.Application;
using Heimdall.Application.Games;

namespace Heimdall.App.Games
{
    /// <summary>Shared DCS-identical live input test Events log panel reused across simulator workspaces.</summary>
    public sealed class InputTestEventsPanel : UserControl
    {
        private readonly Button _clearButton = new() { Content = "Clear log", Padding = new Thickness(8, 2, 8, 2), Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center, IsEnabled = false };
        private readonly Button _copyButton = new() { Content = "Copy events", Padding = new Thickness(8, 2, 8, 2), Margin = new Thickness(0), VerticalAlignment = VerticalAlignment.Center, IsEnabled = false };
        private readonly ComboBox _kindPicker = new() { Width = 100, Margin = new Thickness(0, 0, 8, 4), VerticalAlignment = VerticalAlignment.Center, ItemsSource = new[] { "Both", "Press", "Release" }, SelectedIndex = 0, ToolTip = "Filter live button events by Both, Press, or Release." };
        private readonly CheckBox _showAxisValues = new() { Content = "Show axis values", IsChecked = false, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, 4) };
        private readonly TextBlock _statusText = new() { Margin = new Thickness(0, 0, 0, 4), Visibility = Visibility.Collapsed };
        private readonly ListBox _eventsList = new() { SelectionMode = SelectionMode.Extended, DisplayMemberPath = "Display" };
        private readonly List<InputTestLogEntry> _events = [];

        #region BEGIN Public
        /// <summary>Creates the themed live input Events panel matching DCS input testing.</summary>
        public InputTestEventsPanel()
        {
            var root = new DockPanel();
            var header = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) };
            var title = new TextBlock { Text = "Events", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 4) };
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 4) };
            if (TryFindResource("AppLabel") is Style labelStyle)
            {
                title.Style = labelStyle;
                _statusText.Style = labelStyle;
            }
            if (TryFindResource("ActionButton") is Style buttonStyle)
            {
                _clearButton.Style = buttonStyle;
                _copyButton.Style = buttonStyle;
            }
            if (TryFindResource("AppComboBox") is Style comboStyle) _kindPicker.Style = comboStyle;
            if (TryFindResource("AppCheckBox") is Style checkStyle) _showAxisValues.Style = checkStyle;

            _clearButton.Click += (_, _) => Clear();
            _copyButton.Click += (_, _) => CopyEvents();
            _kindPicker.SelectionChanged += (_, _) => RefreshLog();
            _showAxisValues.Checked += (_, _) => RefreshLog();
            _showAxisValues.Unchecked += (_, _) => RefreshLog();

            buttons.Children.Add(_clearButton);
            buttons.Children.Add(_copyButton);
            header.Children.Add(title);
            header.Children.Add(buttons);
            header.Children.Add(_kindPicker);
            header.Children.Add(_showAxisValues);
            DockPanel.SetDock(header, Dock.Top);
            DockPanel.SetDock(_statusText, Dock.Top);
            root.Children.Add(header);
            root.Children.Add(_statusText);
            root.Children.Add(_eventsList);
            Content = root;
        }

        /// <summary>Records one structured live input event (newest first, bounded to 200 entries).</summary>
        public void AddEntry(InputTestLogEntry entry)
        {
            ArgumentNullException.ThrowIfNull(entry);
            _events.Insert(0, entry);
            while (_events.Count > 200) _events.RemoveAt(_events.Count - 1);
            SetStatus("");
            RefreshLog();
        }

        /// <summary>Clears all recorded live input events.</summary>
        public void Clear()
        {
            _events.Clear();
            _eventsList.Items.Clear();
            UpdateButtons();
            SetStatus("Log cleared.");
        }
        #endregion END Public

        #region BEGIN private helpers
        private InputTestEventKind SelectedKind => _kindPicker.SelectedIndex switch
        {
            1 => InputTestEventKind.Press,
            2 => InputTestEventKind.Release,
            _ => InputTestEventKind.Both
        };

        private void RefreshLog()
        {
            var kind = SelectedKind;
            var showAxis = _showAxisValues.IsChecked == true;
            _eventsList.Items.Clear();
            foreach (var entry in InputTestEventFilter.Filter(_events, kind, showAxis))
                _eventsList.Items.Add(entry);
            UpdateButtons();
        }

        private void UpdateButtons()
        {
            _clearButton.IsEnabled = _eventsList.HasItems;
            _copyButton.IsEnabled = _eventsList.HasItems;
        }

        private void SetStatus(string message)
        {
            _statusText.Text = message;
            _statusText.Visibility = string.IsNullOrWhiteSpace(message) ? Visibility.Collapsed : Visibility.Visible;
        }

        private void CopyEvents()
        {
            var rows = InputTestLogFormatter.SelectRows(
                _eventsList.Items.Cast<InputTestLogEntry>().ToArray(),
                _eventsList.SelectedItems.Cast<InputTestLogEntry>().ToArray());
            if (rows.Count == 0) return;
            try
            {
                var content = InputTestLogFormatter.Format(rows);
                var data = new DataObject();
                data.SetData(DataFormats.Html, content.Html);
                data.SetData(DataFormats.UnicodeText, content.Text);
                data.SetData(DataFormats.Text, content.Text);
                Clipboard.SetDataObject(data, true);
                SetStatus($"Copied {rows.Count} event{(rows.Count == 1 ? "" : "s")}.");
            }
            catch (Exception error) { SetStatus("Could not copy events: " + error.Message); }
        }
        #endregion END private helpers
    }
}
