using Heimdall.Application;
using Heimdall.Application.Games;
using Heimdall.EliteDangerous;
using Heimdall.Infrastructure;
using Xunit;

namespace Heimdall.Tests
{
    /// <summary>Verifies backend-scoped profile listing, unique-name validation, and recent-selection updates.</summary>
    public sealed class GameStoreProfileCatalogTests
    {
        #region BEGIN Public
        /// <summary>ListEntries filters stored workspaces to the requested simulator backend only.</summary>
        [Fact]
        public void ListEntries_filters_by_backend_id()
        {
            var root = Path.Combine(Path.GetTempPath(), "heimdall-catalog-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                var store = new FileGameWorkspaceStore(root);
                var elite = CreateWorkspace("elite-dangerous", "Alpha");
                var squadrons = CreateWorkspace("star-wars-squadrons", "Bravo");
                store.Save(elite, null);
                store.Save(squadrons, null);

                var eliteEntries = GameStoreProfileCatalog.ListEntries(store, "elite-dangerous");
                var squadronsEntries = GameStoreProfileCatalog.ListEntries(store, "star-wars-squadrons");

                Assert.Single(eliteEntries);
                Assert.Equal(elite.Id, eliteEntries[0].Id);
                Assert.Single(squadronsEntries);
                Assert.Equal(squadrons.Id, squadronsEntries[0].Id);
            }
            finally { Directory.Delete(root, true); }
        }

        /// <summary>RequireUniqueName rejects case-insensitive duplicates in the same backend while allowing renames of the same ID or other backends.</summary>
        [Fact]
        public void RequireUniqueName_enforces_case_insensitive_uniqueness_per_backend()
        {
            var root = Path.Combine(Path.GetTempPath(), "heimdall-unique-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                var store = new FileGameWorkspaceStore(root);
                var existing = CreateWorkspace("elite-dangerous", "Combat Preset");
                store.Save(existing, null);

                var error = Assert.Throws<InvalidOperationException>(() =>
                    GameStoreProfileCatalog.RequireUniqueName(store, "elite-dangerous", "combat preset", "Duplicate preset."));
                Assert.Equal("Duplicate preset.", error.Message);

                // Same ID (rename in place) and different backend are allowed
                GameStoreProfileCatalog.RequireUniqueName(store, "elite-dangerous", "combat preset", "Duplicate preset.", exceptId: existing.Id);
                GameStoreProfileCatalog.RequireUniqueName(store, "war-thunder", "combat preset", "Duplicate preset.");
            }
            finally { Directory.Delete(root, true); }
        }

        /// <summary>WithRecentSelection updates backend, workspace ID, and display name while preserving unrelated fields.</summary>
        [Fact]
        public void WithRecentSelection_updates_target_fields_and_preserves_other_preferences()
        {
            var initial = new GameSelectionState("elite-dangerous", Guid.NewGuid(), null, "Old")
            {
                EliteBindingsDirectory = @"C:\Bindings"
            };
            var nextId = Guid.NewGuid();
            var saved = GameStoreProfileCatalog.WithRecentSelection(initial, "war-thunder", nextId, "Air RB");
            Assert.Equal("war-thunder", saved.BackendId);
            Assert.Equal(nextId, saved.WorkspaceId);
            Assert.Equal("Air RB", saved.DisplayName);
            Assert.Equal(@"C:\Bindings", saved.EliteBindingsDirectory);

            var unsaved = GameStoreProfileCatalog.WithRecentSelection(saved, "star-wars-squadrons", null, null!);
            Assert.Equal("star-wars-squadrons", unsaved.BackendId);
            Assert.Null(unsaved.WorkspaceId);
            Assert.Equal("", unsaved.DisplayName);
        }
        #endregion END Public

        #region BEGIN private helpers
        private static GameWorkspace CreateWorkspace(string backendId, string name)
        {
            var backend = new EliteDangerousProfileBackend();
            var profile = backend.Import("controls", new Dictionary<string, string>
            {
                ["controls.binds"] = "<Root PresetName=\"Test\" MajorVersion=\"4\" MinorVersion=\"0\" />"
            });
            if (backendId != "elite-dangerous")
                profile.BackendId = backendId;
            return new(1, Guid.NewGuid(), name, profile, new());
        }
        #endregion END private helpers
    }
}
