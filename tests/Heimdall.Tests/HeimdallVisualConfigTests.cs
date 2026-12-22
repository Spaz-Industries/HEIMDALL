using System.Text.Json;
using Heimdall.Application;
using Heimdall.Application.VisualConfig;
using Xunit;

namespace Heimdall.Tests
{
    /// <summary>Verifies the declarative visual configuration schema, loader validation, partial overrides and provider notifications.</summary>
    public sealed class HeimdallVisualConfigTests
    {
        #region BEGIN Public
        /// <summary>Built-in declarative defaults match current callout, typography, kneeboard, reference-sheet and UI constants.</summary>
        [Fact]
        public void BuiltIn_defaults_load_and_match_existing_visual_contracts()
        {
            var config = HeimdallVisualConfigLoader.LoadBuiltIn();
            Assert.Same(config, HeimdallVisualConfigLoader.LoadBuiltIn());
            Assert.Equal(1, config.SchemaVersion);

            Assert.Equal(KneeboardStateColors.Base, config.Callouts.Base);
            Assert.Equal(KneeboardStateColors.UiBase, config.Callouts.UiBase);
            Assert.Equal(KneeboardStateColors.UnusedModifier, config.Callouts.UnusedModifier);
            Assert.Equal(KneeboardStateColors.Unassigned, config.Callouts.Unassigned);
            Assert.Equal(KneeboardStateColors.Inactive, config.Callouts.Inactive);
            Assert.Equal(KneeboardStateColors.TextOpacity, config.Callouts.TextOpacity);
            Assert.Equal(KneeboardStateColors.UnassignedOpacity, config.Callouts.UnassignedOpacity);
            Assert.Equal(KneeboardStateColors.ModuleShifts, config.Callouts.ModuleShifts);
            Assert.Equal(KneeboardStateColors.UiShifts, config.Callouts.UiShifts);

            Assert.Equal(1200, config.Kneeboard.CanvasWidth);
            Assert.Equal(1600, config.Kneeboard.CanvasHeight);
            Assert.Equal("#06101d", config.Kneeboard.BackgroundColor);
            Assert.True(config.Kneeboard.SummaryAccents.ContainsKey("cyan"));
            Assert.True(config.Kneeboard.SummaryAccents.ContainsKey("gold"));
            Assert.True(config.Kneeboard.SummaryAccents.ContainsKey("red"));
            Assert.True(config.Kneeboard.SummaryAccents.ContainsKey("default"));

            Assert.Equal(44f, config.Typography.KneeboardTitleSize);
            Assert.Equal(8f, config.Typography.CalloutMinSize);
            Assert.Equal(72f, config.Typography.CalloutMaxSize);
            Assert.Equal(16f, config.Typography.CalloutFallbackSize);
            Assert.Contains("DejaVu Sans", config.Typography.SvgFamilyAliases);

            Assert.Equal(64, config.ReferenceSheet.MaxPages);
            Assert.True(config.ReferenceSheet.Papers.ContainsKey("A4"));
            Assert.True(config.ReferenceSheet.Papers.ContainsKey("Letter"));

            Assert.Equal("NavyAmber", config.UiAppearance.DefaultTheme);
            Assert.Equal("NavyAmber", config.UiAppearance.FreeEditionTheme);
        }

        /// <summary>Partial JSON overrides deep-merge onto defaults without losing untouched sections or mutating baseline.</summary>
        [Fact]
        public void Partial_override_merges_and_provider_notifies_and_resets()
        {
            var provider = new HeimdallVisualConfigProvider();
            var baseline = provider.Current;
            var notifications = new List<HeimdallVisualConfig>();
            provider.Changed += (_, next) => notifications.Add(next);

            var updated = provider.ApplyOverrideJson("""
                {
                  "Kneeboard": {
                    "BackgroundColor": "#101820",
                    "SummaryAccents": {
                      "cyan": { "Fill": "#0a2233", "Stroke": "#55e0ff" }
                    }
                  },
                  "Typography": {
                    "KneeboardTitleSize": 48
                  },
                  "UiAppearance": {
                    "DefaultTheme": "CockpitGreen"
                  }
                }
                """);

            Assert.Equal("#101820", updated.Kneeboard.BackgroundColor);
            Assert.Equal("#06101d", baseline.Kneeboard.BackgroundColor);
            Assert.Equal("#0a2233", updated.Kneeboard.SummaryAccents["cyan"].Fill);
            Assert.Equal("#ffc95c", updated.Kneeboard.SummaryAccents["gold"].Stroke);
            Assert.Equal(48f, updated.Typography.KneeboardTitleSize);
            Assert.Equal(20f, updated.Typography.KneeboardKickerSize);
            Assert.Equal("CockpitGreen", updated.UiAppearance.DefaultTheme);
            Assert.Same(updated, provider.Current);
            Assert.Single(notifications);

            // Invalid override fails closed and keeps Current unchanged.
            Assert.Throws<JsonException>(() => provider.ApplyOverrideJson("""{"UnknownRootProperty": true}"""));
            Assert.Same(updated, provider.Current);
            Assert.Single(notifications);

            var reset = provider.Reset();
            Assert.Same(baseline, reset);
            Assert.Same(baseline, provider.Current);
            Assert.Equal(2, notifications.Count);
        }

        /// <summary>Concurrent Apply and Reset never deadlock on state lock and always deliver the latest configuration last.</summary>
        [Fact]
        public async Task Concurrent_apply_and_reset_deliver_coherent_final_notification_without_holding_lock()
        {
            var provider = new HeimdallVisualConfigProvider();
            var baseline = provider.Current;
            var delivered = new List<HeimdallVisualConfig>();
            using var enteredFirstCallback = new ManualResetEventSlim(false);
            using var releaseFirstCallback = new ManualResetEventSlim(false);
            var first = true;

            provider.Changed += (_, next) =>
            {
                if (first)
                {
                    first = false;
                    enteredFirstCallback.Set();
                    Assert.True(releaseFirstCallback.Wait(TimeSpan.FromSeconds(5)));
                }
                lock (delivered) delivered.Add(next);
            };

            var writerTask = Task.Run(() => provider.ApplyOverrideJson("""{"Kneeboard":{"BackgroundColor":"#112233"}}"""));
            Assert.True(enteredFirstCallback.Wait(TimeSpan.FromSeconds(5)));

            // Must complete immediately while writerTask is blocked inside Changed (proving _sync is not held during callbacks).
            var resetResult = provider.Reset();
            Assert.Same(baseline, resetResult);
            Assert.Same(baseline, provider.Current);

            releaseFirstCallback.Set();
            await writerTask;

            Assert.Equal(2, delivered.Count);
            Assert.Equal("#112233", delivered[0].Kneeboard.BackgroundColor);
            Assert.Same(baseline, delivered[1]);
            Assert.Same(provider.Current, delivered[^1]);
        }

        /// <summary>Re-entrant mutations and throwing subscribers preserve coherent ordering and never wedge future notifications.</summary>
        [Fact]
        public void Reentrant_apply_and_subscriber_exception_keep_provider_coherent()
        {
            var provider = new HeimdallVisualConfigProvider();
            var baseline = provider.Current;
            var delivered = new List<HeimdallVisualConfig>();
            var reentered = false;
            var shouldThrow = false;

            provider.Changed += (_, next) =>
            {
                if (shouldThrow)
                {
                    shouldThrow = false;
                    throw new InvalidOperationException("Simulated subscriber failure.");
                }
                delivered.Add(next);
                if (!reentered)
                {
                    reentered = true;
                    provider.Reset();
                }
            };

            provider.ApplyOverrideJson("""{"Kneeboard":{"BackgroundColor":"#223344"}}""");
            Assert.Equal(2, delivered.Count);
            Assert.Equal("#223344", delivered[0].Kneeboard.BackgroundColor);
            Assert.Same(baseline, delivered[1]);
            Assert.Same(baseline, provider.Current);

            shouldThrow = true;
            Assert.Throws<InvalidOperationException>(() => provider.ApplyOverrideJson("""{"Kneeboard":{"BackgroundColor":"#334455"}}"""));

            var afterRecovery = provider.ApplyOverrideJson("""{"Kneeboard":{"BackgroundColor":"#445566"}}""");
            Assert.Equal("#445566", afterRecovery.Kneeboard.BackgroundColor);
            Assert.Same(afterRecovery, delivered[^1]);
        }

        /// <summary>Loader rejects invalid JSON envelopes, duplicate properties, unknown keys, and non-object overrides.</summary>
        [Fact]
        public void Loader_rejects_malformed_oversized_duplicate_and_unknown_json()
        {
            var baseline = HeimdallVisualConfigLoader.LoadBuiltIn();

            Assert.Throws<ArgumentException>(() => HeimdallVisualConfigLoader.Parse("   "));
            Assert.Throws<ArgumentException>(() => HeimdallVisualConfigLoader.Parse(new string('a', HeimdallVisualConfigLoader.MaximumJsonBytes + 1)));
            Assert.Throws<ArgumentException>(() => HeimdallVisualConfigLoader.Parse("""{"SchemaVersion":1,"SchemaVersion":1}"""));
            Assert.Throws<ArgumentException>(() => HeimdallVisualConfigLoader.ParseAndApplyOverride(baseline, "[]"));
            Assert.Throws<JsonException>(() => HeimdallVisualConfigLoader.ParseAndApplyOverride(baseline, """{"Typography":{"NotAField":12}}"""));
        }

        /// <summary>Validation enforces schema version, color format, typography bounds, canvas geometry, paper catalog and theme names.</summary>
        [Theory]
        [InlineData("""{"SchemaVersion":2}""")]
        [InlineData("""{"Callouts":{"Base":"not-a-color"}}""")]
        [InlineData("""{"Callouts":{"TextOpacity":1.5}}""")]
        [InlineData("""{"Callouts":{"ModuleShifts":[]}}""")]
        [InlineData("""{"Typography":{"SvgFamilyAliases":[]}}""")]
        [InlineData("""{"Typography":{"KneeboardTitleSize":0}}""")]
        [InlineData("""{"Typography":{"CalloutMinSize":20,"CalloutFallbackSize":16}}""")]
        [InlineData("""{"Kneeboard":{"CanvasWidth":0}}""")]
        [InlineData("""{"Kneeboard":{"LegendX":-1}}""")]
        [InlineData("""{"ReferenceSheet":{"MaxPages":0}}""")]
        [InlineData("""{"ReferenceSheet":{"LeftColumnRatio":0.7,"RightColumnRatio":0.7}}""")]
        [InlineData("""{"UiAppearance":{"DefaultTheme":"UnknownSkin"}}""")]
        [InlineData("""{"UiAppearance":{"MinimumContrastRatio":0.5}}""")]
        public void Validation_rejects_out_of_contract_overrides(string overrideJson)
        {
            var baseline = HeimdallVisualConfigLoader.LoadBuiltIn();
            Assert.Throws<ArgumentException>(() => HeimdallVisualConfigLoader.ParseAndApplyOverride(baseline, overrideJson));
        }

        /// <summary>Direct Validate rejects missing default summary accent and empty paper catalog.</summary>
        [Fact]
        public void Validate_rejects_missing_default_accent_and_empty_papers()
        {
            var baseline = HeimdallVisualConfigLoader.LoadBuiltIn();

            var noDefaultAccent = baseline with
            {
                Kneeboard = baseline.Kneeboard with
                {
                    SummaryAccents = new Dictionary<string, AccentStyleConfig>(StringComparer.Ordinal)
                    {
                        ["cyan"] = new("#15314e", "#46d8ff")
                    }
                }
            };
            Assert.Throws<ArgumentException>(() => HeimdallVisualConfigLoader.Validate(noDefaultAccent));

            var noPapers = baseline with
            {
                ReferenceSheet = baseline.ReferenceSheet with
                {
                    Papers = new Dictionary<string, PaperSizeConfig>(StringComparer.Ordinal)
                }
            };
            Assert.Throws<ArgumentException>(() => HeimdallVisualConfigLoader.Validate(noPapers));
        }
        #endregion END Public
    }
}
