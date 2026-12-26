# Fly Now and Clear

Select a saved database module on the Modules screen. During setup, choose **Browse…** under **Saved Games DCS Folder** to select the DCS instance folder. You can change this default in Settings later. **Fly Now!** validates and freezes saved database state, independently verifies the native package, and copies its DCS payload into the selected folder. Aircraft and effective module-owned UI Layer profiles/modifiers, retained keyboard profiles, and generated kneeboards are installed together. Package README/version metadata, snapshots, documentation and database files are not installed. DCS is not launched automatically.

Finish **Save to database** or **Discard draft** in the modal module editor before returning to Modules and deploying. Fly Now uses saved state and needs no consumer checkout. The active module and destination are displayed. Its UI Layer becomes the active definition for that DCS instance.

Only one module can be active in Fly Now. SQLite retains its stable identity, original destination and exact copied-file manifest across restarts. Fly Now is disabled for every other module until **Clear** succeeds. Repeating deployment for the same module to the same destination is supported; previously copied files remain tracked even if a later build no longer contains them. Changing the default folder cannot bypass the active lock or redirect cleanup. Clear before moving to another destination.

**Clear**, beside **Restore module snapshot…**, acts on the recorded active deployment even if another module is selected. It deletes exactly the recorded copied files, including that module's UI Layer files. It leaves directories, unrelated files, module authoring data, snapshots and independent shared defaults intact. Already-missing files are treated as removed. A failed or interrupted Clear keeps the active lock; correct the reported obstruction and retry. The lock is released only after every recorded file has been removed.

Before overwriting existing files, Fly Now saves their bytes under `%LOCALAPPDATA%\HEIMDALL\FlyNowBackups\<operation>\original`, preserving DCS-relative paths. These backups remain available for manual recovery. Clear deletes installed files; it does not automatically restore previous controls from backups. Back up your own controls before first use and verify the installed result in DCS.

Copy intents are committed to SQLite before destination writes. An interrupted copy is rolled back from the operation backups on the next service access/startup, restoring the previous activation. If recovery cannot complete, deployment remains blocked and Clear can retry recovery. Operation-specific temporary copy paths are recovered as well. Filesystem links and paths outside the DCS payload families are rejected. A database-associated cross-process lease prevents Fly Now, recovery and Clear from running concurrently.

The initial single-module **Fly Now!** workflow remains available for one-click single-aircraft deployment.

## Multi-Module Deployment & Connected-Rig UI Layer Sync (Mode A)

Because DCS isolates each aircraft under `Config/Input/<AircraftId>/` and `KNEEBOARD/<AircraftId>/` while sharing a single global `Config/Input/UiLayer/`, HEIMDALL also supports decoupling installed aircraft modules from the active UI Layer:

- **Deploy Module:** Installs only the selected aircraft's input profiles and kneeboards without overwriting other deployed modules or `Config/Input/UiLayer/`. Repeat for each aircraft you want installed simultaneously (for example, F/A-18C and F-16C).
- **Clear Module:** Removes only the selected deployed module's recorded files, leaving all other deployed aircraft and `Config/Input/UiLayer/` intact.
- **Sync UI Layer:** Detects currently connected DirectInput controllers and composes `Config/Input/UiLayer/` across your deployed modules (or the selected module if none are deployed yet):
  1. Omits UI Layer modifiers and joystick `.diff.lua` profiles belonging to disconnected controllers (such as an unplugged sidestick when flying with a center stick).
  2. Transitively prunes any UI Layer binding on a connected controller whose reformers reference an omitted modifier, preventing broken modifier references in DCS.
  3. Fails closed with a conflict report if two *currently connected* controllers define conflicting modifier names or same-slot bindings.
  4. Warns if `DCS.exe` is running (DCS reads `Config/Input/UiLayer/` at startup) and atomically replaces obsolete controller `.diff.lua` files with rollback backups on interruption.
- **Clear:** Removes all recorded deployed modules and the active UI Layer in one step.

## DCS Landing Card Dashboard

The DCS landing page presents your hardware and deployment state as a scannable card board:

- **Top Action Strip:** Shows your configured **Saved Games** DCS folder with **Browse…**, **+ New Module**, **Import…**, and **Rescan Rig** (to re-detect DirectInput controllers after plugging or unplugging sticks).
- **Global DCS UI Layer Card:** A singular hero card representing `Config/Input/UiLayer/` with a color-coded left accent bar and status badge (**Synced · Connected Rig**, **Rig Changed · Needs Sync**, **Modifier Conflict**, **Not Synced**, or **Clearing…**), per-controller status pills (green = connected & active, muted = disconnected & omitted from UI Layer, red = connected modifier conflict), a single-line Mode A summary, and direct **Sync UI Layer** / **Clear** buttons.
- **Aircraft Module Cards:** One card per saved DCS module showing its display name, `DcsId`, **Deployed** / **Saved** badge, color-coded connected/disconnected controller pills, connected-controller and kneeboard counts, and direct **Open** and **Deploy** / **Clear** actions. Right-clicking a module card opens a context menu with **Open workspace…**, **Deploy/Clear Module**, and **Delete module…** (disabled while deployed).
- **Clear All Deployments:** Available above the Global UI Layer card to remove all deployed aircraft modules and `Config/Input/UiLayer/` in one step while preserving all saved authoring data.
