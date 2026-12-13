using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Heimdall.Application;
using Heimdall.Infrastructure;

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
                var window = new KneeboardTypographyWindow();
                Exception? failure = null;
                window.Loaded += (_, _) => window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
                {
                    try
                    {
                        ((Slider)WorkspaceUi.Find(window, "PreferredSize")!).Value = 34;
                        ((Slider)WorkspaceUi.Find(window, "MinimumSize")!).Value = 26;
                        ((Slider)WorkspaceUi.Find(window, "LineSpacing")!).Value = 1.3;
                        var images = (StackPanel)WorkspaceUi.Find(window, "RenderedPages")!;
                        if (images.Children.Count == 0 || images.Children.OfType<Image>().Any(x => x.Source is null))
                            throw new InvalidOperationException("Typography preview produced no image.");
                        ((Button)WorkspaceUi.Find(window, "SaveTypography")!).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    }
                    catch (Exception ex) { failure = ex; window.Close(); }
                }));
                if (window.ShowDialog() != true || failure is not null)
                    throw new InvalidOperationException("Typography dialog did not save.", failure);
                if (new FileKneeboardTypographyStore(directory).Current != new KneeboardTypography(34, 26, 1.3))
                    throw new InvalidOperationException("Saved typography did not reopen.");
                var cancelled = new KneeboardTypographyWindow();
                cancelled.Show();
                ((Slider)WorkspaceUi.Find(cancelled, "PreferredSize")!).Value = 42;
                cancelled.Close();
                if (KneeboardTypographyPreferences.Current.PreferredSize != 34)
                    throw new InvalidOperationException("Closing the preview changed saved typography.");
            }
            finally
            {
                KneeboardTypographyPreferences.Store = previous;
                if (Directory.Exists(directory)) Directory.Delete(directory, true);
            }
        }
    }
}
