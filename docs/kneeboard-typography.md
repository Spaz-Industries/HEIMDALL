# Readable illustrated Reference Sheets

Open **Reference Sheets > Text settings...** in a DCS workspace to preview the selected device. The controller picker offers real controllers and current draft labels from that workspace. **Settings > Kneeboard text settings...** uses the same workspace when opened from its editor. Outside a DCS workspace, the dialog explains that no controller is available; it never substitutes a generic sample.

## Layout and readability

- Supplemental function text has one fixed size in pixels on the 1200 x 1600 exported sheet. The default is **32 px**, adjustable from **24 to 60 px**. Earlier settings below 24 px are displayed and rendered at 24 px.
- The first sheet retains the complete original controller drawing, authored callout layout, connectors, proportions and background. It uses the existing renderer. Its filename remains unchanged; supplemental files use `_002`, `_003`, etc., so ordinal filename order keeps the original first. No controller image is replaced or cropped.
- On supplemental sheets, callout boxes grow and wrap at word boundaries. Text never shrinks to fit an authored box and assigned functions are never replaced with button-only labels.
- Supplemental function sheets repeat the **complete** selected drawing at a constant scale, including its authored callouts and connectors. They never crop to an image or zoom to the current inputs. Long functions continue without truncation. Typography settings apply to these larger supplemental functions; the original overview retains its authored layout.
- **Separate base and shifted layers** optionally puts aircraft/UI scopes and modifier chords on independent illustrated sheets.
- Supplemental paper and callouts are opaque white with dark function text. Shared base/shift colors remain on callout stripes and connectors. The original overview retains its existing background/opacity behavior. Interactive editor colors stay unchanged.
- Unassigned controls do not acquire invented functions. Native input keys and manufacturer captions are not changed by rendering.

The layout, preview and export use the same `KneeboardTypography` configuration. Paper and ink are centralized in `KneeboardStateColors.ReferenceBackground` and `ReferenceText`. The old minimum-size property is retained only to read earlier settings and snapshots; illustrated layouts do not shrink text to it.

## Preview at your viewing size

Set **Viewing width** to approximately the screen width used by your DCS kneeboard. At 600 screen pixels wide, a 32 px label in a 1200 px export appears approximately 16 screen pixels high. The dialog reports this scale. Full export size is 1200 pixels wide. This checks screen-space readability; it does not emulate VR optics. Inspect the exported result in your headset before relying on it in flight.

**Apply and save** stores the active profile settings. **Cancel** leaves them unchanged. Changing viewing width affects the preview only. Preview defaults requires Apply to save.

## Rebuilding

Reference Sheets regenerate from current workspace/draft data when opened, revisited, or changed, and when text settings are applied. **Rebuild sheet** explicitly regenerates the selected sheet. Its caption reports the rebuild time, source state, output path and function size.

Exports regenerate from **saved assignments** using current typography. Save assignment edits before exporting. Existing exported PNGs, archives and installed DCS files do not update until you export and install them again. Portable module snapshots pin typography under `config/kneeboard-typography.json`; rebuilding an older snapshot uses its pinned preferences.
