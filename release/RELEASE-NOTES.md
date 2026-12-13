# HEIMDALL v1.6.0.0

## Clear assignment callouts

- Unassigned interactive callouts show the physical input and default hardware caption, such as `BTN_7 - FLAP - FULL`. Assigned commands retain their authored assignment text.
- Unassigned hints use muted gray italic text with separate dimness, making them visibly different from assigned labels. They remain blank in rendered kneeboards and exported artwork.
- Base colors, shift palettes, text opacity, and unassigned hint styling values share the existing `KneeboardStateColors` policy. Editors, generated callout artwork, and live legends consume that policy. Aircraft Base assignment lettering now uses the configured blue consistently in generated kneeboards too.

## WINCTRL PTO2 function captions

- All 41 numbered PTO2 inputs have manufacturer-backed function captions from WINCTRL's PTO2 User Manual V1.1 and panel legends.
- Corrected defaults include the AUTO/HALF flap positions, landing/taxi lights, anti-skid, probe, jettison selectors, hook, gear, wing-fold, and emergency/parking-brake controls.
- One embedded default-label catalog serves built-in discovery and interactive editors. Existing native-key placeholders and known former defaults resolve without replacing custom control names, assigned commands, or immutable drawing revisions.
- Buttons 38–41 retain distinct button prefixes and the common emergency/parking-brake caption because the manual does not name each motion individually. See [hardware default captions](../docs/hardware-default-labels.md).

## Summary-card drag-and-drop fix

- Reordering summary cards preserves every authored heading, description, accent, and metadata value. Moving MFD1 no longer replaces FLT/HOTAS/PTO headings with sequential numbers.
- The moved card stays selected. Stage/Save, SQLite reopen, and generated summary output retain the intended order and authored content.
- Existing numeric headings are also preserved. Headings already overwritten and saved as numbers cannot be reconstructed automatically.

## Build infrastructure

- Consolidates the shared Linux-tool preparation and reusable .NET workflow updates onto the reviewed immutable revision `87f6b0699071b4b61e1538b0ac1678b810179328`.
- Existing self-hosted runner selection and hosted Windows interactive UI checks remain in place.

## Compatibility and upgrade

Profiles, physical controller identities, assignments, shared hardware, licenses, and pinned drawings retain their compatibility paths. The original shared hardware assets keep their source provenance. Free/Premium/Owner edition boundaries are unchanged.

Back up user data and native simulator controls before upgrading. Install the tested Windows x64 installer or use the portable ZIP from the same verified release. See the [release guide](../docs/application-release.md) and [module authoring guide](../docs/module-authoring.md).

## Previous release

[HEIMDALL v1.5.0.0](RELEASE-NOTES-1.5.0.0.md)
