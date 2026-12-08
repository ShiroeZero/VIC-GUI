# VIC-GUI

Independent Windows desktop launcher for VIctory-compatible local repositories. No game files, keys, SDK binaries or assets included. Use your own legally obtained title files.

## Installation

Download the Windows x64 ZIP artifact from a successful [Actions build](https://github.com/ShiroeZero/VIC-GUI/actions), extract and run VIC-GUI.exe. No .NET installation is required for the self-contained build. Alternatively install the .NET 10 SDK and publish with:

    dotnet publish VIC-GUI.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true

Select an existing local repository and your game executable in the launcher. Git, Rust and MSVC are required for updating/building the compatibility layer; its NVIDIA SDK must already be installed if you want DLSS. VIC-GUI never downloads game files or executes unknown repositories automatically.

## Features
- Multiple independent local clone profiles.
- Play and preload & play through the repository's existing PowerShell launcher.
- Graphics configuration with backup and preservation of unrelated F1 settings.
- Fetch upstream and show ahead/behind counts.
- Update only by fast-forward, refusing tracked changes or divergence. Build using cargo; restore the previous executable on failure when available. Source checkout is not rolled back.
- Live process output; open repository and log folders.

Supports the upstream VIctory-NVIDIA script contract. Other forks are experimental and must offer compatible scripts. Each profile must use its own clone. Runtime saves/cache are controlled by the compatibility layer, not isolated by VIC-GUI. Saved F1 overrides can supersede command-line choices. Use Save settings before launching to apply UI selections. Close the game before updates.

Local configuration: %LOCALAPPDATA%\VIC-GUI\profiles.json. No telemetry. No private file paths are committed.

## Status
v0.2.0: dashboard with a customizable banner, six functional cards, automatic local path discovery, synchronized F1 settings, and Windows CI smoke test. The bundled banner is an original vector skyline; select your own artwork in Manage Forks. Hardware/gameplay behavior needs local validation.

## v0.3.0 automatic updates

The selected profile checks its Git upstream at startup and every five minutes while VIC-GUI is open. Auto-update is on by default; turn it off on the dashboard. New commits are fast-forwarded and built only when idle. Checks are deferred while editing settings or when a VIctory/title/Cargo/Rust process is detected. Trusted local clones only: building remote code runs its build scripts. A failed build restores the previous executable where possible, leaves the updated source checkout intact, marks the build pending, pauses auto-update and blocks Play until a successful manual build. No reset, cache deletion or automatic game start. Manual Check Update, Update & Build and Build only remain available. The dashboard shows local and upstream commit IDs and last check time; the activity log shows incoming commit subjects. Monitoring stops when VIC-GUI closes.

## v0.4.0 Hybrid
Manage Forks → Install VIctory-Hybrid: choose a parent folder, clone pinned NVIDIA source, apply two opt-in KAZ adaptations, and compile. Add existing Hybrid also works for a previously prepared tree with HYBRID.md. Graphics Settings → Hybrid mode: baseline / lookup / cleanup / both. Separate cache/data directories, reuse the existing NVIDIA SDK when found. Automatic upstream merges are intentionally disabled for Hybrid; Check Update fetches upstream for review. Build only recompiles local source. No gameplay benchmark or universal stability claim. The Hybrid source lives locally; this launcher does not publish a new GitHub repository.

## v0.5.0 — independent engine repository
Manage Forks → Install managed Hybrid clones https://github.com/ShiroeZero/VIctory-Hybrid into a new VIctory-Hybrid-engine folder. The old local patch installation is left intact. The managed engine is tracked on origin/main and can receive fast-forward updates/builds independently of the GUI. Legacy Hybrid remains pinned. Graphics Settings adds compact mode (only the managed engine). Baseline and compact should be compared with identical Series S/DLSS/FG settings, with cache warmed. The managed engine has separate cache/data; existing installations are never erased. Engine source import and Rust validation are tracked in the engine repository.

## v0.6.0 — launcher self-update
Install this standalone EXE once from the official GitHub Releases page. On startup and every five minutes while idle, the launcher checks stable releases of ShiroeZero/VIC-GUI; alternatively click Update VIC-GUI. After approval it downloads the exact versioned EXE, verifies the SHA-256 and file version, stages it beside the current EXE, exits, and lets a separate PowerShell helper atomically replace the EXE and relaunch it. The old EXE is backed up; early startup failure triggers rollback when safe. No engine, game, profile or cache directory is deleted. A read-only install directory is not supported. Update logs are in %LOCALAPPDATA%\VIC-GUI\launcher-update.log. SHA-256 is an integrity check against assets from the official release, not an Authenticode signature. The next release must bump the project Version; CI publishes only after both validation jobs succeed. Older launcher versions need a final manual upgrade to v0.6.0.

## v0.6.1 — preserve existing Hybrid cache
Select the legacy Hybrid profile, then Manage Forks → Migrate existing Hybrid (keep cache). This keeps the same executable and cache paths, verifies the expected legacy source, backs up the original patch and EXE, switches to the independent repository and builds. Unexpected local files or source modifications are refused instead of being deleted. Fresh installation is still available. No preload is forced. The engine decides whether existing cache entries are compatible.

## v0.6.3 — lightweight game log display
Game output is now drained continuously but displayed in bounded batches twice per second (up to 256 pending lines); excess display lines are explicitly counted. Full game logs continue to be written by the engine. Git and cargo command capture unchanged. This removes per-line WPF dispatch/layout/scroll work as a possible confounder; no measured FPS improvement yet. Engine baseline restoration commit b794566eb8bb5d6c9ec0140f1e3cad5020a4f039; migration confirmed on user's laptop, keep existing repo/cache paths. Compare same scene, baseline, FG off. Fullscreen and custom F3 behavior temporarily reverted to original upstream controls for isolation.

## v0.6.5 — NVIDIA original FPS tuning
The Graphics Settings panel recognizes the NVIDIA launcher contract in v2026.11.29.01 (upstream 829188e). Ultra Performance maps to 640x360 on Series S; Series S DLAA is rejected for this release. Optional NVIDIA FPS presets use Series S, DLSS Performance, water and reflection on, RT off, thin lists and upstream streaming/copy defaults, with official 2x FG or FG off. Confirm before saving; existing backups and unrelated settings remain. No preset is applied automatically, no GPU gain is promised, no preload/cache deletion. Copy current F1 settings exports allowlisted saved settings only, not runtime values. The NVIDIA path follows VICTORY_HOME when specified. Hybrid settings and presets remain unchanged. See [upstream release](https://github.com/trustno1-coder/VIctory-NVIDIA/releases/tag/v2026.11.29.01) and [menu source](https://github.com/trustno1-coder/VIctory-NVIDIA/blob/v2026.11.29.01/crates/victory-gpu/src/host/menu.rs).

## v0.6.6 — local CPU build, warm-used and Quality presets
For compatible current NVIDIA and NVIDIA-based Hybrid, Graphics Settings offers the upstream DLSS model selector (default/auto/K/J/M/L), Series S Quality presets with FG 2x or off, and Warm Used Pipelines. The latter invokes the same PowerShell launcher with -WarmUsed, preserves profile cache/data/SDK environment and does not start gameplay or clear caches. Play at least once before warming; only recorded pipelines are eligible. Quality presets leave model choice unchanged and do not force 16 GB VRAM overrides. Manage Forks offers a per-profile opt-in Native CPU build; enable and choose Build only or Update & Build. RUSTFLAGS is scoped to the child cargo process; conflicting inherited flags are refused rather than overwritten. Uncheck and rebuild for the standard binary. No GPU performance guarantee. No code copied from inaccessible CHECK6960 repository.


## v0.7.0 — Engine profiles, grouped F1 settings and maintenance
The current NVIDIA/Hybrid F1 controls are grouped by purpose with saved values and launcher-default choices. Explicit save preserves untouched advanced values, including FG type and Join Parts; playing a current engine with an existing F1 file reads it rather than rewriting it. Quality presets only change basic graphics. Profile removal backs up the store and deletes only the launcher entry, not folders. Maintenance contains local repository inspection, native build, warm-used/full preload, actual log/settings/cache/data folder shortcuts, full log export and settings backup restore. GPU selection, key binding editor, FSR4 and mod installation remain in-game. Existing paths and caches retained. Hardware performance not benchmarked.

## Primary engine decision — 1 December 2026
Owner selected official VIctory-NVIDIA as the primary runtime after local gameplay testing. Baseline release v2026.11.30.02, source 84bd61e2c73e84933796bf8ede1a3343e64b26b1, official release: https://github.com/trustno1-coder/VIctory-NVIDIA/releases/tag/v2026.11.30.02. Hybrid is retained as an experimental secondary engine, not the play default or a prerequisite for GUI improvements. No source transplant or automatic migration. Manage Forks > Use primary NVIDIA engine selects an existing installation, adds a profile only if needed, preserves existing profiles and files. New primary profile starts with auto-update off to preserve the tested build; existing profile preferences are retained. Support the renamed full play-nvidia.ps1 and older wrapper + play-foxhound.ps1 contract, including Warm Used; modern saved F1 path remains VICTORY_HOME when set. Upstream may invalidate/delete incompatible default-cache shaders itself; launcher changes do not delete cache or force preload. Owner's observed rendering improvements are not a benchmark or stable acceptance. CI pending; no new stable launcher release requested.

## v0.7.1 — primary NVIDIA and disk cleanup
Maintenance > Clean generated data previews eligible paths and estimated logical sizes across all registered profiles, default victory home, VICTORY_HOME and conventional explicit cache/data overrides. Cache/logs preselected; build outputs (including binary), F1 files/backups, and persistent title data/saves explicitly optional. Extra irreversible save confirmation. Refuses drive roots, reparse points, overlapping targets, known protected game/SDK/source roots and running engine/build; reports partial failures. Does not delete source, game, SDK, launcher profiles, shared Cargo or driver caches. Custom TOML-only paths and unregistered installations are not automatically discovered. A deleted build is marked pending and automatic rebuilding paused. No automatic deletion. Windows self-test uses isolated temporary cache/save sentinels. Disk free-space gain is not guaranteed by logical size. CI pending; version bump requests the existing validated launcher release workflow.

## v0.7.2 — one-button master cleanup
Maintenance > MASTER CLEANUP — DELETE ALL GENERATED DATA automatically selects every eligible non-persistent target from the existing all-profile scan (including build outputs, engine settings and backups). The single review dialog confirms permanent deletion; no per-folder selections or second confirmation in master mode. Persistent title data/saves remain unchecked and cannot be selected in master mode; use Advanced cleanup / reset saves for deliberate save deletion. Existing safety checks and build-pending state retained. Scope is detected paths only, not arbitrary drives or unknown custom paths. Rebuilding deleted executable and recompiling shaders can be necessary. Tests cover master selection including mixed cache/save classification. No deletion happens on upgrade or without local confirmation.

## v0.7.3 — Manual launcher updates
VIC-GUI no longer checks its own releases at startup or periodically. Use Update VIC-GUI to check manually. Per-profile engine update/build settings are unchanged; Open Releases remains available.
