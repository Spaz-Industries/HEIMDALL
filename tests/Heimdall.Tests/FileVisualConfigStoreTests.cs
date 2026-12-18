using System.Text.Json;
using Heimdall.Application;
using Heimdall.Application.VisualConfig;
using Heimdall.Infrastructure;
using Xunit;

namespace Heimdall.Tests
{
    /// <summary>Verifies FileVisualConfigStore atomic persistence, fail-closed validation, fallback diagnostics and cleanup.</summary>
    public sealed class FileVisualConfigStoreTests
    {
        #region BEGIN Public
        /// <summary>Missing override file loads built-in defaults with no error; saving and reloading applies partial overrides.</summary>
        [Fact]
        public void Loads_builtin_saves_override_and_clears_cleanly()
        {
            var root = Path.Combine(Path.GetTempPath(), "heimdall-visual-store-" + Guid.NewGuid().ToString("N"));
            try
            {
                var store = new FileVisualConfigStore(root);
                var initial = store.Load();
                Assert.Null(store.LastError);
                Assert.Same(HeimdallVisualConfigLoader.LoadBuiltIn(), initial);

                const string overrideJson = """{"Kneeboard":{"BackgroundColor":"#112233"},"Typography":{"KneeboardTitleSize":46}}""";
                store.SaveOverrideJson(overrideJson);
                Assert.Null(store.LastError);

                var reloaded = store.Load();
                Assert.Null(store.LastError);
                Assert.Equal("#112233", reloaded.Kneeboard.BackgroundColor);
                Assert.Equal(46f, reloaded.Typography.KneeboardTitleSize);
                Assert.Equal(initial.Kneeboard.CanvasWidth, reloaded.Kneeboard.CanvasWidth);

                store.ClearOverride();
                Assert.Null(store.LastError);
                Assert.Same(HeimdallVisualConfigLoader.LoadBuiltIn(), store.Load());
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

        /// <summary>Invalid overrides are rejected before touching disk; corrupt files on disk fall back safely to defaults.</summary>
        [Fact]
        public void Rejects_invalid_save_and_falls_back_on_corrupt_file()
        {
            var root = Path.Combine(Path.GetTempPath(), "heimdall-visual-store-err-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(root);
                var store = new FileVisualConfigStore(root);

                Assert.Throws<JsonException>(() => store.SaveOverrideJson("""{"BadField":1}"""));
                Assert.False(File.Exists(Path.Combine(root, "visual-config.json")));

                File.WriteAllText(Path.Combine(root, "visual-config.json"), "{ not valid json");
                var fallback = store.Load();
                Assert.Same(HeimdallVisualConfigLoader.LoadBuiltIn(), fallback);
                Assert.NotNull(store.LastError);

                store.ClearOverride();
                Assert.Null(store.LastError);
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

        /// <summary>Constructor rejects null or whitespace data directories.</summary>
        [Fact]
        public void Constructor_rejects_blank_directory()
        {
            Assert.ThrowsAny<ArgumentException>(() => new FileVisualConfigStore(" "));
        }
        #endregion END Public
    }
}
