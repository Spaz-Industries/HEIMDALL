using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Heimdall.Application;
using Heimdall.Rendering;

namespace Heimdall.App
{
    /// <summary>Previews actual selected controllers at an adjustable viewing width before saving shared text settings.</summary>
    internal sealed class KneeboardTypographyWindow : Window
    {
        private readonly Slider _size = new() { Name = "PreferredSize", Minimum = 24, Maximum = 60, TickFrequency = 1, IsSnapToTickEnabled = true };
        private readonly Slider _spacing = new() { Name = "LineSpacing", Minimum = 1, Maximum = 2, TickFrequency = 0.1, IsSnapToTickEnabled = true };
        private readonly Slider _width = new() { Name = "PreviewWidth", Minimum = 300, Maximum = 1200, Value = 600, TickFrequency = 50, IsSnapToTickEnabled = true };
        private readonly ComboBox _controller = new() { Name = "ControllerChoice", Margin = new Thickness(0, 4, 0, 8) };
        private readonly CheckBox _layers = new() { Name = "SeparateLayers", Content = "Separate base and shifted layers into their own sheets", Margin = new Thickness(0, 6, 0, 6) };
        private readonly TextBlock _viewingStatus = new() { TextWrapping = TextWrapping.Wrap };
        private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap };
        private readonly StackPanel _images = new() { Name = "RenderedPages", HorizontalAlignment = HorizontalAlignment.Left };
        private readonly IReadOnlyList<(UiLayerDiagram Diagram, KneeboardComposite Page)> _controllers;
        private bool _ready;

        internal KneeboardTypographyWindow(IReadOnlyList<(UiLayerDiagram Diagram, KneeboardComposite Page)>? controllers = null, Guid? selected = null)
        {
            _controllers = controllers ?? [];
            Title = "Kneeboard text and layout"; Width = 1050; Height = 900; MinWidth = 700; MinHeight = 500;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            SetResourceReference(BackgroundProperty, "WindowBackgroundBrush"); SetResourceReference(ForegroundProperty, "PrimaryTextBrush");
            var root = new DockPanel { Margin = new Thickness(16) };
            var controls = new StackPanel(); DockPanel.SetDock(controls, Dock.Top);
            controls.Children.Add(new TextBlock { Text = "The first sheet preserves your original drawing. Text settings resize the larger functions on supplemental sheets; every sheet keeps the complete drawing.", TextWrapping = TextWrapping.Wrap });
            controls.Children.Add(new TextBlock { Text = "Controller from current workspace" });
            _controller.ItemsSource = _controllers.Select(x => x.Diagram.Title).ToArray();
            _controller.IsEnabled = _controllers.Count > 0;
            _controller.SelectedIndex = _controllers.Count == 0 ? -1 : Math.Max(0, _controllers.ToList().FindIndex(x => x.Diagram.ProfileId == selected));
            controls.Children.Add(_controller);
            AddSlider(controls, "Supplemental function text size (export pixels)", _size);
            AddSlider(controls, "Line spacing", _spacing);
            controls.Children.Add(_layers);
            AddSlider(controls, "Viewing width (screen pixels; 1200 = full export size)", _width);
            controls.Children.Add(_viewingStatus);
            var buttons = new WrapPanel();
            var apply = new Button { Name = "SaveTypography", Content = "Apply and save", Margin = new Thickness(0, 8, 8, 8), Padding = new Thickness(12, 4, 12, 4) };
            apply.Click += (_, _) =>
            {
                if (KneeboardTypographyPreferences.Store is not { } store) { _status.Text = "Profile settings are unavailable."; return; }
                if (store.TrySave(Value())) { KneeboardTypographyPreferences.NotifyApplied(); DialogResult = true; } else _status.Text = store.LastError;
            };
            var reset = new Button { Content = "Preview defaults", Margin = new Thickness(0, 8, 8, 8) };
            reset.Click += (_, _) => SetValues(KneeboardTypography.Default);
            buttons.Children.Add(apply); buttons.Children.Add(reset);
            buttons.Children.Add(new Button { Content = "Cancel", IsCancel = true, Margin = new Thickness(0, 8, 0, 8) });
            controls.Children.Add(buttons); controls.Children.Add(_status); root.Children.Add(controls);
            root.Children.Add(new ScrollViewer { Content = _images, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto });
            Content = root; NameScope.SetNameScope(this, new NameScope());
            foreach (var control in new FrameworkElement[] { _size, _spacing, _width, _controller, _layers, _images, apply }) RegisterName(control.Name, control);
            _layers.IsChecked = KneeboardTypographyPreferences.Current.SeparateLayers;
            _size.Value = KneeboardTypographyPreferences.Current.LabelSize; _spacing.Value = KneeboardTypographyPreferences.Current.LineSpacing;
            _size.ValueChanged += (_, _) => Redraw(); _spacing.ValueChanged += (_, _) => Redraw();
            _layers.Checked += (_, _) => Redraw(); _layers.Unchecked += (_, _) => Redraw();
            _width.ValueChanged += (_, _) => ResizePreview(); _controller.SelectionChanged += (_, _) => Redraw();
            Loaded += (_, _) => ResizePreview();
            DpiChanged += (_, _) => ResizePreview();
            _ready = true; Redraw();
        }
        private KneeboardTypography Value() => new(_size.Value, Math.Min(_size.Value, KneeboardTypographyPreferences.Current.MinimumSize), _spacing.Value, _layers.IsChecked == true);
        private void SetValues(KneeboardTypography value)
        {
            _ready = false; _size.Value = value.LabelSize; _spacing.Value = value.LineSpacing; _layers.IsChecked = value.SeparateLayers; _ready = true; Redraw();
        }
        private static void AddSlider(Panel panel, string title, Slider slider)
        {
            slider.ToolTip = title; System.Windows.Automation.AutomationProperties.SetName(slider, title);
            panel.Children.Add(new TextBlock { Text = title, Margin = new Thickness(0, 6, 0, 0) }); panel.Children.Add(slider);
        }
        private void ResizePreview()
        {
            foreach (var image in _images.Children.OfType<Image>()) image.Width = _width.Value / VisualTreeHelper.GetDpi(this).DpiScaleX;
            _viewingStatus.Text = string.Create(CultureInfo.InvariantCulture, $"Preview width {_width.Value:0} screen px; supplemental function text appears at about {_size.Value * _width.Value / 1200:0.#} screen px. Match the width you use in DCS; headset optics are not simulated.");
        }
        private void Redraw()
        {
            if (!_ready) return;
            _images.Children.Clear();
            if (_controller.SelectedIndex < 0) { _status.Text = "Open a DCS workspace to preview its controllers. No sample drawing is substituted."; return; }
            try
            {
                var typography = Value(); typography.Validate(); var selected = _controllers[_controller.SelectedIndex];
                var pages = DeviceKneeboardPages.Render(selected.Diagram, selected.Page with { Typography = typography });
                _status.Text = string.Create(CultureInfo.InvariantCulture, $"{selected.Diagram.Title}: {typography.LabelSize:0} px function text, spacing {typography.LineSpacing:0.0}, {pages.Count} illustrated page(s). Viewing width changes the preview only; check the exported sheets at your DCS kneeboard viewing size.");
                foreach (var bytes in pages)
                {
                    using var stream = new MemoryStream(bytes); var bitmap = new BitmapImage();
                    bitmap.BeginInit(); bitmap.CacheOption = BitmapCacheOption.OnLoad; bitmap.StreamSource = stream; bitmap.EndInit(); bitmap.Freeze();
                    _images.Children.Add(new Image { Source = bitmap, Width = _width.Value, Stretch = Stretch.Uniform, Margin = new Thickness(0, 8, 0, 8) });
                }
                ResizePreview();
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidDataException) { _status.Text = ex.Message; }
        }
    }
}
