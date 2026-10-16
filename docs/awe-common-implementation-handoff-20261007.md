# AWE common implementation handoff

Current incremental adoption: October16 source `95557df` retains unchanged exact
clean Shared `f7cf9323`. Models/Levels parity startup, story metadata and selected
level export now use the existing retained-cleanup collection. Their operation,
selection, cancellation, options and final presentation bodies remain unchanged.

Actual source inspection captures failed reader/cache handles before constructing
metadata and retains the original source last. Setup and presentation failures
remain observable alongside cleanup failures. Explicit cleanup retry never runs
inspection again. Late cleanup marks only the current selection Failed.

All36affected tests pass, three new actual ASE inspection cases. Full tests graph
15/Windows47 warnings, zero errors. Initial finally-throw findings were repaired
through the existing outer failure callback; final app-only Full Windows40warnings,
zeroerrors has no added-line findings. Nine source/PDB bindings and two deployment
files match. Tests ran once; only Windows rebuilt for the GUI-only reporting fix.
[Current receipt](validation/awe-parity-inspection-source-20261016.json).

The preceding thumbnail/export ownership checkpoint `b2f0b3a7` at the same pin
retains its own85passes/six new cases and
[receipt](validation/awe-model-thumbnail-export-ownership-20261016.json).
The earlier [auxiliary lease qualification](validation/shared-awe-auxiliary-cleanup-20261016.json)
also retains its own exact source and scope; none are recounted as current tests.

**Still open:** Shared NativeScenePresenter rejected pre-adoption cleanup is the
next identified gap, not implemented or claimed here. Actual native thumbnail,
parity/story/export/inspection source-change, close and cleanup retry interaction;
richer fidelity, quality, licensing, platform and release acceptance remain open.
The full M1-M6/TB1-TB6 program remains active. Foundation GUI interaction stays
stopped after the owner's Escape. BMT has no active ownership while out of usage;
its unmerged S0b/D1 drafts remain preserved. All six AWE claims are released after
this checkpoint, the primary application is clean, and Foundation jobs are terminal.

The [October 13 checkpoint](../../AweMultitool/docs/shared-adoption-20261013.md)
records AWE `09fe818` / Shared `8ca4cda8` and its own 140 affected cases; the
October 7 source and evidence below are historical. They are not recounted as
current tests for this increment.

October 7, 2026. This is a checkpoint within the existing six-milestone program,
not a replacement plan or a declaration that AWE is fully migrated. The current
[route matrix](application-migration-workflows.md#awe-route-dispositions) separates
Shared implementation, AWE integration and open acceptance. Original requirement
identifiers and TB1-TB6 remain in force.

## Source and completed common work

- Canonical application: `C:/dev/Multitool/AweMultitool`, branch
  `migration/foundation-pin`, commit `0a7873b9c1f13c3617ccf12bd6011e608b0d4e5c`.
  The application tree is clean at handoff.
- Recorded and working Shared pin: `00d66df3435dcf09575db0dabeffde7986f3942e`.
  Shared implementation was authored in the canonical Shared repository and
  adopted through a local exact-commit submodule update.
- Files, Models, Levels, Scenes/Gen4, Textures, Audio, Scripts, Recovery and Game
  setup have applicable common controls and portable operations integrated.
  Game interpretation, codecs and qualified rendering adapters remain application
  code. Compatibility viewers/capture paths remain until their own parity passes.
- Checked, recursive-folder and archive model conversion use the existing shared
  planner/writers/jobs with retained source ownership, exact occurrences, relative
  outputs, partial success and cancellation. GUI and CLI share the operations.
- AWE `7c7da86` adds explicit nested OMT shape selection and original appearance
  preparation. Shared `defb726a` supplies a borrowed bounded range stream;
  directory ordinal, outer occurrence, byte fingerprint and thumbnail identity
  stay distinct. Ambiguous automatic choices report unsupported normally.
- AWE `0a7873b` uses Shared `00d66df3` for strict streaming UTF-8 in ASE preview,
  metadata and donor reads. Original-byte hashes include the BOM; malformed text,
  byte budgets and donor ranking remain unchanged. Full native retention still
  preserves exact encoded bytes. This removes redundant encoded copies without
  changing the parser or claiming new format fidelity.

## Focused verification

| Component | Implementation and integration evidence | Acceptance boundary |
| --- | --- | --- |
| Nested OMT | 7 Shared and 105 AWE tests pass; 3 explicit fixture cases unrun. Full portable and x64 Windows builds pass. | Native selector interaction, language/keyboard behavior and real-game visual acceptance remain queued. |
| Streaming ASE | 73 Shared and 92 AWE focused tests pass, including original-byte provenance, invalid encodings, donor behavior, bounds, cancellation and ownership. Allocation checks exclude a complete encoded copy for seekable and forward-only inputs. | These checks validate reading and provenance, not animated export fidelity. |
| Current consumer build | Full portable build: 537 warnings, 0 errors. Full x64 Windows build: 747 warnings, 0 errors. No changed AWE-file diagnostics. | Existing Shared/dependency diagnostics remain; no repository-wide zero-warning claim. |

The compact local logs are in
[`TestOutput/archive-nested-model-preview-20261007`](../TestOutput/archive-nested-model-preview-20261007/)
and [`TestOutput/ase-streamed-text-20261007`](../TestOutput/ase-streamed-text-20261007/).
Earlier failed test-oracle results remain alongside their corrections. Builds
used the admitted coordinator, Full analyzers and isolated compilation. No GUI
launch/input, WSL startup, payload copies, backup generation or publication was
used for this handoff. Historical visual receipts retain their recorded source
and do not validate this newer selector automatically.

## Work continuing in parallel

**Application migration:** begin NMT background work. Its verified historical
video/browser/streaming slice has been restored to the canonical main checkout:
63 runtime files, 42 tests and 39 historical records. All six original staged
entries remain unchanged. Commit complete source prerequisites and deliberate
Shared adoption before claiming a fresh consumer build. The first identified
new lifetime slice is Textures: borrow the window snapshot, track and cancel
preview/count work, and retain admitted export inputs until they drain.

**AWE integration acceptance:** batch desktop checks only after explicit desktop
availability. Include the new Files shape selector and checked conversion;
source replacement, pending pickers, cancellation and shutdown across routes;
keyboard, localization, menus, themes, resizing/DPI and selection retention.
Leaving media stops playback; language changes retain the session. Preserve
Audio's existing reload-cancels-export policy while keeping retained cleanup and
reachable status/cancellation. Additional verified dialogue and portrait bindings
remain adapter work.

**Shared fidelity:** real-game native captures and static Blender readback are
scoped evidence, not complete animated GLB/Blender qualification. Reporter still
exceeds the existing position bound (`0.000554290153025817` versus `0.0005`).
Use reduced reproductions and dependency-preserving bounds; retain tolerances and
work limits. GLB and Blender remain independent outputs. Preserve peer-owned BMT
GLB/Blender/raw-amplitude and world-renderer slices; exact-rest S1 is already
integrated. Rich materials, animation, world rendering, portraits and capture
parity remain open wherever their corresponding fixtures have not passed.

**Release and quality:** locked recursive restores/builds/publishes, Linux
published-binary checks, applicable macOS paths, analyzer remediation, source-hashed
callable reviews, graphs, duplicate removal after parity, documentation and the
ownership/distribution audit remain open. Retain genuine imported obligations;
apply 0BSD to eligible owned code. No public push or release is authorized here.

The retained brainstorming sources are
`C:/dev/Multitool/Feedback/BMT-NMT-AMT_Notes.txt` and
`C:/dev/Multitool/Feedback/npc_thumbs.txt`. Later accepted native UI,
Windows-first/BYOC playback, programmable rendering and portrait-orientation
corrections take precedence. All M1-M6 and TB1-TB6 obligations remain active.
