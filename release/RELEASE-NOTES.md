# HEIMDALL v1.7.0.0

## Microsoft Flight Simulator 2020 (Premium)

- Adds full **Microsoft Flight Simulator 2020 (MSFS 2020)** support via the new `Heimdall.Msfs2020` plugin and shared `GenericGameWorkspaceWindow` host.
- **Native XML & `wgs` bulk import:** Import individual MSFS 2020 XML controller profiles or scan the UWP `wgs` folder directly (including hidden/system subfolders and shared-read access) to discover and import profiles with a master command palette (`#467`, `#469`).
- **Interactive binding & curve authoring:** Assign, clear, chord, slot, and mode-edit bindings; rename, duplicate, and delete saved profiles; and edit `<Axes>` sensitivity, deadzone, extremity deadzone, reactivity, and neutral curves (`#468`, `#469`).
- **Hardware linking, interactive diagrams & export:** Link physical DirectInput controllers, use interactive controller diagram callouts with zoom/fit, click/right-click menus, and drag-and-drop assignment, capture live inputs, and export reference packs (`#471`, `#474`).
- **Standard tabbed workspace:** Uses the unified **Controllers** and **Assignments & Testing** tabbed layout with live diagram testing (`#477`).

## Unified live input testing & command filtering

- All five simulators (**DCS World**, **Elite Dangerous**, **Star Wars: Squadrons**, **War Thunder**, and **MSFS 2020**) share the DCS-style **Assign / Test inputs** mode toggle and unified **Events** log panel (`#477`, `#479`).
- Live event filtering is standardized across all simulators: **`Both` / `Press` / `Release`** button transition filter, **`Show axis values`** toggle (unchecked by default), compact `ActionButton` controls (`Clear log` / `Copy events`), multi-select `ListBox`, tabular HTML + plain-text clipboard export, and live bound-command resolution (`→ {Commands}`) (`#479`).
- Adds a capability-driven **`Chords`** command filter across DCS, Elite Dangerous, War Thunder, and plugin simulators that declare `ModifierChords` support (`#479`).

## Simulator Plugin Host & unified game selection

- Introduces the Open/Closed **Simulator Plugin Host** (`SimulatorCatalog`, `SimulatorHostRegistry`, `IGameSimulatorModule`, and `GenericGameWorkspaceWindow`), decoupling shell dispatch, session management, and validation from hardcoded simulator names (`#463`, `#464`, `#465`).
- Unifies opening game selection cards with approved full-color simulator badges across all five simulators (`#475`).

## VR kneeboard readability, VisualConfig & hardware templates

- **Declarative VisualConfig & VR split kneeboards:** Introduces `HeimdallVisualConfig`, zoomed split VR kneeboard rendering, and cascading readability overrides (`Global → Device → Module → Module + Device → Control`) (`#440`, `#441`, `#442`).
- **Unified Controller Drawing picker:** Replaces fragmented drawing selectors with a shared drawing picker featuring live artwork preview (`#451`).
- **Updated hardware templates & fixes:**
  - Redesigned **Thrustmaster Cougar MFD** template with bezel artwork and corrected top-left/top-right rocker pairs (`21/22` ↔ `27/28`) (`#454`, `#460`).
  - Redesigned **Viper TQS + Mission Pack** template with transparent hardware photography (`#455`).
  - Fixed **UI Layer Modifiers** so module controllers are visible and auto-enrolled when adding a UI Layer modifier (`#456`).

## Architecture & dependencies

- Completes SOLID/DRY consolidation across multi-sim workspace contexts, drawing presenters, profile operations, assignment availability, and import/export bases (`#438`, `#446`, `#449`, `#452`, `#453`, `#457`, `#459`, `#461`).
- Upgrades `Svg.Skia` from `5.2.5` to `6.0.0` (`#458`).

## Compatibility and upgrade

Profiles, physical controller identities, assignments, shared hardware, licenses, and pinned drawings retain their compatibility paths. Free/Premium/Owner edition boundaries remain unchanged (Free supports DCS World with the reviewed Thrustmaster catalog; Elite Dangerous, Star Wars: Squadrons, War Thunder, and MSFS 2020 require Premium or Owner activation).

Back up user data and native simulator controls before upgrading. Install the tested Windows x64 installer or use the portable ZIP from the same verified release. See the [release guide](../docs/application-release.md) and [module authoring guide](../docs/module-authoring.md).

## Previous release

[HEIMDALL v1.6.0.0](RELEASE-NOTES-1.6.0.0.md)
