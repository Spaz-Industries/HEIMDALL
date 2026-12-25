using System.Reflection;
using Heimdall.Application;
using Heimdall.Application.Games;
using Heimdall.Application.Interfaces;
using Heimdall.Application.VisualConfig;
using Heimdall.Dcs;
using Heimdall.Domain;
using Heimdall.EliteDangerous;
using Heimdall.Infrastructure;
using Heimdall.Msfs2020;
using Heimdall.Packaging;
using Heimdall.Rendering;
using Heimdall.Squadrons;
using Heimdall.WarThunder;
using Xunit;

namespace Heimdall.Tests
{
    /// <summary>Lightweight architectural guardrails verifying dependency direction, simulator registration completeness, and configuration ownership.</summary>
    public sealed class ArchitecturalGuardrailTests
    {
        private static readonly Assembly DomainAssembly = typeof(DcsModule).Assembly;
        private static readonly Assembly ApplicationAssembly = typeof(SimulatorCatalog).Assembly;
        private static readonly Assembly InfrastructureAssembly = typeof(SqliteMigrationRunner).Assembly;
        private static readonly Assembly RenderingAssembly = typeof(CompositeKneeboardRenderer).Assembly;
        private static readonly Assembly PackagingAssembly = typeof(DcsOvGmePackageBuilder).Assembly;
        private static readonly Assembly DcsAssembly = typeof(DcsSimProfileBackend).Assembly;
        private static readonly Assembly EliteAssembly = typeof(EliteDangerousProfileBackend).Assembly;
        private static readonly Assembly SquadronsAssembly = typeof(SquadronsProfileBackend).Assembly;
        private static readonly Assembly WarThunderAssembly = typeof(WarThunderProfileBackend).Assembly;
        private static readonly Assembly Msfs2020Assembly = typeof(Msfs2020ProfileBackend).Assembly;

        private static readonly Assembly[] AllLibraryAssemblies =
        [
            DomainAssembly, ApplicationAssembly, InfrastructureAssembly, RenderingAssembly, PackagingAssembly,
            DcsAssembly, EliteAssembly, SquadronsAssembly, WarThunderAssembly, Msfs2020Assembly
        ];

        private static readonly Assembly[] SimulatorAssemblies =
        [
            DcsAssembly, EliteAssembly, SquadronsAssembly, WarThunderAssembly, Msfs2020Assembly
        ];

        #region BEGIN Public
        /// <summary>Production library assemblies obey Clean Architecture dependency direction with zero cross-adapter or UI references.</summary>
        [Fact]
        public void Production_assemblies_enforce_clean_dependency_direction()
        {
            AssertHeimdallReferences(DomainAssembly);
            AssertHeimdallReferences(ApplicationAssembly, "Heimdall.Domain");

            foreach (var leaf in new[] { InfrastructureAssembly, RenderingAssembly, PackagingAssembly, EliteAssembly, SquadronsAssembly, WarThunderAssembly, Msfs2020Assembly })
                AssertHeimdallReferences(leaf, "Heimdall.Application", "Heimdall.Domain");

            AssertHeimdallReferences(DcsAssembly, "Heimdall.Application", "Heimdall.Domain", "Heimdall.Rendering", "Heimdall.Packaging");

            foreach (var assembly in AllLibraryAssemblies)
            {
                var referenced = assembly.GetReferencedAssemblies().Select(a => a.Name ?? "").ToArray();
                Assert.DoesNotContain(referenced, name =>
                    name.Equals("Heimdall.App", StringComparison.Ordinal) ||
                    name.Equals("PresentationFramework", StringComparison.Ordinal) ||
                    name.Equals("PresentationCore", StringComparison.Ordinal) ||
                    name.Equals("WindowsBase", StringComparison.Ordinal));
            }
        }

        /// <summary>SimulatorCatalog.Default and concrete ISimProfileBackend implementations form a complete 1-to-1 bijection.</summary>
        [Fact]
        public void SimulatorCatalog_matches_all_concrete_simulator_backends_one_to_one()
        {
            var backendTypes = SimulatorAssemblies
                .SelectMany(a => a.GetTypes())
                .Where(t => !t.IsAbstract && typeof(ISimProfileBackend).IsAssignableFrom(t))
                .ToArray();

            var backends = backendTypes
                .Select(t => (ISimProfileBackend)Activator.CreateInstance(t)!)
                .ToArray();

            var backendIds = backends.Select(b => b.SimId).OrderBy(x => x, StringComparer.Ordinal).ToArray();
            var catalogIds = SimulatorCatalog.Default.All.Select(d => d.BackendId).OrderBy(x => x, StringComparer.Ordinal).ToArray();

            Assert.Equal(catalogIds.Length, backendIds.Length);
            Assert.Equal(catalogIds, backendIds);

            var descriptors = SimulatorCatalog.Default.All;
            Assert.Equal(descriptors.Count, descriptors.Select(d => d.BackendId).Distinct(StringComparer.Ordinal).Count());
            Assert.Equal(descriptors.Count, descriptors.Select(d => d.DisplayName).Distinct(StringComparer.Ordinal).Count());
            Assert.Equal(descriptors.Count, descriptors.Select(d => d.TraceComponent).Distinct(StringComparer.Ordinal).Count());
            Assert.Equal(descriptors.Count, descriptors.Select(d => d.WorkspaceWindowKey).Distinct(StringComparer.Ordinal).Count());

            var pickerIndices = descriptors.Select(d => d.PickerIndex).OrderBy(i => i).ToArray();
            Assert.Equal(Enumerable.Range(0, descriptors.Count).ToArray(), pickerIndices);
        }

        /// <summary>Configuration models and store contracts belong to Application, concrete stores belong to Infrastructure, and Domain stays pure.</summary>
        [Fact]
        public void Configuration_ownership_stays_in_Application_and_Infrastructure_while_Domain_remains_pure()
        {
            var domainConfigTypes = DomainAssembly.GetTypes()
                .Where(t => t.Namespace?.Contains("VisualConfig", StringComparison.Ordinal) == true ||
                            t.Name.EndsWith("Store", StringComparison.Ordinal) ||
                            t.Name.EndsWith("SettingsService", StringComparison.Ordinal))
                .ToArray();
            Assert.Empty(domainConfigTypes);

            Assert.Equal(ApplicationAssembly, typeof(HeimdallVisualConfig).Assembly);
            Assert.Equal(ApplicationAssembly, typeof(AppSettings).Assembly);
            Assert.Equal(ApplicationAssembly, typeof(AppearanceSettings).Assembly);
            Assert.Equal(ApplicationAssembly, typeof(IVisualConfigStore).Assembly);
            Assert.Equal(ApplicationAssembly, typeof(IAppearanceStore).Assembly);
            Assert.Equal(ApplicationAssembly, typeof(IAppSettingsService).Assembly);

            Assert.Equal(InfrastructureAssembly, typeof(FileVisualConfigStore).Assembly);
            Assert.Equal(InfrastructureAssembly, typeof(FileAppearanceStore).Assembly);
            Assert.Equal(InfrastructureAssembly, typeof(FileAppSettingsService).Assembly);
            Assert.Equal(InfrastructureAssembly, typeof(SqliteAppSettingsService).Assembly);

            Assert.True(typeof(IVisualConfigStore).IsAssignableFrom(typeof(FileVisualConfigStore)));
            Assert.True(typeof(IAppearanceStore).IsAssignableFrom(typeof(FileAppearanceStore)));
            Assert.True(typeof(IAppSettingsService).IsAssignableFrom(typeof(FileAppSettingsService)));
            Assert.True(typeof(IAppSettingsService).IsAssignableFrom(typeof(SqliteAppSettingsService)));

            var builtIn = HeimdallVisualConfigLoader.LoadBuiltIn();
            HeimdallVisualConfigLoader.Validate(builtIn);
            Assert.True(builtIn.Kneeboard.SummaryAccents.ContainsKey("default"));
        }
        #endregion END Public

        #region BEGIN private helpers
        private static void AssertHeimdallReferences(Assembly assembly, params string[] allowedHeimdallReferences)
        {
            var actual = assembly.GetReferencedAssemblies()
                .Select(a => a.Name ?? "")
                .Where(name => name.StartsWith("Heimdall.", StringComparison.Ordinal))
                .ToArray();
            var allowed = allowedHeimdallReferences.ToHashSet(StringComparer.Ordinal);
            var forbidden = actual.Where(name => !allowed.Contains(name)).ToArray();
            Assert.True(forbidden.Length == 0,
                $"{assembly.GetName().Name} references forbidden Heimdall assemblies: {string.Join(", ", forbidden)}");
        }
        #endregion END private helpers
    }
}
