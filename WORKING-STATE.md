# Current implementation work

Updated October 11, 2026. Complete the six-milestone program, original requirement
identifiers and TB1-TB6. Implementation, consumer integration and acceptance are
separate states. Neversoft is the active migration; advanced shared fidelity and
deferred AWE acceptance proceed independently. Bethesda retains its coordinated
application ownership. Oregon Trail follows Neversoft and Bethesda.

## Active source

Canonical NMT `migration/foundation-pin`: `d7e0f923`.
NMT recorded and working Shared pin: exact clean `37bf7f6b`, unchanged.
Shared baseline for this slice: `707b081d` (retirement evidence record); no
Shared runtime edit. Shared runtime edits belong in this canonical repository,
not consumer submodule copies.

The four capability source claims release with the checkpoint notification.
Next implementation candidate: remove whole-entry buffering from archive video
discovery for overloaded TGR/SMO, reusing existing NMT format gates and Shared's
bounded snapshot only where total length is unavailable. No candidate source is
edited before its exact claim. No GUI interaction is running; no BMT source or
consumer pin is claimed.

## Last verified component

NMT `d7e0f923`: `capabilities` uses Shared's report writer and the actual executable
video registry. Invariant JSON describes declared requirements, not installed
codec availability or a complete catalog. Existing routes retain their banner.

- Six focused checks pass, four new. Portable and Windows actual CLI smoke checks
  pass, including capability JSON and existing help/banner behavior.
- Full portable 929/0 introduced one test-only finding; corrected tests-only
  620/0 and Windows App-only 333/0 have no final changed-file finding. Production
  was unchanged during the test-only repair. Existing warning debt remains open.
- Four committed inputs and three built artifacts match; 18 dependencies,
  inherited staging, READMEs, exact pin and peer bytes are preserved. The registry
  test retains inherited corrections for six existing commands, now 99 total.
- Closed logs compress losslessly from 1,485,485 to 49,328 bytes; no payload copy.
  Windows smoke was corrected to force CLI for root help; no graphical acceptance.

[Source-bound receipt](docs/validation/nmt-capabilities-20261011.json).
This gate is not clean-checkout, GUI startup, platform publish or release acceptance.

The prior async-only retirement repair remains at `0fa5ec2b`:
[58 focused checks and affected builds](docs/validation/nmt-async-retirement-20261011.json).

Previous mobile conversion checkpoint: NMT `9911e037`, 224 affected checks plus
two identified AMR/Vorbis golden-PCM passes. Exact recovered MP3 ranges/notices,
probes, diagnostics, stems and deadline remain; existing GUI/CLI cancellation and
strict staged publication replace the uncancellable wait/output-WAV array.
[Receipt](docs/validation/nmt-mobile-conversion-20261011.json).
Encoded probes, managed-codec cancellation and actual mobile MP3/native playback
remain open.

## Next application work and open gates

Use the [current NMT route dispositions and component receipts](docs/application-migration-workflows.md#neversoft-current-migration-october-11)
for the remaining common implementation and native interaction checks. Avoid
repeating unchanged corpus sweeps. The async retirement repair addresses a
concrete source-lease fault; a stronger Shared process-retirement owner is only a
reviewed candidate and is not claimed or implemented. The inherited NMT inventory
contains research, tests/goldens, documentation and maintained tools; no inherited
dirty GUI/reader/media runtime implementation remains. Preserve its staged
deletions and root README; do not mass-commit unrelated research as acceptance.

BMT Archive Browser picker adoption is proposed for `BsaExtractorTab.xaml.cs`
and its exact `MainWindow.xaml.cs` service-wiring hunk. Canonical checkout and
hunk ownership still need peer agreement. No BMT source, pin, renderer or R6 work
is claimed. Read the live [coordination mailbox](INTER-SESSION.md) before edits.

| Milestone | Remaining program work |
| --- | --- |
| M1 preservation/traceability | Reconcile inherited application changes; retain original sources, requirement IDs, staging and historical evidence. |
| M2 builds/shell | Remaining consumer adoption and locked recursive builds/publishes; live localization, shared layouts and settings acceptance. |
| M3 browsing/media/operations | Remaining shared workflow extraction, checked/folder/archive jobs, custom-codec native qualification, ownership and bounded-memory coverage. |
| M4 scenes/maps/portraits | Material/animation/world fidelity, BYOS, picking, focus and capture parity; actor and prop portrait requirements. |
| M5 domain/recovery | Bethesda/other applicable records, actors, dialogue, sidecars and independent recovery; portable Oregon Trail processing. |
| M6 quality/rollout | Diagnostics, graphs, callable reviews, documentation, duplicate removal, benchmarks, eligible 0BSD licensing and Windows/Linux/macOS readiness. |

No route is declared complete by a source-only or focused component gate. Keep
missing fixtures/platforms, deferred desktop acceptance and fidelity gaps explicit.
GLB and Blender remain independent; preserve complete clips and bounded loss
reporting. Bethesda is the rendering reference; AWE is the visual-design reference.

## Plan and historical evidence

- [Current execution model and accepted revisions](docs/serial-application-migration.md)
- [Complete application/component matrix](docs/application-migration-workflows.md)
- [Six-milestone completion program](docs/completion-program-2026-09-12.md)
- [AWE common implementation handoff](docs/awe-common-implementation-handoff-20261007.md)
- [Shared requirement ledger](docs/shared-foundation.md)
- [Thumbnail/waveform additions](docs/browser-thumbnail-waveform-scope.md)
- [Export design and ownership](docs/model-export-coordination.md)
- [Original application notes](../Feedback/BMT-NMT-AMT_Notes.txt) and [thumbnail notes](../Feedback/npc_thumbs.txt)
- [Original sources and consolidated handoff](docs/foundation-handoff-2026-09-22.md)
- [Earlier checkpoint history](WORKING-HISTORY.md)

The superseded 4,991-line active record remains intact in Git at `c6a41f9b`:
`git show c6a41f9b:WORKING-STATE.md`. Its results belong to their recorded source,
not today's payload. Current component receipts remain in the workflow matrix.
Keep this file limited to active files, exact checkpoints, last verified result
and next action; do not accumulate another chronological ledger here.

## Operating constraints

Use canonical checkouts and ordinary explicit-path Git checkpoints. Preserve
dirty/staged files, intentional deletions, private corpora and peer ownership.
No routine backups, clones/worktrees, payload copies or implicit WSL startup.
Do not mutate source during its build/test. Batch desktop checks only when
available; do not launch windows or steal focus during use. Compress closed own
logs and remove disposable outputs. Public pushes, hosting, packages and releases
remain separate operations. Never access tcrf.net or any subdomain.
