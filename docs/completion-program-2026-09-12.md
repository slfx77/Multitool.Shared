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

The source-checkpoint tool's exact-pin override and durable validation-ref support
pass 16 real-Git tests, including initial submodule adoption and unchanged original
indexes. Receipt: `TestOutput/source-checkpoint-tests/implementation-20260912.json`.

Shared build coordination passes 15 real-mutex/synthetic-SDK cases, including
abandoned owners, two-slot admission, compiler ownership, cleanup and dry runs.
Actual SDK and consumer-wrapper acceptance remain separate gates.
Receipt: `TestOutput/build-coordination-adoption-20260912/coordinator-tests.json`.

Native material admission is prepared and awaiting bounded build validation.
No component or milestone is completed solely by the existence of these changes.
