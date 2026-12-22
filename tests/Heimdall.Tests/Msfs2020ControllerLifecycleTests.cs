using Heimdall.Application;
using Heimdall.Application.Games;
using Heimdall.Domain.MultiSim;
using Heimdall.Msfs2020;
using Heimdall.TestSupport;
using Xunit;

namespace Heimdall.Tests
{
    /// <summary>Verifies adding, binding, exporting, and removing controllers in MSFS 2020 profiles.</summary>
    public sealed class Msfs2020ControllerLifecycleTests
    {
        private const string SampleXml = """
            <Version Num="3134"/>
            <FriendlyName PlatformAvailability="15">Warthog Stick</FriendlyName>
            <Device DeviceName="Joystick - HOTAS Warthog" GUID="{51FA39B0-CB32-11ED-800A-444553540000}" ProductID="1026" CompositeID="0">
            	<Context ContextName="PLANE">
            		<Action ActionName="KEY_GEAR_TOGGLE" Flag="2">
            			<Primary>
            				<KEY Information="Joystick Button 1">0</KEY>
            			</Primary>
            		</Action>
            	</Context>
            </Device>
            """;

        #region BEGIN Public
        /// <summary>AddNativeController appends a connected controller, supports per-device rebinding, exports both XML files, and RemoveController removes it cleanly.</summary>
        [Fact]
        public void Msfs2020_add_rebind_export_and_remove_controller_round_trips()
        {
            var backend = new Msfs2020ProfileBackend();
            var profile = backend.Import("default", new Dictionary<string, string> { ["warthog.xml"] = SampleXml });
            Assert.Single(profile.Devices);

            var addedGuid = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");
            var productGuid = Guid.Parse("0404044f-0000-0000-0000-504944564944");
            var detected = new DetectedDcsDevice(addedGuid, "T-Pendular-Rudder", true, ProductGuid: productGuid);
            var observation = new ControllerObservation(detected, new(1, [], []));

            var withSecond = backend.AddNativeController(profile, "T-Pendular-Rudder", observation);
            Assert.Equal(profile.ProfileId, withSecond.ProfileId);
            Assert.Equal(2, withSecond.Devices.Count);
            var addedDevice = Assert.Single(withSecond.Devices, d => d.LogicalId == "msfs:aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");
            Assert.Equal("T-Pendular-Rudder", addedDevice.Identity?.WindowsName);

            // Rebind a command specifically on the added controller
            var commandId = Msfs2020CommandCatalog.CommandId("PLANE", "KEY_AP_MASTER");
            var edit = backend.CreateRebindEdit(commandId, "Primary", ["JOY_BTN2"], BindingMode.Press, addedDevice.LogicalId);
            var rebound = edit.Apply(withSecond);
            var updatedAdded = Assert.Single(rebound.Devices, d => d.LogicalId == addedDevice.LogicalId);
            Assert.Contains(updatedAdded.Buttons, b => b.CommandId == commandId && b.SourceButton == "JOY_BTN2");

            // Export emits valid XML for both controllers
            var plan = backend.Export(rebound);
            Assert.Empty(plan.Diagnostics);
            Assert.Equal(2, plan.Files.Count);
            Assert.Contains("warthog.xml", plan.Files.Keys);
            Assert.Contains("T-Pendular-Rudder.xml", plan.Files.Keys);
            Assert.Contains("KEY_AP_MASTER", plan.Files["T-Pendular-Rudder.xml"], StringComparison.Ordinal);
            Assert.DoesNotContain("KEY_AP_MASTER", plan.Files["warthog.xml"], StringComparison.Ordinal);

            // Removing the added controller restores a single-device profile
            var removal = backend.RemoveController(rebound, addedDevice.LogicalId);
            Assert.Single(removal.Profile.Devices);
            Assert.Single(removal.RemainingIds);

            // Clearing on an additional controller and removing the primary controller promotes the remaining controller
            var clearedAdded = backend.CreateClearEdit(commandId, "Primary", addedDevice.LogicalId).Apply(rebound);
            var afterClear = Assert.Single(clearedAdded.Devices, d => d.LogicalId == addedDevice.LogicalId);
            Assert.Empty(afterClear.Buttons);

            var primaryId = profile.Devices[0].LogicalId;
            var removePrimary = backend.RemoveController(clearedAdded, primaryId);
            Assert.Equal(addedDevice.LogicalId, Assert.Single(removePrimary.Profile.Devices).LogicalId);

            // Unknown device ID throws
            Assert.Throws<InvalidOperationException>(() => backend.RemoveController(rebound, "msfs:missing"));

            // Removing the last remaining controller is rejected
            Assert.Throws<InvalidOperationException>(() => backend.RemoveController(removal.Profile, removal.Profile.Devices[0].LogicalId));
        }

        /// <summary>GameProfileSession exposes CanAddNativeControllers and stages PreviewAddNativeController / PreviewRemoveController for MSFS 2020.</summary>
        [Fact]
        public void GameProfileSession_supports_add_and_remove_controller_for_msfs2020()
        {
            var backend = new Msfs2020ProfileBackend();
            var profile = backend.Import("default", new Dictionary<string, string> { ["warthog.xml"] = SampleXml });
            var workspace = new GameWorkspace(1, Guid.NewGuid(), "MSFS Test", profile, new());
            var rudderGuid = Guid.Parse("12345678-1234-1234-1234-123456789abc");
            var rudderProd = Guid.Parse("b68f044f-0000-0000-0000-504944564944");
            var rudder = new DetectedDcsDevice(rudderGuid, "T-Pendular-Rudder", true, ProductGuid: rudderProd);

            using var issuer = new OwnerLicenseTestIssuer();
            var session = new GameProfileSession(backend, workspace, issuer.Policy, [], () => [rudder]);
            Assert.True(session.CanAddNativeControllers);

            var addChange = session.PreviewAddNativeController(rudderGuid, "T-Pendular-Rudder");
            session.ApplyControllerChange(addChange);
            Assert.Equal(2, session.Snapshot.Profile.Devices.Count);
            Assert.True(session.IsPhysicalPinned(rudderGuid));

            var removeChange = session.PreviewRemoveController(addChange.ResultDeviceId!);
            session.ApplyControllerChange(removeChange);
            Assert.Single(session.Snapshot.Profile.Devices);
            Assert.False(session.IsPhysicalPinned(rudderGuid));
        }
        #endregion END Public
    }
}
