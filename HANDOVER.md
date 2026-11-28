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
