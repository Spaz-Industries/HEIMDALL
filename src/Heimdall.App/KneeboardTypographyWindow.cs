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

    /// <summary>Tests typography against the actual renderer before saving one shared profile preference.</summary>
    internal sealed class KneeboardTypographyWindow : Window
    {
        private readonly Slider _preferred = new() { Name = "PreferredSize", Minimum = 16, Maximum = 60, TickFrequency = 1, IsSnapToTickEnabled = true };
        private readonly Slider _minimum = new() { Name = "MinimumSize", Minimum = 16, Maximum = 60, TickFrequency = 1, IsSnapToTickEnabled = true };
        private readonly Slider _spacing = new() { Name = "LineSpacing", Minimum = 1, Maximum = 2, TickFrequency = 0.1, IsSnapToTickEnabled = true };
        private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap };
        private readonly StackPanel _images = new() { Name = "RenderedPages" };
        private readonly UiLayerDiagram _diagram;
        private readonly KneeboardComposite _page;
        private bool _ready;

        internal KneeboardTypographyWindow(UiLayerDiagram? diagram = null, KneeboardComposite? page = null)
        {
            Title = "Kneeboard text settings";
            Width = 1050; Height = 900; MinWidth = 700; MinHeight = 500;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            SetResourceReference(BackgroundProperty, "WindowBackgroundBrush");
            SetResourceReference(ForegroundProperty, "PrimaryTextBrush");
            _diagram = diagram ?? SampleDiagram();
            _page = page ?? new("Controller function preview", "Actual 1200 x 1600 export rendering",
                new Dictionary<string, IReadOnlyList<KneeboardLabelVariant>>
                {
                    ["one"] = [new("Wing incidence handle - UP", KneeboardStateColors.Base, AssignmentLayer.Module, "")],
                    ["two"] = [new("Approach lights hook bypass - CARRIER", KneeboardStateColors.Base, AssignmentLayer.Module, ""),
                        new("Alternate shifted controller function", KneeboardStateColors.ModuleShifts[0], AssignmentLayer.Module, "Shift")]
                }, new Dictionary<string, string>(), []);
            var root = new DockPanel { Margin = new Thickness(16) };
            var controls = new StackPanel(); DockPanel.SetDock(controls, Dock.Top);
            controls.Children.Add(new TextBlock { Text = "Sizes are pixels on the exported page. Labels that cannot fit continue on additional pages.", TextWrapping = TextWrapping.Wrap });
            AddSlider(controls, "Preferred label size", _preferred);
            AddSlider(controls, "Minimum readable size", _minimum);
            AddSlider(controls, "Line spacing", _spacing);
            var buttons = new WrapPanel();
            var apply = new Button { Name = "SaveTypography", Content = "Apply and save", Margin = new Thickness(0, 8, 8, 8), Padding = new Thickness(12, 4, 12, 4) };
            apply.Click += (_, _) =>
            {
                if (KneeboardTypographyPreferences.Store is not { } store) { _status.Text = "Profile settings are unavailable."; return; }
                if (store.TrySave(Value())) { KneeboardTypographyPreferences.NotifyApplied(); DialogResult = true; } else _status.Text = store.LastError;
            };
            var reset = new Button { Content = "Preview defaults", Margin = new Thickness(0, 8, 8, 8) };
            reset.Click += (_, _) => SetValues(KneeboardTypography.Default);
            var cancel = new Button { Content = "Cancel", IsCancel = true, Margin = new Thickness(0, 8, 0, 8) };
            buttons.Children.Add(apply); buttons.Children.Add(reset); buttons.Children.Add(cancel);
            controls.Children.Add(buttons); controls.Children.Add(_status);
            root.Children.Add(controls);
            root.Children.Add(new ScrollViewer { Content = _images, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            Content = root;
            NameScope.SetNameScope(this, new NameScope());
            foreach (var control in new FrameworkElement[] { _preferred, _minimum, _spacing, _images, apply })
                RegisterName(control.Name, control);
            SetValues(KneeboardTypographyPreferences.Current);
            _preferred.ValueChanged += (_, _) => Redraw(); _minimum.ValueChanged += (_, _) => Redraw(); _spacing.ValueChanged += (_, _) => Redraw();
            _ready = true; Redraw();
        }
        private KneeboardTypography Value() => new(_preferred.Value, _minimum.Value, _spacing.Value);
        private void SetValues(KneeboardTypography value)
        {
            _ready = false;
            _preferred.Value = value.PreferredSize; _minimum.Value = value.MinimumSize; _spacing.Value = value.LineSpacing;
            _ready = true; Redraw();
        }
        private static void AddSlider(Panel panel, string title, Slider slider)
        {
            slider.ToolTip = title;
            System.Windows.Automation.AutomationProperties.SetName(slider, title);
            panel.Children.Add(new TextBlock { Text = title, Margin = new Thickness(0, 6, 0, 0) });
            panel.Children.Add(slider);
        }
        private void Redraw()
        {
            if (!_ready) return;
            _images.Children.Clear();
            try
            {
                var typography = Value(); typography.Validate();
                var pages = DeviceKneeboardPages.Render(_diagram, _page with { Typography = typography });
                _status.Text = string.Create(CultureInfo.InvariantCulture, $"Preferred {typography.PreferredSize:0} px; minimum {typography.MinimumSize:0} px; spacing {typography.LineSpacing:0.0}. {pages.Count} page(s). Preview is scaled to this window; check the exported page in your cockpit.");
                foreach (var bytes in pages)
                {
                    using var stream = new MemoryStream(bytes);
                    var bitmap = new BitmapImage(); bitmap.BeginInit(); bitmap.CacheOption = BitmapCacheOption.OnLoad; bitmap.StreamSource = stream; bitmap.EndInit(); bitmap.Freeze();
                    _images.Children.Add(new Image { Source = bitmap, Stretch = Stretch.Uniform, MaxWidth = 800, Margin = new Thickness(0, 8, 0, 8) });
                }
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidDataException) { _status.Text = ex.Message; }
        }
        private static UiLayerDiagram SampleDiagram() => new("Controller", null, "preview.svg", 1600, 900, [], [])
        {
            Svg = "<svg xmlns='http://www.w3.org/2000/svg' width='1600' height='900'><rect x='600' y='250' width='400' height='400' fill='#334155'/><rect x='40' y='100' width='450' height='70' fill='none' stroke='#94a3b8'/><text id='lbl-one' x='45' y='130'/><rect x='40' y='250' width='450' height='70' fill='none' stroke='#94a3b8'/><text id='lbl-two' x='45' y='280'/></svg>",
            Controls = [new("one", "Wing incidence", "JOY_BTN3", 40, 100, 450, 70), new("two", "Hook bypass", "JOY_BTN13", 40, 250, 450, 70)]
        };
    }
}
