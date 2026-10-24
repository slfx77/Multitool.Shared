# Shared Foundation completion record

Updated October 23, 2026 (America/Chicago). **Target November 1; hard deadline
November 14. Whole milestones accepted: 0 of 6.** This is the one authoritative
current checklist. The owner approved the deadline plan on October 23; earlier
sequencing and status tables are historical references, not competing backlogs.

All six original milestones, original requirement IDs, TB1-TB6 and accepted
additions remain required, including quality, documentation and licensing.
Platforms are **Windows GUI/CLI and Linux CLI**. macOS support and validation are
excluded by the owner's latest scope decision. The deliverable is complete,
validated local source and release-ready outputs. Public pushes, hosting changes,
packages and releases remain separately authorized.

## Schedule and closure rules

| Milestone | Target closure | Latest planned closure | Current state |
| --- | --- | --- | --- |
| M1 Preservation and reconciliation | Oct 25 | Oct 26 | Open: inherited source groups and final requirement/pin dispositions |
| M2 Builds and shell | Oct 26 | Oct 28 | Open: consolidated shell acceptance and current locked platform checkpoints |
| M3 Browsing, media and operations | Oct 28 | Oct 31 | Open: application journeys and named remaining behavior |
| M4 Native viewers and conversion | Oct 30 | Nov 7 | Open: production adapters, rendering parity and independent animated outputs |
| M5 Domain features | Oct 30 | Nov 7 | Open: unified dialogue playback and remaining game/domain acceptance |
| M6 Quality and rollout | Nov 1 | Nov 14 | Open: current whole-scope quality, terms and final Windows/Linux qualification |

By October 24, spend at most four working hours reconciling the finite checklist
below, crediting delivered work and naming actual failures. Do not restart the
architecture survey. By October 25, report the risks to both deadlines. November 1
is an aggressive target, not yet a reliable forecast. If unfinished then, publish
exact remaining requirements and recovery dates within November 14. All feature
implementation must finish by November 7; otherwise issue an explicit deadline-risk
report. November 8-12 is reserved for integrated qualification and required quality
closure, November 13-14 for corrections and delivery. Never silently reduce scope,
relax tolerances, extend dates or call missing evidence complete.

A completed milestone keeps its dated acceptance. Later changes require affected
regressions, not reopening every accepted requirement. Historical results apply to
their recorded source; current builds alone do not establish GUI or fidelity parity.

## Finite delivery checklist

The row number is a scheduling reference; parenthesized IDs preserve the original
[requirements](docs/program.md) and [TB additions](docs/browser-thumbnail-waveform-scope.md).
The six milestone names above are completion gates, not a renumbering of old IDs.
Implementation / consumer integration / acceptance are distinct. `Partial` means
some applicable scope remains; `Named` means only recorded cases are accepted.
All rows remain open until their stated criteria pass. These 24 unequal groups
are not a completion percentage. Every row is owned by Foundation (`F`); `F-Q`
is its quality/licensing track. Foundation is the sole integrator for Shared and
consumer pins. Bethesda is stopped per the owner; do not assume a peer is working.

Actual dates below record the new closure work, not invented historical start
dates. `Inherited` means implementation predates this schedule and its exact start
has not been reconstructed. A dash means no closure date yet.

| # / requirement | Owner | Implementation / integration / acceptance | Remaining action and acceptance criterion | Planned target / latest | Actual start / finish | Blocker or risk |
| --- | --- | --- | --- | --- | --- | --- |
| 1. M1 source reconciliation (M0.1-0.3, M1.4) | F | Partial / Partial / Named | Checkpoint migration-owned source/test groups; identify unrelated preserved work; settle exact pins and every requirement disposition. Clean-source claims must exclude dirty-test ambiguity. | Oct 25 / Oct 26 | Oct 23 / - | NMT 213 entries; OTV four historical docs/tooling/release paths; test oracle changes need disposition |
| 2. M2 reproducible integration (M3.1-3.4, R1) | F | Implemented / Partial / Named | Current recursive locked Windows/Linux source builds and Windows publishes from recorded inputs, with no sibling dependency. Preserve CLI defaults, schemas and exit behavior. | Oct 26 / Oct 28 | Inherited / - | Reconciled inputs; serialized build window; explicit Linux batch |
| 3. M2 shell/settings/localization (M1.1, M4.1-4.2) | F | Partial / Partial / Named | Accept source/history/load-order, pickers, window isolation, keyboard, themes, DPI and pseudo-localized layout; finish applicable en-US extraction and invariant machine output. | Oct 26 / Oct 28 | Inherited / - | Desktop availability; remaining string extraction |
| 4. M3 AWE common journeys (M3.1, M3.5, TB6) | F | Implemented / Integrated / Named | One consolidated pass: browsing, nested OMT selection, checked conversions and partial results, cancellation, replacement/shutdown, independent Recovery and Game setup. Repair demonstrated failures only. | Oct 28 / Oct 31 | Inherited / - | Consolidated interaction acceptance |
| 5. M3 NMT common journeys (M3.2, M3.5, TB6) | F | Implemented / Integrated / Named | Accept current seven Explore panes, palette inspection, media/export, Archive/Unpack/Hash tools, loaded cancellation, cleanup retry, replacement and shutdown. | Oct 28 / Oct 31 | Oct 23 / - | GUI batch; inherited test inputs |
| 6. M3 BMT common journeys (M1.1, M3.5, TB6) | F | Partial / Integrated / Named | Accept Data/Records, Assets/Maps transitions, retained checks/selection, actual exports, replacement/shutdown and independent recovery. Preserve saves, reports, load order and cross-record navigation. | Oct 28 / Oct 31 | Inherited / - | BMT export-volume discrepancy; current application acceptance |
| 7. M3 OTV common journeys (M3.3-3.5, TB6) | F | Implemented / Integrated / Named | Accept hidden/recursive checks, category/group outputs and partial results, explicit SF2/DLS banks, bounded MIDI, cancellation/close, table layout and source-language identity. No unsupported 3D/map/video/actor destinations. | Oct 28 / Oct 31 | Inherited / - | Consolidated interaction; inherited inputs |
| 8. M3 browsers/thumbnails (M1.3, TB1-3) | F | Implemented / Partial / Named | Per supported browser, accept modes/search, focus/scroll/check retention, complete accessible metadata, artwork/poster identity and invalidation, bounded workers and 512 MiB per-app cache. | Oct 28 / Oct 31 | Inherited / - | Cross-consumer acceptance; do not rerun unchanged accepted paths |
| 9. M3 media correctness (M2.2, TB5, G-CUSTOM-VIDEO) | F | Partial / Integrated / Named | Timestamped custom-video playback already uses Shared's native clock; do not reopen the old timer migration. Verify named tracks, readiness/timestamps, seek/sync/listening, waveform interaction, retirement and remaining whole-payload buffering. Resolve BMT quiet-export discrepancy. Windows first; unsupported-codec refusal can fall back, I/O/malformed failures stay distinct. | Oct 28 / Oct 31 | Inherited / - | Listening/real-codec cases; required unsupported tracks remain explicit |
| 10. M3 operations/recovery (M1.2, M2.5-2.6, M3.5) | F | Partial / Integrated / Named | Close exact-original/ordering/partial/cancel parity, checked DDX conversion, DMP reconstruction/carving and named repacker/BSA oracle gates. Accept independent inputs and optional-packing terminal behavior without changing CLI contracts. | Oct 28 / Oct 31 | Inherited / - | Current disposition of historical repacker/BSA failures |
| 11. M4 NIF/SpeedTree (M2.1) | F | Partial / Partial / Named | Qualify required material/animation/skin strata and actual parity declines; deliberately admit production callers through existing neutral contracts. Retire compatibility only after parity. | Oct 30 / Nov 7 | Inherited / - | NIF normalized production admission table is empty; historical tree counts are not current evidence |
| 12. M4 Shadowkey/Oblivion PSP (M2.1, G-CLASSIC-MAPS) | F | Partial / Partial / Named | Complete required export/adoption coverage and rendering parity, including documented lighting/blend/sky approximations. PSP geometry/world/placement/texture reading already exists. | Oct 30 / Nov 7 | Inherited / - | Current independent export and rendering acceptance |
| 13. M4 Granny/animated conversion (M2.1) | F | Partial / Partial / Named | Preserve complete clips, geometry/skin/material semantics; qualify real GLB and Blender independently against unchanged bounds and work limits. Consolidate existing adapters without replacing them with placeholders. | Oct 30 / Nov 7 | Inherited / - | Reporter position bound above tolerance; bounded investigation needed |
| 14. M4 native scenes/maps/inspection (M2.1, G-NATIVE-FIDELITY) | F | Partial / Partial / Named | Close required game rendering, programmable shaders, streaming/visibility/collision, camera, picking/source reveal, focus continuity and capture/replacement parity. BMT rendering and AWE visual design remain references. | Oct 30 / Nov 7 | Inherited / - | Game-specific parity and consumer interaction |
| 15. M4 portraits (TB4, M4.3) | F | Partial / Partial / Named | Resolve full-actor idle composition, including equipment, before a head-and-shoulders crop; finish cache identity and gallery acceptance. Actors face right, gaze toward viewer only where controls are verified; props isometric front bottom-left. A head-only render or facing check does not close this requirement. | Oct 30 / Nov 7 | Inherited / - | Remaining verified actor profiles and bindings |
| 16. M5 records/actors/inventory (M4.3) | F | Implemented / Integrated / Named | Accept authored/inherited/leveled provenance, winning source, repeatable seeded generation, consistent statistics/equipment/preview and reference navigation. Preserve honest unknown standalone provenance. | Oct 30 / Nov 7 | Inherited / - | Current consolidated domain acceptance |
| 17. M5 voice bindings/export (M4.4-4.5) | F | Partial / Integrated / Named | Accept original named FO3/FNV/AWE bindings, missing/ambiguous matches, originals/export and source replacement. Complete required recorded bindings; no speculative game-layout expansion. | Oct 30 / Nov 7 | Inherited / - | Named binding and export acceptance |
| 18. M5 FO3/FNV immersion (M5.1, G-DIALOGUE) | F | Partial / Partial / Named | Connect existing audio clock, LIP/TRI and rig sampling to one native actor face/body playback controller. Verify real bindings/deformation, pause/seek/reset and retirement. Separate audio and LIP inspectors do not satisfy immersion. | Oct 30 / Nov 7 | Oct 23 / - | Concrete GUI integration dependencies under bounded review |
| 19. M5 Skyrim FUZ/animation (M5.2) | F | Partial / Partial / Named | Complete container-to-codec-to-LIP-to-actor/animation wiring; qualify supported revisions, malformed inputs and end-to-end originals. Reuse the existing strict FUZ reader. | Oct 30 / Nov 7 | Inherited / - | Remaining transport/actor bindings |
| 20. M5 DialogueViews (M5.3) | F | Partial / Integrated / Named | Resolve remaining styling/layout; accept folder/ZIP sidecars, stale references, source reset and original table/text geometry through existing native presentation. | Oct 30 / Nov 7 | Inherited / - | Exact current table styling disposition |
| 21. M6 diagnostics/layering/duplicates (M2.3-2.4, M6.4, M6.6) | F-Q | Partial / Partial / Named | Refresh actionable diagnostics and allowed crossings, repair defects, apply authored type/partial rules, remove superseded copies after parity. Incremental zero-warning builds do not clear historical debt. | Nov 1 / Nov 12 | Inherited / - | Exact analyzer workflow terms; current repository-wide assessment |
| 22. M6 documentation/callables/graphs/performance (M6.1-3, M6.5) | F-Q | Partial / Partial / Named | Finish current authored-method/XML documentation and cost reviews, evaluated dependency/call graphs with exclusions, and required measured bottlenecks using correctness-preserving baselines. | Nov 1 / Nov 12 | Inherited / - | Scope of unreviewed authored code; avoid unrelated optimizations |
| 23. M6 ownership/distribution (M6.7) | F-Q | Partial / Partial / Named | Resolve exact imported/dependency terms; apply 0BSD only to eligible owned code; retain genuine obligations and verify actual distributed notices/payload eligibility. | Nov 1 / Nov 12 | Oct 23 / - | THUG/PCSX2 provenance, Sonar workflow terms, exact binary/package disposition |
| 24. M6 final platform/release readiness (R1-3, TB6) | F | Partial / Partial / Named | Current locked Windows publishes/startup plus scheduled Linux source builds and published CLI execution; all applicable app acceptance, package identity, notices and delivery docs. Prepare publication separately. | Nov 1 / Nov 14 | Inherited / - | Earlier gates; public visibility/push remains owner-controlled, macOS excluded |

## Current committed sources and preserved work

| Repository | Main checkpoint | Exact recorded Shared pin | State / evidence boundary |
| --- | --- | --- | --- |
| Shared | `65102c97018e568f52c4d8fe4ee5e71ebe7bb58d` before this record-only revision | Canonical repository | Eight inherited dirty paths below; no blanket staging. Current source contains retained renderer/media/animation work. |
| AWE | `904ae0b6ed2476b6ab01aaa8d4667ea71445941f` (runtime `d96115d8`) | `a8c1b056685f29e8dfcc7379baa23f87bd3bae6d` | Clean; all nine common destinations adopted. 287 scoped cases and three Full builds pass for recorded source. Current named mono-waveform/halfseek/navigation and BFBB viewer/gallery facing accepted. |
| NMT | `76280c1571618214056a13635193e74ed90adedc` (runtime `57cff391`) | `8ff08964ca3803db2b8aff764122e804557354af` | Seven Explore panes and three tools adopted. PSX palette 34 cases/17 methods and portable/Tests/Windows Full builds pass; 213 inherited entries preserved, empty index. Working-tree Tests includes 36 inherited modified sources. |
| BMT | `373180c2acfd6296772c67ce0ca17bcb26973455` | `8647b296d90e1f022026b6c94dcc35140080f30f` | Preserved dirty README.md, CLAUDE.md and untracked AGENTS.md; no peer work overwritten. Current pin supersedes old mailbox checkpoint. |
| OTV | `ca0a5df4e142c97dcda80b8eb0dc0cb23ae2fa8e` (runtime `4dccdefd`) | `22a374b7c464490f2f3b8395f37a1b083f869485` | Seven supported common routes adopted. Bank fingerprint 12 cases/9 methods; final publication 20 cases/13 methods and affected builds pass. Four inherited docs/tooling/release paths remain; all local TestOutput files preserved and ignored, no remaining runtime/test source edit. |

Pins are deliberate and need not all equal Shared HEAD. Each future bump belongs
to a coherent consumer adoption batch with affected checks, not a routine refresh.

Shared inherited dirty files: `INTER-SESSION.md`, `docs/bethesda-session-handoff.md`,
`docs/signed-cut-operands-20261021.md`,
`docs/validation/nmt-spu-source-streaming-20261018.json`,
`docs/validation/signed-cut-operands-20261021.json`, and the locks in WinUI,
WinUI.Direct3D12 and NativeRendering.Sample. Preserve peer mailbox sections and
these mixed/unrelated inputs. Current-record edits are explicitly scoped separately.

NMT's 36 modified test sources and 20 golden JSONs are substantive, not an EOL-only
migration. Samples remove independent exact corpus counts/hashes or replace them
with nonzero/relational assertions. Keep corpus locator migration separate from
oracle changes; do not bulk-stage or weaken acceptance. The remaining 213 entries
are 119 GBC research paths, 57 test/golden/inventory paths, 17 SafeDisc/CorpusTool
forwarding paths, 16 other guidance/development records, three other tools and
root README. Six completed locator/comment-only tool changes are now committed
in `76280c15`, with Python/PowerShell/JSON parsing and source review, without
executing corpus tools. The other three tools are a destructive-output cleanup
proposal, an expanded GUI smoke helper and a profiler package change; keep them
out of the locator checkpoint. SafeDisc remains CorpusTool-owned.

Root README remains excluded from ordinary commits under the stable-release
policy. OTV's corpus guidance and `/TestOutput/` exclusion are committed in
`ca0a5df`; all 327 existing local output files retained their bytes. The 174 formerly
untracked evidence entries are not unfinished source. OTV still has its release
README edit plus `docs/compact-navigation.md`, `docs/modernization.md` and
`tools/scripts/test-explore-smoke.ps1`. The two historical OTV docs and NMT's
`docs/compact-navigation.md`/`docs/neutral-scenes.md` cite old receipts no longer
present at their stated paths: preserve as historical material, not current
acceptance. The old OTV smoke is not a newly qualified automation runner.

## Active work and next actions

At most **two feature deliverables plus one quality/licensing track** may be active:

1. **M1 reconciliation (Foundation integrator):** the completed NMT PSX palette
   batch is now committed unchanged; its handoff is updated. The inherited release
   guard is committed after 50 local Git-only cases passed. Six inherited NMT
   locator changes and OTV's corpus guidance/output exclusion are also committed.
   Next reconcile the test-oracle/locator split and classify historical docs;
   do not open the unrelated GBC/SafeDisc feature scope or parked DDS/PNG refactor.
2. **M5 FO3/FNV playback (Foundation):** the first bounded source review is complete.
   Implement the BMT-local join of source-bound speaker/LIP/ordered GMST preparation,
   pre-skin facial positions in the existing dynamic vertex path, and one controller
   driven by `NativeMediaSession.Player.PlaybackSession.Position`. Rebind on player
   replacement; stop restores rest. Retain exact head-shape/destination mapping and
   a verified body clip. Current generic morphing rejects skinned/multipart scenes
   and cannot simply be reused. Three unapplied head-rotation channels and automatic
   dialogue-body gesture binding remain explicit dependencies; a CPU sampling demo
   does not close them. Initial scope needs no Shared API or pin change. Use the
   four-working-hour decision limit before broadening or changing approach.
3. **M6 quality/licensing:** resolve imported mapping provenance and analyzer
   workflow terms early; prepare the first current repository-wide diagnostic
   assessment after its terms and inputs are settled. Do not defer discovery to
   the final week or invent new analyzer-equivalence claims.

No SDK workload remains reserved for the finished NMT batch. Its R2 completed
October 23 at 22:00:48 CDT, with all 11 children and recorded resource owners
retired. The failed R1 timeout remains historical and supplies no qualification
credit. Evidence is in the existing NMT
`TestOutput/next-common-image-inspection-20261024/actual-r2/qualification.json` and
`actual-r2-independent-assessment.json`. No extra persistent-terminal proof was
created: automatic approval review blocked that separate terminal command;
ordinary Git checkpoints used the completed recorded results. No SDK rerun.

## Early deadline risks and decisions

- **Animation:** Reporter's latest reduced query bound is
  `0.0005241229090158421`, above unchanged `0.0005`; 436,094 source-work units,
  three attempts, signed-cut depths 6/2/6. Experiment `dfe092dc` produced no
  real-model improvement and was withdrawn in `25d33818`. Its binaries/results
  are historical experiment evidence, not qualification of restored source.
  Inspect the nonwinning depth-2 Y interval/fate before another expensive run.
  Use four-hour decisions/eight-hour approach-change limits. GLB and Blender
  remain independent; complete clips and bounded losses remain mandatory.
- **Domain integration:** existing LIP/TRI/clock/rig primitives do not equal a
  finished immersive viewer. FO3/FNV, Skyrim wiring and required production
  adapter parity are real remaining feature work. The October 25 assessment
  must estimate these from concrete dependencies, not historical feature counts.
- **Licensing:** Shared PS2 mapping builders and `Ps2Gs16Addressing` retain
  THUG-derived provenance with no identified grant; NMT's separate PCSX2-cited
  extent needs review. Obtain
  applicable permission or independently replace affected code with parity;
  owner 0BSD cannot relabel imports. Exact Sonar terms need workflow/permission
  disposition or an assessed replacement; do not assume older installed versions
  or alternative analyzers are equivalent. ImageSharp 3.1.12 contains an
  open-source/source-available license branch: document actual applicability and
  preserve notices, without importing later paid-key requirements. Keep the
  owner's pin. Pfim MIT and other established grants are not missing-permission
  work. Exact Win2D binary declarations, Microsoft distributed-file terms and
  LGPL-derived Bink source/binary obligations remain final-artifact checks.
- **Platforms and acceptance:** Windows is available; Linux is an explicitly
  scheduled validation batch, never a memory probe. Desktop testing must not
  interrupt gaming. Missing access or results stay open, with an early risk
  report rather than an automatic waiver. No macOS gate remains.

November 1 is not yet a defensible forecast. These are early risks, not evidence
that November 14 is impossible. By October 25, report the exact obligations that
threaten the hard deadline and a recovery schedule within it.

## Review evidence and feedback

The existing [review page](http://127.0.0.1:8768/) remains the owner-facing visual,
audio and video review surface. Its catalog and saved answers are preserved.
The October 23 repair restored 66 display strings and 24 prior feedback matches;
88 recorded events / 80 answers / zero orphans were verified at that repair, not
asserted as forever-current counts. Reviewed items default to history, including
notes/issues; unresolved BMT music remains a follow-up. Changed evidence requires
new acceptance rather than inheriting approval from its predecessor.

Actual current named native/GUI samples remain in
[AWE evidence](docs/validation/awe-current-gui-20261023.json),
[NMT evidence](docs/validation/nmt-current-gui-20261023.json) and the existing OTV
handoff. The diagnostic animation video compares source playback with an
unverified approximation; it does not qualify final animated GLB/Blender output.
Reuse valid evidence. Capture occasional real before/after samples for visible
changes, not new collections for unchanged implementations. No feedback rewrite,
server restart, media copy or forced browser reload is needed for this record.

## Execution discipline

- Work in canonical main checkouts and exact submodule pins. Use explicit-path
  Git checkpoints; preserve unrelated work and genuine third-party obligations.
- Compile affected targets once per coherent integration batch; focused tests
  once, then only repeat for changes, failures or a concrete unresolved concern.
  Run comprehensive checks at integrated candidates and final qualification.
- Serialize heavy work under existing memory limits. Background builds during
  gaming are authorized when limits pass; desktop interaction is not. Keep
  Windows memory checks local. Do not start WSL implicitly.
- Time uncertain investigations: decision at four working hours; after eight
  hours without measurable progress, change approach or report the blocking
  decision while independent work continues. Waiting time is not active work.
- Refactor only for a requirement, demonstrated defect or required quality
  finding. Group nonurgent cleanup into M6, still due November 14. No new evidence
  machinery without a demonstrated need; ordinary logs and existing tools suffice.
- Shared owns native UI/playback, bounded delivery and retirement; Windows codecs
  first, optional FFmpeg and application codecs. Keep programmable rendering,
  independent exports, game interpretation outside portable Core, and all CLI
  contracts. No feature flags or fidelity placeholders to close requirements.
- End each active working day with milestones/deliverables closed, remaining
  actions, blockers and deadline risk. Completed gates retain dated acceptance.
- CorpusTool remains available for fixtures/disc reuse. Its redesign, OTV
  reconstruction and PS3 repacking remain excluded. Never contact tcrf.net or
  its subdomains. No routine backup clones or duplicate payload collections.

## October 23 working-day checkpoint

**Milestones closed: 0/6. One feature integration and three source-reconciliation
checkpoints delivered.** NMT PSX palette integration committed `57cff391` using
34 passing cases and the completed three-build batch; release README guard
committed `f266b369` after 50 local Git-only tests (147 seconds); inherited locator
tools committed `76280c15`; OTV corpus guidance/output exclusion committed
`ca0a5df`. These are not four completed milestones or four new runtime features.
No additional SDK compile or GUI run was started for these commits. All remaining
inherited entries, root README bytes and OTV output files were preserved. The
finite backlog and deadline record replace the previous microcomponent
current-status table; history remains in Git.

Remaining: M1 inherited-source dispositions; consolidated application acceptance;
M4/M5 fidelity/domain features; required quality/licensing and Windows/Linux
closure. Active effort in this resumed batch was integration, bounded source
review and reconciliation, not waiting on SDK admission. Exact historical labor
hours are not reconstructed from elapsed session time. Early risks are listed
above; no deadline or scope waiver has been applied.

## Traceability

Original [application notes](../Feedback/BMT-NMT-AMT_Notes.txt) and
[thumbnail notes](../Feedback/npc_thumbs.txt), [original IDs](docs/program.md),
[TB1-TB6](docs/browser-thumbnail-waveform-scope.md),
[route dispositions](docs/application-migration-workflows.md),
[export coordination](docs/model-export-coordination.md),
[AWE handoff](docs/awe-common-implementation-handoff-20261007.md),
[NMT handoff](../NeversoftMultitool/docs/foundation-common-workflow-handoff-20261008.md),
[OTV handoff](../OTWINRe/docs/foundation-workspace-adoption-20261012.md),
[BMT handoff](../BethesdaMultitool/docs/foundation-adoption-handoff-20261023.md).
Later owner corrections take precedence. Detailed prior progress and all retained
receipts remain available at `git show 65102c97018e:WORKING-STATE.md` and earlier
[history](WORKING-HISTORY.md). Use canonical [INTER-SESSION.md](INTER-SESSION.md)
for ownership and build scheduling; edit only Foundation's own section.
