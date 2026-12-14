using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Heimdall.Application;
using Heimdall.Infrastructure;
using Heimdall.TestSupport;
using Heimdall.Dcs;

namespace Heimdall.App.Smoke
{

    /// <summary>Exercises the actual typography dialog's rendered preview and persistent Apply action.</summary>
    internal static class KneeboardTypographySmoke
    {
        internal static void Verify()
        {
            var directory = Path.Combine(Path.GetTempPath(), "heimdall-type-" + Guid.NewGuid().ToString("N"));
            var previous = KneeboardTypographyPreferences.Store;
            try
            {
                KneeboardTypographyPreferences.Store = new FileKneeboardTypographyStore(directory);
                var diagram = new UiLayerDiagram("Actual PTO2 test", null, "device.svg", 1000, 800, [], [])
                {
                    ProfileId = Guid.NewGuid(), Svg = "<svg xmlns='http://www.w3.org/2000/svg' width='1000' height='800'><rect x='250' y='250' width='500' height='400' fill='gray'/></svg>",
                    Controls = [new("one", "Wing incidence", "JOY_BTN3", 0, 0, 100, 12)]
                };
                var page = new KneeboardComposite("Actual controller preview", "", new Dictionary<string, IReadOnlyList<KneeboardLabelVariant>>
                    { ["one"] = [new("Wing incidence handle UP", KneeboardStateColors.Base, AssignmentLayer.Module, "")] }, new Dictionary<string, string>(), []);
                var window = new KneeboardTypographyWindow([(diagram, page)], diagram.ProfileId);
                Exception? failure = null;
                window.Loaded += (_, _) => window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
                {
                    try
                    {
                        ((Slider)WorkspaceUi.Find(window, "PreferredSize")!).Value = 34;
                        if (((ComboBox)WorkspaceUi.Find(window, "ControllerChoice")!).SelectedIndex != 0)
                            throw new InvalidOperationException("The actual selected controller was not previewed.");
                        ((Slider)WorkspaceUi.Find(window, "LineSpacing")!).Value = 1.3;
                        var images = (StackPanel)WorkspaceUi.Find(window, "RenderedPages")!;
                        if (images.Children.Count == 0 || images.Children.OfType<Image>().Any(x => x.Source is null))
                            throw new InvalidOperationException("Typography preview produced no image.");
                        window.UpdateLayout();
                        var renderedWidth = images.Children.OfType<Image>().First().ActualWidth * System.Windows.Media.VisualTreeHelper.GetDpi(window).DpiScaleX;
                        if (Math.Abs(renderedWidth - ((Slider)WorkspaceUi.Find(window, "PreviewWidth")!).Value) > 1)
                            throw new InvalidOperationException("Preview screen width did not account for Windows display scaling.");
                        ((Button)WorkspaceUi.Find(window, "SaveTypography")!).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    }
                    catch (Exception ex) { failure = ex; window.Close(); }
                }));
                if (window.ShowDialog() != true || failure is not null)
                    throw new InvalidOperationException("Typography dialog did not save.", failure);
                if (new FileKneeboardTypographyStore(directory).Current != new KneeboardTypography(34, 22, 1.3))
                    throw new InvalidOperationException("Saved typography did not reopen.");
                var cancelled = new KneeboardTypographyWindow();
                cancelled.Show();
                ((Slider)WorkspaceUi.Find(cancelled, "PreferredSize")!).Value = 42;
                cancelled.Close();
                if (KneeboardTypographyPreferences.Current.PreferredSize != 34)
                    throw new InvalidOperationException("Closing the preview changed saved typography.");
                var workspace = MixedSnapshotFixture.Create();
                var editor = new DcsModuleWorkspaceWindow(new DcsModuleWorkspaceViewModel(workspace), deviceDiscovery: new EmptyDeviceDiscovery());
                try
                {
                    editor.Show();
                    var view = WorkspaceUi.Navigate(editor, "Kneeboards");
                    var list = (ListBox)view.FindName("KneeboardList");
                    var ordered = workspace.Pages.OrderBy(x => x.Order).ToArray();
                    list.SelectedIndex = Array.FindIndex(ordered, x => x.Kind == Heimdall.Domain.KneeboardPageKind.Device);
                    editor.UpdateLayout();
                    var image = (Image)view.FindName("KneeboardPreview");
                    var before = image.Source;
                    if (before is null) throw new InvalidOperationException("Reference sheet was not generated.");
                    ((Button)view.FindName("RebuildReferenceSheet")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    if (ReferenceEquals(before, image.Source) || image.Source is null || !((TextBlock)view.FindName("KneeboardCaption")).Text.StartsWith("Rebuilt", StringComparison.Ordinal))
                        throw new InvalidOperationException("Explicit reference-sheet rebuild did not regenerate its image.");
                    var rebuilt = image.Source;
                    WorkspaceUi.Navigate(editor, "Devices");
                    WorkspaceUi.Navigate(editor, "Kneeboards");
                    if (ReferenceEquals(rebuilt, image.Source)) throw new InvalidOperationException("Returning to Reference Sheets left a stale preview.");
                }
                finally { editor.Close(); }
            }
            finally
            {
                KneeboardTypographyPreferences.Store = previous;
                if (Directory.Exists(directory)) Directory.Delete(directory, true);
            }
        }
    }
}
