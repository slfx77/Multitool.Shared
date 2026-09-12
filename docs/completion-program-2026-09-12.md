# Approved completion sequence

This records the accepted September 12 continuation of the existing Shared
Multitool Foundation program. The requirement ledger remains [program.md](program.md);
the [application workflows](application-migration-workflows.md) and accepted
[thumbnail/waveform additions](browser-thumbnail-waveform-scope.md) remain active.
No earlier unfinished feature is removed by the handoff or this sequence.

## Foundation milestones

| Milestone | Remaining implementation and acceptance |
| --- | --- |
| 1. Preserve and reconcile | Capture complete tested application source with exact dependency pins while preserving original HEAD/index and unrelated edits. Retain source-bound receipts and refresh verified backups. |
| 2. Builds and shell | Finish recursive locked builds/publishes; repair dependency configuration and NMT CLI compatibility; use shared bounded build coordination; complete native shell/styles and immediate localization adoption. |
| 3. Browsing, media and operations | Consolidate actual browser/filter/gallery controllers; finish List/Thumbnail/search and bounded persistent cache, artwork/posters and waveforms; adopt shared executable operations, bounded decoding and single exporters. Finish Bethesda material preparation and adapter coverage. |
| 4. Native viewers | Refresh current native readiness; implement AWT's parity route and native ASE adoption, then richer scenes and the other viewers. Complete material rendering, camera/inspection, native 2D maps, coordinate-aware focus, offscreen capture and idle portraits before retiring their old callers. |
| 5. Domain presentation | Share records/text/scripts/characters/dialogue; preserve Bethesda's domain workflows and inventory rules; integrate immersive FO3/FNV playback, Skyrim FUZ/audio/lip and DialogueViews sidecars; finish applicable OTV and other dialogue paths. |
| 6. Quality and rollout | Remove superseded copies after parity, fix actionable diagnostics/layering, refresh graphs and source-hashed callable reviews, complete documentation/provenance/licensing and measured performance work, and validate final platform publishes. Apply these checks throughout earlier milestones. |

The first implementation wave addresses build correctness and durable application
checkpoints. Browser/cache work can proceed independently in an isolated checkout
while native readiness runs. Shared components are adopted in AWT, NMT, Bethesda,
then applicable OTV views; each consumer retains an independent acceptance record.

## Fixed implementation boundaries

- Core remains portable. Extend existing browsing, scene, camera and inspection
  contracts; add executable operation handlers and portable domain presentation
  documents without importing application record classes.
- Common GUI uses native WinUI and AWT styling. MediaPlayerElement retains playback
  ownership. Pane departure stops playback; language-only updates preserve active
  state. OTV receives no unsupported destinations.
- Native previews consume normalized owned data directly. Renderer admission must
  reject unsupported source features until their rendering parity is implemented.
  Existing browser capture assets remain until their own native replacement passes.
- Keep the accepted portrait, label, tooltip, waveform and 512 MiB cache defaults.
  Source fingerprints and runtime generations have distinct responsibilities.
- Recovery inputs/jobs remain independent. Preserve CLI contracts, successful
  outputs, per-item failures, donor ordering and provenance.
- Keep .NET 10 and existing Windows target/minimum boundaries. Shared source
  consumption uses exact submodule commits and committed dependency locks.
- Build coordination starts at two slots and 4 GB free-memory admission. BMT keeps
  isolated compilation. Only positively identified idle compiler ownership permits
  targeted retirement. Direct SDK/IDE activity is not silently treated as coordinated.
- Known imported diagnostic exceptions remain narrow. Missing fixtures, unavailable
  platforms, unchanged failed tests and missing payload correspondence remain gaps.
- Publication is separate. CorpusTool fixture/build support remains included; its
  redesign, OTV game reconstruction and PS3 repacking remain excluded.

## Initial implementation evidence

The NMT worldzone compatibility repair passed an ordinary Release solution build
and 53 focused tests with two existing skips. The existing regression test is
unchanged. The full suite, publish and native application checks are separate.
Receipt: `NeversoftMultitool/TestOutput/worldzone-compatibility-20260912-v1/acceptance.json`.

All five solution mappings now include the source-built SharpGLTF project; OTV also
includes its previously omitted Media project. Twenty-one target-only probes reproduce
the old Debug fallback and verify corrected Release/Debug and direct-project mappings.
They do not replace compiled or published payload validation.
Receipt: `TestOutput/dependency-configuration-20260912/acceptance.json`.

A read-only audit of the retained NMT build verifies a single project runtime for
SharpGLTF in both Windows and portable dependency manifests. Both assembly/PDB
pairs match the Release project output; all six distributed vendor notices match
their source files. This audit does not run a new build or publish and remains
bound to the source freeze in the original worldzone build receipt.
Receipt: `TestOutput/build-coordination-adoption-20260912/nmt-built-dependency-v1.json`.

The source-checkpoint tool's exact-pin override and durable validation-ref support
pass 16 real-Git tests, including initial submodule adoption and unchanged original
indexes. Receipt: `TestOutput/source-checkpoint-tests/implementation-20260912.json`.

Shared build coordination passes 15 real-mutex/synthetic-SDK cases, including
abandoned owners, two-slot admission, compiler ownership, cleanup and dry runs.
Actual SDK and consumer-wrapper acceptance remain separate gates.
Receipt: `TestOutput/build-coordination-adoption-20260912/coordinator-tests.json`.

Native material admission is prepared and awaiting bounded build validation.
No component or milestone is completed solely by the existence of these changes.

## Complete application source checkpoints

These commits capture the migrated implementation, dependency mappings and tracked
build wrappers. Each original repository retains its HEAD, branch, index bytes,
working source and README. Checkpoints retain the parent commit's released README
wording and are named by `refs/validation/foundation-20260912-build-v1`.

| Consumer | Full-source checkpoint | Captured source paths | Shared pin |
| --- | --- | ---: | --- |
| AWT | `2cf7118eb64c173697bf0d9f890ef83b2b1a50e0` | 545 | `2d498be3aac356795a983f34088bfddfd93686f8` |
| NMT | `b342410992723f10ca98211ba2d4188ae729adfb` | 3,636 | same |
| Bethesda | `e7389e5bfe1383db75b26bba89e2f12e83a75ee0` | 5,233 | same |
| Oregon Trail | `27b1e64e69b42b0e8fc9dbab63b0420cbe0d365c` | 1,164 | same |
| CorpusTool build support | `00cf58c6d3a44a53c7ec7fdbfb8e117fec7d069d` | 66 | same |

All five recursive clones are clean at their recorded pins under
`C:\dev\Multitool-validation\20260912-build-v1`. Each imports the pinned coordinator
and has the intended wrapper profile. Source counts include configuration and
documentation, excluding README and gitlinks; private corpora remain external.
Git blob equality and CRLF-normalized wrapper equality are distinguished from raw
working-byte equality. These complete checkpoints still need their own locked
restore, build, publish and application acceptance. Transfer used the explicit
local Shared origin because the new pin is unpublished; build references resolve
inside each recursive checkout. Remote availability is a separate publication gate.

The OTV clone initially failed because Git's upload-pack ownership check treated a
backslash source spelling differently from its existing exact trusted path. The
checkpoint helper now uses forward-slash local transfer paths. The successful
retry changed no global/local trust, ACL or repository configuration. All 16 Git
checkpoint tests pass after that transport correction.

Receipts are under `TestOutput/build-coordination-adoption-20260912`, including
each `*-checkpoint.json`, `application-checkpoints-verification-v1.json` and the
wrapper adoption/dry-run records. `durability-v2.json` records seven independent
Git bundle restores and full strict object checks at
`D:\MultitoolBackup\20260912\completion-212716`: Shared, five consumers and Bethesda's
existing DDXConv dependency. Every named application checkpoint and its exact pins
survives its standalone restore. No application branch or original index moved.

Bethesda's follow-up complete checkpoint `fb75e345c16d10aeac751966ead9ac4c35cf5aa1`,
named `refs/validation/foundation-20260912-build-v2`, adds only the coordinated
coverage wrapper and its tracking allowlist relative to v1. It captures 5,234 paths
at the same Shared pin and has a clean recursive clone under the corresponding
`20260912-build-v2` directory. Five synthetic SDK/coverlet/mutex cases pass. The
tested, adopted and checkpoint wrapper Git blobs match; original HEAD, branch,
index and README remain unchanged. No real coverage or SDK run is claimed.
Receipts: `TestOutput/bmt-coverage-coordination-20260912/acceptance.json` and
`checkpoint-v2-verification.json` in that directory.

## Pending implementation candidates

The TB3 persistent cache is committed as an unvalidated isolated implementation,
`eb9d8000fe93ba901c948268d4da5ee6e54733ed`, in `.worktrees/thumbnail-cache-v1`.
Its first OMT texture-gallery adoption is an unvalidated application candidate,
`803942d14d505f12b664bec5d027758bacae425e`, at
`C:\dev\Multitool-validation\20260912-thumbnail\AweMultitool`, pinned to that exact
cache commit. Shared owns storage location, lazy initialization, clearing and
failure handling; AWT supplies only game decoding/identity rules and presentation
wiring. Eligible OMT leaf bytes are copied once, then hashed and decoded from the
same snapshot. Existing loose and ineligible inputs keep their uncached behavior.
The candidate adds contextual cache clearing without resetting previews.

Native material
admission is isolated at `.worktrees/native-material-admission-v1`, commit
`8215fc9b5102417b956f321f34967c82940618f9`. Shared main is clean of those pending
implementations. None is accepted or adopted by the complete build checkpoints above.

Native and cache SDK attempts were refused before execution by the agreed 4 GiB
free-memory guard. The refusals are evidence of admission behavior, not build or
test passes. Continue with their actual portable tests and native/consumer builds
when capacity is available; the threshold and foreign processes remain unchanged.
