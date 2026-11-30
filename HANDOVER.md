# CURRENT HANDOVER — 29 November 2026 (WIB)

## v0.7.0 candidate (29 November 2026 WIB)
- Grouped F1 controls from current menu source, explicit save/default removal, no blind preset overrides, profile-only remove with backup, maintenance/log export/restore and per-profile native build. Preserve current engine settings on play; legacy path unchanged. GPU selection, bindings, FSR4 and mods remain in-game. No engine deletion, cache clear, or runtime benchmark. Windows CI required.


## Candidate v0.6.6 — local tuning (29 Nov 2026 WIB)
- NVIDIA-based Hybrid e07041f passed CI 46263027266; PR #4 pending updated CI. Compatible GUI offers Series S Quality, FG 2x/off, optional DLSS model K (not forced), Warm Used without launching game, per-profile native CPU build (off by default). Native build refuses inherited custom Rust flags; no global environment changes, cache deletion or preload. Existing profile paths and old legacy behavior retained. Windows CI required before release. Actual FPS/stuttering gain unverified; CHECK6960 repo unavailable, no donor code imported.


## Candidate v0.6.5 — NVIDIA original FPS settings (29 November 2026 WIB)
- User reports official NVIDIA v2026.11.29.01 feels much better than Hybrid; actual current local F1 values/FPS unavailable. Upstream main/release 829188e969ffd2907e5867c5d9aca29bd91cb1b6 verified. No engine change or rebase requested.
- Optional NVIDIA-only presets (FG 2x or off): Series S, Performance, RT off, water/reflections on, Thin on, known upstream streaming/copy defaults; no blind experimental barriers/constants switches, no forced MFG, no VRAM budget override. Presets explicitly confirmed, no auto application. Ultra Performance mapped 360; Series S DLAA rejected. Saved F1 file honors VICTORY_HOME only for detected current NVIDIA script contract. Copy current F1 settings uses allowlisted keys; not actual runtime telemetry. Existing settings backups, cache, save and Hybrid profile retained. Hardware FPS not measured. Windows CI/self-test and release required before installation.


## Validated CPU submission recovery — 29 Nov 2026 WIB
- Engine PR #3 merged as 85f8ef656ea62f311e5e872978e5ba8c9c68a136; candidate c020414ba82edeb8e8f1973672e2808b1bb72e56 passed all 18 source/regression validation steps ([CI 46211228776](https://github.com/ShiroeZero/VIctory-Hybrid/actions/runs/46211228776)). Merge CI [46212770202](https://github.com/ShiroeZero/VIctory-Hybrid/actions/runs/46212770202) in_progress. Existing managed D:\VIctory-Hybrid profile, Update & Build once and Play Game with same settings; preserve cache, save, SDK and installation. No preload or GUI version bump. GPU performance and visual correctness unverified. Compare submission/refresh timing, early heap rounds/marks, FPS/frame-time and memory census in next gameplay log.


## CPU submission recovery checkpoint — 29 Nov 2026 WIB
- Engine [PR #3](https://github.com/ShiroeZero/VIctory-Hybrid/pull/3), head c020414ba82edeb8e8f1973672e2808b1bb72e56, candidate Windows CI [46211228776](https://github.com/ShiroeZero/VIctory-Hybrid/actions/runs/46211228776) in_progress. Direct descriptor heap marks, reusable refresh allocations, grouped worker claims and redundant optional watch look-ahead avoidance. Main retains previous validated upstream merge until latest CI passes; no measured GPU performance claim. GUI v0.6.4 unchanged. Preserve D:\VIctory-Hybrid, caches, settings, saves and existing launcher; no forced preload.


## Validated integrated NVIDIA merge checkpoint
- PR #2 merged as be5aa5e986f06324577627c0fa4d6594d93f9578; candidate 70dfee7fa06be494a259ec9dd37d34ca435fad95 passed all combined Windows CI steps ([run 46208512150](https://github.com/ShiroeZero/VIctory-Hybrid/actions/runs/46208512150)). Merge CI [46209100299](https://github.com/ShiroeZero/VIctory-Hybrid/actions/runs/46209100299) in_progress at this checkpoint. Existing managed profile D:\VIctory-Hybrid, Update & Build once, Play Game with existing settings, no forced preload. GPU runtime and FPS still unverified. Preserve all caches, saves and installations; GUI v0.6.4 unchanged.


## Combined upstream optimization candidate — 29 Nov 2026 WIB
Engine [PR #2](https://github.com/ShiroeZero/VIctory-Hybrid/pull/2), head 70dfee7fa06be494a259ec9dd37d34ca435fad95. Eleven upstream ports/adaptations plus existing renderer recovery; conflict resolved; latest combined CI required before merge. Prior branch CI 46208409768 was running. GUI v0.6.4 unchanged. Keep existing D:\VIctory-Hybrid profile, cache, saves, settings and installation; no forced preload. Other upstream changes remain unported; actual FPS unverified.


## Selective NVIDIA update checkpoint — 29 Nov 2026 WIB
- Upstream 05a269d86306da6f0c68b69d68f57ae2f7539849 peak-based target reservation ported into existing [recovery PR #2](https://github.com/ShiroeZero/VIctory-Hybrid/pull/2), head a6427639c314625801f63cdcaa080f6a0d3a12e2. Previous recovery CI 46175791540 passed, combined candidate CI not yet listed. Main remains prior stable functional build until full combined validation. Upstream latest release v2026.11.28.03 at check; upstream main f9dfb76 contains broader changes not merged blindly. Existing cache/save/settings/install paths unchanged; no preload or launcher release bump. Actual GPU FPS/rendering still unverified. Port preserves flat reserve override, Hybrid opt-out and explicit SETTLE_MS=0 behavior.


## Renderer recovery checkpoint — 29 Nov 2026 WIB
Engine [PR #2](https://github.com/ShiroeZero/VIctory-Hybrid/pull/2) head 5a2da3abd4fdef5de0e28ef99fdc30c58a301f0d, [Windows CI](https://github.com/ShiroeZero/VIctory-Hybrid/actions/runs/46175791540) in_progress. Candidate addresses descriptor texture retry readiness, incomplete CBV tables, DLSS present proxy and worker overhead; engine main remains previous validated build until candidate validation. GUI v0.6.4 unchanged; no version bump or migration. Do not force cache deletion, preload, save changes or new settings. No hardware FPS result; Wave64, high-slot remapping and lighting are unresolved.


## Latest release checkpoint — 29 November 2026 WIB
- v0.6.4 published ([release](https://github.com/ShiroeZero/VIC-GUI/releases/tag/v0.6.4)); all build, smoke, legacy source and release jobs [passed](https://github.com/ShiroeZero/VIC-GUI/actions/runs/46174238096). Installation not yet confirmed. No new version bump for docs.
- Engine candidate ecadf48 passed all eight CI validation steps and [PR #1](https://github.com/ShiroeZero/VIctory-Hybrid/pull/1) merged as 3d03adfb2d580a31e647f17d47c8b67e2c897a1f. Main merge CI [46174948421](https://github.com/ShiroeZero/VIctory-Hybrid/actions/runs/46174948421) in_progress at checkpoint. After green CI, update & build on D:\VIctory-Hybrid and play with unchanged settings, no preload. Runtime remains unverified.

Supersedes stale earlier installation instructions. User confirmed v0.6.2 then v0.6.3 installed and migration completed. Select managed profile with repository D:\VIctory-Hybrid (not D:\VIctory-Hybrid-engine; duplicate managed profile names may exist). Preserve D:\VIctory-Hybrid\target\release\victory.exe and sibling D:\VIctory-Hybrid-data\cache and data. Preserve backup target\release\victory.exe.legacy-20261128155631856.bak. No migration/reinstall/preload needed. Do not automatically remove any extra engine folders.
- Latest launcher functional commit a503451e33c8fb30cafec9f8ba8597a30ca42d29, release v0.6.3, Windows CI 46164701964 passed. Self-update path is in use; no claim every rollback edge case tested on hardware. Engine update independent from launcher.
- Current engine functional commit 02a78e2a151fb968abab96a4372ad9676b761845, CI 46172230412 passed. Integrated stability did not significantly improve user's actual gameplay; next engineering package not implemented yet. Full runtime diagnosis and next work live in [engine HANDOVER.md](https://github.com/ShiroeZero/VIctory-Hybrid/blob/main/HANDOVER.md). Do not duplicate engineering work in launcher.
- Exact GUI labels: Graphics Settings → Renderer mode (default: baseline); checkbox Thin lists (not “Thin Submission”); Reflection estimate; Water light; Ray tracing (experimental). Current settings Series S / DLSS performance / frame generation 0 / FPS cap 1000 / Thin lists OFF / Reflection estimate OFF / water OFF / RT OFF / renderer baseline. F1 Texture No Wait OFF. Fullscreen ON via upstream path. Preserve these for matched comparison.
- v0.6.3 game log batches UI updates every 500ms (256 pending lines) with full engine log retained in %LOCALAPPDATA%\victory\logs. User upload Hybrid-FullLog.zip is latest diagnosis, not a file to publish. User wants one GUI workflow instead of repeated commands or per-setting testing. Future useful launcher work: clearly distinguish duplicate managed profiles by path; safe export diagnostic ZIP including launch settings/build identity and log with preview/consent, no personal/game data beyond needed diagnostics; do not implement instead of engine fixes unless requested.
- Do not bump version for documentation-only changes. Read current HEAD, release and CI; maintain cross-links and actual status. No destructive git reset/clean, no cache removal, no unapproved settings overwrite, no credentials or proprietary title files in repo. Engine runtime tests must be done on user hardware.

## Candidate v0.6.4 — path-safe profile selection (29 Nov 2026 WIB)
- Functional change: active profile choices show name and exact local repository folder; dashboard and Update & Build confirmation display repository path. Same selected index, persisted profile structure, existing cache/data and migration behavior; no auto-selection, renaming, deletion, migration or preload. Labels refresh on entering Manage Forks and explicit profile save. Smoke test checks duplicate names with distinct paths and blank repo label.
- Candidate version 0.6.4 requires Windows build/self-test and legacy source validation before release (existing CI release gate). Do not claim published/installed until verified. Previous installed stable remains v0.6.3.
- Engine candidate [PR #1](https://github.com/ShiroeZero/VIctory-Hybrid/pull/1), commit ecadf48a7141aa1b7535c1e2ef0ee6eba8986068; Windows [CI run 46174141184](https://github.com/ShiroeZero/VIctory-Hybrid/actions/runs/46174141184) in progress at this update. Engine main remains e44c326 until validated; do not switch the local managed clone to candidate branch or trigger preload. Engine candidate handover: https://github.com/ShiroeZero/VIctory-Hybrid/blob/hybrid-integrated-budget-correctness-20261129/HANDOVER.md . No GPU benchmark yet.

---

# Historical notes (may be obsolete)

# VIC-GUI — handover (28 November 2026)

Read this together with [VIctory-Hybrid/HANDOVER.md](https://github.com/ShiroeZero/VIctory-Hybrid/blob/main/HANDOVER.md). This is a development snapshot, not a promise that every pending build or runtime test passed. Inspect current HEAD, Actions and Releases before making changes.

## Goal and ownership
VIC-GUI is a Windows WPF/.NET 10 x64 launcher for the user's local VIctory engine installations. Engine changes belong in ShiroeZero/VIctory-Hybrid; launcher/UX/self-update changes belong here. User wants direct commits and a simple GUI workflow, not repeated manual PowerShell steps. Never include game binaries, private save data, credentials or SDK redistribution.

## Latest verified state
- v0.6.0 release: https://github.com/ShiroeZero/VIC-GUI/releases/tag/v0.6.0
- Source commit 68830fd5079cac7e171c4e2fca45ea0ca9a8226d; Windows build, standalone smoke test, legacy Hybrid patch/cargo check and release publication passed: https://github.com/ShiroeZero/VIC-GUI/actions/runs/46159602704
- Official assets VIC-GUI.exe and VIC-GUI.exe.sha256. Versions older than 0.6.0 require one last manual replacement. Actual in-place upgrade to a subsequent version has NOT yet been proven end-to-end on the user's machine.
- v0.5.0 managed engine integration commit da923a7bd91aeb9cc0a8266366ff6f0e008b95f8; passed CI.
- Engine fullscreen/F3 patch committed separately: 4f658cb0732f01d38af687d56da14158e965494f; validation at https://github.com/ShiroeZero/VIctory-Hybrid/actions/runs/46160193397 (in progress at handover). No launcher version bump needed for this engine-only change.

## Key files
- Program.cs: WPF MainWindow, profiles, graphics settings, Play/Preload, repo checks, fast-forward update/build, managed engine installation, smoke test.
- LauncherUpdater.cs: stable releases API, strict numeric tag, exact versioned assets, size/SHA-256 and file-version validation, staged download alongside current VIC-GUI.exe, helper startup/ready marker.
- ApplyLauncherUpdate.ps1: waits for old PID, rechecks old/new hashes, atomic same-volume File.Replace, backup, restarts, early-exit rollback when safe. Log %LOCALAPPDATA%/VIC-GUI/launcher-update.log. Integrity is not Authenticode signing. Backup retention may need bounding in a future release. Only update while game/build is idle.
- VIC-GUI.csproj: bump Version for each release; title uses assembly version. Standalone self-contained single EXE.
- .github/workflows/windows.yml: Windows publish, standalone self-test, legacy Hybrid cargo check; release job waits for both, publishes versioned release and checksum. Existing tag is not overwritten.
- InstallHybrid.ps1: legacy patch installer resource; still used by CI, not the new managed engine installer.

## User workflow / environment
- Windows, RTX 4060 Laptop 8 GB VRAM, RAM 32 GB; CPU previously reported i7-14650HX (reconfirm if needed).
- Existing D:\VIctory-NVIDIA, D:\Project-507, D:\VIctory-Hybrid (legacy); managed install D:\VIctory-Hybrid-engine. Managed clone tracks origin/main of ShiroeZero/VIctory-Hybrid. Use Manage Forks → Install managed Hybrid once; existing folders preserved.
- Settings/profiles in %LOCALAPPDATA%\VIC-GUI\profiles.json. Game path is user-local; never upload title files. Cache/data isolation for Hybrid: sibling <repo>-data\cache and data; SDK reused from existing profile/root when detected.
- Auto-update checks every 5 minutes while idle; legacy Hybrid pinned and blocked from upstream merges. Managed Hybrid updates must validate origin and origin/main, refuse tracked modifications/divergence, merge --ff-only, build cargo --release --locked -p victory; build failure restores previous exe and pauses updates. No destructive reset/clean.
- Graphics modes: baseline, lookup, cleanup, both, compact (managed only). Writes switches in victory-settings.txt; user prefers fullscreen and F3 toggle FPS. F1 menu saves settings; F4 detailed stats on new engine. Do not override FPS preferences unnecessarily.
- Launcher update separate from engine update; user should not have to download/extract every time. Manual Update VIC-GUI button or startup check prompts approval.
- Existing preload: user was running a preload on older installation; do not interrupt/delete cache. Exact status now unknown. New managed engine uses distinct cache; verify before assuming warm.

## Next actions
1. Check latest CI of engine fullscreen/F3 commit; fix compile errors based on logs, not guesses. User runtime-test fullscreen/F3/F4.
2. Confirm managed engine installation is selected, and v0.6.0 actually installed by user; no claim of installation until confirmed.
3. Prove end-to-end self-update from v0.6.0 to next release (including hash mismatch and rollback); avoid gratuitous bump until useful fixes. Improve release/update safety if tests reveal issues.
4. Prioritize performance profiling in engine: compare warmed baseline vs compact, identical settings, FG off. No promises of FPS gain. See engine handover.
5. Maintain this file when material architecture/status changes. Use git commits, check Actions logs on failure, avoid manual user work where connector can do it. Never expose credentials or reset user files.

## v0.6.1 migration update
User confirmed v0.6.0 installed. The new Manage Forks → Migrate existing Hybrid (keep cache) action operates on the selected legacy profile, preserving the exact repository, target/release/victory.exe, sibling -data/cache and -data/data paths. Validates pinned base, reviewed patch blobs, status allowlist and managed ancestry; backs up original executable, branch and patch stash; switches to a new local branch tracking origin/main; builds and restores old branch/stash/executable on failure when possible. No preload is launched, no caches deleted. Nonstandard files/edits cause a safe refusal (remote fetch may already have happened). Existing fresh-install option remains. This is designed to preserve path-keyed driver warmup; exact cache reuse is still dependent on translator/settings/driver fingerprints. Full migration on user hardware remains untested.

## v0.6.3 — lightweight game log display
Game output is now drained continuously but displayed in bounded batches twice per second (up to 256 pending lines); excess display lines are explicitly counted. Full game logs continue to be written by the engine. Git and cargo command capture unchanged. This removes per-line WPF dispatch/layout/scroll work as a possible confounder; no measured FPS improvement yet. Engine baseline restoration commit b794566eb8bb5d6c9ec0140f1e3cad5020a4f039; migration confirmed on user's laptop, keep existing repo/cache paths. Compare same scene, baseline, FG off. Fullscreen and custom F3 behavior temporarily reverted to original upstream controls for isolation.

## Primary engine decision — 1 December 2026
Owner selected official VIctory-NVIDIA as the primary runtime after local gameplay testing. Baseline release v2026.11.30.02, source 84bd61e2c73e84933796bf8ede1a3343e64b26b1, official release: https://github.com/trustno1-coder/VIctory-NVIDIA/releases/tag/v2026.11.30.02. Hybrid is retained as an experimental secondary engine, not the play default or a prerequisite for GUI improvements. No source transplant or automatic migration. Manage Forks > Use primary NVIDIA engine selects an existing installation, adds a profile only if needed, preserves existing profiles and files. New primary profile starts with auto-update off to preserve the tested build; existing profile preferences are retained. Support the renamed full play-nvidia.ps1 and older wrapper + play-foxhound.ps1 contract, including Warm Used; modern saved F1 path remains VICTORY_HOME when set. Upstream may invalidate/delete incompatible default-cache shaders itself; launcher changes do not delete cache or force preload. Owner's observed rendering improvements are not a benchmark or stable acceptance. CI pending; no new stable launcher release requested.

## v0.7.1 — primary NVIDIA and disk cleanup
Maintenance > Clean generated data previews eligible paths and estimated logical sizes across all registered profiles, default victory home, VICTORY_HOME and conventional explicit cache/data overrides. Cache/logs preselected; build outputs (including binary), F1 files/backups, and persistent title data/saves explicitly optional. Extra irreversible save confirmation. Refuses drive roots, reparse points, overlapping targets, known protected game/SDK/source roots and running engine/build; reports partial failures. Does not delete source, game, SDK, launcher profiles, shared Cargo or driver caches. Custom TOML-only paths and unregistered installations are not automatically discovered. A deleted build is marked pending and automatic rebuilding paused. No automatic deletion. Windows self-test uses isolated temporary cache/save sentinels. Disk free-space gain is not guaranteed by logical size. CI pending; version bump requests the existing validated launcher release workflow.

## v0.7.2 — one-button master cleanup
Maintenance > MASTER CLEANUP — DELETE ALL GENERATED DATA automatically selects every eligible non-persistent target from the existing all-profile scan (including build outputs, engine settings and backups). The single review dialog confirms permanent deletion; no per-folder selections or second confirmation in master mode. Persistent title data/saves remain unchecked and cannot be selected in master mode; use Advanced cleanup / reset saves for deliberate save deletion. Existing safety checks and build-pending state retained. Scope is detected paths only, not arbitrary drives or unknown custom paths. Rebuilding deleted executable and recompiling shaders can be necessary. Tests cover master selection including mixed cache/save classification. No deletion happens on upgrade or without local confirmation.
