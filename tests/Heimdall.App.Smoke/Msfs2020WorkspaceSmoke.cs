using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Heimdall.App.Games;
using Heimdall.Application;
using Heimdall.Application.Games;
using Heimdall.Domain.MultiSim;
using Heimdall.Infrastructure;
using Heimdall.Msfs2020;
using Heimdall.TestSupport;

namespace Heimdall.App.Smoke
{
    /// <summary>Verifies MSFS 2020 GenericGameWorkspaceWindow, unified InputTestEventsPanel, Capture UX, multi-controller Export Pack, and wgs deploy/restore.</summary>
    public static class Msfs2020WorkspaceSmoke
    {
        private const string SampleXml = """
            <Version Num="3134"/>
            <FriendlyName PlatformAvailability="15">Warthog Stick</FriendlyName>
            <Device DeviceName="Joystick - HOTAS Warthog" GUID="{51FA39B0-CB32-11ED-800A-444553540000}" ProductID="1026" CompositeID="0">
            	<Context ContextName="PLANE">
            		<Action ActionName="KEY_AILERON_TRIM_LEFT" Flag="2">
            			<Primary>
            				<KEY Information="Joystick Button 12">11</KEY>
            			</Primary>
            		</Action>
            		<Action ActionName="KEY_RUDDER_TRIM_LEFT" Flag="2">
            			<Secondary>
            				<KEY Information="Joystick Button 7">6</KEY>
            				<KEY Information="Joystick Button 12">11</KEY>
            			</Secondary>
            		</Action>
            	</Context>
            </Device>
            """;

        #region BEGIN Public
        /// <summary>Runs all MSFS 2020, unified Events panel, and standardized Capture smoke assertions.</summary>
        public static void Verify()
        {
            var previous = EditionAccess.Policy;
            var root = Path.Combine(Path.GetTempPath(), "heimdall-msfs-smoke-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            using var issuer = new OwnerLicenseTestIssuer();
            try
            {
                EditionAccess.SetForTests(issuer.Policy);
                VerifyInputTestEventsPanel();
                VerifyCaptureButtonContract();
                VerifyWorkspaceAndMultiControllerPack(root, issuer.Policy);
            }
            finally
            {
                EditionAccess.SetForTests(previous);
                if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
            }
        }
        #endregion END Public

        #region BEGIN private helpers
        private static void VerifyInputTestEventsPanel()
        {
            var panel = new InputTestEventsPanel();
            var host = new Window { Width = 640, Height = 420, Content = panel };
            host.Show();
            ThemeControlSmoke.Pump(host);
            try
            {
                var combo = FindDescendants<ComboBox>(panel).Single();
                var check = FindDescendants<CheckBox>(panel).Single();
                var list = FindDescendants<ListBox>(panel).Single();
                var buttons = FindDescendants<Button>(panel).ToArray();
                var clear = buttons.Single(b => Equals(b.Content, "Clear log"));
                var copy = buttons.Single(b => Equals(b.Content, "Copy events"));

                var filterLabels = combo.Items.Cast<object>().Select(x => x.ToString()).ToArray();
                if (!filterLabels.SequenceEqual(["Both", "Press", "Release"]))
                    throw new InvalidOperationException("InputTestEventsPanel filter dropdown must match DCS (Both/Press/Release).");
                if (check.IsChecked != false)
                    throw new InvalidOperationException("InputTestEventsPanel Show axis values must default to unchecked.");
                if (clear.IsEnabled || copy.IsEnabled)
                    throw new InvalidOperationException("InputTestEventsPanel Clear/Copy must be disabled when empty.");

                var guid = Guid.Parse("51fa39b0-cb32-11ed-800a-444553540000");
                var now = DateTime.Now;
                panel.AddEntry(new InputTestLogEntry(now, guid, "JOY_BTN12", "Press", 1.0, "Base", "Aileron Trim Left"));
                panel.AddEntry(new InputTestLogEntry(now, guid, "JOY_BTN12", "Press", 1.0, "JOY_BTN7", "Rudder Trim Left"));
                panel.AddEntry(new InputTestLogEntry(now, guid, "JOY_BTN12", "Release", 0.0, "JOY_BTN7", "Rudder Trim Left"));
                panel.AddEntry(new InputTestLogEntry(now, guid, "JOY_X", "Position", 0.75, "Base", "Ailerons Axis"));

                if (list.Items.Count != 3)
                    throw new InvalidOperationException($"Expected 3 button events with Show axis values unchecked, got {list.Items.Count}.");
                if (!clear.IsEnabled || !copy.IsEnabled)
                    throw new InvalidOperationException("Clear/Copy buttons should enable when events are present.");

                check.IsChecked = true;
                if (list.Items.Count != 4)
                    throw new InvalidOperationException($"Expected 4 events with Show axis values checked, got {list.Items.Count}.");

                check.IsChecked = false;
                combo.SelectedIndex = 1; // Press
                if (list.Items.Count != 2 || list.Items.Cast<InputTestLogEntry>().Any(e => e.Transition != "Press"))
                    throw new InvalidOperationException("Press filter did not isolate Press events.");

                combo.SelectedIndex = 2; // Release
                if (list.Items.Count != 1 || ((InputTestLogEntry)list.Items[0]).Transition != "Release")
                    throw new InvalidOperationException("Release filter did not isolate Release events.");

                clear.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                if (list.Items.Count != 0 || clear.IsEnabled || copy.IsEnabled)
                    throw new InvalidOperationException("Clear log did not empty list and disable Clear/Copy.");
            }
            finally
            {
                host.Close();
            }
        }

        private static void VerifyCaptureButtonContract()
        {
            var button = new Button();
            var disconnected = InputCaptureAvailability.Evaluate(true, true, false, running: false, testingOrBusy: false);
            GenericDirectInputCapture.ApplyButtonState(button, disconnected);
            if (button.IsEnabled || !Equals(button.Content, "Capture…") || !ToolTipService.GetShowOnDisabled(button))
                throw new InvalidOperationException("Disconnected Capture button must be disabled with disabled-visible tooltip.");

            var ready = InputCaptureAvailability.Evaluate(true, true, true, running: false, testingOrBusy: false);
            GenericDirectInputCapture.ApplyButtonState(button, ready);
            if (!button.IsEnabled || !Equals(button.Content, "Capture…"))
                throw new InvalidOperationException("Ready Capture button must be enabled with Capture… label.");

            var running = InputCaptureAvailability.Evaluate(true, true, true, running: true, testingOrBusy: false);
            GenericDirectInputCapture.ApplyButtonState(button, running);
            if (!button.IsEnabled || !Equals(button.Content, "Stop"))
                throw new InvalidOperationException("Running Capture button must be enabled with Stop label.");
        }

        private static void VerifyWorkspaceAndMultiControllerPack(string root, EditionPolicy policy)
        {
            var stickGuid = Guid.Parse("51fa39b0-cb32-11ed-800a-444553540000");
            var rudderGuid = Guid.Parse("22222222-cb32-11ed-800a-444553540000");
            var stickProd = Guid.Parse("0402044f-0000-0000-0000-504944564944");
            var rudderProd = Guid.Parse("b68f044f-0000-0000-0000-504944564944");
            var stick = new DetectedDcsDevice(stickGuid, "Joystick - HOTAS Warthog", true, ProductGuid: stickProd);
            var rudder = new DetectedDcsDevice(rudderGuid, "T-Pendular-Rudder", true, ProductGuid: rudderProd);

            var store = new FileGameWorkspaceStore(Path.Combine(root, "store"));
            var backend = new Msfs2020ProfileBackend();
            var profile = backend.Import("default", new Dictionary<string, string> { ["warthog.xml"] = SampleXml });
            var drawings = GameWorkspaceServices.HardwareAsync().GetAwaiter().GetResult();
            var drawingIds = drawings.Select(d => d.DeviceId).ToArray();
            var firstDrawing = drawings.First(d => d.DeviceId.Contains("warthog", StringComparison.OrdinalIgnoreCase)).DeviceId;
            var secondDrawing = drawings.First(d => d.DeviceId.Contains("tpr", StringComparison.OrdinalIgnoreCase) || d.Label.Contains("Pendular", StringComparison.OrdinalIgnoreCase)).DeviceId;
            var workspace = new GameWorkspace(1, Guid.NewGuid(), "MSFS Smoke Profile", profile,
                new Dictionary<string, GameHardwarePin>(StringComparer.Ordinal) { [profile.Devices[0].LogicalId] = new(firstDrawing, stick) });
            var session = new GameProfileSession(backend, workspace, policy, drawingIds, () => [stick, rudder]);

            // Add 2nd controller, assign & replace drawing cleanly, then save
            var addChange = session.PreviewAddNativeController(rudderGuid, "T-Pendular-Rudder");
            session.ApplyControllerChange(addChange);
            session.ChangeDrawing(addChange.ResultDeviceId!, firstDrawing);
            session.ChangeDrawing(addChange.ResultDeviceId!, null);
            session.ChangeDrawing(addChange.ResultDeviceId!, secondDrawing);
            store.Save(session.Snapshot, null);

            // Open the real MSFS 2020 GenericGameWorkspaceWindow and verify tabbed UI & buttons
            var services = new GameWorkspaceServices(store, new GameSmokeDiscovery(stick, rudder));
            using var window = new GenericGameWorkspaceWindow(new Msfs2020SimulatorModule(), services, workspace.Id);
            window.Show();
            ThemeControlSmoke.Pump(window);
            try
            {
                if (!window.Title.Contains("MSFS 2020", StringComparison.Ordinal))
                    throw new InvalidOperationException("GenericGameWorkspaceWindow did not display MSFS 2020 title.");
                var nav = FindDescendants<GameFeatureNavigation>(window).Single();
                if (nav.Items.Count != 2)
                    throw new InvalidOperationException($"Expected 2 workspace tabs (Controllers / Assignments & Testing), found {nav.Items.Count}.");
                var toolbarButtons = FindDescendants<Button>(window).Select(b => b.Content?.ToString()).ToHashSet(StringComparer.Ordinal);
                if (!toolbarButtons.Contains("Deploy to Game…") || !toolbarButtons.Contains("Restore Backup…"))
                    throw new InvalidOperationException("MSFS 2020 workspace is missing Deploy to Game… or Restore Backup… buttons.");
                ThemeControlSmoke.SaveImage(window, "msfs2020-workspace");
            }
            finally
            {
                window.Close();
            }

            // Verify multi-controller Export Pack exports PNGs for BOTH controllers
            var packDir = Path.Combine(root, "pack");
            Directory.CreateDirectory(packDir);
            var (exported, skipped) = GenericReferencePackExporter.ExportAll(
                store, backend, "MSFS 2020", SimulatorCatalog.Msfs2020.BackendId, drawings, _ => null, packDir);
            if (exported != 2 || skipped != 0)
                throw new InvalidOperationException($"Expected Export Pack to export 2 controllers (0 skipped), got exported={exported}, skipped={skipped}.");
        }

        private static IEnumerable<T> FindDescendants<T>(DependencyObject root) where T : DependencyObject
        {
            if (root is T match) yield return match;
            var count = VisualTreeHelper.GetChildrenCount(root);
            for (var i = 0; i < count; i++)
            {
                foreach (var child in FindDescendants<T>(VisualTreeHelper.GetChild(root, i)))
                    yield return child;
            }
        }
        #endregion END private helpers
    }
}
