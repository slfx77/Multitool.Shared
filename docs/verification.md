# Modernization verification

These checks were executed on September 9, 2026 from isolated source snapshots.
Private inputs remain external; logs, corpus exports and packages are ignored.
A build, a focused test suite, an interactive preview and full milestone acceptance
are distinct claims. See [the coverage ledger](program.md) and
[brainstorming traceability](brainstorming-coverage.md) for remaining work.

## Shared packages and tests

All four package families exist as immutable local versions
`0.1.0-preview.20260909.2` through `.7`. Packing `.7` used locked restore and
completed without warnings or errors. WinUI targets Windows SDK 19041 with minimum 17763; executable targets
remain separate. Exact adoption pins are BMT `.4`, AWT `.4`, NMT `.5`, OTV `.2`.
Existing versions are never overwritten when source changes.

| Suite | Windows | Linux | Scope |
| --- | --- | --- | --- |
| Core, including workflow settings and path fixes | 74 passed, 1 explicit symlink-privilege skip | 75 passed, no skips | Source identity/lifetime, selection, worker/cache bounds, folder streams, WAVE, preferences and atomic settings migration |
| Media | 8 passed, no skips | 8 passed, no skips | GLB hierarchy, skin, morph/transform animation, materials/extras, stream ownership, cancellation and output preservation |
| DevTools | 5 passed, no skips | 5 passed, no skips | Inventories, graphs, exclusions, review invalidation and dependency policies |
| Workspace integration | 9 Python tests passed | Not separately run | Conflict refusal, backups, incremental integration, explicit deferred paths and baseline restoration |

These results follow ReSharper cleanup and the subsequent [path correctness/performance increment](selection-performance.md). All three Linux
test builds and the Windows solution build have zero warnings and errors.
Removing the runner's inappropriate single-project target override resolved the
duplicate test-entrypoint warnings. GLB tests establish the
writer's behavior; neutral mesh models and all game-specific adapters remain open.

A Linux consumer restored exact Core/Media `.7` packages in locked mode into an
empty cache without project references or a sibling source checkout, then passed
fourteen checks. Its committed package lock remained byte-identical.
No public NuGet publication is implied.

## Application checks

| Increment | Executed evidence | Remaining limits |
| --- | --- | --- |
| BMT Explore and actors | Combined Windows build; 107 focused tests; GUI statistics/inventory, level candidates, navigation, recovery-input independence, visible options and same-path/empty thumbnail refresh | Seeded inventory, rendered equipment parity and full map/recovery/corpus matrix |
| BMT dialogue/sidecars | Real FNV audio export, native play/pause/seek, repeated lookup and source replacement release; exact diagram node dimensions/offsets, routes, stale links and scrolling | Complete table-cell styling and other-game bindings |
| BMT LIP | 12 focused tests including independent comparison of 19,405 files; real FO3/FNV CLI samples and malformed-input exits; GUI 124-frame/33-track inspection and frame-30 selection | Actor morph/body playback and audio-clock alignment |
| BMT portable entrypoint | 154 focused Linux tests pass; 17 synthetic commands pass through both the Windows-hosted portable executable and published Linux binary: folder/ZIP, selections, partial export, overwrite/traversal refusal, voice identity/export, LIP and sidecar failures | Full corpus/rendering/platform coverage remains open |
| AWT Explore/export | Windows navigation/source/settings and native thumbnail checks; Linux 330 default tests passed, 186 explicitly filtered; 43 focused corpus/workspace tests passed | Full localization, archive families beyond the verified cabinet adapter and all-explicit corpus coverage |
| AWT cabinet Explore | Windows build: zero warnings/errors, 351 default tests passed; 19 focused Windows/Linux tests decode 18,653 records across nine cabinets; GUI selection/filter/image/WAVE/export/source replacement and 14 published Linux CLI checks pass; locked restore unchanged | InstallShield 5/7 only; archive companion-dependent models, maps, scripts and dialogue remain explicitly unsupported |
| AWT dialogue | 16 focused audio tests; GUI clock advance, missing-row disabled playback and refresh cleanup; final Windows build has zero warnings/errors; final Linux eight dialogue tests and published JSON/export/refusal pass | Only verified LCPPC scene layout supported |
| NMT Explore/export | 63 focused Windows/Linux tests; folder/JAR propagation, native textured pigeon preview, published Linux GLB identical to Windows | Analyzer backlog and full game/platform matrix |
| NMT workflow settings | Final combined build: zero errors, 328 existing warnings; final Windows test build: zero errors, 357 existing warnings; all 13 Windows migration tests pass; final Linux phase passes 12 with one explicit Windows registry skip | Broader existing analyzer backlog remains open |
| OTV portable CLI/Explore | Both targets build without warnings/errors; 170 Windows tests pass; Linux 163 pass, seven explicit Windows-font skips; GUI/source/settings and published corpus conversion checks | Additional fonts/platforms and broader GUI matrix |

AWT and OTV also passed [published Windows executable checks](windows-publish-awt-otv.md),
including startup, native-pane navigation, dialogue playback, and CLI JSON routing.
Both self-contained publishes completed without warnings or errors.
[BMT and NMT published Windows checks](windows-publish-nmt-bmt.md) also passed,
including source/navigation, recovery-input separation, native dialogue transport,
LIP/sidecar inspection and unchanged NMT GLB export. All owned processes exited.

BMT's combined Windows build disabled application analyzers and shader-pack
regeneration. Its zero warnings are compilation/behavior evidence, not a globally
clean analyzer result. Focused suites overlap and their counts must not be summed
as distinct coverage.

BMT and NMT document development acceptance in `docs/shared-explore-adoption.md`.
AWT and OTV use `docs/modernization.md`. BMT's supported LIP revision, fixtures and
limitations are in `docs/formats/lip-fo3-fnv.md`. Stable-release claims remain separate.

## Published Linux execution

[The Linux report](linux-validation.md) records commands and source/package/input/
output hashes. Ubuntu under WSL uses isolated .NET SDK 10.0.400. Source-only archives
exclude corpora and build outputs and include required captured submodule source.
All builds acquire the machine-wide compiler mutex. The runner executes an
immutable hashed script copy, preventing later edits from changing active jobs.

| Published application | Executed processing |
| --- | --- |
| OTV | 521 managed-PE resources scanned, 421 successful conversions, explicit-DLS MIDI rendered to stereo 44,100 Hz WAVE with 2,015,998 frames |
| AWT `.4` | 141-mesh GLB, 47 PNGs, 26 dialogue rows and mono 22,050 Hz WAVE with 87,455 frames |
| NMT `.3` | 12,248-byte GLB with 45 triangles, one material and one embedded image; byte-identical to Windows |
| BMT `.4` | 17 synthetic CLI commands verify archive selections/export, source-relative voice identity, strict LIP and XML-sidecar behavior |

These execute self-contained published binaries. Later increments require their
own checks. No macOS host has been validated in this pass.

## Quality and provenance

The .7 package checkpoint inventory contains 272 authored callables across nine
evaluated projects with zero XML-documentation or partial-declaration audit findings. Baseline application
inventories and exclusions are in [the DevTools report](../src/Slfx77.Multitool.DevTools/BASELINE.md).
All 16 baseline SVG projections parse. The .7 shared graph has 1,453 nodes and
3,275 edges; its four SVG projections parse. Project/package and symbol/call
artifacts retain explicit unresolved and runtime-dispatch edges.

Six source-derived complexity ledgers cover 122 checkpoint callables; all
six scoped checks pass against exact source hashes. One removed authored getter's
review remains marked removed. The full 272-callable check deliberately fails until
the remaining 150 callables are reviewed. Changes invalidate affected hashes.
At the earlier .6 checkpoint, ReSharper 2026.2.1 CleanupCode completed and its diff
was reviewed. That InspectCode run reports zero errors, 36 warnings with [member-specific decisions](inspection-exceptions.md),
and 62 informational notes retained for follow-up. Independent shared types were manually extracted
into matching files. No GUI Extract Types action is claimed.

Pinned PMD 7.27.0 CPD scanned 54 shared C# inputs at a 100-token threshold but
reported five raw-string lexer skips. This is not complete duplicate coverage.
Installed Visual Studio is Community, so Enterprise clone analysis was not run.
Full application Roslyn/Sonar, documentation and complexity backlogs remain open.

[The dependency/license inventory](dependency-licenses.md) covers 19 lock files,
104 package versions and 24 declarations requiring further review. Only new
original shared code receives 0BSD; existing/imported terms remain intact.
Complete ownership and distribution review remains pending.

All four accepted application increments are integrated with conflict checks and
preservation backups listed in [the program ledger](program.md). Original OTV Git
metadata remains untouched; recovery applies only to its copied checkout. New
increments remain in isolated checkouts until their acceptance checks pass.
No public package or application release occurred.
