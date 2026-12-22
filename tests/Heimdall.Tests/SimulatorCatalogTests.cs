using Heimdall.Application;
using Heimdall.Application.Games;
using Xunit;

namespace Heimdall.Tests
{
    /// <summary>Verifies declarative simulator metadata, catalog invariants, extension, and tracing/appearance integration.</summary>
    public sealed class SimulatorCatalogTests
    {
        #region BEGIN Public
        /// <summary>Default catalog resolves built-in simulators by backend ID, picker index, display name, and type prefix.</summary>
        [Fact]
        public void Default_catalog_resolves_all_built_in_simulators()
        {
            var catalog = SimulatorCatalog.Default;

            Assert.Equal(5, catalog.All.Count);
            Assert.Equal("DCS World", catalog.DisplayNameFor("dcs"));
            Assert.Equal("Elite Dangerous", catalog.DisplayNameFor("elite-dangerous"));
            Assert.Equal("Star Wars: Squadrons", catalog.DisplayNameFor("star-wars-squadrons"));
            Assert.Equal("War Thunder", catalog.DisplayNameFor("war-thunder"));
            Assert.Equal("MSFS 2020", catalog.DisplayNameFor("msfs-2020"));
            Assert.Equal("unknown-sim", catalog.DisplayNameFor("unknown-sim"));
            Assert.Equal("Unknown simulator", catalog.DisplayNameFor(null));
            Assert.Equal("Unknown simulator", catalog.DisplayNameFor("   "));
            Assert.Equal("Fallback", catalog.DisplayNameFor(null, "Fallback"));
            Assert.Equal("Fallback", catalog.DisplayNameFor("unknown-sim", "Fallback"));

            Assert.Equal("dcs", catalog.FindByPickerIndex(0)?.BackendId);
            Assert.Equal("elite-dangerous", catalog.FindByPickerIndex(1)?.BackendId);
            Assert.Equal("star-wars-squadrons", catalog.FindByPickerIndex(2)?.BackendId);
            Assert.Equal("war-thunder", catalog.FindByPickerIndex(3)?.BackendId);
            Assert.Equal("msfs-2020", catalog.FindByPickerIndex(4)?.BackendId);
            Assert.Null(catalog.FindByPickerIndex(-1));
            Assert.Null(catalog.FindByPickerIndex(99));

            Assert.Equal("Shared", catalog.TraceComponentFor(typeof(SimulatorCatalogTests)));
            Assert.False(SimulatorCatalog.Dcs.RequiresNativeHardwareLinks);
            Assert.False(SimulatorCatalog.EliteDangerous.RequiresNativeHardwareLinks);
            Assert.True(SimulatorCatalog.Squadrons.RequiresNativeHardwareLinks);
            Assert.True(SimulatorCatalog.WarThunder.RequiresNativeHardwareLinks);
            Assert.All(catalog.All, sim => Assert.True(AppearanceTargets.All.ContainsKey(sim.WorkspaceWindowKey)));
        }

        /// <summary>With registers new simulators (e.g. IL-2) without mutating the base catalog and preserves replacement semantics.</summary>
        [Fact]
        public void With_extends_catalog_immutably_and_replaces_existing_backend_ids()
        {
            var il2 = new SimulatorDescriptor("il2-sturmovik", "IL-2 Sturmovik", "IL2", "Il2", "Il2WorkspaceWindow", "IL-2 workspace", 5);
            var extended = SimulatorCatalog.Default.With(il2);

            Assert.Null(SimulatorCatalog.Default.Find("il2-sturmovik"));
            Assert.Equal(6, extended.All.Count);
            Assert.Equal("IL-2 Sturmovik", extended.DisplayNameFor("il2-sturmovik"));
            Assert.Equal("il2-sturmovik", extended.FindByPickerIndex(5)?.BackendId);

            var renamed = extended.With(il2 with { DisplayName = "IL-2 Great Battles" });
            Assert.Equal(6, renamed.All.Count);
            Assert.Equal("IL-2 Great Battles", renamed.DisplayNameFor("il2-sturmovik"));
            Assert.Equal("il2-sturmovik", renamed.FindByPickerIndex(5)?.BackendId);
        }

        /// <summary>Catalog constructor and With reject duplicate backend IDs, duplicate picker indices, and invalid picker indices.</summary>
        [Fact]
        public void Catalog_enforces_unique_backend_ids_and_unambiguous_picker_indices()
        {
            var first = new SimulatorDescriptor("sim-a", "Sim A", "SimA", "SimA", "SimAWindow", "Sim A", 0);
            var duplicateId = new SimulatorDescriptor("sim-a", "Sim A Duplicate", "SimA2", "SimA2", "SimA2Window", "Sim A 2", 1);
            var duplicateIndex = new SimulatorDescriptor("sim-b", "Sim B", "SimB", "SimB", "SimBWindow", "Sim B", 0);
            var negativeInvalid = new SimulatorDescriptor("sim-c", "Sim C", "SimC", "SimC", "SimCWindow", "Sim C", -2);
            var unlistedA = new SimulatorDescriptor("unlisted-a", "Unlisted A", "UA", "Ua", "UaWindow", "UA", -1);
            var unlistedB = new SimulatorDescriptor("unlisted-b", "Unlisted B", "UB", "Ub", "UbWindow", "UB", -1);

            Assert.Throws<ArgumentException>(() => new SimulatorCatalog([first, duplicateId]));
            Assert.Throws<ArgumentException>(() => new SimulatorCatalog([first, duplicateIndex]));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SimulatorCatalog([negativeInvalid]));
            Assert.Throws<ArgumentException>(() => SimulatorCatalog.Default.With(duplicateIndex));

            // Multiple unlisted descriptors (PickerIndex == -1) are allowed without ambiguity.
            var unlistedCatalog = new SimulatorCatalog([unlistedA, unlistedB]);
            Assert.Equal(2, unlistedCatalog.All.Count);
            Assert.Null(unlistedCatalog.FindByPickerIndex(-1));
        }

        /// <summary>TraceComponentFor selects the most specific (longest) matching type prefix regardless of registration order.</summary>
        [Fact]
        public void TraceComponentFor_prefers_most_specific_type_prefix()
        {
            var general = new SimulatorDescriptor("sim-general", "General", "GeneralTrace", "Simulator", "GenWindow", "General", 0);
            var specific = new SimulatorDescriptor("sim-specific", "Specific", "SpecificTrace", "SimulatorCatalog", "SpecWindow", "Specific", 1);

            var forward = new SimulatorCatalog([general, specific]);
            var reversed = new SimulatorCatalog([specific, general]);

            Assert.Equal("SpecificTrace", forward.TraceComponentFor(typeof(SimulatorCatalogTests)));
            Assert.Equal("SpecificTrace", reversed.TraceComponentFor(typeof(SimulatorCatalogTests)));
        }

        /// <summary>Catalog constructor and lookup methods validate required arguments.</summary>
        [Fact]
        public void Catalog_validates_null_and_blank_arguments()
        {
            Assert.Throws<ArgumentNullException>(() => new SimulatorCatalog(null!));
            Assert.Throws<ArgumentNullException>(() => new SimulatorCatalog([null!]));
            Assert.Throws<ArgumentException>(() => new SimulatorCatalog([new("", "Blank", "Blank", "Blank", "BlankWindow", "Blank")]));
            Assert.Throws<ArgumentNullException>(() => SimulatorCatalog.Default.TraceComponentFor(null!));
            Assert.Throws<ArgumentNullException>(() => SimulatorCatalog.Default.With(null!));
        }
        #endregion END Public
    }
}
