using System.IO.Compression;
using Heimdall.Msfs2020;
using Xunit;

namespace Heimdall.Tests
{
    /// <summary>Verifies turn-key MSFS 2020 container deployment, automatic ZIP backup, and restore.</summary>
    public sealed class Msfs2020ContainerDeployerTests
    {
        private const string WarthogOriginalXml = """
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
        /// <summary>PlanDeployment matches existing wgs containers, reports missing ones, deploys atomically with backup, and RestoreBackup reverts verbatim.</summary>
        [Fact]
        public void Msfs2020_deployer_matches_backs_up_writes_and_restores_wgs_containers()
        {
            var root = Path.Combine(Path.GetTempPath(), "heimdall-msfs-deploy-" + Guid.NewGuid().ToString("N"));
            var wgs = Path.Combine(root, "wgs");
            var containerDir = Path.Combine(wgs, "000901F79083D334_00000000000000000000000069F80140", "AABBCCDD11223344");
            var containerFile = Path.Combine(containerDir, "95DEA1ED156A498B819771FB5E619855");
            var backups = Path.Combine(root, "backups");
            Directory.CreateDirectory(containerDir);

            try
            {
                File.WriteAllText(containerFile, WarthogOriginalXml);

                var backend = new Msfs2020ProfileBackend();
                var imported = backend.Import("default", new Dictionary<string, string> { ["95DEA1ED156A498B819771FB5E619855"] = WarthogOriginalXml });
                // Rebind an action on Warthog so deployed payload differs from original
                var edited = backend.CreateRebindEdit(
                    Msfs2020CommandCatalog.CommandId("PLANE", "KEY_AP_MASTER"),
                    "Primary", ["JOY_BTN2"], Domain.MultiSim.BindingMode.Press).Apply(imported);
                // Add a second controller that has NO container in wgs yet
                var withUnmatched = backend.AddNativeController(edited, "T-Pendular-Rudder");

                var plan = backend.PlanDeployment(withUnmatched, wgs);
                Assert.Single(plan.Matched);
                Assert.Equal(containerFile, plan.Matched[0].TargetFilePath);
                Assert.Single(plan.Unmatched);
                Assert.Equal("T-Pendular-Rudder", plan.Unmatched[0].ControllerName);
                Assert.Contains("custom profile", plan.Unmatched[0].Reason, StringComparison.OrdinalIgnoreCase);

                var result = backend.ExecuteDeployment(plan, backups);
                Assert.True(File.Exists(result.BackupZipPath));
                Assert.Single(result.WrittenFiles);
                Assert.Contains("KEY_AP_MASTER", File.ReadAllText(containerFile), StringComparison.Ordinal);

                // Restore reverts the container file to the original XML
                backend.RestoreBackup(result.BackupZipPath, wgs);
                var restored = File.ReadAllText(containerFile);
                Assert.DoesNotContain("KEY_AP_MASTER", restored, StringComparison.Ordinal);
                Assert.Contains("KEY_GEAR_TOGGLE", restored, StringComparison.Ordinal);

                // DeviceName fallback matches when GUID differs
                var renamedGuidXml = WarthogOriginalXml.Replace("51FA39B0-CB32-11ED-800A-444553540000", "99999999-CB32-11ED-800A-444553540000", StringComparison.Ordinal);
                var otherProfile = backend.Import("default", new Dictionary<string, string> { ["other.xml"] = renamedGuidXml });
                var namePlan = backend.PlanDeployment(otherProfile, wgs);
                Assert.Single(namePlan.Matched);
                Assert.Equal(containerFile, namePlan.Matched[0].TargetFilePath);
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
            }
        }

        /// <summary>Deployer rejects missing folders, empty plans, and Zip Slip backup entries.</summary>
        [Fact]
        public void Msfs2020_deployer_validates_errors_and_blocks_zip_slip()
        {
            var root = Path.Combine(Path.GetTempPath(), "heimdall-msfs-deploy-err-" + Guid.NewGuid().ToString("N"));
            var wgs = Path.Combine(root, "wgs");
            Directory.CreateDirectory(wgs);
            try
            {
                var backend = new Msfs2020ProfileBackend();
                var profile = backend.Import("default", new Dictionary<string, string> { ["stick.xml"] = WarthogOriginalXml });

                Assert.Throws<DirectoryNotFoundException>(() => backend.PlanDeployment(profile, Path.Combine(root, "missing")));
                var emptyPlan = backend.PlanDeployment(profile, wgs);
                Assert.Empty(emptyPlan.Matched);
                Assert.Single(emptyPlan.Unmatched);
                Assert.Throws<InvalidOperationException>(() => backend.ExecuteDeployment(emptyPlan, Path.Combine(root, "backups")));

                var badZip = Path.Combine(root, "bad.zip");
                using (var archive = ZipFile.Open(badZip, ZipArchiveMode.Create))
                {
                    var entry = archive.CreateEntry("../escape.xml");
                    using var writer = new StreamWriter(entry.Open());
                    writer.Write(WarthogOriginalXml);
                }
                Assert.Throws<InvalidDataException>(() => backend.RestoreBackup(badZip, wgs));
                Assert.Throws<FileNotFoundException>(() => backend.RestoreBackup(Path.Combine(root, "nope.zip"), wgs));
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
            }
        }
        #endregion END Public
    }
}
