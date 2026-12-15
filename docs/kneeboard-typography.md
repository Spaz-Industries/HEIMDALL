# Readable illustrated Reference Sheets

Open **Reference Sheets > Text settings...** in a DCS workspace to preview the selected device. The controller picker offers real controllers and current draft labels from that workspace. **Settings > Kneeboard text settings...** uses the same workspace when opened from its editor. Outside a DCS workspace, the dialog explains that no controller is available; it never substitutes a generic sample.

## Layout and readability

- Function text has one fixed size in pixels on the 1200 x 1600 exported sheet. The default is **32 px**, adjustable from **24 to 60 px**. Earlier settings below 24 px are displayed and rendered at 24 px.
- Each controller uses **one readable callout layout**. The old overview is not emitted as a second rendering, and authored placeholder labels, callout boxes and their connectors are removed from the artwork layer before new callouts are drawn.
- The actual controller illustration, full canvas and proportions remain intact. There is no image crop or automatic zoom to the current inputs. Removing old callouts does not replace the controller image or change saved artwork.
- Callout boxes grow and wrap at word boundaries. Text never shrinks to fit an authored box and assigned functions are never replaced with button-only labels. Additional pages are created only to continue functions or separate layers, using the same rendering style.
- The first filename remains unchanged; continuation files use `_002`, `_003`, etc., in display order.
- **Separate base and shifted layers** optionally puts aircraft/UI scopes and modifier chords on independent illustrated sheets.
- Paper and callouts are opaque white with dark function text. Shared base/shift colors remain on callout stripes and connectors. The exported page uses opaque paper for contrast. Interactive editor colors stay unchanged.
- Unassigned controls do not acquire invented functions. Native input keys and manufacturer captions are not changed by rendering.

The layout, preview and export use the same `KneeboardTypography` configuration. Paper and ink are centralized in `KneeboardStateColors.ReferenceBackground` and `ReferenceText`. The old minimum-size property is retained only to read earlier settings and snapshots; illustrated layouts do not shrink text to it.

## Preview at your viewing size

Set **Viewing width** to approximately the screen width used by your DCS kneeboard. At 600 screen pixels wide, a 32 px label in a 1200 px export appears approximately 16 screen pixels high. The dialog reports this scale. Full export size is 1200 pixels wide. This checks screen-space readability; it does not emulate VR optics. Inspect the exported result in your headset before relying on it in flight.

**Apply and save** stores the active profile settings. **Cancel** leaves them unchanged. Changing viewing width affects the preview only. Preview defaults requires Apply to save.

## Rebuilding

Reference Sheets regenerate from current workspace/draft data when opened, revisited, or changed, and when text settings are applied. **Rebuild sheet** explicitly regenerates the selected sheet. Its caption reports the rebuild time, source state, output path and function size.

Exports regenerate from **saved assignments** using current typography. Save assignment edits before exporting. Existing exported PNGs, archives and installed DCS files do not update until you export and install them again. Portable module snapshots pin typography under `config/kneeboard-typography.json`; rebuilding an older snapshot uses its pinned preferences.
