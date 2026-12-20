using Heimdall.Application;
using Heimdall.Application.Games;
using Xunit;

namespace Heimdall.Tests
{
    /// <summary>Verifies shared base-layer controller diagram composite projection.</summary>
    public sealed class GameDrawingProjectionTests
    {
        #region BEGIN Public
        /// <summary>CreateComposite projects distinct base-layer label variants per control and preserves optional categories.</summary>
        [Fact]
        public void CreateComposite_projects_distinct_base_labels_and_categories()
        {
            var diagram = new UiLayerDiagram("Stick", null, "stick.svg", 100, 100, [], [])
            {
                Controls =
                [
                    new HardwareGraphicControl("btn1", "Trigger", "JOY_BTN1", 0, 0, 10, 10),
                    new HardwareGraphicControl("btn2", "Pickle", "JOY_BTN2", 20, 0, 10, 10)
                ]
            };
            var categories = new Dictionary<string, string>(StringComparer.Ordinal) { ["top"] = "Weapons" };

            var composite = GameDrawingProjection.CreateComposite(
                "Stick", "Sim · Flight", diagram,
                control => control.Control == "btn1" ? ["Fire", "Fire", "fire"] : [],
                categories);

            Assert.Equal("Stick", composite.Title);
            Assert.Equal("Sim · Flight", composite.Kicker);
            Assert.Equal(["Fire", "fire"], composite.Labels["btn1"].Select(x => x.Text).ToArray());
            Assert.All(composite.Labels["btn1"], variant =>
            {
                Assert.Equal(KneeboardStateColors.Base, variant.Color);
                Assert.Equal(AssignmentLayer.Module, variant.Scope);
                Assert.Equal("", variant.ModifierChord);
            });
            Assert.Empty(composite.Labels["btn2"]);
            Assert.Equal("Weapons", composite.CategoryLabels["top"]);
            Assert.Empty(composite.Legend);
        }

        /// <summary>CreateComposite defaults to an empty category dictionary and validates required arguments.</summary>
        [Fact]
        public void CreateComposite_defaults_categories_and_validates_arguments()
        {
            var diagram = new UiLayerDiagram("Stick", null, "stick.svg", 100, 100, [], []);
            var composite = GameDrawingProjection.CreateComposite("Stick", "Sim", diagram, _ => []);

            Assert.Empty(composite.CategoryLabels);
            Assert.Throws<ArgumentNullException>(() => GameDrawingProjection.CreateComposite("Stick", "Sim", null!, _ => []));
            Assert.Throws<ArgumentNullException>(() => GameDrawingProjection.CreateComposite("Stick", "Sim", diagram, null!));
        }
        #endregion END Public
    }
}
