# Visual Configuration Reference (`HeimdallVisualConfig`)

HEIMDALL controls kneeboard typography, callout colors, zoomed split layouts, dark-cockpit contrast, reference-sheet geometry, and UI appearance defaults through a single declarative schema (`SchemaVersion: 1`).

## Built-in defaults vs. user overrides

- **Built-in defaults:** Embedded in `Heimdall.Application` from `src/Heimdall.Application/VisualConfig/heimdall-visual-config.v1.json`.
- **User overrides:** Stored as a **partial JSON patch** in `visual-config.json` inside your active HEIMDALL user-data directory (`FileVisualConfigStore`).
  - Only include the keys you want to override. Omitted keys automatically inherit from `heimdall-visual-config.v1.json`.
  - Changes made in **Preferences** or **Kneeboard Readability Overrides** deep-merge into `visual-config.json` without clobbering unrelated custom keys.

### Validation and safe fallback

`HeimdallVisualConfigLoader` enforces strict validation before applying any override:
- Maximum document size: **64 KiB** (UTF-8), maximum JSON nesting depth: **8**, duplicate keys disallowed.
- Unknown property names are rejected (`JsonUnmappedMemberHandling.Disallow`).
- Colors must be valid `#RRGGBB` hex tokens; sizes must be finite and positive.
- If `visual-config.json` contains a typo or out-of-range value, `FileVisualConfigStore.Load()` records the error in `LastError` and falls back to the built-in defaults so startup is never blocked.

---

## `Typography`

Controls pinned rendering fonts and role-based text sizes across kneeboards, generic tables, callouts, and reference sheets.

| Key | Default | Validation / Notes |
| --- | --- | --- |
| `BoldFontResource` | `Heimdall.Rendering.Fonts.DejaVuSans-HEIMDALL.ttf` | Non-empty embedded font manifest resource in `Heimdall.Rendering`. |
| `RegularFontResource` | `Heimdall.Rendering.Fonts.DejaVuSans-HEIMDALL-Regular.ttf` | Non-empty embedded font manifest resource in `Heimdall.Rendering`. |
| `SvgFamilyAliases` | `["DejaVu Sans", "Arial", "sans-serif"]` | At least one non-empty SVG font-family alias. |
| `KneeboardTitleSize` | `44` | Positive float (pt). |
| `KneeboardKickerSize` | `20` | Positive float (pt). |
| `KneeboardFooterSize` | `18` | Positive float (pt). |
| `KneeboardLegendHeadingSize` | `14` | Positive float (pt). |
| `KneeboardLegendItemSize` | `16` | Positive float (pt). |
| `GenericTitleSize` | `30` | Positive float (pt). |
| `GenericBodySize` | `22` | Positive float (pt). |
| `CalloutMinSize` | `8` | Positive float; must satisfy `CalloutMinSize <= CalloutFallbackSize <= CalloutMaxSize`. |
| `CalloutMaxSize` | `72` | Positive float; upper bound for authored callout sizes. |
| `CalloutFallbackSize` | `16` | Positive float; fallback size when an authored callout omits or exceeds bounds. |
| `ReferenceHeadingSize` | `12` | Positive float (pt). |
| `ReferenceBodySize` | `10` | Positive float (pt). |

---

## `Callouts`

Controls assignment state colors and opacity shared by interactive diagrams and exported kneeboards.

| Key | Default | Validation / Notes |
| --- | --- | --- |
| `Base` | `#007ACC` | Base (unmodified) module assignment color (`#RRGGBB`). |
| `UiBase` | `#0891b2` | Base UI Layer assignment color (`#RRGGBB`). |
| `UnusedModifier` | `#94a3b8` | Color for declared modifiers with no active chord bindings. |
| `Unassigned` | `#78818e` | Unassigned editor placeholder text color. |
| `Inactive` | `#78818e` | Inactive/filtered callout color. |
| `TextOpacity` | `1.0` | Range `0.0` to `1.0`. |
| `UnassignedOpacity` | `0.55` | Range `0.0` to `1.0`. |
| `ModuleShifts` | `["#dc2626", "#ea580c", "#c026d3", "#16a34a", "#9333ea"]` | Non-empty array of `#RRGGBB` colors for module modifier chords. |
| `UiShifts` | `["#7c3aed", "#be185d", "#0f766e"]` | Non-empty array of `#RRGGBB` colors for UI Layer modifier chords. |

---

## `Kneeboard`

Controls canvas dimensions, chrome colors, modifier legend geometry, zoomed VR split modes, dark-cockpit contrast, summary card accents, and cascading readability overrides.

| Key | Default | Validation / Notes |
| --- | --- | --- |
| `CanvasWidth` | `1200` | Integer `1` to `4096` px. |
| `CanvasHeight` | `1600` | Integer `1` to `4096` px. |
| `BackgroundColor` | `#06101d` | `#RRGGBB`. |
| `TitleColor` | `#ffffff` | `#RRGGBB`. |
| `KickerColor` | `#ffc95c` | `#RRGGBB`. |
| `FooterColor` | `#8ea5bd` | `#RRGGBB`. |
| `GenericFooterColor` | `#94a3b8` | `#RRGGBB`. |
| `LegendBackgroundColor` | `#0b1726` | `#RRGGBB`. |
| `LegendBorderColor` | `#334155` | `#RRGGBB`. |
| `LegendHeadingColor` | `#94a3b8` | `#RRGGBB`. |
| `LegendItemColor` | `#e2e8f0` | `#RRGGBB`. |
| `LegendX` | `54` | Finite float `>= 0`. |
| `LegendY` | `1350` | Finite float `>= 0`. |
| `LegendWidth` | `1092` | Positive float. |
| `LegendRowHeight` | `28` | Positive float. |
| `LegendCornerRadius` | `8` | Finite float `>= 0`. |
| `SplitMode` | `"Single"` | `"Single"`, `"AutoSplit"`, `"TopBottom"`, or `"LeftRight"`. |
| `SplitLandscapeAspectRatio` | `1.15` | Range `0.2` to `5.0`. Aspect ratio threshold used by `"AutoSplit"` to choose `LeftRight` vs `TopBottom`. |
| `SplitTopBottomOverlap` | `0.04` | Range `0.0` to `0.4`. Vertical viewport overlap fraction for `TopBottom` splits. |
| `SplitLeftRightOverlap` | `0.22` | Range `0.0` to `0.4`. Horizontal viewport overlap fraction for `LeftRight` splits. |
| `DarkCockpitContrast` | `false` | When `true`, brightens standard callout/legend colors for dark-cockpit VR readability (`KneeboardContrastPalette`). |
| `SummaryAccents` | Map of `cyan`, `gold`, `red`, `blue`, `orange`, `purple`, `green`, `default` | Must include `"default"`; each entry defines `{ "Fill": "#RRGGBB", "Stroke": "#RRGGBB" }`. |
| `DeviceOverrides` | `null` | Optional case-insensitive map of `deviceId -> KneeboardReadabilityOverride`. |
| `ModuleOverrides` | `null` | Optional case-insensitive map of `moduleId -> ModuleKneeboardOverride` (may nest `Devices` and `Controls`). |
| `ControlOverrides` | `null` | Optional case-insensitive map of `controlId` or `inputKey -> ControlReadabilityOverride`. |

### Cascading Readability Overrides

`KneeboardReadabilityResolver` merges scoped overrides in deterministic specificity order (only non-null fields override inherited values):

```text
global  <  module  <  device  <  module + device
```

For per-control overrides (`FontSize`, `MinFontSize`, `Color`, `DarkCockpitContrast`), `controlId` takes precedence over `inputKey` within each layer. Validation enforces `6 <= FontSize <= 72`, `6 <= MinFontSize <= 72`, and `MinFontSize <= FontSize`.

#### Example `visual-config.json`

```json
{
  "Typography": {
    "KneeboardTitleSize": 48,
    "CalloutFallbackSize": 18
  },
  "Kneeboard": {
    "SplitMode": "AutoSplit",
    "DarkCockpitContrast": true,
    "DeviceOverrides": {
      "tm-tpr": {
        "SplitMode": "Single"
      }
    },
    "ModuleOverrides": {
      "FA-18C_hornet": {
        "SplitLeftRightOverlap": 0.28,
        "Devices": {
          "viper-tqs": {
            "SplitMode": "TopBottom",
            "Controls": {
              "JOY_BTN1": { "MinFontSize": 16, "Color": "#ffff66" }
            }
          }
        }
      }
    }
  }
}
```

---

## `ReferenceSheet`

Controls printable PNG/PDF reference sheets generated by `ReferenceSheetRenderer`.

| Key | Default | Validation / Notes |
| --- | --- | --- |
| `Margin` | `36` | Positive float (pt). |
| `HeaderLineHeight` | `16` | Positive float (pt). |
| `RowLineHeight` | `14` | Positive float (pt). |
| `MaxPages` | `64` | Integer `1` to `256`. |
| `LeftColumnRatio` | `0.44` | Positive float; `LeftColumnRatio + RightColumnRatio` must sum to `1.0` (±0.01). |
| `RightColumnRatio` | `0.56` | Positive float. |
| `Papers` | `A4` (`595.28 × 841.89`), `Letter` (`612 × 792`) | Non-empty map of paper names to `{ "Width", "Height" }` (positive floats in pt). |

---

## `UiAppearance`

Controls default desktop theme and opacity/contrast guardrails.

| Key | Default | Validation / Notes |
| --- | --- | --- |
| `DefaultTheme` | `"NavyAmber"` | Must match a defined `AppearanceTheme`. |
| `FreeEditionTheme` | `"NavyAmber"` | Must match a defined `AppearanceTheme`. |
| `MaxPhotoOpacity` | `0.3` | Range `0.0` to `1.0`. |
| `MinimumContrastRatio` | `4.5` | Range `1.0` to `21.0` (WCAG contrast floor). |
| `DefaultControlOpacity` | `1.0` | Range `0.0` to `1.0`. |
| `DefaultPanelOpacity` | `0.35` | Range `0.0` to `1.0`. |
| `DefaultArtworkOpacity` | `1.0` | Range `0.0` to `1.0`. |
