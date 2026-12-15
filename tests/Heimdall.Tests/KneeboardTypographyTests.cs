using System.Xml.Linq;
using Heimdall.Application;
using Heimdall.Infrastructure;
using Heimdall.Rendering;
using Heimdall.Dcs;
using Heimdall.TestSupport;
using Xunit;

namespace Heimdall.Tests
{

    /// <summary>Checks final-page readability, portable settings and safe persistence.</summary>
    public sealed class KneeboardTypographyTests
    {
        #region BEGIN Public
        /// <summary>Small artwork boxes produce a readable continuation instead of illegible labels.</summary>
        [Fact]
        public void Font_sizes_are_measured_on_the_final_page_and_overflow_is_not_shrunk()
        {
            var diagram = new UiLayerDiagram("Device", null, "device.svg", 2200, 1000, [], [])
            {
                Svg = "<svg xmlns='http://www.w3.org/2000/svg'><text id='lbl-one' x='0' y='20'>Old</text></svg>",
                Controls = [new("one", "Trigger", "JOY_BTN1", 0, 0, 200, 20)]
            };
            var page = new KneeboardComposite("Device", "", new Dictionary<string, IReadOnlyList<KneeboardLabelVariant>>
            {
                ["one"] = [new("A long controller function that must remain readable", KneeboardStateColors.Base, AssignmentLayer.Module, "")]
            }, new Dictionary<string, string>(), []) { Typography = new(28, 24, 1.2) };
            var sheets = ReadableKneeboardRenderer.BuildPages(diagram, page);
            Assert.Single(sheets);
            Assert.Contains("A long controller function that must remain readable", sheets[0], StringComparison.Ordinal);
            Assert.DoesNotContain("data-kneeboard-overflow", sheets[0], StringComparison.Ordinal);
            Assert.Equal(2, DeviceKneeboardPages.Render(diagram, page).Count);
        }

        /// <summary>Only successfully persisted preferences become effective.</summary>
        [Fact]
        public void Typography_round_trips_and_invalid_values_do_not_replace_saved_preferences()
        {
            var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            try
            {
                var store = new FileKneeboardTypographyStore(directory);
                var expected = new KneeboardTypography(32, 26, 1.3);
                Assert.True(store.TrySave(expected));
                Assert.Equal(expected, new FileKneeboardTypographyStore(directory).Current);
                Assert.False(store.TrySave(new(12, 30, 1.2)));
                Assert.Equal(expected, store.Current);
            }
            finally { if (Directory.Exists(directory)) Directory.Delete(directory, true); }
        }

        /// <summary>Non-finite and inverted sizes never reach the renderer.</summary>
        [Theory]
        [InlineData(double.NaN, 20, 1.2)]
        [InlineData(28, 40, 1.2)]
        [InlineData(28, 20, 0.5)]
        public void Invalid_typography_is_rejected(double preferred, double minimum, double spacing) =>
            Assert.Throws<ArgumentOutOfRangeException>(() => new KneeboardTypography(preferred, minimum, spacing).Validate());
        /// <summary>Portable snapshots retain exact settings without modifying the original workspace.</summary>
        [Fact]
        public void Typography_is_pinned_in_portable_exports()
        {
            var workspace = MixedSnapshotFixture.Create();
            var expected = new KneeboardTypography(34, 24, 1.4);
            var pinned = expected.Pin(workspace);
            var reopened = DcsEditorSnapshotSerializer.Deserialize(DcsEditorSnapshotSerializer.Serialize(pinned));
            Assert.Equal(expected, KneeboardTypography.FromWorkspace(reopened));
            Assert.False(workspace.Sources!.ContainsKey(KneeboardTypography.SourceKey));
            Assert.Equal(KneeboardTypography.Default, KneeboardTypography.FromWorkspace(workspace));
        }

        /// <summary>A roomy callout uses the preferred size after compensating for artwork scaling.</summary>
        [Fact]
        public void Preferred_size_survives_final_page_scaling()
        {
            var diagram = new UiLayerDiagram("Device", null, "device.svg", 2260, 1000, [], [])
            {
                Svg = "<svg xmlns='http://www.w3.org/2000/svg'><text id='lbl-one' x='0' y='20'>Old</text></svg>",
                Controls = [new("one", "Trigger", "JOY_BTN1", 0, 0, 600, 160)]
            };
            var page = new KneeboardComposite("Device", "", new Dictionary<string, IReadOnlyList<KneeboardLabelVariant>>
            {
                ["one"] = [new("Trigger", KneeboardStateColors.Base, AssignmentLayer.Module, "")]
            }, new Dictionary<string, string>(), []) { Typography = new(28, 22, 1.2) };
            var xml = XDocument.Parse(Assert.Single(ReadableKneeboardRenderer.BuildPages(diagram, page)));
            var text = Assert.Single(xml.Descendants(), x => x.Attribute("data-function") is not null);
            Assert.Equal(28, (double)text.Attribute("font-size")!);
            Assert.Equal(KneeboardStateColors.ReferenceText, text.Attribute("fill")!.Value);
            Assert.Equal(2, DeviceKneeboardPages.Render(diagram, page).Count);
        }

        /// <summary>Bad stored JSON falls back without silently overwriting the damaged file.</summary>
        [Fact]
        public void Corrupt_preferences_are_reported_and_failed_writes_keep_previous_values()
        {
            var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                var path = Path.Combine(directory, "kneeboard-typography.json");
                File.WriteAllText(path, "bad json");
                var store = new FileKneeboardTypographyStore(directory);
                Assert.Equal(KneeboardTypography.Default, store.Current);
                Assert.NotNull(store.LastError);
                File.Delete(path);
                Directory.CreateDirectory(path);
                Assert.False(store.TrySave(new(40, 30, 1.5)));
                Assert.Equal(KneeboardTypography.Default, store.Current);
            }
            finally { Directory.Delete(directory, true); }
        }
        #endregion END Public

    }
}
