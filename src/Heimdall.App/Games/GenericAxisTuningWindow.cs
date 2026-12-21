using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Heimdall.Application.Games;

namespace Heimdall.App.Games
{
    /// <summary>Compact themed dialog for editing per-axis response curves in generic simulator workspaces.</summary>
    internal sealed class GenericAxisTuningWindow : Window
    {
        private static readonly string[] StandardAxes = ["X", "Y", "Z", "RX", "RY", "RZ", "Slider X", "Slider Y"];
        private readonly Dictionary<string, GenericAxisTuning> _byAxis;
        private readonly ComboBox _axisPicker = new() { Margin = new Thickness(0, 0, 0, 8) };
        private readonly TextBox _sensPlus = new() { Margin = new Thickness(0, 0, 0, 6) };
        private readonly TextBox _sensMinus = new() { Margin = new Thickness(0, 0, 0, 6) };
        private readonly TextBox _deadZone = new() { Margin = new Thickness(0, 0, 0, 6) };
        private readonly TextBox _neutral = new() { Margin = new Thickness(0, 0, 0, 6) };
        private readonly TextBox _outDeadZone = new() { Margin = new Thickness(0, 0, 0, 6) };
        private readonly TextBox _responseRate = new() { Margin = new Thickness(0, 0, 0, 10) };
        private readonly TextBlock _errorText = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) };

        #region BEGIN Public
        /// <summary>Gets the validated axis tuning selected when the user clicks Apply.</summary>
        internal GenericAxisTuning? SelectedTuning { get; private set; }

        /// <summary>Initializes the dialog with existing captured curves for the active profile.</summary>
        internal GenericAxisTuningWindow(Window owner, string gameName, IReadOnlyList<GenericAxisTuning> existing, string? initialAxis = null)
        {
            Owner = owner;
            Title = gameName + " — Axis Curves";
            Icon = ApplicationBranding.Icon;
            Width = 380;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            AppearanceManager.Attach(this);

            _byAxis = existing.ToDictionary(a => a.AxisName, StringComparer.OrdinalIgnoreCase);
            var choices = existing.Select(a => a.AxisName).Concat(StandardAxes).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            _axisPicker.ItemsSource = choices;
            _axisPicker.SelectionChanged += (_, _) => LoadAxis(_axisPicker.SelectedItem as string ?? "X");
            Content = BuildLayout();
            ApplyStyles();
            var initialMatch = !string.IsNullOrWhiteSpace(initialAxis)
                ? choices.FirstOrDefault(c => string.Equals(c, initialAxis, StringComparison.OrdinalIgnoreCase))
                : null;
            if (initialMatch is not null) _axisPicker.SelectedItem = initialMatch;
            else _axisPicker.SelectedIndex = 0;
        }
        #endregion END Public

        #region BEGIN private helpers
        private StackPanel BuildLayout()
        {
            var root = new StackPanel { Margin = new Thickness(16) };
            root.Children.Add(MakeLabel("Axis"));
            root.Children.Add(_axisPicker);
            root.Children.Add(MakeLabel("Sensitivity (+) [-100 to 100]"));
            root.Children.Add(_sensPlus);
            root.Children.Add(MakeLabel("Sensitivity (-) [-100 to 100]"));
            root.Children.Add(_sensMinus);
            root.Children.Add(MakeLabel("Deadzone [0 to 100]"));
            root.Children.Add(_deadZone);
            root.Children.Add(MakeLabel("Neutral [-100 to 100]"));
            root.Children.Add(_neutral);
            root.Children.Add(MakeLabel("Extremity deadzone [0 to 100]"));
            root.Children.Add(_outDeadZone);
            root.Children.Add(MakeLabel("Reactivity [-1 for default, or 0 to 100]"));
            root.Children.Add(_responseRate);
            root.Children.Add(_errorText);

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var apply = new Button { Content = "Apply", Padding = new Thickness(16, 5, 16, 5), Margin = new Thickness(0, 0, 8, 0), IsDefault = true };
            var cancel = new Button { Content = "Cancel", Padding = new Thickness(16, 5, 16, 5), IsCancel = true };
            apply.Click += (_, _) => ApplyClicked();
            buttons.Children.Add(apply);
            buttons.Children.Add(cancel);
            root.Children.Add(buttons);
            return root;
        }

        private TextBlock MakeLabel(string text)
        {
            var label = new TextBlock { Text = text, Margin = new Thickness(0, 0, 0, 2) };
            if (TryFindResource("AppLabel") is Style style) label.Style = style;
            return label;
        }

        private void ApplyStyles()
        {
            if (TryFindResource("AppComboBox") is Style comboStyle) _axisPicker.Style = comboStyle;
            if (TryFindResource("AppTextBox") is Style boxStyle)
            {
                foreach (var box in new[] { _sensPlus, _sensMinus, _deadZone, _neutral, _outDeadZone, _responseRate })
                    box.Style = boxStyle;
            }
        }

        private void LoadAxis(string axisName)
        {
            var tuning = _byAxis.TryGetValue(axisName, out var found)
                ? found
                : new GenericAxisTuning(axisName, 0, 0, 0, 0, 0, -1);
            _sensPlus.Text = Format(tuning.Sensitivity);
            _sensMinus.Text = Format(tuning.SensitivityMinus);
            _deadZone.Text = Format(tuning.DeadZone);
            _neutral.Text = Format(tuning.Neutral);
            _outDeadZone.Text = Format(tuning.OutDeadZone);
            _responseRate.Text = Format(tuning.ResponseRate);
            _errorText.Text = "";
        }

        private void ApplyClicked()
        {
            if (_axisPicker.SelectedItem is not string axisName || string.IsNullOrWhiteSpace(axisName)) return;
            if (!TryParseRange(_sensPlus.Text, -100, 100, "Sensitivity (+)", out var sp)
                || !TryParseRange(_sensMinus.Text, -100, 100, "Sensitivity (-)", out var sm)
                || !TryParseRange(_deadZone.Text, 0, 100, "Deadzone", out var dz)
                || !TryParseRange(_neutral.Text, -100, 100, "Neutral", out var neu)
                || !TryParseRange(_outDeadZone.Text, 0, 100, "Extremity deadzone", out var odz)
                || !TryParseRange(_responseRate.Text, -1, 100, "Reactivity", out var rr))
                return;

            SelectedTuning = new GenericAxisTuning(axisName, sp, sm, neu, dz, odz, rr);
            DialogResult = true;
            Close();
        }

        private bool TryParseRange(string text, double min, double max, string label, out double value)
        {
            if (double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value) && value >= min && value <= max)
                return true;
            _errorText.Text = $"{label} must be a number between {min} and {max}.";
            return false;
        }

        private static string Format(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);
        #endregion END private helpers
    }
}
