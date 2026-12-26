using Heimdall.Application;
using Heimdall.Application.VisualConfig;
using Heimdall.Rendering;
using Xunit;

namespace Heimdall.Tests
{
    /// <summary>Verifies cascading global, device, module, and control kneeboard readability overrides and validation.</summary>
    [Collection("VisualConfigProvider")]
    public sealed class KneeboardScopedOverridesTests
    {
        #region BEGIN Public
        /// <summary>Kneeboard resolution cascades deterministically: global &lt; module &lt; device &lt; module+device.</summary>
        [Fact]
        public void ResolveKneeboard_cascades_global_module_device_and_module_device_overrides()
        {
            var config = HeimdallVisualConfigLoader.ParseAndApplyOverride(HeimdallVisualConfigLoader.LoadBuiltIn(), """
                {
                  "Kneeboard": {
                    "SplitMode": "Single",
                    "DarkCockpitContrast": false,
                    "DeviceOverrides": {
                      "viper-tqs": {
                        "SplitMode": "TopBottom",
                        "DarkCockpitContrast": true
                      },
                      "tm-tpr": {
                        "SplitMode": "Single",
                        "DarkCockpitContrast": false
                      }
                    },
                    "ModuleOverrides": {
                      "FA-18C_hornet": {
                        "SplitMode": "AutoSplit",
                        "SplitLeftRightOverlap": 0.30,
                        "DarkCockpitContrast": true,
                        "Devices": {
                          "viper-tqs": {
                            "SplitMode": "Single",
                            "DarkCockpitContrast": false
                          }
                        }
                      }
                    }
                  }
                }
                """);

            // No scope -> global defaults
            var global = KneeboardReadabilityResolver.ResolveKneeboard(config);
            Assert.Equal("Single", global.Kneeboard.SplitMode);
            Assert.False(global.Kneeboard.DarkCockpitContrast);

            // Global device override (case-insensitive)
            var tqsGlobal = KneeboardReadabilityResolver.ResolveKneeboard(config, deviceId: "VIPER-TQS");
            Assert.Equal("TopBottom", tqsGlobal.Kneeboard.SplitMode);
            Assert.True(tqsGlobal.Kneeboard.DarkCockpitContrast);

            // Module override for another device without a device override inherits module SplitMode + overlap
            var hornetOther = KneeboardReadabilityResolver.ResolveKneeboard(config, deviceId: "winctrl-pto2", moduleId: "fa-18c_hornet");
            Assert.Equal("AutoSplit", hornetOther.Kneeboard.SplitMode);
            Assert.Equal(0.30f, hornetOther.Kneeboard.SplitLeftRightOverlap);
            Assert.True(hornetOther.Kneeboard.DarkCockpitContrast);

            // Global device override beats module default (e.g. tm-tpr stays Single even in an AutoSplit module)
            var hornetTpr = KneeboardReadabilityResolver.ResolveKneeboard(config, deviceId: "tm-tpr", moduleId: "FA-18C_hornet");
            Assert.Equal("Single", hornetTpr.Kneeboard.SplitMode);
            Assert.False(hornetTpr.Kneeboard.DarkCockpitContrast);
            Assert.Equal(0.30f, hornetTpr.Kneeboard.SplitLeftRightOverlap);

            // Most specific module+device override wins over both module and global device
            var hornetTqs = KneeboardReadabilityResolver.ResolveKneeboard(config, deviceId: "viper-tqs", moduleId: "FA-18C_hornet");
            Assert.Equal("Single", hornetTqs.Kneeboard.SplitMode);
            Assert.False(hornetTqs.Kneeboard.DarkCockpitContrast);
            Assert.Equal(0.30f, hornetTqs.Kneeboard.SplitLeftRightOverlap);
        }

        /// <summary>Control resolution cascades global &lt; module &lt; device &lt; module+device with controlId taking precedence over inputKey.</summary>
        [Fact]
        public void ResolveControl_cascades_all_four_scopes_and_prefers_controlId_over_inputKey()
        {
            var config = HeimdallVisualConfigLoader.ParseAndApplyOverride(HeimdallVisualConfigLoader.LoadBuiltIn(), """
                {
                  "Kneeboard": {
                    "ControlOverrides": {
                      "JOY_BTN1": { "MinFontSize": 14, "Color": "#112233", "DarkCockpitContrast": true },
                      "btn1": { "MinFontSize": 16 }
                    },
                    "DeviceOverrides": {
                      "viper-tqs": {
                        "Controls": {
                          "btn1": { "Color": "#224466" }
                        }
                      }
                    },
                    "ModuleOverrides": {
                      "F-14": {
                        "Controls": {
                          "JOY_BTN1": { "FontSize": 22 }
                        },
                        "Devices": {
                          "viper-tqs": {
                            "Controls": {
                              "btn1": { "Color": "#ffaa00", "DarkCockpitContrast": false }
                            }
                          }
                        }
                      }
                    }
                  }
                }
                """);

            var resolved = KneeboardReadabilityResolver.ResolveControl(
                config, controlId: "btn1", inputKey: "JOY_BTN1", deviceId: "viper-tqs", moduleId: "F-14");
            Assert.Equal(22f, resolved.FontSize);
            Assert.Equal(16f, resolved.MinFontSize);
            Assert.Equal("#ffaa00", resolved.Color);
            Assert.False(resolved.DarkCockpitContrast);
        }

        /// <summary>Partial overrides across all five kneeboard fields merge cleanly without clobbering inherited values, and controlId beats inputKey within each layer.</summary>
        [Fact]
        public void Partial_kneeboard_and_control_overrides_preserve_inherited_fields_and_precedence()
        {
            var config = HeimdallVisualConfigLoader.ParseAndApplyOverride(HeimdallVisualConfigLoader.LoadBuiltIn(), """
                {
                  "Kneeboard": {
                    "SplitMode": "Single",
                    "SplitLandscapeAspectRatio": 1.40,
                    "SplitTopBottomOverlap": 0.05,
                    "SplitLeftRightOverlap": 0.04,
                    "DarkCockpitContrast": false,
                    "ControlOverrides": {
                      "JOY_BTN5": { "FontSize": 14, "Color": "#111111" },
                      "ctrl5": { "Color": "#222222" }
                    },
                    "ModuleOverrides": {
                      "F-16C_50": {
                        "SplitLandscapeAspectRatio": 1.55,
                        "SplitTopBottomOverlap": 0.11,
                        "Controls": {
                          "JOY_BTN5": { "MinFontSize": 12, "Color": "#333333" },
                          "ctrl5": { "Color": "#444444" }
                        },
                        "Devices": {
                          "viper-tqs": {
                            "DarkCockpitContrast": true
                          }
                        }
                      }
                    },
                    "DeviceOverrides": {
                      "viper-tqs": {
                        "SplitMode": "TopBottom",
                        "SplitLeftRightOverlap": 0.09
                      }
                    }
                  }
                }
                """);

            // Global < Module < Device < Module+Device: every layer patches only its non-null fields.
            var merged = KneeboardReadabilityResolver.ResolveKneeboard(config, deviceId: "viper-tqs", moduleId: "F-16C_50").Kneeboard;
            Assert.Equal("TopBottom", merged.SplitMode);
            Assert.Equal(1.55f, merged.SplitLandscapeAspectRatio, precision: 4);
            Assert.Equal(0.11f, merged.SplitTopBottomOverlap, precision: 4);
            Assert.Equal(0.09f, merged.SplitLeftRightOverlap, precision: 4);
            Assert.True(merged.DarkCockpitContrast);

            // Within each layer, controlId beats inputKey while preserving non-overlapping fields from inputKey.
            var globalCtrl = KneeboardReadabilityResolver.ResolveControl(config, controlId: "ctrl5", inputKey: "JOY_BTN5");
            Assert.Equal(14f, globalCtrl.FontSize);
            Assert.Equal("#222222", globalCtrl.Color);

            var moduleCtrl = KneeboardReadabilityResolver.ResolveControl(config, controlId: "ctrl5", inputKey: "JOY_BTN5", moduleId: "F-16C_50");
            Assert.Equal(14f, moduleCtrl.FontSize);
            Assert.Equal(12f, moduleCtrl.MinFontSize);
            Assert.Equal("#444444", moduleCtrl.Color);
        }

        /// <summary>Scoped device, module, and control overrides drive CompositeKneeboardRenderer page counts, SVG font-size, and colors.</summary>
        [Fact]
        public void Rendering_honors_scoped_device_module_and_control_overrides()
        {
            var config = HeimdallVisualConfigLoader.ParseAndApplyOverride(HeimdallVisualConfigLoader.LoadBuiltIn(), """
                {
                  "Kneeboard": {
                    "SplitMode": "Single",
                    "DeviceOverrides": {
                      "viper-tqs": {
                        "SplitMode": "TopBottom",
                        "Controls": {
                          "btn1": { "FontSize": 26, "Color": "#ffff00" },
                          "JOY_BTN2": { "MinFontSize": 20 }
                        }
                      }
                    },
                    "ModuleOverrides": {
                      "A-4E-C": {
                        "Devices": {
                          "viper-tqs": { "SplitMode": "Single" }
                        }
                      }
                    }
                  }
                }
                """);

            const string svg = """
                <svg xmlns="http://www.w3.org/2000/svg" width="600" height="1200" viewBox="0 0 600 1200">
                  <rect width="600" height="1200" fill="#06101d"/>
                  <text id="lbl-btn1" x="20" y="40" font-size="14" fill="#ffffff">BTN1</text>
                  <text id="lbl-btn2" x="20" y="700" font-size="10" fill="#ffffff">BTN2</text>
                </svg>
                """;
            var diagram = new UiLayerDiagram("viper-tqs", null, "tqs.svg", 600, 1200, [], [])
            {
                Svg = svg,
                Controls = [
                    new HardwareGraphicControl("btn1", "Button 1", "JOY_BTN1", 10, 10, 180, 40, false),
                    new HardwareGraphicControl("btn2", "Button 2", "JOY_BTN2", 10, 660, 180, 22, false)
                ]
            };
            var page = new KneeboardComposite(
                "Viper TQS", "Weapons",
                new Dictionary<string, IReadOnlyList<KneeboardLabelVariant>>(StringComparer.Ordinal)
                {
                    ["btn1"] = [new("Fire", "#007ACC", AssignmentLayer.Module, "")],
                    ["btn2"] = [new("Very Long Command Label That Shrinks", "#007ACC", AssignmentLayer.Module, "")]
                },
                new Dictionary<string, string>(StringComparer.Ordinal),
                []);

            // Global device override splits viper-tqs into 2 pages
            var splitPages = DeviceKneeboardPages.Render(diagram, page, visualConfig: config, deviceId: "viper-tqs");
            Assert.Equal(2, splitPages.Count);

            // Module+device override keeps A-4E-C viper-tqs on 1 page
            var singlePages = DeviceKneeboardPages.Render(diagram, page, visualConfig: config, deviceId: "viper-tqs", moduleId: "A-4E-C");
            Assert.Single(singlePages);

            // Control overrides apply explicit FontSize (26), MinFontSize floor (20), and explicit Color (#ffff00)
            var builtSvg = CompositeKneeboardRenderer.BuildDeviceSvg(diagram, page, config, "viper-tqs", "A-4E-C");
            Assert.Contains("fill=\"#ffff00\"", builtSvg, StringComparison.Ordinal);
            Assert.Contains("font-size=\"26\"", builtSvg, StringComparison.Ordinal);
            Assert.Contains("font-size=\"20\"", builtSvg, StringComparison.Ordinal);
        }

        /// <summary>Validation rejects out-of-contract split modes, font sizes, and color strings inside scoped overrides.</summary>
        [Theory]
        [InlineData("""{"Kneeboard":{"DeviceOverrides":{"viper-tqs":{"SplitMode":"Bad"}}}}""")]
        [InlineData("""{"Kneeboard":{"ModuleOverrides":{"F-14":{"SplitTopBottomOverlap":0.9}}}}""")]
        [InlineData("""{"Kneeboard":{"ModuleOverrides":{"F-14":{"Devices":{"viper-tqs":{"SplitMode":"Nope"}}}}}}""")]
        [InlineData("""{"Kneeboard":{"ControlOverrides":{"btn1":{"FontSize":2}}}}""")]
        [InlineData("""{"Kneeboard":{"ControlOverrides":{"btn1":{"MinFontSize":100}}}}""")]
        [InlineData("""{"Kneeboard":{"ControlOverrides":{"btn1":{"FontSize":14,"MinFontSize":18}}}}""")]
        [InlineData("""{"Kneeboard":{"ControlOverrides":{"btn1":{"Color":"red"}}}}""")]
        public void Validation_rejects_invalid_scoped_overrides(string overrideJson)
        {
            var baseline = HeimdallVisualConfigLoader.LoadBuiltIn();
            Assert.Throws<ArgumentException>(() => HeimdallVisualConfigLoader.ParseAndApplyOverride(baseline, overrideJson));
        }
        #endregion END Public
    }
}
