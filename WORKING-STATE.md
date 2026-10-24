# Shared Foundation completion record

Updated October 24, 2026 (America/Chicago). **Target November 1; hard deadline
November 14. Whole milestones accepted: 1 of 6 (M1, October 24).** This is the one authoritative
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
| M1 Preservation and reconciliation | Oct 25 | Oct 26 | Accepted October 24: owned checkpoints, exact pins, requirement dispositions and preserved unrelated work |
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
Rows close only when their stated criteria pass. These 24 unequal groups
are not a completion percentage. Every row is owned by Foundation (`F`); `F-Q`
is its quality/licensing track. Foundation is the sole integrator for Shared and
consumer pins. Bethesda is stopped per the owner; do not assume a peer is working.

Actual dates below record the new closure work, not invented historical start
dates. `Inherited` means implementation predates this schedule and its exact start
has not been reconstructed. A dash means no closure date yet.

| # / requirement | Owner | Implementation / integration / acceptance | Remaining action and acceptance criterion | Planned target / latest | Actual start / finish | Blocker or risk |
| --- | --- | --- | --- | --- | --- | --- |
| 1. M1 source reconciliation (M0.1-0.3, M1.4) | F | Implemented / Reconciled / Accepted Oct 24 | Migration-owned checkpoints and deliberate consumer pins recorded; all original IDs/TB1-6 have a disposition. NMT original-oracle repair passes 28 cases with 47 inherited files restored byte-exact; remaining 204 entries are explicitly preserve-only or unrelated. Existing preservation/CLI/source-lifetime baselines retain their recorded scope. | Oct 25 / Oct 26 | Oct 23 / Oct 24 | Closed; later source changes require affected regression checks, not wholesale reopening |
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
| 13. M4 Granny/animated conversion (M2.1) | F | Partial / Partial / Named | Preserve complete clips, geometry/skin/material semantics; qualify real GLB and Blender independently against unchanged bounds and work limits. Consolidate existing adapters without replacing them with placeholders. | Oct 30 / Nov 7 | Inherited / - | Reporter GLB bound above tolerance; Blender persistent proof-work cap; changed proof approach required |
| 14. M4 native scenes/maps/inspection (M2.1, G-NATIVE-FIDELITY) | F | Partial / Partial / Named | Close required game rendering, programmable shaders, streaming/visibility/collision, camera, picking/source reveal, focus continuity and capture/replacement parity. BMT rendering and AWE visual design remain references. | Oct 30 / Nov 7 | Inherited / - | Game-specific parity and consumer interaction |
| 15. M4 portraits (TB4, M4.3) | F | Partial / Partial / Named | Resolve full-actor idle composition, including equipment, before a head-and-shoulders crop; finish cache identity and gallery acceptance. Actors face right, gaze toward viewer only where controls are verified; props isometric front bottom-left. A head-only render or facing check does not close this requirement. | Oct 30 / Nov 7 | Inherited / - | Remaining verified actor profiles and bindings |
| 16. M5 records/actors/inventory (M4.3) | F | Partial / Integrated / Named | Accept authored/inherited/leveled provenance, winning source, repeatable seeded generation, consistent statistics/equipment/preview and reference navigation. Preserve honest unknown standalone provenance. | Oct 30 / Nov 7 | Inherited / - | Current consolidated domain acceptance |
| 17. M5 voice bindings/export (M4.4-4.5) | F | Partial / Integrated / Named | Accept original named FO3/FNV/AWE bindings, missing/ambiguous matches, originals/export and source replacement. Complete required recorded bindings; no speculative game-layout expansion. | Oct 30 / Nov 7 | Inherited / - | Named binding and export acceptance |
| 18. M5 FO3/FNV immersion (M5.1, G-DIALOGUE) | F | Partial / Partial / Named | Selected INFO/speaker/original LIP and full-actor native facial integration committed at 23e346319; 66 synthetic cases plus real FNV Boone preparation pass. Portable/Tests and Windows Fast builds pass. Accept actual face/body/audio playback, pause/seek/reset, player/source replacement and retirement; finish verified head/gesture semantics. | Oct 30 / Nov 7 | Oct 23 / - | Head channels 30-32 remain raw/unapplied: engine scaling/rotation math proved, actual node/base composition unproved; native/GUI/listening and FO3 real-actor acceptance open |
| 19. M5 Skyrim FUZ/animation (M5.2) | F | Partial / Partial / Named | Selected INFO/FUZ audio at 89040db5d and verified original-Skyrim LIP decoding at 8e79af2df are committed. Decoder passes 24 cases, including independent original voice-file samples, plus locked Fast portable/Tests and Windows builds. Clock/same-FUZ integration at ebe0165c9 passes54 cases and portable/Windows builds. Authored HDPT carriers and conditional matching-voice preparation at ce89e6d15 pass82 cases and portable/Windows builds; complete codec/native playback and replacement acceptance. Baked face binding at51961cec9 passes26 distinct cases and portable/Windows builds. | Oct 30 / Nov 7 | Oct 24 / - | Actor preparation, actual audio alignment/XWMA/listening and SSE parity remain unaccepted |
| 20. M5 DialogueViews (M5.3) | F | Partial / Integrated / Named | Authored table/cell geometry, spans, text, source cancellation and stale publication guards at23463af76 pass27 cases, including an original MIT-authored CK sidecar and folder/ZIP replacement. Portable and Windows builds pass. Accept native presentation and remaining exact legacy styling/layout. | Oct 30 / Nov 7 | Oct 24 / - | Native visual acceptance and retained unsupported style flags |
| 21. M6 diagnostics/layering/duplicates (M2.3-2.4, M6.4, M6.6) | F-Q | Partial / Partial / Named | Refresh actionable diagnostics and allowed crossings, repair defects, apply authored type/partial rules, remove superseded copies after parity. Incremental zero-warning builds do not clear historical debt. | Nov 1 / Nov 12 | Inherited / - | Exact analyzer workflow terms; current repository-wide assessment |
| 22. M6 documentation/callables/graphs/performance (M6.1-3, M6.5) | F-Q | Partial / Partial / Named | Finish current authored-method/XML documentation and cost reviews, evaluated dependency/call graphs with exclusions, and required measured bottlenecks using correctness-preserving baselines. | Nov 1 / Nov 12 | Inherited / - | Scope of unreviewed authored code; avoid unrelated optimizations |
| 23. M6 ownership/distribution (M6.7) | F-Q | Partial / Partial / Named | Three authored Shared PS2 kernels at 3f7611bb pass 30 cases and NMT adoption passes 59 affected cases. NMT eight-map hardware review is recorded at be741def with bounded conclusions; historical donor notices remain. Resolve remaining dependency/distribution terms and verify actual released payload obligations. | Nov 1 / Nov 12 | Oct 23 / - | Older consumer pins; remaining imported/provenance boundaries; Sonar workflow terms; exact binary/package disposition |
| 24. M6 final platform/release readiness (R1-3, TB6) | F | Partial / Partial / Named | Current locked Windows publishes/startup plus scheduled Linux source builds and published CLI execution; all applicable app acceptance, package identity, notices and delivery docs. Prepare publication separately. | Nov 1 / Nov 14 | Inherited / - | Earlier gates; public visibility/push remains owner-controlled, macOS excluded |

## Current committed sources and preserved work

| Repository | Main checkpoint | Exact recorded Shared pin | State / evidence boundary |
| --- | --- | --- | --- |
| Shared | `7fad9298ed6a570fd87189f3994129802abd330b` (source acquisition; key-aligned refinement `44deb32a`; SDK pack `f85e5f6b`; point diagnostic `05d8ca3a`; Win2D recipe `e74aaba1`) | Canonical repository | Eight inherited dirty paths below preserved. New PS2 composition has 30 passing cases/12 methods and a locked Fast build; NMT adoption passes all 59 affected cases. Other consumer adoption and Full quality remain open. |
| AWE | `e90eb1831bdc623669e7001f2ef4fbf1ff0a1bcd` (policy `e48878a3`; runtime `d96115d8`) | `baa3fb561296ee32251f328c2cb7c3d5a88c4614` | Current committed adoption passes locked Fast portable/Tests1m45.89s,55warnings/0errors and Windows2m26.74s,18/0. Earlier12 PNG/model cases retain their preceding scope. Reporter Blender retryr4 fails11.996s before saving in source-key refinement merge at the persistent work cap. Actual animated output stays open. Current f9079a2 locked Linux source build/help passes2m09.69s,59warnings/0errors; five earlier archive CLI checks remain scoped to e48878a3. All nine common destinations adopted. Prior 287 scoped cases and three Full builds retain their recorded scope; current named mono-waveform/halfseek/navigation and BFBB viewer/gallery facing accepted. |
| NMT | `10f0ac03bfac727e90671a89977a51b8519ed722` (DOM `5e2a2fb8`) (manifest `72081a77`) (legacy metadata `952015f3`; N64 `e6406acd`; animation `8b569bcf`; original-source repair `b4516227`) | `3f7611bbb3c421b0699738dcc93e7d977720279b` | Seven Explore panes and three tools adopted. Generated metadata: animation exporters13 cases/11 methods, four N64 exporters12 cases, six legacy inspection serializers10 cases, model manifest/GLB metadata9 cases. Each coherent group passes its locked Fast Tests/portable/Windows batch. Four Microsoft notices match current Windows output bytes. Current5e2a2fb8 Linux locked source build/help passes2m03.11s,5warnings/0errors after a process-cap retry; three earlier animation-inspection commands retain their recorded scope. Actual trimmed publication remains open. Original-source/KVAG repair retains28 cases and original Nokia79/16/456/1463060 assertions. All47 inherited test/golden files restored byte-exact; all204 inherited entries preserved. Restored oracle changes are not accepted. |
| BMT | `cbc462fcc0894c6a8cd0fc96619b2758e46a83bb` (authored skills/statistics; actor details `33aa0c79b`; head proof `2dad011ba`; DialogueViews `23463af76`; authored speech `ce89e6d15`; clock `ebe0165c9`) (baked binding `51961cec9`; actor composition `bedc8b99c`; actor sources `39556ea72`; decoder `8e79af2df`) | `8647b296d90e1f022026b6c94dcc35140080f30f` | Mesh-independent authored Skyrim details at33aa0c79b pass59cases and portable/Windows builds; DNAM authored skills/statistics atcbc462fcc pass44cases including original Lydia and portable/Windows builds; nested source-bound inventory is next. Authored DialogueViews table geometry/source retirement at23463af76 passes27 cases and portable/Windows builds; exact legacy styling and native visual acceptance remain open. Original Skyrim complete-actor composition/skin rendering pass66 cases; baked expression binding passes26 distinct cases including actual Lydia and retained Boone. Original-clock and same-FUZ ownership at ebe0165c9 pass54cases and portable/Windows builds; Authored carriers and conditional selected-voice speech preparation at ce89e6d15 pass82 cases plus portable/Windows builds; native playback/listening remains open. Portable/Tests and Windows Fast builds pass; native visual acceptance remains open. Earlier decoder24, INFO/FUZ30, actor-source62 and FO3/FNV67 cases retain their recorded scopes. Four Microsoft package notices match actual Windows output; publishing is unqualified. Inherited README.md, CLAUDE.md and untracked AGENTS.md preserved; pin unchanged. |
| OTV | `e29ae1c8de9053e1397cb8cc0b4a3780e179599a` (policy build `60479e7a`) (policy `a7aee6f4`; runtime `4dccdefd`) | `22a374b7c464490f2f3b8395f37a1b083f869485` | Pinned Shared build policy is now imported; locked Fast Linux source build/help/capabilities pass (1m20s,54 warnings/0 errors), plus affected Windows build (1m43s,17/0). Seven supported common routes adopted. Bank fingerprint 12 cases/9 methods; final publication 20 cases/13 methods retain their recorded acceptance. Four inherited docs/tooling/release paths remain preserved. |

Pins are deliberate and need not all equal Shared HEAD. Each future bump belongs
to a coherent consumer adoption batch with affected checks, not a routine refresh.

Shared inherited dirty files: `INTER-SESSION.md`, `docs/bethesda-session-handoff.md`,
`docs/signed-cut-operands-20261021.md`,
`docs/validation/nmt-spu-source-streaming-20261018.json`,
`docs/validation/signed-cut-operands-20261021.json`, and the locks in WinUI,
WinUI.Direct3D12 and NativeRendering.Sample. Preserve peer mailbox sections and
these mixed/unrelated inputs. The two validation JSONs and three locks are
line-ending-only changes against HEAD: JSON values and LF-normalized bytes match.
No dependency version change is inferred; raw working bytes remain preserved.
Current-record edits are explicitly scoped separately.

NMT's remaining 32 modified test sources and 15 golden JSONs are substantive, not an EOL-only
migration. Samples remove independent exact corpus counts/hashes or replace them
with nonzero/relational assertions. Keep corpus locator migration separate from
oracle changes; do not bulk-stage or weaken acceptance. The remaining 204 entries
are 119 GBC research paths, 48 test/golden/inventory paths, 17 SafeDisc/CorpusTool
forwarding paths, 16 other guidance/development records, three other tools and
root README. Six completed locator/comment-only tool changes are now committed
in `76280c15`, with Python/PowerShell/JSON parsing and source review, without
executing corpus tools. The other three tools are a destructive-output cleanup
proposal, an expanded GUI smoke helper and a profiler package change; keep them
out of the locator checkpoint. Eleven test-file locator hunks are committed in
`5f6dfd27`, using the existing mobile package resolver and preserving the PSP
oracle path namespace. All original assertions, methods, counts and hash literals
remain in the checkpoint. Every working-file byte was preserved by partial
staging; the remaining oracle changes are still uncommitted and are not qualified
by that source-only reconciliation. No corpus rerun or SDK build was claimed for it.
The separately reviewed nine-file GBC cohort is now committed in `2e020527`:
all 438 THPS1 and 5,312 THPS2 prior texture entries remain unchanged prefixes;
95 appended entries match six clean independent inputs. Three stale input SHA
strings were repaired without changing any entry; sprite labels match existing
runtime semantics. The focused original-ROM/independent-reference checks passed
as recorded below. The other 204 entries and root README were preserved.
SafeDisc remains CorpusTool-owned and its forwarding migration is preserved as
unrelated work; GBC research and the remaining corpus-policy changes likewise
have a named disposition, not permission for automatic staging or assertion removal.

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

At most **two feature deliverables plus one quality/licensing track** may be active.
The current features are bounded M4 animation qualification and M5 semantic actor
inspection. M2 platform runs below are the integrator's serialized validation of
those candidates, not a third feature investigation.

**M4 current decision:** capture-only checkpoint `765905fe` retains the
immediately preceding native edge with exact source/output/parent owners. Core,
Media and Core.Tests compile, and all14 selected cases pass (11 initial cases
plus three corrected runner selections; no repeated tests or relaxed assertions).
The single reduced original-model query completed successfully but still declines
conversion: position bound0.0005241229090158421 exceeds0.0005, with436094 source
work,116 repair times and the same mesh42/primitive0/vertex137/window. This is
successful diagnosis, not accepted animation export. The captured Y predecessor
is source node33/parent32/depth1. Offline dependence analysis is complete: the exact independent-box hull is
wider than the existing signed interval; retaining the earlier prefix gains only
2.16e-12 against a required3.82e-5 reduction. This hypothesis is closed with no
accepted proof change. Select a genuinely different source-dependent or output
representation approach before another runtime query. Do not repeat the full conversion or collect another capture
without a concrete mathematical need. Existing records remain in
`TestOutput/reporter-winner-operands-20261023/native-predecessor-r2`.

The different fixed-point discriminator completed October24 at02:41CDT: actual
original source positions versus the pinned SharpGLTF hierarchy/animation at the
start, midpoint and end of the failing interval. All16 representative written
arithmetic schedules at each time are below0.0005: maximum1.9363346691785395e-5,
with final-time errors1.2063131908844732e-5 through1.585080163499133e-5.
The query took1.2seconds and retained the existing116 refinement times; only its
small host was rebuilt. This supports investigating conservative certification,
not an actual demonstrated sampled-position failure. Three samples and16
schedules are not a whole-interval/whole-clip proof or every GPU association.
Evidence is
`TestOutput/reporter-winner-operands-20261023/fixed-point-r1/run/probe.json`.

The follow-up 1.15-second query identifies the exact existing contractor refusal:
node34/lane5 contains26 values with capacity for only1 remaining tuple.
Substituting complete raw quaternion inputs is also infeasible: the leaf alone
requires48,841 combinations and its parent37,349, before the remaining chain;
root translation additionally has non-stored interval endpoints. This approach
is closed without production changes or increased caps. Existing scalar-rounding
and normalized mean-value refinements already apply. A new relational proof is
a substantive unresolved research gap, not a justified small rewrite.
The two synthetic raw-native Blender save/reopen cases already passed on October2
at source57b6e1fa, as recorded in `BlenderNativeCandidates02/native-writer-readback-final.json`
and its retained log. Their test bodies are unchanged; this historical acceptance
is credited, not repeated or relabeled as a current real-game result.
The original Reporter complete-idle Blender attempt completed October24 at
03:16CDT through the existing registered writer, AWEe48878a3/Shareda8c1b056.
It includes the previously untried affine-work improvement5ebb7fe6. The single
case failed in19.347seconds before saving: complete hierarchy preparation still
exhausts its persistent1,048,576 work allowance. Portable18.57seconds and
Tests37.19seconds Fast builds pass (5/6warnings,0errors). There is no saved-file
acceptance. Logs/XML are in `TestOutput/deadline-platform-20261024/reporter-blender*`.
Canonical `c21e3776` now retains one completed original-source phase enclosure
across destination-key retries, within the existing memory budget. Destination
and geometry proofs are recomputed. Independent review and all30 focused
cases pass; locked Fast build58.03seconds,16warnings/0errors. This is not yet a
accepted real-model fix. AWE `f9079a2` adopts that exact Shared pin after the
locked Fast portable/Tests graph1m52.01seconds,55warnings/0errors, Windows
2m23.51seconds,18/0, and12 independent PNG/model consumer cases (2.433seconds).
Current copied Shared versions/Python helpers and original model/idle/Blender
identities were checked; no MSB3026 occurred. The single Reporter Blender
case still fails before saving in15.965seconds: persistent1,048,576 proof-work
allowance exhausted, now in interval enclosure. No saved-file acceptance or
controlled performance improvement is claimed. Ordinary xUnit output omits
Exception.Data counters. This cache approach is stopped; do not expand it or
repeat the conversion just for counters. A materially different proof/refinement
approach is required. GLB remains independently open; limits stay unchanged.

The remaining active work is:

**M4 changed approach, October24 at04:03:** the accepted-window replay is sound:
inserted Blender keys can change later chord/search behavior. Do not retain those
old results or expand caches. A bounded implementation now targets an optional
same-output-time source-minus-Blender motion bound using existing Core Taylor
evidence and actual Blender matrix F-curves/armature operations. Its first gate
is a complete skinned synthetic scene with independently known output where the
new bound accepts the same window that independent ranges reject. Expanded
fuzzy-key crossings, unsupported clocks/graphs, owner mismatch and normal
failures retain conservative behavior. Persistent work/cancellation/tolerances
are unchanged. Decision checkpoint within four working hours; stop if faithful
timing/rounding provides no measurable improvement. No new real-model retry
until this gate passes; no claim yet that this subset solves Reporter.
The first focused gate exposed two concrete issues: lane-specific fuzzy-time
reach and repeated input-point correlation. Both are corrected without changing
runtime errors or work/tolerance limits. Temporary diagnostics were removed.
The first reports misdiagnosed the fixture's true-rest bounds of .000668/.000720:
its output scale is2, so the existing production position limit is .001 output
meters, not .0005. Both rest phases already passed. The failing assertions used
the unscaled limit; no rest-pose production refinement was needed. Unnecessary
experimental rest edits were restored byte-exact to74ae7f12. The original
nonidentity/sheared two-joint fixture, raw byte weights and independent affine
oracle remain. The corrected10-case cohort passes after one locked Fast build
(44.44seconds,16warnings/0errors); the30 retained hierarchy/refinement cases and
11 Core cases retain their preceding acceptance because production is unchanged.
The committed paired-motion implementation74ae7f12 therefore admits the complete
synthetic scene, including rest and the whole animated window, under unchanged
runtime errors, work limits and tolerances. This does not establish real-game
saved-file fidelity. AWE adopted this candidate in0b6b2ab; its coherent portable/Tests
and Windows Fast builds pass. The real Reporter retryr3 still fails before saving
at16.921s: repeated numeric destination chord enclosure exhausts the unchanged
1,048,576-work cap before the improved paired comparison can qualify it.
No further rest-pose investigation is pending.

**October24 at10:27:** Shared`baa3fb561296ee32251f328c2cb7c3d5a88c4614`
reuses each immutable candidate's existing complete runtime hull only for exact
full-playback queries. Partial intervals, fuzzy keys, source proofs, cancellation,
runtime-error bounds and work/tolerance limits remain unchanged. Full queries
cost16 scalar copies, or12 affine lanes, independent of key count. One locked
Fast build passes48.85s (16warnings/0errors); all89 numeric/matrix/fuzzy-window/
complete-motion/refinement/phase cases pass2.704s,0skips. This is scoped synthetic
evidence. AWE`e90eb183` adopts this pin after portable/Tests1m45.89s
(55warnings/0errors) and Windows2m26.74s (18/0). Actual Reporter retryr4 fails
11.996s before saving: the same persistent cap now exhausts in source-key
MergeRefinement, rather than destination IncludeChord. No unchanged rerun is
queued. Source-first diagnosis must establish whether the paired path applies
to this actual graph and why it still refines; no further blind cache/allocation
project. The changed-approach decision remains due by12:03CDT (eight hours
from04:03), with independent M5/M6 work continuing. Real animated GLB and
Blender remain independently unqualified.

**October24 at11:00:** diagnostic-only checkpoint `05d8ca3a` retains the first
already computed rejected singleton on the original resource exception, with no
extra geometry traversal, changed budget or altered cancellation/exception identity.
The locked Fast build passes50.11s (16warnings/0errors); all13 affected cases
pass2.052s. One no-export preparation with canonical Shared and the existing AWE
r4 reader reproduces the failure: phase0,12attempts,revision494, work1,048,576,
source-key MergeRefinement. The recorded0.001953125..0.0029296875seconds interval
was popped before deferred refinement and is not established to have been evaluated;
revision494 can include partial track replacements, rather than a prepared phase.
The first historical
point refusal is phase0,time2seconds,revision0,node42/mesh0/primitive0/skin0/vertex0,
position bound0.002078545369762019m versus0.0005m. This is a conservative bound,
not a measured pose error or proof that this early refusal causes the terminal
failure. No file was saved,
no consumer pin/build was repeated, and the12:03 decision checkpoint remains.
Logs: `TestOutput/deadline-platform-20261024/reporter-first-refusal-r1.*`.

**October24 at11:17:** the reduced original-vertex check resolves that early2s
point. Its exact initial bound reproduces; one source-key insertion across the42
original tracks lowers the position bound to0.00003331041187679956m, below the
unchanged0.0005m limit. Before insertion, the source and destination Y intervals
are separated by at least0.0017375946m under the admitted arithmetic profile,
establishing an actual candidate interpolation mismatch at that point rather than
only a loose upper bound. The current candidate also admits complete paired-motion
preparation on the small near-zero interval; this is not a replay of revision494.
All work remains charged (42,766units), and no complete geometry scan or exported
file was produced. Two preceding script-only bootstrap failures reached no vertex
query; their logs remain distinct. Stop investigating the resolved2s point.
Decision at11:27, before the12:03 checkpoint: after a failed parent window,
prefer the nearest existing native output key as the split/probe. This targets
repeated dyadic windows crossing non-dyadic candidate chords. Keep whole-parent
acceptance, original singleton refusal, complete inclusive coverage, cancellation
and the persistent work cap. Four scoped files are prepared for independent review,
one focused batch and one changed-candidate Reporter preparation; no export is
accepted yet. Source-only caches and arbitrary budget increases are not pursued.
Result: `TestOutput/deadline-platform-20261024/reporter-point-reduced-r3.stdout.log`.

**October24 at11:40:** Shared`44deb32a` implements that key-aligned traversal.
Locked Fast build passes51.86s (16warnings/0errors). Initial40cases:38pass;
the two new two-node fixture cases omitted their second direct-layout node.
Only that fixture was fixed; Tests-only rebuild16.32s (4warnings/0errors) and
both failed cases pass. All40distinct cases pass; unchanged38 retained. Independent
review and scoped diff checks pass. One original Reporter preparation still refuses
at the unchanged1,048,576 work cap, now3attempts/revision84 (previous12/494).
Refinement work falls185,156 to26,964 and phase preparation52,290 to11,571;
geometry work is749,466 on the failing traversal. The terminal callback evaluates
[1.0430814e-9,1.0927519e-9]seconds with no pending native keys. First historical
point refusal is now0.0008333334seconds/revision0/vertex469, position bound
0.0012221454503756016m; it is not automatically the terminal failure's cause.
No file was saved or consumer pin moved. Logs: reporter-first-refusal-r2.*.
**October24 at11:59, decision before12:03:** the one reduced fresh-revision0 query
passes that exact tiny interval across all1,395vertices: maximum position
0.00046808101638522214m, normal0.0006051794566897602degrees,28,326work items.
No refinement, complete traversal or saved output was performed. The old
revision84 is not reconstructable from its first-failure receipt: revision counts
replaced curves, not timestamps, and the complete key batches were not retained.
Thus a blanket near-zero normal/position floor is not established. Logs:
reporter-tiny-interval-r1.*. Stop that experiment; no guessed revision84 replay.
The changed approach is now a bounded source investigation of native-key refinement
stability and preservation of existing endpoint values. The first documented
revision0 request at0.0008333334s may support a separately labelled single-insertion
experiment if a source finding warrants it. No unchanged full conversion, new
cache project or tolerance/work-limit increase is queued.

1. **M2 builds/shell (Foundation integrator):** AWE `e48878a3`, NMT
   `8b569bcf` and OTV `a7aee6f4` retain accepted locked Fast Linux source builds,
   help and named CLI checks from the October 24 batch. AWE's five archive checks
   include four exact synthetic originals; OTV emits capabilities JSON; NMT's
   three animation-inspection commands use authored fixtures, not real-game
   fidelity evidence. AWE/OTV import their own pinned Shared build policy, so
   Windows-generated obj files no longer enter Linux portable compilation.
   Their affected Windows builds pass. These are source-built CLI results, not
   published-binary acceptance. SDK10.0.401 was installed in the existing Linux
   cache with SHA-512 verification; its download archive was removed.
   BMT's October 24 01:36 Linux run compiled dependencies but could not complete
   the main compiler in the existing 2 GiB VM. WSL control timed out at 01:56;
   only Ubuntu was terminated at 01:57. Logs remain under
   `TestOutput/deadline-platform-20261024`; no main-build/help/LIP-command pass
   follows. The explicitly scheduled04:10 retry on BMT`ebe0165c9` with a1.5GiB
   per-process managed-heap cap, conservative collection and serial compilation
   failed in the main compiler with out-of-memory after3m22.99s (5warnings/1error).
   Help and literal-LIP execution did not run. Ubuntu has stopped; no global VM
   setting changed. The next coherent BMT candidate needs an explicitly scheduled
   capacity adjustment or a separate adequate Linux runner, not another identical
   retry. This remains a platform acceptance gap, not a Windows source failure.
   The03:51 explicitly scheduled batch qualifies current AWEf9079a2/Sharedc21e3776
   Linux source/help (2m09.69s,59warnings/0errors). NMT5e2a2fb8 first exhausted
   its1GiB per-process managed cap after1m48.83s. A targeted retry with1.5GiB
   per-process cap in the unchanged2GiB VM passed source build/help2m03.11s,
   5warnings/0errors. No successful AWE rebuild was repeated. The owned Ubuntu
   instance is retired. A later BMT retry must use this observed capacity result
   rather than blindly repeat the known-insufficient1GiB compiler cap.
   Full/publishing remains held for the existing Sonar workflow-terms decision.
   Shell/localization interaction acceptance waits for desktop availability.
2. **M5 full-actor dialogue (Foundation):** FO3/FNV INFO/speaker/original LIP,
   complete actor/equipment preparation and audio-position-driven native facial
   integration remain committed at `23e346319`. The existing tests and real Boone
   preparation retain their scope; actual synchronized native playback,
   replacement and shutdown acceptance remain open. Nonzero head channels30-32
   are explicitly unsupported until the actual consuming-node/base-animation
   composition is established. The bounded engine review proved channel scaling
   and Euler math but not that binding; do not resume an unbounded search or add
   guessed transforms. This requirement remains due by November7.
   Skyrim selected INFO/FUZ audio (`89040db5d`) and independently verified
   original LIP decoding (`8e79af2df`,24 cases) are committed. Original TESV
   profile/clock evidence is recorded in the format documentation (`b7f86c281`).
   Actor-source checkpoint `39556ea72` preserves ordered HDPT/RACE references,
   authored skeleton/skin/outfit and source provenance, while refusing unresolved
   composition. All62 distinct affected cases pass:60 initial passes plus two
   corrected test-only retries. Portable/Tests3m23s,37 warnings/0errors;
   Windows4m53s,39/0. The fixed original Lydia witness is NPC000A2C8E,
   female Nord00013746, weight100, voice00013ADD, skin00000D64 and outfit000FF7E9
   in Skyrim.esm SHA256 `bc84992ac392672ae38dfa400307baef1e5c84d7c19aea3a7caf552916a5b6ed`.
   Generic Skyrim semantic actor inspection remains a separate open gap; raw
   source-record verification does not close it.
   **Delivered October24:** `bedc8b99c` completes the original Skyrim viewer's
   actor-composition and skin-rendering implementation: effective-sex fallback,
   authored weight endpoint/companion, TXST/QNAM interpretation, occupied-model
   and partition visibility, rigid SHIELD placement, model-space normals and the
   original directional-subsurface formula. All66 distinct selected cases pass:
   the first run passed64; two fixture/oracle mistakes were corrected and only
   those two rerun (13.055seconds). Actual Lydia complete-actor preparation,
   retained Boone preparation and real shader compilation pass. The portable
   runtime compiled during the corrected batch; final Tests-only build1m41s,
   29warnings/0errors, Windows5m16s,39/0. No locked-copy warnings were found;
   the test runtime matches the portable producer. Earlier failed builds/test
   results remain preserved in `TestOutput/deadline-platform-20261024`.
   Actual native visual parity remains open. The existing windowless NPC sprite
   renderer rejects original Skyrim and is not this viewer's reference pipeline;
   do not use it as substitute evidence or create another capture framework.
   **Delivered October24 at03:36:** `51961cec9` binds original Skyrim HDPT
   expression TRI deltas to retained baked FaceGen geometry, preserving body,
   equipment and no-weapon policy. Selected and standalone owner namespaces are
   distinguished explicitly; ambiguous/clamped/unavailable owners are refused.
   All26 distinct cases pass:20 affected synthetic cases plus actual Lydia after
   fixing that namespace defect, and five retained FO3/FNV/shape cases. The
   corrected21-case run takes9.823seconds. Locked Fast Tests/portable and Windows
   builds pass; Windows4m49.22seconds,39warnings/0errors. The test runtime matches
   the producer, no MSB3026, and all three inherited files remain byte-exact.
   **Delivered October24 at04:10:** `ebe0165c9` adds the original-Skyrim clock
   policy and same-FUZ audio/LIP ownership in nine source/test paths plus the
   format guide. Independent source/WinUI lifetime review is clear. All54 cases
   pass0.445s, including retained Fallout schedule/cursor/playback regressions.
   Locked Fast portable/Tests3m36.58s (37warnings/0errors) and Windows4m59.54s
   (39/0) pass; the runtime matches its producer, noMSB3026, inherited three
   files and Shared pin unchanged. The same-source Linux compiler then exhausted
   its1.5GiB managed-heap cap in the unchanged2GiB VM after3m22.99s; help/LIP
   execution did not run. Source hold is released for the remaining HDPT slice.
   The exact EDID-to-baked-shape association is now proved from the original
   executable and recorded in the existing speech trace. Next implementation
   binds authored HDPT carriers by that identity without invented Fallout roles.
   Head channels30-32 remain unsupported until the actual skeleton binding is
   proved. Keep live speech closed until all required active carriers qualify.
   **Delivered October24 at09:43:** `ce89e6d15` commits27 owned BMT paths: exact
   reachable baked-child EDIDs, every declared role-1 carrier, part-identity
   rather than enum-only lookup, bounded shared source bytes, and selected
   INFO/FUZ/NPC voice ownership. The complete timeline refuses nonzero
   unsupported tracks before attachment. Portable production compiled in the
   first3m39.21s batch, which stopped on one missing test namespace; that import
   alone was repaired. Tests-only rebuild1m47.04s (29warnings/0errors) and all82
   distinct cases pass22.072s, including actual Lydia/Boone preparation. The
   full affected Windows graph passes5m21.36s (39warnings/0errors). Final scoped
   WinUI review corrected two stale messages and the empty-FUZ message; that
   Windows-only build passes5m23.92s (36warnings/0errors). No portable tests were
   repeated for those resource-only corrections. All three inherited files and
   the exact Shared pin remain unchanged. Conditional original-Skyrim speech
   preparation now admits only a matching authored voice and fully supported
   timeline/carrier set; this is not native playback or listening acceptance.
   Native playback/listening, SSE parity and audio alignment/XWMA remain open.
   **Delivered October24 at11:00:** `23463af76` preserves the observed original
   CK table/caption/row/cell geometry, spans and inert styled runs in the native
   DialogueViews control, with bounded parsing and stale picker/load/reference
   guards. An original MIT-author sidecar, folder/ZIP ownership, cancellation,
   malformed spans and retained reader cases pass27 distinct cases in3.689s.
   Locked Fast Tests/portable4m50.37s (86warnings/0errors) pass. Windows first
   caught a missing FontWeights namespace; the GUI-only import repair passes
   Windows4m57.92s (36warnings/0errors), without rerunning unchanged portable tests.
   Post-build WinUI/source review passed; authored diagram colors/layout remain
   source data. Exact legacy styling and actual native visual acceptance stay open.
   `2dad011ba` separately records proved TESV head attachment/model-space pose math;
   active controller head-index initialization remains unproved and refused.
   Delivered October24 at11:38, BMT`33aa0c79b`: original Skyrim schema actor details without mesh archives,
   through the existing NpcProfile/schema and exact winner-source mapping. Selected
   reads are canceled/drained before source retirement; authored inventory retains
   signed counts and unknowns. Portable/Tests build passes3m39.99s (37warnings/0errors).
   Initial59cases:58pass; one header-only test used a bare record where the scanner
   requires a TES4 plugin header. Only that fixture was repaired; Tests-only rebuild
   passes1m44s (24warnings/0errors), and the repaired case passes. All59distinct
   cases therefore pass; the unchanged58 were not rerun. Windows passes5m40.98s
   (39warnings/0errors), with no locked-copy warnings. Post-build scoped WinUI
   review passes; existing profile-label localization remains M2. The exact Shared
   pin and three inherited files stay unchanged. Existing Fallout generation
   remains covered by the42 passing prior cases. Skyrim runtime inheritance,
   runtime-calculated statistics/seeded generation and native interaction remain unaccepted.
   **October24 at11:59:** BMT`cbc462fcc` corrects the exact generated NPC_/DNAM
   framing to retain both18-byte skill arrays and its typed health/magicka/stamina,
   model-distance and geared-weapon tail. Changed/foreign schemas are untouched;
   truncated fields stay absent. The pinned local xEdit declaration and original
   Lydia bytes independently establish the52-byte layout and H/M/S158/50/67.
   All44selected cases pass, including actual Lydia and big-endian/truncated cases,
   with no skips. Locked Fast portable/Tests3m56.11s (37warnings/0errors), Windows
   5m22.98s (39warnings/0errors); scoped post-build review passes. Seven owned paths
   committed, exact Shared pin and inherited files preserved. Logs:
   bmt-skyrim-dnam-batch-r1.* and bmt-skyrim-dnam-r1.*. This is authored parsing,
   not inherited/runtime statistics or GUI acceptance.
   Next coherent M5 slice is source-bound nested Skyrim inventory inspection:
   lazy referenced LVLI/COED/global records, order/duplicates/counts/levels and
   exact winning-source provenance, bounded cycles/rows and honest missing or
   malformed entries. Reuse existing models/UI without applying Fallout template
   rules, multiplying/selecting candidates or enabling seeded generation.
3. **M6 quality/licensing:** Shared's three-file PS2 replacement is adopted by NMT
   at `6167922e` with the exact `3f7611bb` pin and all 59 affected PS2 cases passing.
   The separate NMT eight-map/992-entry hardware-address review is recorded in
   `be741def`; arbitrary-base final XOR and imported obligations remain open.
   Existing Full diagnostics have now been assessed without recompiling. NMT has
   38 unique IL2026 sites in 17 files (compiler summaries print each twice),
   including six sites in three animation JSON sidecar exporters. Its portable
   CLI enables trimming. Fixed DTO metadata is now committed at `8b569bcf` for
   those three exporters, addressing six sites without changing DTOs or JSON
   policies. All 13 selected cases/11 methods pass, including three complete
   independent literal schemas and nonfinite-value rejection. Locked Fast
   Tests/portable:2m09s,12 warnings/0 errors; Windows:3m20s,17/0. The first compile
   failed on duplicate source-generator hint names; distinct context identifiers
   repaired that concrete defect, and only NMT's failed/unstarted batch resumed.
   Actual trimmed CLI execution remains required; it is not inferred from Fast.
   No trimmed-output failure is claimed before execution. The demonstrated KVAG
   lost-token call is repaired at `b4516227`; existing 10 focused KVAG cases pass.
   This is source-verified token forwarding, not a new deterministic mid-call
   cancellation witness.
   BMT's older cycle-30 Full report has 4,032 warnings; recent speech builds use
   Fast analysis and do not replace that baseline. AWE, NMT and OTV retain their
   recorded Full findings; no zero-warning whole-program claim follows.
   The current 83-project/114-reference graph is declaration-only, not MSBuild-
   evaluated; the 18-method callable register is not all-authored-code coverage.
   Exact Sonar workflow terms still need disposition; no substitute-analyzer
   equivalence is assumed. A bounded replacement review identifies the existing
   Microsoft/Roslynator stack as the smallest candidate, with explicit CA1849,
   CA1062, CA2000, CA2213 and CA1508 assessment needed beyond Recommended.
   Regex timeout, retained-field cancellation, exact-float/loop correctness,
   cognitive/style and assertion-free-test coverage still require a disposition
   and discriminating checks. No replacement or Full pass is credited from that
   source-only comparison. ImageSharp stays at the owner's requested version.
   Shared `38c0df66` records exact Microsoft package obligations. Existing AWE
   output already carries SDK2.4 license/NOTICE and ML2.1.74 license/ThirdPartyNotices;
   BMT/NMT/OTV outputs lacked all four. NMT `0a26be98` and OTV `60479e7` now include
   byte-exact package texts with the existing Windows copy/output/publish pattern.
   NMT actual Windows delivery now matches all four files byte-for-byte. OTV's
   actual delivery waits for its next integrated candidate. BMT's equivalent
   change is committed at `f69138046`; all four files match the actual Windows
   output byte-for-byte. NMT `e6406acd` replaces eight recorded IL2026 sites in
   four N64 inspection exporters. All12 existing clean-oracle cases pass; locked
   Fast Tests/portable2m04s (12warnings/0errors), Windows3m19s (17/0), no locked
   copy warnings. The initial runner rejected report flags before executing tests;
   only the invocation was corrected and existing binaries reused. Trimmed
   publication remains open. Six legacy inspection serializers are now committed
   at`952015f3`, with generated metadata and unchanged DTO/JSON/parser policies.
   Eight original-oracle cases plus two new boxed-TRG regressions pass:10total,
   zero skips. Locked Fast Tests/portable2m13.53s (12warnings/0errors) and
   Windows3m13.76s (17/0) pass;204 inherited entries remain untouched.
   Model manifest/GLB metadata is now committed at`72081a77`: three production
   paths, three new literal tests and one test-local anonymous-fixture options
   repair. All nine selected cases pass in3.192seconds, including actual ZIP and
   GLB outputs, boxed metadata, raw registers and null/number policies. Locked
   Fast Tests/portable2m09.37s (12warnings/0errors) and Windows3m13.59s (17/0)
   pass with no locked-copy warnings; test/runtime producer bytes match. The204
   inherited entries were preserved byte-exact and remain unqualified. Actual
   trimmed publication is still required; generated metadata and Fast builds do
   not close that gate.
   The final two recorded IL2026 sites are addressed by DOM overload selection
   at NMT`5e2a2fb8`. Locked Fast Tests/portable passes2m05.87s,12warnings/0errors;
   the saved GLB/Blender mip-identity case passes0.794s. The first test selection
   matched zero cases; only the corrected selection reran on those same binaries.
   All204 inherited entries remain byte-exact. All38 recorded source sites are
   now addressed; actual Full/trimmed publication remains unqualified. Its two
   casts receive Windows regression in the coherent notice-delivery batch below.
   **Delivered October24 at04:40:** NMT`10f0ac03` includes Pfim0.11.2's exact
   MIT notice beside both CLI and GUI outputs, with single-file publication
   metadata preserving it externally. Locked Fast portable58.34s (4warnings/0errors)
   and Windows3m19.41s (17/0) pass; both output notice hashes equal the source
   `93ad2777cde2b38196c3291a375084154c99cb97ddfd95237a28d764397bd671`.
   The Windows build also qualifies the pending two DOM casts. All204 inherited
   entries and the Shared pin remain unchanged. Actual publication stays open.
   OTV's analogous MeltySynth2.4.1 gap is source-prepared: verbatim1392-byte MIT
   text, including all four attributions, and the same all-TFM delivery rule.
   Committed as OTV`e29ae1c8`: locked Fast portable6.73s (3warnings/0errors)
   and Windows40.91s (9/0) pass; both copied license files match SHA256
   `a6e36a00aa2163aa2468f183c9c7c8f32f024d76850a4241803a8c47c3eba737`.
   Four inherited entries and the exact Shared pin remain unchanged; publication
   acceptance stays open.
   **Win2D source replacement, October24 at10:35:** the adopted signed1.4.0
   package's binary terms remain open. Official public source commit
   `25680382dd2136779e10ea6084f0c5ba437ae288` distinguishes signed prebuilt
   agreement from local MIT-source builds; signed build57e06e2c is not publicly
   available. One source tree (1,174files/9,732,992bytes) was Git-blob-verified;
   its download archive was removed. The owner approved tool installation.
   The initial UWP.VC bundle unnecessarily included ARM components; applications
   and this replacement remain x64 only. Installation completed09:48 and the
   narrow x86/x64 VC14.44 component completed10:04:41; no reboot was required.
   The proven r4 recipe uses VC14.44.35207 with installed v145UWP adapters and
   SDK26100, preserving native17763. No vendor-source compatibility rewrite or
   platform reduction was needed. Projection restore/build isolates ancestor
   central-package policy and retains original upstream dependencies.
   Native DLL1,723,904bytes SHA256a10bc76d532499b83c5c52c109cfb6941cc44ef282bd42baa3e436a4464ee4cf;
   managed Interop1,183,232bytes SHA256e22d92beb727d4447e955187b9955b2c520b8ba5ddece46e1ca847b70e19079a;
   WinMD272,384bytes SHA2560f980d0c9d9efa63de26b9b3d4871953cc03cabdf9b24d8bd371b0d5b3b00ec4.
   Native PE is AMD64 with the required WinRT activation entry points.
   The existing ControlGallery now has an explicit headless route before any
   Window construction, reusing its bounded sampling and upload-ownership checks.
   One locked Fast build passes3m03.13s (79warnings/0errors). With the source
   WinMD and the two exact source DLLs, all19 actual offscreen rendering/upload
   checks pass, with completion and native-resource retirement. Both generated
   gallery DLLs were restored afterward from the existing package; NuGet caches,
   application outputs and runtime dependency graphs were not changed. This
   establishes source-build/runtime feasibility, not full application acceptance.
   `e74aaba1` commits the five durable source build/package recipe, projection
   adapter and provenance/notice files under `third_party/Win2D`. Owned recipe
   code is0BSD; original MIT and dependency obligations stay separate. Prepare
   produced only the local version1.4.0-multitool.source.x64.20261024.2 nuspec and
   manifest of19 verified inputs, without payload copies. The explicit r4
   retrospective binding reuses qualified binaries and reconstructs the exact
   source Git tree; the promoted build wrapper itself has not been executed.
   Local package execution approval is pending under the owner's separate-package
   rule. No nupkg, upload, feed/cache change or consumer adoption occurred.
   `f85e5f6b` adds an offline packaging fallback using the installed .NET10.0.401
   SDK PackTask; PowerShell/XML parsing and independent source review pass.
   No new tool download is needed; the package task has not been executed.
   `7fad9298` adds the pinned source-acquisition entrypoint and separate instructions
   for a fresh checkout. Source review and PowerShell parsing pass; it is unexecuted
   and does not establish clean-checkout qualification. No duplicate source was
   downloaded. The19 previously prepared package input files remain byte-exact;
   existing package approval/version/preparation remain unchanged.
   Next is approved local packaging, archive inspection and deliberate consumer
   qualification. Source acquisition on a clean checkout and final release
   obligations remain open. Bounded inputs/results remain under
   `TestOutput/deadline-win2d-source-20261024`.


Historical qualification details remain in the ordinary logs/XML under
`TestOutput/deadline-platform-20261024`, BMT `TestOutput/deadline-speech-20261023`,
NMT `TestOutput/deadline-gbc-20261023`, and Shared
`TestOutput/ps2-gs-hardware-mapping-20261023`. Earlier narratives are retained in
`git show 0278b803:WORKING-STATE.md`; the committed-source table and active rows
above supersede their old next-action statements. NuGet vulnerability-service
lookup failures remain explicit; successful locked builds are not fresh
vulnerability-audit clearance. No inherited corpus-oracle changes were accepted.

## Early deadline risks and decisions

- **Animation:** Reporter's latest reduced query bound is
  `0.0005241229090158421`, above unchanged `0.0005`; 436,094 source-work units,
  three attempts, signed-cut depths 6/2/6. Experiment `dfe092dc` produced no
  real-model improvement and was withdrawn in `25d33818`. Its binaries/results
  are historical experiment evidence, not qualification of restored source.
  The depth-2 Y predecessor capture at`765905fe` and exact offline box analysis
  rule out that rewrite; it gains no meaningful reduction. Fixed-point samples
  are comfortably within tolerance, but cannot certify the interval. The next
  raw-input enumeration hypothesis is also closed by its actual cardinalities.
  A tighter relational proof remains a deadline risk; independent animated
  Blender qualification is independently blocked by the persistent1,048,576 work
  cap. Key-aligned refinement reduces attempts12 to3; complete geometry windows
  still subdivide to nanosecond intervals. The current assessment isolates that
  bound failure and does not repeat a complete conversion unchanged.
  Use four-hour decisions/eight-hour approach-change limits. GLB and Blender
  remain independent; complete clips and bounded losses remain mandatory.
- **Domain integration:** existing LIP/TRI/clock/rig primitives do not equal a
  finished immersive viewer. FO3/FNV, Skyrim wiring and required production
  adapter parity are real remaining feature work. The October 25 assessment
  must estimate these from concrete dependencies, not historical feature counts.
- **Licensing:** Shared's current three PS2 kernels are authored hardware-address
  replacements, with donor history retained and scoped 0BSD disposition in the
  notices. Older consumer pins still contain the historical implementation and
  need qualified adoption. NMT now adopts the authored replacements; its separate
  eight-map/992-entry review is recorded with the arbitrary-base XOR/provenance
  limits intact. Obtain
  applicable permission or replace remaining affected implementation with parity;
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

## October 24 working checkpoint

**1/6 milestones closed; five remain.** M1 accepted October24 after source/pin/
requirement reconciliation and original-oracle qualification. Delivered since
that closure: original Skyrim LIP decoding, actor sources, complete-actor/skin
rendering (`bedc8b99c`), baked expression binding (`51961cec9`), and original-clock/
same-FUZ integration (`ebe0165c9`); NMT generated
metadata for animation, N64, legacy and model export; Microsoft package notices;
and AWE/OTV pinned build-policy imports. AWE/NMT/OTV locked Linux source builds
and named CLI checks passed at their recorded checkpoints. BMT Linux remains
open after its explicit1.5GiB compiler-cap retry failed. Detailed acceptance stays scoped in the
source table and active rows; these deliveries do not close M2-M6.

The current two features are M4 real animated-export qualification and M5
semantic actor inspection after the committed DialogueViews table slice. The M6
track is the Win2D source replacement and required dependency disposition.
Shared's complete-motion synthetic proof passes; AWE's latest real Reporter retry
still failed before writing. The first2s point was reduced successfully, but the
remaining tiny interval passes on the fresh candidate. M4 now investigates
refinement-candidate stability; no unchanged consumer retry is queued.
BMT speech/HDPT/baked binding work retains its recorded acceptance. Nonzero head
motion remains blocked on proving the controller's selected skeleton index,
not its Euler scaling or NIF coordinate convention. An authentic author-supplied
Creation Kit table fixture supports the committed27-case layout batch; exact style
and native presentation acceptance remain open. The original Win2D source builds
native x64 and the managed projection and passes19 actual offscreen checks;
its durable recipe is committed, with local packaging approval pending and
consumer qualification open. No platform support change
or public operation has occurred.

November1 remains an aggressive target, not a reliable forecast. Reporter proof
limits, remaining actor/native bindings, licensing disposition and final platform/
GUI acceptance threaten it; none is waived. November14 remains the hard deadline.
All activity here is implementation, source review and bounded compilation/tests;
no memory-admission wait is recorded for the completed batches. Historical labor
hours are not inferred from elapsed session time. Saved feedback and existing
visual/audio/video evidence remain intact; no new live-playback acceptance is
claimed by these source and portable checks.

## October 23 working-day checkpoint

**Milestones closed: 0/6. Delivered: NMT palette integration, five source-reconciliation
checkpoints, BMT speech runtime and selected-dialogue/full-actor facial integration,
and the Shared PS2 replacement.**
NMT PSX palette integration committed `57cff391` using
34 passing cases and the completed three-build batch; release README guard
committed `f266b369` after 50 local Git-only tests (147 seconds); inherited locator
tools committed `76280c15`; OTV corpus guidance/output exclusion committed
`ca0a5df`; eleven test locator hunks committed `5f6dfd27`, preserving the original
independent assertions and all working-file bytes. Those five checkpoints reused
their existing evidence without additional SDK or GUI runs. NMT's nine-file GBC
test/golden reconciliation `2e020527` then passed the single build and 30-case batch
above, preserving all prior texture entries and the other 204 dirty paths. BMT speech runtime
committed `7174b03fe` after 46 tests; Shared PS2 replacement committed `3f7611bb`
after 30 tests. BMT selected-dialogue/full-actor facial integration committed
`23e346319` after the 67-case composition and portable/Windows builds above. These are
partial deliveries, not completed milestones. All remaining inherited entries,
root README bytes and OTV output files were preserved. The
finite backlog and deadline record replace the previous microcomponent
current-status table; history remains in Git.

Remaining: M1 inherited-source dispositions; consolidated application acceptance;
M4/M5 fidelity/domain features; required quality/licensing and Windows/Linux
closure. Remaining NMT oracle changes are explicitly preserve-only: PG package
coverage drops 76 to 63, P8 88 to 52; MIDI locations drop 954 to 678 despite the
same 51 distinct streams; one audio PCM regression and exact CAS/WGT/QB/PRE/COL
checks were removed. These are separate corpus-policy changes, not Shared
adoption, and are not staged or credited. The next NMT integrated candidate must
retain independent HEAD coverage or record an explicit corpus-baseline decision.
Active effort was implementation, bounded review, reconciliation and the recorded
compiler/tests; there was no memory-admission wait. Exact historical labor hours
are not reconstructed from elapsed session time. Early risks are listed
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
