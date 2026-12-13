using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Heimdall.Application;
using Heimdall.Domain;
using Heimdall.App;

namespace Heimdall.App.Smoke
{
    /// <summary>Checks that translucent assignment callouts contain only the current caption.</summary>
    public static class AssignmentsLabelSmoke
    {
        #region BEGIN Public
        /// <summary>Detects placeholder ghost text beneath assigned callouts at multiple control opacities.</summary>
        public static void Verify()
        {
            var module = new DcsModule(Guid.NewGuid(), "LABELS", "Assignment label regression");
            var profile = new DcsDeviceProfile(Guid.NewGuid(), "tm-tpr", null, "Rudder", "Rudder.diff.lua");
            var secondProfile = new DcsDeviceProfile(Guid.NewGuid(), "other-test", null, "Second controller", "Second.diff.lua");
            var slot = new DcsDraftAssignmentSlot(module.Id, profile.Id, AssignmentLayer.Module, BindingSection.Axis, "JOY_X");
            var graphic = new UiLayerDiagram("Rudder", null, "rudder.svg", 240, 90, [], [])
            {
                ProfileId = profile.Id,
                Svg = "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 240 90'>" +
                    "<rect width='240' height='90' fill='black'/><!-- box:axis -->" +
                    "<rect x='20' y='20' width='200' height='50' fill='black'/>" +
                    "<text id='lbl-axis' x='120' y='48' text-anchor='middle' fill='white'>Original label</text></svg>",
                Controls = [new("axis", "Axis", "JOY_X", 20, 20, 200, 50, true)]
            };
            var secondGraphic = graphic with
            {
                ProfileId = secondProfile.Id,
                Device = "Second controller",
                Controls = [new("pto2-button-7", "JOY_BTN7", "JOY_BTN7", 20, 20, 200, 50)],
                Svg = graphic.Svg.Replace("black", "navy", StringComparison.Ordinal)
                    .Replace("axis", "pto2-button-7", StringComparison.Ordinal)
            };
            var workspace = new DcsEditorWorkspaceSnapshot(new(module, [profile, secondProfile], [], [], "smoke"), [], [],
                [graphic, secondGraphic],
                [new("X", "X", "Axis", true)], [], [new(slot, new("X", "X", true, AssignmentLayer.Module))],
                new Dictionary<string, string>(), new Dictionary<string, string> { ["config/kneeboard.json"] = "{}" });
            var window = new DcsModuleWorkspaceWindow(new DcsModuleWorkspaceViewModel(workspace),
                deviceDiscovery: new EmptyDeviceDiscovery(), persistLayout: false);
            try
            {
                window.Show();
                var view = WorkspaceUi.Navigate(window, "Assignments");
                var devices = (ComboBox)view.FindName("DeviceChoice")!;
                devices.SelectedValue = profile.Id;
                view.Resources["ControlForegroundBrush"] = Brushes.Gold;
                view.Resources["AccentTextBrush"] = Brushes.Gold;
                ThemeControlSmoke.Pump(window);
                AssignmentEditingConformanceSmoke.Verify((Heimdall.App.Games.GameAssignmentsView)view, window.DcsContext);
                var diagram = (Canvas)view.FindName("Diagram")!;
                var surface = diagram.Children.OfType<Canvas>().Single();
                var captions = surface.Children.OfType<Border>().ToArray();
                if (captions.Length != 1 || captions[0].Tag is not HardwareGraphicControl ||
                    captions[0].Child is not TextBlock { Text: "X" })
                    throw new InvalidOperationException("Assignments rendered an extra placeholder caption or lost its current assignment.");

                var blue = (Color)ColorConverter.ConvertFromString(KneeboardStateColors.Base);
                if (captions[0] is not ContrastOutlineBorder || (captions[0].BorderBrush as SolidColorBrush)?.Color != blue ||
                    (((TextBlock)captions[0].Child).Foreground as SolidColorBrush)?.Color != blue)
                    throw new InvalidOperationException("Assignments Base retained theme gold instead of shared blue state ink.");

                var assignedText = (TextBlock)captions[0].Child;
                if (assignedText.Opacity != KneeboardStateColors.TextOpacity || assignedText.FontStyle != System.Windows.FontStyles.Normal)
                    throw new InvalidOperationException("Assigned DCS text did not use the shared assigned appearance.");
                foreach (var opacity in new[] { 1.0, .35, 0.0 })
                {
                    view.Resources["ControlBackgroundBrush"] = new SolidColorBrush(Color.FromArgb((byte)(255 * opacity), 0, 0, 0));
                    ThemeControlSmoke.Pump(window);
                    var bitmap = new RenderTargetBitmap(240, 90, 96, 96, PixelFormats.Pbgra32);
                    bitmap.Render(surface);
                    var pixels = new byte[240 * 90 * 4];
                    bitmap.CopyPixels(pixels, 240 * 4, 0);
                    // This area is inside the callout, left of the narrow current caption "X".
                    // The old "Unassigned" mask drew visible letters here through translucent backgrounds.
                    for (var y = 25; y < 65; y++)
                        for (var x = 75; x < 108; x++)
                        {
                            var offset = (y * 240 + x) * 4;
                            if (pixels[offset] > 8 || pixels[offset + 1] > 8 || pixels[offset + 2] > 8)
                                throw new InvalidOperationException($"Ghost callout text is visible at control opacity {opacity}.");
                        }
                }
                ThemeControlSmoke.SaveImage(window, "assignments-single-caption-transparent");
                var deviceSource = devices.ItemsSource;
                var firstArtwork = surface.Children.OfType<Image>().Single().Source;
                devices.SelectedValue = secondProfile.Id;
                ThemeControlSmoke.Pump(window);
                var secondArtwork = diagram.Children.OfType<Canvas>().Single().Children.OfType<Image>().Single().Source;
                var unassigned = diagram.Children.OfType<Canvas>().Single().Children.OfType<Border>().Single();
                if (unassigned.Child is not TextBlock { Text: "BTN_7 - FLAP - FULL" })
                    throw new InvalidOperationException("Unassigned DCS callout lost its physical input and authored caption.");
                var dcsHint = (TextBlock)unassigned.Child;
                var muted = (Color)ColorConverter.ConvertFromString(KneeboardStateColors.Unassigned);
                if ((dcsHint.Foreground as SolidColorBrush)?.Color != muted || dcsHint.Effect is not null ||
                    dcsHint.Opacity != KneeboardStateColors.TextOpacity * KneeboardStateColors.UnassignedOpacity ||
                    dcsHint.FontStyle != System.Windows.FontStyles.Italic)
                    throw new InvalidOperationException("Unassigned DCS hint looks like an assigned command.");
                ((ComboBox)view.FindName("InputPicker")!).SelectedValue = "JOY_BTN7";
                ThemeControlSmoke.Pump(window);
                if (((TextBox)view.FindName("LabelEditor")!).Text.Length != 0)
                    throw new InvalidOperationException("An editor-only unassigned hint leaked into the saved label editor.");
                var sharedCanvas = new Canvas();
                sharedCanvas.Resources["ControlForegroundBrush"] = Brushes.Gold;
                var presenter = new Heimdall.App.Games.HardwareDiagramPresenter(sharedCanvas);
                var emptyPage = new KneeboardComposite("", "", new Dictionary<string, IReadOnlyList<KneeboardLabelVariant>>(),
                    new Dictionary<string, string>(), []);
                presenter.Show(secondGraphic, emptyPage, new Heimdall.App.Games.HardwareDiagramInteractions(null));
                if (presenter.Regions.Single().Outline.Child is not TextBlock { Text: "BTN_7 - FLAP - FULL" })
                    throw new InvalidOperationException("Shared game editor omitted the unassigned input hint.");
                var hint = (TextBlock)presenter.Regions.Single().Outline.Child;
                if ((hint.Foreground as SolidColorBrush)?.Color != muted || hint.Opacity != dcsHint.Opacity ||
                    hint.FontStyle != dcsHint.FontStyle)
                    throw new InvalidOperationException("Shared editor and DCS unassigned hints use different appearance policies.");
                sharedCanvas.Resources["ControlForegroundBrush"] = Brushes.LimeGreen;
                if ((hint.Foreground as SolidColorBrush)?.Color != muted)
                    throw new InvalidOperationException("A general UI color overrode the semantic unassigned hint color.");
                var assignedPage = emptyPage with
                {
                    Labels = new Dictionary<string, IReadOnlyList<KneeboardLabelVariant>>
                    {
                        ["pto2-button-7"] = [new("Assigned", "#ffffff", AssignmentLayer.Module, "")]
                    }
                };
                presenter.Show(secondGraphic, assignedPage, new Heimdall.App.Games.HardwareDiagramInteractions(null));
                if (presenter.Regions.Single().Outline.Child is not null || emptyPage.Labels.Count != 0)
                    throw new InvalidOperationException("An editor hint covered an assignment or mutated the render projection.");
                if (ReferenceEquals(firstArtwork, secondArtwork))
                    throw new InvalidOperationException("Switching to distinct DCS artwork reused the previous controller image.");
                devices.SelectedValue = profile.Id;
                ThemeControlSmoke.Pump(window);
                var restored = diagram.Children.OfType<Canvas>().Single().Children.OfType<Image>().Single().Source;
                if (!ReferenceEquals(firstArtwork, restored) || !ReferenceEquals(deviceSource, devices.ItemsSource))
                    throw new InvalidOperationException("Revisiting a DCS controller rerasterized its artwork or republished the unchanged controller list.");
            }
            finally { window.Close(); }
        }
        #endregion END Public
    }
}
