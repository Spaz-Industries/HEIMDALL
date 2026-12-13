# Hardware default captions

Unassigned PTO2 editor callouts use the physical button number followed by the function printed on the panel: for example, `BTN_8 - LDG/TAXI LIGHT - ON`. Assigned commands retain their command/custom assignment text. Unassigned callouts remain blank in rendered kneeboards and exports.

The single HEIMDALL-owned catalog is `src/Heimdall.Application/HardwareDefaults/winctrl-pto2.json`, embedded in the Application assembly. `HardwareControlDefaultLabels` uses exact control-marker and native-input pairs. It replaces native-key placeholders and known former default captions; personal control labels remain intact. Both editor paths and built-in hardware discovery consume the same catalog. Existing saved generic PTO2 captions resolve at display time without rewriting the drawing revision, assignments, or bindings.

Source: [WINCTRL PTO2 User Manual V1.1, October 2023](https://winctrl.com/static/assets/files/en/PTO2-User%20Manual%20EN%20V1.1.pdf), section 2.2, printed page 7 (PDF page 9), matched to the printed panel legends. Existing shared assets retain their pinned provenance and hashes.

The manual identifies buttons 38–41 with the emergency/parking-brake control but does not individually name each input's motion. All four therefore use `EMERG/PARK BRK`; the `BTN_38`–`BTN_41` prefixes distinguish them without inventing motion names. Center lever positions are described as CENTER rather than inventing a cockpit assignment for that physical input.
