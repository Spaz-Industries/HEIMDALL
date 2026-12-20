using Heimdall.Application;
using Heimdall.Application.Games;
using Xunit;

namespace Heimdall.Tests
{
    /// <summary>Verifies that a new IGameSimulatorModule plugs into SimulatorCatalog and backend workflows cleanly.</summary>
    public sealed class GameSimulatorModuleTests
    {
        #region BEGIN Public
        /// <summary>A new simulator module registers in SimulatorCatalog and runs import, catalog, drawing, and export without modifying core code.</summary>
        [Fact]
        public void Custom_simulator_module_plugs_into_catalog_and_shared_workflows()
        {
            var module = new StubSimulatorModule();
            var catalog = SimulatorCatalog.Default.With(module.Descriptor);

            Assert.Equal("Microsoft Flight Simulator 2020", catalog.DisplayNameFor("msfs-2020"));
            Assert.Equal("Aircraft control profiles", catalog.Find("msfs-2020")?.CardSubtitle);
            Assert.Equal("Select controls profile →", catalog.Find("msfs-2020")?.CardActionLabel);
            Assert.Equal("MSFS 2020 XML (*.xml)|*.xml", module.ImportFileFilter);
            Assert.Equal("Import MSFS 2020 profile", module.ImportDialogTitle);

            var backend = module.CreateBackend();
            var profile = backend.Import(module.DefaultContextId, new Dictionary<string, string> { ["profile.xml"] = "<Profile />" });
            Assert.Equal("msfs-2020", profile.BackendId);
            Assert.Single(backend.GetCatalog(profile).Commands);
            Assert.True(backend.Validate(profile, backend.ValidationDefinition).IsValid);

            var exported = backend.Export(profile);
            Assert.Equal("<Profile />", exported.Files["profile.xml"]);

            var diagram = new UiLayerDiagram("Stick", null, "stick.svg", 100, 100, [], [])
            {
                Controls = [new HardwareGraphicControl("axis-y", "Pitch", "JOY_Y", 0, 0, 10, 10, true)]
            };
            var composite = GameDrawingProjection.CreateComposite("Stick", module.Descriptor.DisplayName, diagram, _ => ["Elevator Axis"]);
            Assert.Equal("Elevator Axis", composite.Labels["axis-y"].Single().Text);
        }
        #endregion END Public
    }
}
