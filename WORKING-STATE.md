# Shared Foundation completion record

Updated October 25, 2026 (America/Chicago). **Target November 1; hard deadline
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
| 6. M3 BMT common journeys (M1.1, M3.5, TB6) | F | Partial / Integrated / Named | Accept Data/Records, Assets/Maps transitions, retained checks/selection, actual exports, replacement/shutdown and independent recovery. Preserve saves, reports, load order and cross-record navigation. The historical FM-versus-GM volume explanation was accepted Oct 21; do not reopen it as an unexplained defect. | Oct 28 / Oct 31 | Inherited / - | Current application acceptance, including matched-source music export/listening |
| 7. M3 OTV common journeys (M3.3-3.5, TB6) | F | Implemented / Integrated / Named | Accept hidden/recursive checks, category/group outputs and partial results, explicit SF2/DLS banks, bounded MIDI, cancellation/close, table layout and source-language identity. No unsupported 3D/map/video/actor destinations. | Oct 28 / Oct 31 | Inherited / - | Consolidated interaction; inherited inputs |
| 8. M3 browsers/thumbnails (M1.3, TB1-3) | F | Implemented / Partial / Named | Per supported browser, accept modes/search, focus/scroll/check retention, complete accessible metadata, artwork/poster identity and invalidation, bounded workers and 512 MiB per-app cache. | Oct 28 / Oct 31 | Inherited / - | Cross-consumer acceptance; do not rerun unchanged accepted paths |
| 9. M3 media correctness (M2.2, TB5, G-CUSTOM-VIDEO) | F | Partial / Integrated / Named | Timestamped custom-video playback already uses Shared's native clock; do not reopen the old timer migration. Verify named tracks, readiness/timestamps, seek/sync/listening, waveform interaction, retirement and remaining whole-payload buffering. Credit the accepted BMT FM-versus-GM explanation and existing GM calibration; qualify current exports against the matching arrangement/device. BMT FM playback/export is committed at3c64ae032 with183 passing cases, Full portable/Windows builds and an original83.34s application export; native/listening acceptance remains. Windows first; unsupported-codec refusal can fall back, I/O/malformed failures stay distinct. | Oct 28 / Oct 31 | Inherited / - | Listening/real-codec cases; FM native playback/listening remains open independently of the resolved volume report |
| 10. M3 operations/recovery (M1.2, M2.5-2.6, M3.5) | F | Partial / Integrated / Named | Close exact-original/ordering/partial/cancel parity, checked DDX conversion, DMP reconstruction/carving and named repacker/BSA oracle gates. Accept independent inputs and optional-packing terminal behavior without changing CLI contracts. | Oct 28 / Oct 31 | Inherited / - | Current disposition of historical repacker/BSA failures |
| 11. M4 NIF/SpeedTree (M2.1) | F | Partial / Partial / Named | Qualify required material/animation/skin strata and actual parity declines; deliberately admit production callers through existing neutral contracts. Retire compatibility only after parity. | Oct 30 / Nov 7 | Inherited / - | S4 passes150 inspected/133 compared and validated; narrow Oblivion explicit-GUI integration committed at4d088fd45 with focused and Windows checks passed; native interaction and remaining family/skin/material strata stay open |
| 12. M4 Shadowkey/Oblivion PSP (M2.1, G-CLASSIC-MAPS) | F | Partial / Partial / Named | Complete required export/adoption coverage and rendering parity, including documented lighting/blend/sky approximations. PSP geometry/world/placement/texture reading already exists. | Oct 30 / Nov 7 | Inherited / - | Current independent export and rendering acceptance |
| 13. M4 Granny/animated conversion (M2.1) | F | Partial / Partial / Named | Preserve complete clips, geometry/skin/material semantics; qualify real GLB and Blender independently against unchanged bounds and work limits. Consolidate existing adapters without replacing them with placeholders. | Oct 30 / Nov 7 | Inherited / - | Reporter GLB bound above tolerance; Blender persistent proof-work cap; changed proof approach required |
| 14. M4 native scenes/maps/inspection (M2.1, G-NATIVE-FIDELITY) | F | Partial / Partial / Named | Close required game rendering, programmable shaders, streaming/visibility/collision, camera, picking/source reveal, focus continuity and capture/replacement parity. BMT rendering and AWE visual design remain references. | Oct 30 / Nov 7 | Inherited / - | Game-specific parity and consumer interaction |
| 15. M4 portraits (TB4, M4.3) | F | Partial / Partial / Named | Resolve full-actor idle composition, including equipment, before a head-and-shoulders crop; finish cache identity and gallery acceptance. Actors face right, gaze toward viewer only where controls are verified; props isometric front bottom-left. A head-only render or facing check does not close this requirement. | Oct 30 / Nov 7 | Inherited / - | Remaining verified actor profiles and bindings |
| 16. M5 records/actors/inventory (M4.3) | F | Partial / Integrated / Named | Accept authored/inherited/leveled provenance, winning source, repeatable seeded generation, consistent statistics/equipment/preview and reference navigation. Preserve honest unknown standalone provenance. | Oct 30 / Nov 7 | Inherited / - | Native Skyrim names unreadable and HousecarlWhiterun model loading failed Oct25; authored statistics and level20/seed1 inventory/provenance displayed; repeatability and full domain acceptance open |
| 17. M5 voice bindings/export (M4.4-4.5) | F | Partial / Integrated / Named | Accept original named FO3/FNV/AWE bindings, missing/ambiguous matches, originals/export and source replacement. Complete required recorded bindings; no speculative game-layout expansion. | Oct 30 / Nov 7 | Inherited / - | Named binding and export acceptance |
| 18. M5 FO3/FNV immersion (M5.1, G-DIALOGUE) | F | Partial / Partial / Named | Selected INFO/speaker/original LIP and full-actor native facial integration committed at 23e346319; 66 synthetic cases plus real FNV Boone preparation pass. Portable/Tests and Windows Fast builds pass. Accept actual face/body/audio playback, pause/seek/reset, player/source replacement and retirement; finish verified head/gesture semantics. | Oct 30 / Nov 7 | Oct 23 / - | Head channels 30-32 remain raw/unapplied: matched Xenon FNV target/product and INI/Euler semantics proved at2bbdc19ed/cb33b11f7; corresponding PC plaintext witness is missing, so production head integration remains open; native/GUI/listening and FO3 real-actor acceptance open |
| 19. M5 Skyrim FUZ/animation (M5.2) | F | Partial / Partial / Named | Selected INFO/FUZ audio at 89040db5d and verified original-Skyrim LIP decoding at 8e79af2df are committed. Decoder passes 24 cases, including independent original voice-file samples, plus locked Fast portable/Tests and Windows builds. Clock/same-FUZ integration at ebe0165c9 passes54 cases and portable/Windows builds. Authored HDPT carriers and conditional matching-voice preparation at ce89e6d15 pass82 cases and portable/Windows builds; complete codec/native playback and replacement acceptance. Baked face binding at51961cec9 passes26 distinct cases and portable/Windows builds. | Oct 30 / Nov 7 | Oct 24 / - | Actor preparation, actual audio alignment/XWMA/listening and SSE parity remain unaccepted |
| 20. M5 DialogueViews (M5.3) | F | Partial / Integrated / Named | Authored table/cell geometry, spans, text, source cancellation and stale publication guards at23463af76 pass27 cases, including an original MIT-authored CK sidecar and folder/ZIP replacement. Portable and Windows builds pass. Strikeout inheritance/native decoration at36244e964 passes29 table cases within36 total affected cases and Full portable/Windows builds. Authored link ARGB at936d62dce passes22cases and portable/Windows builds, including original green/black links. Explicit shape fills and stable authored stacking at96a9b5616 pass53cases and portable/Windows builds. Shape outline/text colors at74f73b310 pass95cases/27methods, Full portable/Tests, Windows publish and original published CLI. Authored label text/color at d33783d60 passes18cases/13methods and affected portable/Windows builds. Accept native presentation and remaining exact legacy styling/layout. | Oct 30 / Nov 7 | Oct 24 / - | Native visual acceptance and retained unsupported style flags |
| 21. M6 diagnostics/layering/duplicates (M2.3-2.4, M6.4, M6.6) | F-Q | Partial / Partial / Named | Refresh actionable diagnostics and allowed crossings, repair defects, apply authored type/partial rules, remove superseded copies after parity. Incremental zero-warning builds do not clear historical debt. | Nov 1 / Nov 12 | Inherited / - | Replacement policy ca98182f and distribution fix3afc12f0 pass144 fixture checks; canonical Full baselines remain. Six-file checkpoint5263a466 passes Full targets and8focused cases; broader consumer integration and diagnostic remediation remain open |
| 22. M6 documentation/callables/graphs/performance (M6.1-3, M6.5) | F-Q | Partial / Partial / Named | Finish current authored-method/XML documentation and cost reviews, evaluated dependency/call graphs with exclusions, and required measured bottlenecks using correctness-preserving baselines. | Nov 1 / Nov 12 | Inherited / - | Scope of unreviewed authored code; avoid unrelated optimizations |
| 23. M6 ownership/distribution (M6.7) | F-Q | Partial / Partial / Named | Three authored Shared PS2 kernels at 3f7611bb pass 30 cases and NMT adoption passes 59 affected cases. NMT eight-map hardware review is recorded at be741def with bounded conclusions; historical donor notices remain. Resolve remaining dependency/distribution terms and verify actual released payload obligations. | Nov 1 / Nov 12 | Oct 23 / - | Remaining imported/provenance boundaries and exact binary/package distribution disposition |
| 24. M6 final platform/release readiness (R1-3, TB6) | F | Partial / Partial / Named | Current locked Windows publishes/startup plus scheduled Linux source builds and published CLI execution; all applicable app acceptance, package identity, notices and delivery docs. Prepare publication separately. | Nov 1 / Nov 14 | Inherited / - | Earlier gates; public visibility/push remains owner-controlled, macOS excluded |

## Current committed sources and preserved work

| Repository | Main checkpoint | Exact recorded Shared pin | State / evidence boundary |
| --- | --- | --- | --- |
| Shared | `51f0b9f0c0a3da38cbe0de55990915593545dcee` (scene JSON/ownership quality; exact unit-weight proof8ac5a852; qualified consumer pin `ac858b2a`; 33 scene ownership dispositions; static pixels `fd3c9f1d`; capture ownership `cd0c3455`; committed-app Linux capture `6f0df4d9`; quality `5263a466`; distribution guard `3afc12f0`; Linux tooling `7cad7dd6`; runtime `2c9e3e7a`; memory `870e1233`; analyzer replacement `ca98182f`) | Canonical repository | Five inherited dirty paths below preserved. Static image integration passes139cases/71methods, Full Media.Tests2m06.92s and ControlGallery5m17.52s. Exact native image DLL/notice match the restored15.0.0 package. Earlier PS2, Full solution and Selection acceptance retain their recorded sources. Consumer adoption, remaining image compatibility APIs, distribution terms and diagnostic remediation stay open. |
| AWE | `3f819dfd87a70049df6a0a900e810a773f09b534` (image adoption; Win2D/memory `92c475bd`; analyzer `88a20171`) | `ac858b2a4ffb9e8d4211984edb5dd4f56559535f` | Current image adoption passes Fast portable54.84s,Tests20.92s,Windows3m30.16s and9cases/3methods with zero skips; exact native assets/notices verified. Three paths committed; checkout clean. Prior locked Full portable/Tests6m14.62s (16,048warnings/0errors), Windows5m06.47s (7,850/0), and actual saved Blender fixture12.151s pass. Exact producer/output, two Win2D DLLs and seven notices verified. Four owned paths committed; checkout clean. Reporter animated conversion remains unqualified. All nine common destinations adopted; prior GUI/facing/waveform and older Linux checks retain recorded scope. Current GUI, publish and Linux acceptance remain open. |
| NMT | `c8059a68993f3708092c8fd52add08607f3e411e` (bounded badge/source-refresh repair; prior63131ead) (GBC/GS shared PNG exports; prior8f23bde5) (native image adoption; prior b24bb6ed) (PSS streaming/Win2D; analyzer `5283d463`; prior attribution `08c3fee3`) (MDEC attribution/delivery; runtime `10f0ac03`) (DOM `5e2a2fb8`) (manifest `72081a77`) (legacy metadata `952015f3`; N64 `e6406acd`; animation `8b569bcf`; original-source repair `b4516227`) | `51f0b9f0c0a3da38cbe0de55990915593545dcee` | Current bounded badge/source-refresh repair passes affected Windows build and original GBC native GUI checks described below. Native image adoption passes Fast portable4m14.38s,Tests2m20.35s,Windows6m59.38s,retirement-probe38.17s and11cases/4methods (zero skips). Exact native/managed images and notices match; four owned paths committed and204 inherited entries byte/status-preserved. Prior affected locked Fast portable/Tests3m39.50s, retirement-probe6m58.64s and Windows4m17.24s pass; all48 conversion/PSS cases pass, no skips. Exact current Windows/probe producers, both Win2D DLLs and seven notices verified. Earlier Full analyzer baseline retains its recorded source scope. Seven Explore panes and three tools adopted. Generated metadata: animation exporters13 cases/11 methods, four N64 exporters12 cases, six legacy inspection serializers10 cases, model manifest/GLB metadata9 cases. Earlier5e2a2fb8 Linux locked source build/help passes2m03.11s,5warnings/0errors after a process-cap retry; three earlier animation-inspection commands retain their scope. Prior b24bb6ed/3afc12f locked Fast Linux source build/help/original-pigeon export pass3m21.19s (13warnings/0errors), with exact committed source/feed checks. Current Full Windows-hosted Linux cross-publish and exact-committed Fast Linux source build/help (3m29.86s,54warnings/0errors), three native image cases, and published original-pigeon/BMP conversions pass. Native assets/notices match; source/lock and original-input hashes retained. Windows published/GUI and distribution terms remain open. Original-source/KVAG repair retains28 cases and original Nokia79/16/456/1463060 assertions. All204 inherited entries were byte-preserved through the seven-path commit. Restored oracle changes are not accepted. |
| BMT | `d33783d604fe6c3eadef141bfda5dbdbae8898aa` (authored shape outline/text; fills/stacking96a9b5616; link colors936d62dce; atomic BSA5cb436bca; archive spooling2e1b39dc1; image adoption4470ed54b; repacker cancellationb1bda31a8; qualified Oblivion NIF export4d088fd45; FM playback/export `3c64ae032`; prior Shared/DialogueViews adoption36244e964; FNV INI/Euler proof; target/product `2bbdc19ed`; direct-NPC templates `b3992036e`; generated inventory/outfit `5c6ff6545`; nested authored inventory `d0ce3eb47`; statistics `cbc462fcc`; actor details `33aa0c79b`; head proof `2dad011ba`; DialogueViews `23463af76`; authored speech `ce89e6d15`; clock `ebe0165c9`) (baked binding `51961cec9`; actor composition `bedc8b99c`; actor sources `39556ea72`; decoder `8e79af2df`) | `ac858b2a4ffb9e8d4211984edb5dd4f56559535f` | Currentd33783d60:18label cases/13methods and affected portable/Tests plus Windows pass. Native original Skyrim Actors exposed localized-name and model-loading defects; seeded inventory/provenance displayed. DialogueViews native acceptance remains open after picker cancellation. Prior74f73b310:95cases/27methods pass; Full portable/Tests and locked Windows publish plus actual published help/original DialogueViews JSON pass October25. Native GUI and distribution closure remain open. Authored shape fills/stable stacking pass Fast portable2m50.64s,Tests2m59.95s,Windows9m01.08s and53cases/16methods,zero skips; six paths committed, inherited guidance/pin preserved. Authored link colors pass Fast portable1m53.60s,Tests1m36.07s,Windows8m34.98s and22cases/8methods; five owned files committed, guidance/pin preserved. Image/spool Fast portable/Tests5m00.79s,Windows12m18.95s,EgtAnalyzer4m06.79s and75cases/48methods pass. Exact current image-native DLL/notice and producer copies match. Prior FM Full portable/Tests and main Windows pass;183 focused cases pass. Original83.34s FM export is available for listening review. Prior three companion builds retain their unchanged source/dependencies. Exact Win2D binaries/seven notices verified in built output. Mesh-independent authored Skyrim details at33aa0c79b pass59cases and portable/Windows builds; DNAM authored skills/statistics atcbc462fcc pass44cases including original Lydia and portable/Windows builds; nested source-bound inventory atd0ce3eb47 passes80cases and portable/Windows builds. Captured seeded inventory/default-outfit preview/export at5c6ff6545 passes114cases and portable/Windows builds; Direct-NPC Stats/Inventory inheritance at b3992036e passes133cases/92methods and locked Fast portable/Tests plus Windows builds; native acceptance remains open. Authored DialogueViews table geometry/source retirement at23463af76 passes27 cases and portable/Windows builds; exact legacy styling and native visual acceptance remain open. Original Skyrim complete-actor composition/skin rendering pass66 cases; baked expression binding passes26 distinct cases including actual Lydia and retained Boone. Original-clock and same-FUZ ownership at ebe0165c9 pass54cases and portable/Windows builds; Authored carriers and conditional selected-voice speech preparation at ce89e6d15 pass82 cases plus portable/Windows builds; native playback/listening remains open. Portable/Tests and Windows Fast builds pass; native visual acceptance remains open. Earlier decoder24, INFO/FUZ30, actor-source62 and FO3/FNV67 cases retain their recorded scopes. Four Microsoft package notices match actual Windows output; current Windows publication is qualified at74f73b310, while distribution/relink remains open. Inherited README.md, CLAUDE.md and untracked AGENTS.md preserved; qualified pin adoption committed. |
| OTV | `8e505074e45cfde686b06086bafa15cf1e3abd34` (indexed image export) (owned icon pixels/image adoption; prior cb766e5b) (policy build `60479e7a`) (policy `a7aee6f4`; runtime `4dccdefd`) | `ac858b2a4ffb9e8d4211984edb5dd4f56559535f` | Current8e505indexed-image checkpoint passes Full portable/Tests63cases49methods, locked Full Windows publish and published original521-resource scan on October25. Actual published GUI image/thumbnail, mono playback/half-seek, theme/localization, Data inspection, refresh and normal close pass their named checks; picker/export-dialog and consolidated acceptance remain open. Earlier image/icon adoption passes Fast portable50.68s,Tests12.22s,Windows1m49.54s,both CLI companion builds and31cases/14methods,zero skips. Eleven paths committed; four inherited files preserved. Current locked Full Windows publish and published help/capabilities/original521-resource scan pass23:32:18, with exact bundled natives/notices. Native GUI and distribution/relink acceptance remain open. Prior Full portable/Tests and Windows pass; all8 focused cases pass; actual Win2D binaries/seven notices match. Earlier Linux evidence retains its original source scope. Pinned Shared build policy is now imported; locked Fast Linux source build/help/capabilities pass (1m20s,54 warnings/0 errors), plus affected Windows build (1m43s,17/0). Seven supported common routes adopted. Bank fingerprint 12 cases/9 methods; final publication 20 cases/13 methods retain their recorded acceptance. Four inherited docs/tooling/release paths remain preserved. |

Pins are deliberate and need not all equal Shared HEAD. Each future bump belongs
to a coherent consumer adoption batch with affected checks, not a routine refresh.

Shared inherited dirty files: `INTER-SESSION.md`, `docs/bethesda-session-handoff.md`,
`docs/signed-cut-operands-20261021.md`,
`docs/validation/nmt-spu-source-streaming-20261018.json`, and
`docs/validation/signed-cut-operands-20261021.json`. Preserve peer mailbox sections
and these mixed/unrelated inputs. The two validation JSONs retain their inherited line-ending-only changes. The three
locks were deliberately included in ca98182f: only Sonar entries were removed, with
all other package graphs preserved; their inherited CRLF disposition is retained.
The five inherited paths remain excluded from foundation commits; four Win2D
locks were subsequently deliberately updated in `2c9e3e7a` with all unrelated
external dependency entries preserved.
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

**October 25, current integration batch (02:31 CDT):** M1 remains accepted;
M2-M6 remain open. Desktop testing is authorized while the owner is away.
Windows admission remains 4 GiB current commit headroom without a physical-RAM
veto. Heavy workloads remain serial; Linux receiver linking needs a narrow recipe
correction and the BMT actor batch is being prepared. No public operation is authorized.

- **M3 NMT repair closed:** `c8059a68993f3708092c8fd52add08607f3e411e` records exact Shared
  `51f0b9f0c0a3da38cbe0de55990915593545dcee` and source-query reset. The affected
  Fast Windows build passed in6m18.16s,87warnings/0errors. Actual original THPS2
  GBC GUI verified a visible bounded badge/full tooltip, native160x144 preview,
  query/selection across list-thumbnail changes, and Refresh clearing the old
  query/preview and restoring the container. Normal Alt-F4 shutdown retired the
  process. Actual after-image: `TestOutput/deadline-platform-20261024/nmt-gallery-fixed-gui-20261025.png`.
  The first candidate hid the badge; that demonstrated failure was corrected
  before this acceptance. Prior Full88-case/export checks retain their scope;
  unrelated PNG/export suites were not repeated. Broader journeys remain open.
- **M4 animation decision:** the common-world candidate passed13Core and46Blender
  cases but did not improve the actual stored v155 witness:0.000523029366320023m
  remains above0.0005m. The14.603s reduced run failed honestly; the v161 replay
  did not have the old live internal state and is not an exact replay claim.
  No full conversion was rerun. All11 candidate paths were withdrawn into scoped
  stash `aa8b8b8f17bccfe834bc8fd9d6c90a144087b6aa`; inherited changes preserved.
  Existing Fast Core/Blender binaries still contain that withdrawn candidate and
  cannot qualify restored production source. A different stored-rounding proof
  approach is required; complete animated export remains a deadline risk.
- **M5 BMT actor fixes:** source candidate has plugin-localized NPC names with
  exact declaring-plugin tables and EditorID fallback, plus native loading/error
  text and stale-load guards. Fifteen new name cases and six existing cases are
  prepared, not run. Original TESV executable/map and SteelSword/female skeleton
  inspection establish the separate Skyrim weapon subtype/mount/scabbard rules;
  the replacement candidate is frozen for independent review: separate TES5 fields,
  exact sheathed mounts and independently parented Scb local transforms. Thirteen
  new cases and an original level20/seed1 Lydia test are prepared, not run.
  One coherent affected test/build batch follows review, then the
  original Lydia GUI retry. Inherited guidance and exact Shared pin preserved.
- **M3 AWE current GUI:** `3f819dfd` loaded the original BFBB PC SB_Model in the
  native renderer, facing the camera. Refresh cleared the selected scene and
  details, rescanned144models and restored the filtered catalog. Different-source
  replacement remains open: PickerHost is absent from targetable windows and both
  the initial and single refreshed input attempt were rejected as a non-target
  window. The owned test process was terminated to retire the blocked picker;
  this is not normal-shutdown acceptance. No additional screenshot copy retained.
- **M3 OTV:** prior named original terrain/thumbnail, WAV playback/half-seek,
  theme/localization, Data inspection, refresh and normal close checks stand.
  Picker/export, cancellation and consolidated acceptance remain open.
- **M6 distribution:** Windows modified-lqr rebuild/relink/runtime remains
  passed with originals restored. Linux preflight passed its existing1GiB guest
  floor after four standard build prerequisites were installed. Modified lqr and
  ImageMagick builds passed, but the final native link could not find the staged
  libraries. No replacement/runtime occurred;22protected inputs remain exact.
  The next action is the linker search-path correction, reusing completed outputs
  where source identity permits. Three PNG cases and original AWE output comparison
  remain unaccepted; they are scoped receiver checks, not blanket licensing clearance.

Next: finish the grounded BMT actor correction and its actual GUI check while
advancing the Linux receiver obligation. Preserve review feedback and resolved
items. November1 is not yet a defensible forecast; November14 remains the hard
constraint and all feature work remains due by November7.


**October24, current integration batch (23:36 CDT):** the owner explicitly
requested reassessment of memory limits and continued independent work. Windows
pageable work now uses validated current commit capacity, with the existing4GiB
SDK admission reserve, process/job ceilings, runtime reserves, cancellation and
time limits. The former independent1GiB physical veto is removed; measured free
RAM still limits compiler concurrency and remains telemetry. Linux retains its
physical-only policy. Invalid counters still refuse admission. Nine focused
coordinator cases pass9.583s; all99 Core/media policy cases now pass. The change
is committed at `870e1233`, with independent review and invalid-counter, exact
reserve, Linux-policy and process-cap regressions retained. No OS/pagefile settings or WSL were changed.

AWE Win2D/memory adoption is committed at `92c475bd6e6d426c1dd7656009eef770c304c866`,
exact Shared `2c9e3e7a1bd8e7f596d5d014225879209d93d18a`. Full portable/Tests
passed6m14.62s (16,048warnings/0errors), Windows5m06.47s (7,850/0), and the
actual saved Blender fixture passed12.151s (runner12.374s), no skips. The original
five-animated-sample plus native-rest/all-vertex0.008m oracle is unchanged; this fixture does not qualify Reporter.
Windows obj/bin SHA2564048f62a38d17e14ccb5b215cd69e7f5863502ccc08cbd0e3fd1d46869cac143
matches. Exact two Win2D DLLs, three source-package and four Microsoft notices match;
no analyzer exceptions or copy retries, stderr empty. A first notice selection
incorrectly counted all NuGet notices; selecting the four relevant files corrected
that read-only check without rebuilding. Four owned paths committed, checkout clean.

NMT analyzer adoption remains committed at
`5283d4634e06e5f988bb3934c53ca0f7622994dc`, exact Shared `ca98182f`.
Locked Full portable/Tests8m25.47s (12,863warnings/0errors), retirement probe
8m46.27s (4,593/0), Windows10m21.30s (954/0), and all18 conversion cases10.676s
pass, including reopening a static Blender file. All204 inherited entries remain
preserved. These builds do not establish GUI/probe/publish acceptance.

The M4 reference-relative experiment was rejected at its decision checkpoint.
Replayr3 reached actual vertex149 and returned the identical
0.0005123403599009903m bound against0.0005m, with ReferenceRelative=false;
133,829 charged query work, reconstructed revision42, all42curves/3,794keys
bitmatched. Prior36+5 fixture passes did not demonstrate useful target improvement.
The eight experimental paths are withdrawn into scoped Git stash
`49baa6cd6f9d9b0aa4ec22ede7f47ee9b6a78c87`; baseline source is restored.
No full Reporter conversion was repeated. Future investigation must identify a
different source-grounded proof term within the four-hour decision rule.

The serialized Shared batch completed all five locked Fast builds: Core.Tests
1m48.50s/74warnings, Media.Tests45.59s/24, Blender.Tests34.91s/8,
scene.Tests16.83s/24, and ControlGallery2m44.18s/91; all0errors and no
MSB3026/AD0001/AD0002. Its first test selection intersected class/method filters
and ran0 cases; a tests-only correction ran the exact146 cases with no rebuild:
Core80 (0.650s), scene20 (0.415s), media45 (0.571s), Blender1 (1.655s).
Allpass, noskips. These comprise47 cleanup cases plus99 memory-policy cases.
Core producer/test-copy SHA2561fc2e0041b4a5fbbcba9ef95b4dab5b4c13b66e37bda3a8c4e641da50cd06c42
matches throughout. Cleanup is committed at `f96c04c0`; the actual native media
retry probe remains unrun, so this does not claim its GUI acceptance.

Approved Win2D package adoption is committed at
`2c9e3e7a1bd8e7f596d5d014225879209d93d18a`. The19 windowless offscreen checks
passed against the package-built Gallery, with native resource retirement, exact
DLL/dependency identity, allthree immutable MIT/provenance notices and the current
map notice verified. No DLL replacement or UI window was used. Four owned locks
changed only Win2D .2 versions/hashes and corresponding Project edges. Existing
ImageSharp3.1.12 advisories and library AnyCPU warnings remain visible; general
publishing, non-x64 use and application-specific runtime acceptance remain open.

BMT adoption is committed at `36244e964c567dbca581eb8b18cb7d65aabe8a3e`,
exact Shared `2c9e3e7a1bd8e7f596d5d014225879209d93d18a`. Full portable/Tests
passed23m29.41s (23,486warnings/0errors); all36focused cases/20methods passed
7.969s with no skips. Main Windows passed21m09.31s (12,304/0) and
AudioTranscriber19m21.11s (8,432/0). The redundant third main-app compile was
stopped deliberately. A reviewed continuation reused unchanged qualified
producers; Map2DProfiler then passed19.01s (45/0) and RendererProfiler21.07s
(46/0), including existing shader-pack validation and actual app-copy checks.
All11 retained producers stayed byte-identical. No analyzer exceptions or copy
retry warnings were recorded. The actual main Windows output has both exact
Win2D DLLs, three immutable MIT/provenance files and four Microsoft notices.
All15 owned paths are committed; inherited README/CLAUDE/AGENTS are preserved.
This is built-output qualification, not publishing or native acceptance.

OTV adoption is committed at `cb766e5b0edab785eda9bb043541221aa30a2f7d`,
with the same exact Shared pin. Full portable/Tests passed3m47.52s
(9,547warnings/0errors), all8focused cases/5methods passed, and Windows passed
2m25.67s (2,501/0). Actual obj/bin copies and both Win2D DLLs/seven notice files
match. Exactly seven owned paths were committed; all four inherited paths remain.
GUI, publish and whole-program diagnostic acceptance remain open.

NMT's affected Fast portable/Tests build passed3m39.50s (70warnings/0errors),
and all48cases/21methods passed52.018s. ProbeBuild failed6m08.25s because the
ordinary MSIX output-collection path invokes PrepareForPublish. Canonical fix
`3afc12f036cafbf04d18d64db89f75e605078d03` guards actual distribution graphs and
allows ordinary builds. Existing policy fixtures pass144checks/50commands in75.186s,
including rejected CLI/direct publish/pack with no artifacts and preserved initial
targets, queries and restores. No runtime source/lock graph changed from2c9e3e7a.
NMT's ProbeBuild continuation passed6m58.64s (102warnings/0errors), then Windows
passed4m17.24s (38/0). Prior portable/tests were retained, not repeated. Exact
Windows obj/bin SHA256dcac84fc6467ca0ec5de95197812c5a3e2b2f37532ca1af2cc318fee6ff57fd3
and probe dfd7099edcf851defd5850916dc19c0773155ae9f6f23649ed4d9da79be38959 match;
both Win2D DLLs and seven notices match, no analyzer exceptions/copy retries,
stderr empty. Commit `b24bb6ed0aff46e2adbd02b92b8608a2fe42c295` contains exactly
seven owned paths and records3afc12f0; all204 inherited entries were byte-preserved.
BMT FM playback/export is committed at `3c64ae032229e7d75f9ca8683fc942237046aa7d`,
including exact Shared `3afc12f036cafbf04d18d64db89f75e605078d03`. Portable Full
passed12m11.67s (6,180warnings/0errors). An initial Tests build failed on one missing
namespace import; the corrected Tests-only continuation passed4m38.16s (6,748/0),
all183cases/106methods passed17.596s with zero skips, and Windows Full passed
19m47.61s (6,911/0). Eleven qualified dependencies and the portable producer were
retained; no companions or successful stages were repeated. All21 owned paths are
committed and inherited README/CLAUDE/AGENTS remain byte-exact. Windows producer
c8c9e06074e498f19bf890772bd693105b4ba74d94a7de1eff0805c9fd480881 and exact Win2D/
seven notices are verified. Original FMOVER_S.HMI exported through the current
application in about10s:83.340499s PCM16 dual-mono,14,701,308bytes, zero clipped
samples, gain1.0/no normalization. The existing review item now contains that WAV;
accepted music feedback is unchanged. A harness basename assertion was corrected
and existing bytes rechecked without rerendering. Listening/native GUI and new Linux
acceptance remain open. Optional static/parameter-order/formatting findings and one
stale XML parameter description remain named M6 work, not runtime failures.

Shared quality checkpoint `5263a4665272301652f45ee3610998e06e9275d9` commits
six reviewed files: explicit null-path validation, the existing cancellation token
forwarded to saved-file matrix sampling, and narrowly justified staged-ownership
analyzer dispositions. Full Core.Tests5m30.94s (11,349warnings/0errors),
Blender.Tests1m21.35s (2,732/0), and ControlGallery7m24.25s (6,676/0) pass.
Seven table cases and the actual saved Blender matrix case17.763s pass, zero skips;
producer/test copies match and no analyzer exceptions or copy retries occurred.
Remaining style and broader diagnostics remain open; this is not repository-wide
quality closure. The bounded follow-up review found NativeSceneCapture's gate/device
ownership findings to be staged-ownership false positives: device release clears
the retained field only after successful render-thread disposal, and retaining the
managed semaphore preserves concurrent shutdown waiters and retries without an
AvailableWaitHandle allocation. No behavior change, extra build or test was made
for those findings; analyzer disposition belongs with the next affected quality
batch. The batch used two
logical compiler processors, one MSBuild node and a6GiB per-process managed-heap
cap with4GiB current-commit admission. No physical-memory veto, OS/pagefile change
or extra benchmark build was introduced.

S4 now passes its actual original-source and mandatory Khronos-validator gate:
150 inspected,133 compared/passed/validated,15 skinned declines,one nonfinite-UV
decline andone no-scene input; zero comparison/validator failures or warnings.
Test184.862s, runner190.262s; receipt5650dbea0045419b96f9e79b229bf4051c931f4d019efc5fd89bb15d7704bab4,
XML3f62f782dc47d2908903944be18fea1cf2d233b1bf3d3c23177c891e9562a10e.
The initial unsupported-filter invocation ran no tests. Escaped XML display quotes
were corrected only during result readback; no gate was rerun or weakened.
The11-file NIF candidate now routes explicit GUI export through the existing plan/
writer and admits only little-endian Oblivion. It reuses the original parse, retains
source identity, texture lifetime and incomplete-geometry diagnostics, and leaves
CLI/compatibility previews native. Independent review is clear. Fast portable/Tests
passed8m43.73s (88warnings/0errors). The53-case run passed48, including allfour
original-game cases; five new synthetic cases failed because their BS34 fixture
omitted a drawing property and was correctly excluded as a nonvisual helper.
Only that fixture gained a complete no-map NiTexturingProperty. Production
filtering and assertions remain unchanged. Corrected Tests build3m30.10s
(25warnings/0errors) and allsix affected cases/fivemethods now pass, zero skips.
The48 unchanged passing cases are retained; S4 was not rerun. Windows Fast integration
passed12m39.59s (62warnings/0errors), with matching obj/bin SHA256
7c21a089e35614ff7d52ffa89939fc8519acd12bd93cee29c47dd6f1b25e62af.
The11 owned files are committed at4d088fd456074520b822669e775e80d251aa978f;
current Shared pin3afc12f0 is unchanged. The three inherited guidance files remain
untouched. Native GUI interaction is still open.
Fast dependency restore is locked because its previous assets still named the old
Win2D package. The first corrective launcher rejected an unsupported wrapper
parameter before starting the SDK; the corrected launcher uses BuildArgs.
Shared69347bab separately clarifies delivered Microsoft runtime notices and their
existing source-request instructions; exact final published payload and required
covered-source access remain open.

BMT's strikeout-inheritance repair has29 targeted table cases in the36-case cohort.
Original CK geometry remains supported; unknown legacy style flags remain raw.
The freshly built portable CLI inspected original0200AE2C.xml successfully:
schema1, diagramversion12,9nodes/12links and retained original XML, exit0 with
empty stderr. The source fixture SHA256 is
d4243760a3a9e32f939d8a93626025bff2f91d35e5e5c4f09a2d4c3351da319c.
This CLI does not expose typed-table styling; native layout remains a desktop
check. The bounded read-only music assessment
found a stale backlog item: the old comparison used FMOVER_S on the game's FM path
and OVERSNOW on its GM path. Matched GM conversion differed by only0.1dB in the
retained measurement, and the owner accepted `progress-music-level-20261019` on
October21 at08:22:11Z. Current preview/export share the approved-4.5dB MeltySynth
calibration, with no export normalization. References: BMT
`TestOutput/quiet-music-investigation-20261020/FINDINGS.md` and
`TestOutput/owner-review-feedback/feedback.jsonl` entry21. These are historical
measurements/feedback, not a new listening pass. Current CLI export/listening and
BMT's later approved FM implementation are distinct obligations; no new gain fix is
justified by the old pair. No GUI interaction or audio playback is active.
The M4 proof issue is isolated from these deliverables.

Source-only Linux validation tooling is repaired and committed at `7cad7dd6`
(four existing files). Apps-only captures now use committed validation tooling,
preserve unrelated dirty canonical sources, and carry the exact approved Win2D
package from the clean pinned consumer subtree. Generated NuGet configuration
isolates sources and mappings; restored package identity is checked. The existing
source-only build path uses Full, one node and serial compilation. Windows
tooling tests passed21cases with one Linux-only Bash-stub case skipped; three
targeted checks and six final feed/configuration checks passed after review.
No SDK, WSL, network or Linux execution was performed for this repair. New
scheduled acceptance must use qualified consumer pins; old platform receipts
remain scoped to their recorded sources.
`6f0df4d9c652a2a0ced3a014d8c4c22480ad9742` adds explicit committed-app capture
in the existing Linux preparation tool. Thirteen distinct focused Python checks
pass, including dirty/staged/deleted oracles, exact committed Shared metadata,
mixed snapshot modes and legacy-gitlink refusal. This prevents NMT's32 inherited
test sources and15 goldens from entering qualification while preserving all204
working entries. NMT-only committed-source preparation now passes: 9,918 regular
archive members, all47 original test/golden blobs match HEAD, and all204 inherited
dirty entries plus status/index/HEAD are preserved. One347,924,480-byte source tar
has SHA256b354ab89462ab49d94b6428965ca691ce55f0deb8c6dc5378e5ee4adffc5f72d;
manifest cdfcd837e540adc36a4ce3116569008d80175a0983749768d28175d134cf6d3a.
No corpus payload is copied. Scheduled Linux prepare passed extraction/all-file
hash verification under label deadline-nmt-committed-20261024-r1. The redundant
host tar is retired; the manifest and guest source remain. The NMT locked Full attempt compiled Shared dependencies but its2GiB VM became
unresponsive during the application compiler. A bounded control query returned
Wsl/Service/WSAETIMEDOUT. Only Ubuntu was terminated at20:06; the owned batch
exited1 after687.3seconds. Focused tests, publish and original pigeon conversion
did not run. This repeats the VM capacity problem, so no identical retry is
scheduled: use the separately requested capacity adjustment or an adequate Linux
runner. Source snapshot and logs are retained. No OS/WSL configuration changed.
Windows measured43.08GiB current commit headroom after retirement; its independent
image restore/build resumed immediately. Linux acceptance remains open.
The smaller scheduled continuation completed21:11:15, exit0 (PID116592), using
the same immutable snapshot and existing1.5GiB managed-heap cap with one processor/node.
Locked Fast Linux source build passed3m21.19s,13warnings/0errors. CLI help and the
original THUG2 PC pigeon conversion pass:45triangles,1material,1embedded image,
12,360byte GLB, SHA256e2bcb99e6c16a2df7c6c26e625ce32678b7709b718d7fff0ca399e926db19e91.
Current Linux producer07f948bd007650f2abf79a9d1894c3fe6ae4adea5574a2af753e488d7dc1b206
and source/feed pre/post checks match; all stage stderr files are empty. This closes
this checkpoint's Fast source/CLI gate only. Full-analysis, publishing and published
CLI acceptance remain open. The earlier Windows comparison was a September9 checkpoint with the same original
fixture hashes, not matched current source. Its retired12,248byte output is unavailable;
the112byte difference cannot be classified. No current cross-platform byte parity is
claimed. The completed batch's Ubuntu instance was stopped after all SDK work and
readback settled, preserving guest sources. No OS/pagefile/WSL settings changed.
Other apps can retain the existing separately
identified working-source mode; BMT's legacy DDXConv dependency is not silently
represented as committed app blobs.


At most **two feature deliverables plus one quality/licensing track** may be active.
M4 narrow NIF production adoption is committed. The active image candidate has
11 reviewed source/test paths. Its first combined Full Media.Tests build stopped
at one compile error after2m27.70s: PNG profile skipping requires PngProfileTypes
flags rather than a string. That API mismatch is fixed; no tests ran in that
attempt. The first restore's eight lock diffs were Magick-only. Its14.14.0
advisories triggered a bounded dependency review:15.0.0 includes the later XMP
fix and preserves the APIs used by Shared. macOS is outside the agreed platform
scope. The15.0.0 restore passed; all eight lock diffs contain only Magick/Core15.0.0
and their project edges, preserving every other package version/hash. The restored
package source matches79bb8700; its original428,101byte notice is retained.
The first15.0.0 Full Media.Tests build passed3m30.62s,10,747warnings/0errors;
the137-case run passed130 and failed7. Five TGA cases exposed an invalid native
footer probe incorrectly recorded as source I/O failure. The fix uses the existing
bounded borrowed cursor around every admitted native input, also preserving a
prefixed image's origin. Two new APNG cases had an incorrect original-decoder
oracle: pinned Identify overskips fdAT while its explicit decoder reads both
frames correctly. Tests now preserve the established GLB refusal and independently
check decoded pixels/census. The changed batch passes139cases/71methods,1.841s
test time (runner2.694s), zero skips. Full Media.Tests2m06.92s (5,635warnings/0errors)
and ControlGallery5m17.52s (6,641/0) pass without analyzer exceptions/copy retries.
The Gallery's native DLL and original notice match the restored package exactly.
The22-file image change is committed atfd3c9f1d. Failed logs remain; no GUI or
Linux acceptance follows. Heavy compilers are manually serialized: the coordinator
offers two slots and is not itself a one-compiler mutex.
Pinned PNG/JPEG Identify metadata counts remain separate from truthful frame
census. CMYK/YCCK JPEG, animation, full metadata and three public ImageSharp-typed
APIs remain explicit migration obligations; this static slice does not remove
ImageSharp or close its five advisories. Q16 native cache/output accounting
retains the existing limits. The native package statically links components with
additional distribution obligations. M6 must complete the exact Windows/Linux
component/source/relink disposition described in docs/dependency-licenses.md;
copying Notice.txt alone does not close that requirement.

Shared cd0c3455 records two reviewed CA2213 field dispositions in NativeSceneCapture.
The qualified quality group at ac858b2a covers33fields across11scene source files, including
frame/inspection/texture owners, presenter/controller retirement and capture-task
ownership. Only scoped attributes/imports changed; removing them reproduces HEAD
executable text. No runtime leak fix is claimed. The affected integrated Full
ControlGallery build emits zero Scenes CA2213 findings. Broader diagnostic debt
remains open; this was not a separate compile or a whole-repository quality pass.

BMT repacker cancellation is committed atb1bda31a8 (four source paths and22new
synthetic cases). Locked portable/Tests passed3m07.45s,39warnings/0errors; all33
focused cases/18methods passed1.316s with zero skips and matching producers.
Windows passed6m56.36s,62warnings/0errors; obj/bin SHA256
b105c2c502c75f72244938d5db569fe84619fe37b360bfe8254c181447a595e2 matches,
with no stale-copy retries. Inherited README/CLAUDE/AGENTS are unchanged. BSA
writes and XMA converters receive cancellation; BSA/ESM/ESP/INI propagate it
rather than reporting ordinary failure; the service stops before later phases
or final success. GUI and real FFmpeg cancellation remain unaccepted.

The repacker now stages whole-archive payloads in existing AssetSpool/PackedAsset
regions. BsaProcessor and its13new focused cases preserve original order,
duplicates, DDX companion lookup, conversion fallbacks and cancellation. Phase
spools are sealed before deferred reads and retained through writing. The existing
spool/writer helpers are unchanged. Per-worker full-entry buffers, temporary disk
usage remain explicit limits. The subsequent path-publication repair below closes
mid-write replacement loss for each BSA, not the whole multi-output operation.

The combined image/spool portable/Tests build passed5m00.79s,89warnings/0errors.
All75cases/48methods passed7.829s with zero skips:13new spool,22cancellation,
7music,3baseline,10writer and20image/material. This includes the32MiB archive
retained-memory check below12MiB, output failures and phase cancellation. The
post-test harness rejected only the existing tests' empty bmt-repack-tests parent;
no staged payload remained. The empty parent was removed, the guard corrected,
and exact results/producers rechecked without rebuilding or repeating tests.
Windows passed12m18.95s,62warnings/0errors; EgtAnalyzer passed4m06.79s,24/0.
Portable producer/obj/test/tool copies remain byte-identical atd33fbebef8ad;
Windows obj/bin match atce9a7824b12f. Its native Magick15 DLL and original notice
match the restored package, with no analyzer exceptions/copy retries. Image adoption
is committed at4470ed54bf20c17ab7d16cbe43c87281b827ed91 with exact Shared
ac858b2a4ffb9e8d4211984edb5dd4f56559535f; archive spooling is committed at
2e1b39dc1318167446ca38a998a7f3a377ed3f8a. All18owned paths are committed; the
three inherited guidance files remain byte-exact. Three AlphaAction API updates
replace the renamed supplier enum; BMT inherits Magick15 from Shared.
All11 targeted restores pass; lock diffs contain only Magick15/Core15 and required
project edges, preserving other versions/hashes and pinned Shared sources.
Unchanged companion runtime acceptance remains open. EgtAnalyzer's graph rebuilt
the already qualified portable application after the Windows restore; its bytes
remained identical. Put affected portable tools before the Windows stage in future
batches to avoid that graph-switch recompilation. No tests were repeated.

BSA destination preservation is committed at5cb436bca9c17b5d83c145667ced6934b2500d2d.
The path overload stages through existing AtomicFileWriter; late source failure or
cancellation before publication preserves the previous destination. Stream output
is unchanged. Two owned files add3cases and strengthen replacing-output coverage.
Portable application passed2m59.41s (14warnings/0errors), Tests3m38.87s (26/0),
all41selected cases/21methods3.820s with zero skips, and Windows11m04.66s (59/0).
The single batch ended21:35:25,exit0. Windows obj/bin match at
989eadbe2688ae83bee3dad7c5b15785ddaecbbbed910b7afed4b85d2895420e;
qualified dependencies remain unchanged, stderr is empty. No unaffected image/Egt
cohort repeated. Inherited README/CLAUDE/AGENTS remain byte-exact. This is per-BSA
publication, not an archive-plus-loose-song transaction; native interaction remains open.

Consumer image adoption continues. NMT is committed at
8f23bde51756c0c02b685ef04daca76b39995573 with exact Sharedac858b2a. Its four
owned paths are the gitlink and three Magick15/Core15 locks; all204 inherited
entries retain their bytes and status. Fast portable4m14.38s (54warnings/0errors),
Tests2m20.35s (6/0), all11cases/4methods6.969s with zero skips, Windows6m59.38s
(38/0), and retirement-probe38.17s (35/0) pass. The batch ended21:54:06,exit0.
Windows obj/bin/probe copy match at
52490edb767184102d2c1adca6aaca92f4ccde53079408ac76be303b3dd65242;
native/managed Magick15 bytes and the original notice match restored packages.
The selected cutout test exercises native alpha pixels through the actual preview
adapter; explicit compatibility decoders cannot stand in for that acceptance.
The first app restore passed; a lowercase-project guard correction reused that
result without repeating restore. No unchanged stage repeated in continuationr2.
AWE image adoption is committed at3f819dfd87a70049df6a0a900e810a773f09b534:
Fast portable54.84s (59warnings/0errors),Tests20.92s (15/0),9cases/3methods
3.170s,Windows3m30.16s (43/0),zero skips. OTV image/icon adoption is committed
at ee4ec8a106419f63fbff084f05eb42587cbee10c: portable50.68s (54/0),both CLI
companions,Tests12.22s (5/0),31cases/14methods5.416s andWindows1m49.54s (21/0)
pass with no skips or changed-file warnings. The r3 batch ended22:19:36 exit0.
AWE's three paths and OTV's eleven paths deliberately pin Sharedac858b2a; OTV's
four inherited files retain exact bytes/status. Both actual native image assets
and notices match restored inputs. OTV icon/cursor decoding now owns neutral
RGBA8 and uses the existing PNG writer, preserving XOR depths, AND transparency,
first-entry/language selection, cursor hotspots,cancellation and96dpi density.
Independent review is clear. Original Rifle/Oregon EXE/Oregonsp DLL tests pass.
Other compatibility routes remain. Current GUI,publish andLinux acceptance stay open.

BMT authored DialogueViews link colors are committed at936d62dce. Strict optional
Pen/Color ARGB reaches the existing Polyline, preserving alpha and absent/malformed
gray fallback. An original CK fixture independently identifies six green and six
black links previously all rendered gray. Constructor compatibility, raw XML and
source ownership are preserved. Root/independent source and WinUI reviews clear;
Fast portable1m53.60s (14warnings),Tests1m36.07s (26),Windows8m34.98s (59), all0errors,
and22cases/8methods pass, zero skips. Windows producer
SHA256aec55acd401586d58907d73bd55e05a52fdc85d31f79b7c5cba84a40248d1cb9;
portable029a0ef56e51e6853c8b18457aae3c2ff06ff3445d4aba1d14f3110dd047d96a.
Batch ended22:08:28 exit0; no old archive/image/Egt cohorts repeated. Five owned
files committed; inherited README/CLAUDE/AGENTS and pin preserved. Native visual
acceptance remains open. The narrow M4 correction is committed at
`8ac5a852aa27c7c8799ccc03283c548becaa3d92` in SceneGranny2SkinImages.cs and
SceneGranny2BindPointBoundsTests.cs. It preserves already-rounded values through
exact byte255 multiplication and sole-unit/zero reduction identities; full original
admission and all other weight patterns remain. Independent production/test review
is clear. Core.Tests built2m26.79s (70warnings/0errors), Blender.Tests42.48s (0/0).
A runner-only PowerShell variable collision stopped before tests; the corrected
continuation reused both binaries. All36Core/18methods and24Blender/16methods pass,
zero skips, ending22:29:37. No successful build was repeated.
The actual original vertex149/node42 replay reproduced all42curves/3,794keys and
all16 sampled/destination lanes. Its bound improved from0.0005123403599009903m to
0.0004961368970075393m, below the unchanged0.0005m limit. One bounded complete
preparation then moved beyond that vertex but exhausted the unchanged1,048,576
persistent-work cap at revision84. Last rejected vertex155/node42 remains
0.000523029366320023m >0.0005m (time bits823985002..824432395).
The tested correction is delivered; whole-model and saved GLB/Blender acceptance
remain open. No saved conversion was attempted. This investigation is stopped at
its decision checkpoint while platform qualification proceeds. Reopen only for a
specific cause addressing the later refusal; do not repeat preparation unchanged.
Retained logs are reporter-stored-identities-r2, -vertex-r1 and -preparation-r1 under
TestOutput/deadline-platform-20261024. Closed tuple/runtime-image/reference-relative
experiments remain withdrawn. Current AWE saved-file oracle evaluates five animated
times plus native rest; previous seven-time descriptions above were corrected without
changing any oracle or qualification scope.
Two justified PlaybackController ownership dispositions (CA2213 semaphore and
CA2000 linked cancellation source) are included in the coherent M6 candidate below;
no separate compile or behavioral fix is warranted.

Source/policy review confirms the platform/analyzer split: perform current Full
linux-x64 cross-publish on Windows from committed NMT8f23bde5/ac858b2a, then run a
locked Fast source build, native tests and published CLI in an explicit Linux batch.
Original M6.6/R2 require analysis and actual platform execution, not Linux-hosted
analyzers; no host-conditioned portable C# source set was found. Full still applies
to actual CI/publish/packing. This local split does not qualify Linux CI, and broader
M6 diagnostics remain open. Do not repeat the constrained Full Linux attempt merely
to run the same analyzers on a different host. The existing RID/ILLink graph supports this without AOT/ReadyToRun or OS
changes. The Linux source-build requirement remains separately required; the
completed old-pin Fast run does not qualify changed sources. Published execution
must cover help and original conversion, plus copied native assets/notices. Source
inspection then showed NMT standard-image CLI explicitly selects the compatibility
decoder and does not reach the new Magick branch. Native Magick load/pixel acceptance
therefore requires a separate existing portable image test; a CLI conversion alone
cannot establish it. The Full host runner publish-nmt-linux-on-windows-r1.ps1 (SHA256
5c8de905ae8afae0274284372241731cfdc1a4c8b0cdd8700ad58f88a6ff1bbf) completed
22:44:31 exit0 at committed NMT8f23bde5/ac858b2a. Actual published app30,829,734bytes,
SHA256119b4825bd3bb83262bf601649449b3571eb932fad9398c8c402c96de612181b;
native38,638,192bytes SHA256698904771e316fb34b2991c0055189088e773e143934f4385bd29eef1bb06d90
and notice428,101bytes SHA256a08ce0f18e36f83c971ab35a7504523fa25a797e99eec57e67c96ab4648b1409
match restored inputs. Full diagnostics retain ImageSharp advisories and authored/imported
trimming warnings; no whole-M6 clearance. Exact committed-source r2 capture has9,916
product entries and six separately recorded validation files, manifest
389b7f1eded398bc303f398794e074eb4a2950a71134fc1c439e1c9f900684dc.
Explicit Linux preparation passed22:46. Initial source launcher failed on wslpath quoting
before SDK work; r3 changes only slash normalization and retains the successful preparation.
Fast locked source build/help/assets passed22:53:22 (3m29.86s,54warnings/0errors).
Native tests built41.88s (10warnings/0errors), allthree exact PNG8/PNG16 cases passed,
zero skips; copied native asset/notice and producer identities matched. Published execution
passed22:56:18: help, original THUG2 PC pigeon toGLB (46vertices,45triangles,1material,
1embeddedimage) and original THPS2 Dreamcast ABUTTON.BMP toPNG. BMP input2,104bytes,
SHA256f09c0f3a6a79e2e72626146653eba3f1204c1caf518f26de9613dfaad873ad3c;
output32x32 decodedRGBA d679cf1760b923ff3de2090c28c0a03fe38e463b399315e213702658a77fa565
matches the independent original-palette oracle. GLB SHA256e2bcb99e6c16a2df7c6c26e625ce32678b7709b718d7fff0ca399e926db19e91.
The published CLI uses its original compatibility image path; the separate three native
cases qualify Magick loading/pixels. Before/after source/lock/original hashes passed.
Ubuntu was terminated only after no SDK/test/app process remained. The verified disposable
348,047,360byte source.tar (ee5c97abdf1e52871fe7eeedc3f2eedc90df5e471890b19a1a9cf5f0ff62855e)
was removed; compact manifest/logs, qualified published output and guest source remain.
No OS settings changed; no GUI, Linux CI or distribution/relink acceptance is claimed.

BMT authored shape-fill/stable-stacking is committed at96a9b5616353ddc18e2419216fa5888d7c60eda8.
Strict explicit nontransparent ShapeNode/Solid Brush #AARRGGBB preserves original fill/alpha;
malformed/unsupported forms retain prior fallback. Optional full integer ZIndex values
preserve source text. Stable visual insertion preserves authored order, ties, line/label
order and absent-value behavior without passing source indices into Canvas's narrower
range. Original CK node0's opaque background no longer covers links9..20 by unconditional
late insertion. Root/independent source and WinUI reviews clear. One Fast locked batch
passed portable2m50.64s (14warnings/0errors), Tests2m59.95s (26/0),53cases/16methods
with zero skips, and Windows9m01.08s (59/0), ending23:12:17 exit0.
Windows producer ebbc0bb21a789c17d7d5cb1b6aafc968a3c00c055e8d6f073d1278818652a509.
Only six owned paths committed; inherited README/CLAUDE/AGENTS and exact ac858b2a pin
preserved. The failed agent's partial source was preserved and completed by root.
Native visual acceptance remains open; no unchanged archive/image cohorts repeated.

Shared quality is committed at a7b823617fdf98d619cb86664e722fa76f3eb4c2.
Four JsonArray calls now select the explicit JsonNode overload; two narrowly scoped
PlaybackController CA2213/CA2000 dispositions document existing managed semaphore/CTS
ownership. No intended runtime or JSON-output change. One locked Full Media.Tests graph
passed3m04.72s (10,786warnings/0errors); all28existing cases/4methods passed with zero
skips in the reflection-disabled host. Actual PDB/source and producer/test-copy bindings,
reviewed source hashes and all committed locks passed. Batch ended23:20:42 exit0;
qualify-shared-scene-quality-r1.ps1 SHAfc69ea0c54a1be5f0a2c6148342cba311b7ae5eaba4c14b58f1cc711a0690bbc.
Actual final ILLink disappearance awaits the next coherent consumer publish; no pin churn.
Read-only log triage found formatting dominates (10,128 of10,702distinct diagnostics);
sampled ownership warnings did not demonstrate a new runtime defect. Broader M6 remains open.

OTV Full Windows publication at ee4ec8a1/ac858b2a passed October24 23:32:18.
The r5 batch ran23:23:54-23:32:18: locked Full declared-graph restore, self-contained
win-x64 publish, and actual published help/capabilities/original-resource scan all passed.
OregonTrailViewer.exe is110,197,303bytes, SHA256
d455fc3ce11ed86020310c5b2f0f1af5545fe10b3603adddba1aef702b6bbe69.
The original DLL yielded521unique resources, all language1033. Bundled Magick/Win2D
payloads and notices match restored inputs; four inherited files, all source and locks
remain unchanged. Only this run's verified extraction cache was retired. Native GUI
and distribution/relink acceptance stay open. Runner3a42d25de8d6a710d43b8ebb0ae13c675c35f14b803082f6479af7f5405e7274
and host/publish r5 logs remain in TestOutput/deadline-platform-20261024.
Earlier r1/r2 launcher errors and r3 unsupported slot argument stopped before SDK;
r4 global-RID lock mismatch stopped before compilation. Reusing the NMT pattern
(declared locked restore then publish --no-restore) resolved it without changing locks
or repeating a completed compilation.

BMT authored shape outline/text colors are committed at74f73b310fa26f9722ff723f315e1c84620db75c.
The combined batch ran October24 23:36:04 to October25 00:24:19, exit0.
Locked restore, Full portable build19m46.46s (16,839warnings/0errors), Full Tests
build6m16.76s (6,782warnings/0errors), and all95cases/27methods passed without skips.
Locked Windows publish and actual published --no-gui help/original DialogueViews JSON
passed; the original sidecar retains schema1/version12/9nodes/12links. Native Magick,
Win2D, shader pack and notices match origins. Published exe131,198,999bytes,
SHA3138eba11b108a823b3a7b94777db72dadcfee577917da212a260e8c4c1cbc1e.
Exactly five files committed; inherited README/CLAUDE/AGENTS and exactac858 pin preserved.
Runner SHAefb3b5ce4cb6728f476a533b4a5dc0bc2f632da49242c078ccad085e0ff5b7c1.
This credits source/test/published CLI acceptance; native appearance/accessibility,
legacy font-unit/alignment interpretation and broader M6 debt remain open.

OTV indexed images are committed at8e505074e45cfde686b06086bafa15cf1e3abd34.
The single Full portable/Tests graph passed in1m03.16s (639warnings/0errors),
all63cases/49methods passed without skips, and original hunt-background0x4B00
converted to a580x306 PNG. The subsequent locked Full Windows publish and actual
published help/capabilities/521-resource scan passed00:33:14. Published executable
SHAa446b9d8d5635e45379283f198d78f5e5b5bc2dc76e6862bbe3720d984182fde;
all required native DLLs/notices matched. Six owned files committed; four inherited
files and exactac858 pin preserved. Existing logs:otv-indexed-r1-* and
 otv-indexed-windows-publish-r1-* underTestOutput/deadline-platform-20261024.
GUI window authorized October25: the actual published app loads the original DLL,
shows its terrain in the full preview and thumbnail grid, preserves selection
across filtering/mode changes (421to420 after unchecking), and plays embedded
WAV0x0C22 to0:02. Its waveform seek bar is vertically centered over the waveform;
seeking50percent updates both controls and elapsed0:01. Actual screenshots retained
asotv-original-terrain-gui-20261025.png andotv-original-waveform-gui-20261025.png.
Listening quality is not inferred from control movement. Light theme and pseudo-localization passed with source, search, selection and checks retained; both preferences were restored. Data displays the original 308-byte cursor resource. Refresh reloads521resources, clears the old preview and resets conversion checks to421 while retaining the search. Normal close retired PID116836. Native picker completion/export-dialog, broader cancellation/partial-failure and listening checks remain open because the desktop tool cannot target the separate PickerHost process.

NMT14-file PNG export batch is committed at63131ead0e08026edc2f2f4070df4b7c8d217539. Its single locked Full portable/Tests graph passed October25 00:40:41,6m15.36s,2402warnings/0errors;88cases/61methods passed at00:54:41 (11m51s), zero failures/skips/errors. Locked Full Windows publish passed01:02:47; the actual published executable passed help and the original THPS2 GBC default export in155.23s:52contexts/5275selected frames,20359files/26182205bytes below134217728bytes. Exact three native DLLs and nine notices matched; all25locks and204inherited entries preserved. Compact qualification and one original PNG retained. Cleanup of owned disposable export/extraction was blocked by automatic approval review; payloads remain explicitly disposable. The14owned files remove13WriteImage uses,
leaving18; decoding, timing, source IDs, palette identity, cancellation and original
assertions remain. All204 inherited entries remain preserved; exact source/lock
snapshot is nmt-image-exports-r1-inputs.json. ImageSharp3.1.12 is still needed:
two explicit decoder callers, public typed APIs, loaded-image metadata/frame
behavior and remaining renderers remain open. No upgrade.

BMT's next nine-file authored label candidate is frozen and independently reviewed,
not built: direct shape/link text, explicit local styled-text gate, inherited or
complete-local font metadata and inert unsupported markup. Numeric legacy font
units/alignment remain unproven. The18focused cases/13methods are queued once the
current serialized NMT work ends; no acceptance credited to unexecuted source.

The bounded Reporter diagnostic ran October25 00:25:39-00:27:09 and exited0.
The actual immutable v155/node42/revision84 candidate and exact current keys reproduced
ordinary range bound0.000523029366320023m; paired bound0.0055809468467886295m.
The final scalar minimum is the ordinary bound, still above0.0005m.87588diagnostic
work items captured actual per-axis terms and original weight slots. Status:
actual-v155-live-keys-and-post-motion-terms-captured-no-export. No model was exported;
no tolerance/work-cap changed. A rejection-first traversal candidate is source-reviewed. Initial Fast build passed62.35s (8warnings/0errors);34focused cases produced33passes and one stale interval-versus-singleton cost assertion. The test now compares identical windows with and without tail placements. Tests rebuild18.88s and all34cases/28methods pass3.06s. Original v155 reduced query proves identical bound/refusal and523to44charged work (479saved). It retains
only the last rejected vertex index, freshly recomputes every proof and preserves
full coverage on acceptance. Seven new traversal cases pass. Exactly one changed production preparation completed15.25s with an honest resource refusal: unchanged1,048,576-item cap, revision84, now last rejected vertex161 (bound0.0007041382024338349m). No completed geometry/export. Full runs stop until a changed approach addresses the observed failure. Qualification:reporter-rejection-first-r2-tests.xml; reduced:reporter-rejection-first-v155-r1.stdout.log; full:reporter-rejection-first-preparation-r1.stdout.log (SHA279698af4881a4f78d86848cbc4a9716481e02e1c362e8eaa914de5e2c8c9162). Log:
TestOutput/deadline-platform-20261024/reporter-stored-identities-preparation-r2.stdout.log.
Preparation helper SHAed6e6db4ab5937eaecd16ec81b5ae4ec0355f762949b2d590a08f72ed01cabbc;
body879e93c18e2958b585c686e7428fb3e07ba17363d1ea27f71420c6cb45c6cfa3.
The diagnostic allowance is separate from the unchanged exhausted production cap.

M6 source/relink preparation now retains15pinned compressed source archives for11
covered library families plus Native/ImageMagick/Dependencies/Configure. Added source
payload104,150,418bytes; complete retained acquisition inputs343,600,424bytes/23files, no extracted
source trees or duplicate payloads at acquisition. Inventory SHA2566026c4bbec9b6e0a954499994ec70b17015d537e5421687240a35c669dab671d records local hashes/URLs/commits and limits. Final linkage,
modified-dependency rebuild/relink and replacement execution remain open. Receiver staging completed:3,629files/829,776,440logical bytes, using only retained archives. Installed x64v145/SDK is present; Configure source rebuild additionally needs
missingMFC. The exact upstream841,904byte Configure.Release.x64.exe is now retained
and publisher-hash verified (7ac3cfa78a82), with a109line local-staging recipe.
Missing MFC blocks rebuilding Configure itself, not running this retained executable;
the prior progress-window blocker is removed by the owner's October25 GUI permission.
The existing Configure generator ran00:56:05, exited0 and generated the v145/x64/static-runtime solution and projects. No compiler ran for this step. The generated lqr project uses retained GLib headers and correct Release static runtime; actual covered-dependency execution must still be identified before choosing the modified-library proof. Existing application routes do not admit HEIF, so adding that unsupported format solely for this check is not planned. No downloads/installations or replacement proof are claimed.
This isolated check does not block remaining consumer adoption or product work.
M3 BMT FM implementation is delivered; listening/native acceptance remains open.
NMT duplicate-name PSS export is committed and qualified
atb24bb6ed: exact PCM/output naming, partial failure, cancellation and bounded
allocation pass in48cases, plus probe/Windows builds. VAB is unchanged and204
inherited entries remain preserved. DialogueViews native acceptance still needs
desktop access. BMT FM is committed across20product/test/doc paths plus its exact pin,
digest91a89cadb7b32e075906377e587c041c19acc9869a2e83ac4b2d06afcf09b5dc.
Two source reviews found no blocking defect. It binds source-relative verified driver/banks
to bounded OPL2 delivery,64-tap resampling and existing CLI/Assets/DMUS playback/export;
GM calibration is unchanged. Its183-case/106-method cohort includes46new cases,
all now passed. Original-audio export is qualified; native/listening acceptance
stays open. NIF S4 and its independent validator now pass as recorded above;
the explicit GUI caller and narrow Oblivion admission are committed and pass affected
integration qualification. Other families, skins/material strata and native GUI acceptance
remain open. CLI and compatibility previews remain native.
The music assessment is complete; its accepted explanation is credited above.
M4 reference-relative work has stopped after its failed decision
checkpoint; its remaining proof obligation stays open without blocking these rows.
FNV head-pose integration is blocked on a missing matching plaintext PC witness;
the proved Xbox 360 semantics do not qualify the normal PC caller. M2 platform runs below are the integrator's serialized validation of
those candidates, not a third feature investigation.

**M4 current status, October24:** actual Reporter animated GLB and Blender outputs
remain independently unqualified; position tolerance0.0005m and angle/work limits
remain unchanged. Consumer pins do not move without qualified adoption.

- GLB bound0.0005241229090158421m remains above tolerance. Predecessor correlation
  and raw-input enumeration hypotheses are closed; samples do not prove intervals.
- Committed Blender7c4a2606 passes25distinct cases but Reporter attempt3/revision84
  still exceeds1,048,576work:1,048,142spent,434remaining,707,976geometry work.
- A subsequent stored-runtime-image contraction experiment passed30distinct cases
  (25unchanged plus5corrected-fixture cases). Its one changed Reporter preparation
  still refused at attempt3/revision84:1,048,502spent,74remaining,710,396geometry
  work. No animated file was saved. Six extra contraction stages per joint and a
  new public overload did not improve the required asset. All four paths were
  withdrawn into scoped Git stash`a3f4eaa794ff94cc08ea68852b1c2070f7b46360`;
  eight inherited dirty paths remain. Built DLLs/logs are experimental, not
  qualification of restored main. Do not repeat that conversion unchanged.
- The preceding retained revision84 cache has42curves/3,794keys. Its terminal query
  passes1,395vertices with0.0004944579292283029m/.0010584795455261952degree bounds,
  costing93,029separate diagnostic work. That does not qualify the production cap.
  Exact constants923f9d77 (55cases) and key-aligned44deb32a (40cases) remain.
- Delivered `dff9e73f`: bounded actual-rejection diagnostics without changing math,
  evaluation or charged work. All24distinct cases pass:23initial passes plus one
  corrected existing fixture rerun. The fixture now accounts for five existing
  key-selection work units and preserves every original point-stage assertion.
  Initial build54.07s, continuation42.82s, each16warnings/0errors. Tested Blender
  DLL SHA256 `6449e3809dac6c4a5d4f6ae4bee562ae8f12b81e9a4af74b303ec885ff71d5c0`.
- One changed Reporter preparation retained the original cap failure and exposed
  the actual last rejected window: phase0/revision84, first/last Float32 bits
  821412496/822642825, vertex149 of node42/mesh0/primitive0/skin0, position bound
  0.0005123403599009903m >0.0005m at1,034,263work. No enclosure exception. The
  terminal smaller window and cap remain1,048,142spent/434remaining. No output saved.
- Reduced replay passed in about eight seconds: all42curves/3,794key arrays match
  the retained candidate, and the actual rejected vertex/window bound is bit-identical.
  Existing paired Taylor bound is0.008005483030755644m; curvature terms are about
  1e-18, so rounding bounds survive further subdivision. The ordinary range bound
  wins. Next decision is one existing bounded complete-tuple contraction for the
  single byte255 influence. That existing contraction declined before charging work
  under its unchanged1,024-tuple/64-ancestor limits; no production hook was added.
  This approach is closed. No full retry, new proof framework or allowance change.
  The16:03CDT decision checkpoint withdrew the reference-relative approach after
  the unchanged actual-vertex result; no full conversion retry follows.

Logs: blender-runtime-images-batch-r1/r2.*, blender-runtime-images-r1/r2.*,
reporter-runtime-images-r1.*, preceding reporter-coarse-admission-r1.* and
reporter-retained-candidate-r1.stdout.log in the existing deadline output folder.
Changed fixture continuation built15.44s (8warnings/0errors). No animated export
acceptance follows. Canonical Full baseline passed for the solution, ControlGallery
and Selection after the policy fixture and17-lock restoration passed. NMT adoption is committed at5283d463 with all affected Full builds/tests passed.
AWE saved-file r4 now passes its unchanged five-animated-sample plus native-rest/all-vertex oracle. The M4
reference candidate returned no actual bound improvement and was withdrawn; its
fixture passes do not qualify restored main. Memory/cleanup/Win2D integration is
proceeding in the combined batch above.
Consumer acceptance is pending; this controlled fixture does not qualify Reporter. Do not reinvestigate the resolved2second
point or closed predecessor/raw-input hypotheses.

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
   The October24 late reassessment distinguishes this managed allocation failure
   from proven VM exhaustion: no contemporaneous heap/RSS/kernel-OOM measurements
   were retained. The existing NMT preparation log records1,311MiB available RAM
   and1,023MiB free swap before that separate run; these are historical guest
   counters, not current capacity. BMT's retry omitted the one-processor limit
   used by successful NMT. A next explicitly scheduled experiment can assess
   fresh guest capacity before choosing a bounded higher compiler cap and one
   processor; do not start WSL merely to sample it or infer guest capacity from
   Windows commit headroom. No VM/configuration change or blind retry is made.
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
   A temporary4GiB WSL limit for a scheduled batch has been requested from the
   owner; current2GiB setting remains unchanged. Full/publishing remains held
   until the Sonar replacement is integrated into each exact consumer graph.
   Current AWE/NMT Full build passes are recorded above; BMT/OTV and publishing
   remain pending.
   Shell/localization interaction acceptance waits for desktop availability.
2. **M5 full-actor dialogue (Foundation):** FO3/FNV INFO/speaker/original LIP,
   complete actor/equipment preparation and audio-position-driven native facial
   integration remain committed at `23e346319`. The existing tests and real Boone
   preparation retain their scope; actual synchronized native playback,
   replacement and shutdown acceptance remain open. Nonzero head channels30-32
   remain unapplied in production. `2bbdc19ed` proves the matched August22 FNV
   consumer: authored BPTD/BPNI selects the role-1 skeleton index; current model-space
   head rotation is postmultiplied by speech offset with dependent pose maintenance.
   Exact88-byte VMX decoding uses pinned primary Xenia definitions; no vendor or
   proprietary payload imported. Runtime integration, FO3 equivalence, gestures
   and live acceptance remain open. Use existing source-qualified pose/retirement
   seams, not a guessed fixed bone, rest pose or isolated head-mesh rotation.
   `cb33b11f7` additionally proves the three INI multipliers and exact Euler signs/
   axis order in that same Xbox 360 image. The retained PC runtime image previously
   recorded under `TestOutput/fnv-runtime-dump-20260927` is absent; the available
   original/installed PC executables have protected code. The bounded PC pass
   stopped at that precise missing input: no game launch, dump or speculative
   cross-platform admission. Independent M5 work continues with the authored
   DialogueViews strikeout flag; numeric legacy style mappings remain unknown.
   This requirement remains dueNovember7.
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
   **October24 at12:19:** BMT`d0ce3eb47` commits source-bound nested Skyrim
   inventory inspection across eight owned paths. Lazy LVLI/COED/global reads
   preserve exact declaring/winning namespaces, order, duplicate and signed counts,
   levels, flags, raw ownership fields and malformed/missing evidence. No count
   multiplication, eligibility filter, template inference or RNG is applied.
   The existing selected-source worker publishes localized rows and additive CLI
   JSON; source replacement/cancellation and old Fallout output behavior remain.
   All80cases pass (20new), no skips; locked Fast portable/Tests3m39.81s,
   37warnings/0errors and Windows5m28.77s,39/0. Scoped WinUI/JSON review passes.
   Exact Shared pin and inherited README/CLAUDE/AGENTS are preserved. Logs remain
   bmt-skyrim-inventory-batch-r1.* and bmt-skyrim-inventory-r1.*.
   **October24 at12:57:** `5c6ff6545` commits the17-file captured Skyrim seeded
   inventory/default-outfit workflow. One labelled BMT-policy result supplies
   details, preview and export without reroll or fallback for empty outfits.
   One RNG and shared work/row budget span inventory then outfit. Invalid level,
   pending/refused results, cancellation and source replacement cannot silently
   export authored equipment. Original engine RNG remains unclaimed.
   All114cases/76methods pass, no skips (5.367srunner). Initial test compilation
   found7target-typed constructor errors; only those fixture constructors changed.
   Failed/unstarted continuation: portable/Tests1m58.07s29warnings/0errors,
   Windows5m17.69s39/0. No locked-copy warnings; exact obj/bin/test copies match.
   Scoped post-build WinUI review passes; unchanged pin/inherited guidance retained.
   Logs: bmt-skyrim-generated-batch-r1/r2.* and bmt-skyrim-generated-r1.*.
   Native/GUI acceptance and complete template behavior remain open.
   **Delivered October24:** `b3992036e` commits16paths for direct-NPC Skyrim
   Stats/Inventory inheritance. Independent16-step chains retain declaring/winning
   sources. NullTPLT precedes mask logic; parent-first copying replaces inventory,
   outfits and geared weapons including empty values. Stats copies class, named
   ACBS fields and18skill/18offset arrays; inheritedPCmult enables AutoCalc. DNAM
   HMS remains separate. Root/effective source identities guard stale same-ID
   replacement; details, preview/export share the captured generation. Malformed
   fields stay explicit with independent known fields retained. LVLN/default
   dispatch, other groups, runtime formulas/engine RNG remain unsupported.
   All133cases/92methods pass, no skips. Initial5fixture namespace errors were
   fixed with one import. Continuation: locked Fast Tests/portable1m39.00s
   (29warnings/0errors), Windows5m28.57s (39/0), scoped WinUI review clear.
   Native acceptance open; pin/inherited guidance preserved. Logs:
   bmt-skyrim-template-batch-r1/r2.* and bmt-skyrim-template-r1.*.
   Next M5 delivery: verified FNV head-pose binding above.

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
   Exact installed Sonar SSAL1.0 terms exclude the autonomous AI-assisted
   workflow; no agent-run Sonar baseline is authorized by package availability.
   The Microsoft/Roslynator replacement is committed in Shared ca98182f and
   independently reviewed: canonical owned-project policy, explicit missing SDK
   rules, unchanged Full/distribution/analyzer-failure guards, and scoped consumer
   configs. The existing policy fixture passes all guards and paired positive/
   corrected examples for both retained Roslynator versions in
   `TestOutput/analyzer-policy-20261024-134840-f263fd12/receipt.json`. The three
   canonical restores pass; exactly17 locks lose only Sonar entries, preserving
   every other package/version/target and the inherited newline disposition.
   The locked Full solution plus ControlGallery/Selection baseline passes.
   Consumer policy/source changes, exact pins and owned locks are being qualified
   as one coherent batch per application; AWE is running first. Existing callable
   and graph obligations remain, and actual baseline diagnostics require remediation.
   Full default diagnostics and non-equivalent manual obligations remain required,
   including regex bounds, retained cancellation, exact floats, loop progress,
   cognitive complexity and assertion intent. Shared has23,016 unique diagnostic
   identities (20,968 braces/formatting and1,186 ownership findings); this is a
   baseline, not23,016 established defects. Triage preserves intentional borrowing
   and transfers. The six-file current quality candidate is applied and independently
   source-reviewed CLEAR, but remains unbuilt and uncommitted: SceneRenderer and
   NativeFileMediaOperation document15 specific CA2213 field ownership transfers
   and one ReadAsync CA2000 transfer; no disposal calls or broad suppressions were
   added. TablePropertyValue explicitly validates null paths with documentation and
   one regression in SortedTableValueTests (seven total cases), preserving null rows
   and missing properties. BlendMatrixAnimationIntegrationTests forwards its existing
   cancellation token to Sample. NativeSceneCapture adds two method-scoped CA2000
   dispositions for four already-owned preparation/renderer/target/readback sites;
   failed retirement retains them for retry, with no executable change. Twenty-two
   diagnostic dispositions are expected, not
   yet verified. Compile/analyze the affected Core.Tests, Blender.Tests and native
   Gallery graph in the next coherent Shared quality batch after current consumer
   qualification; run seven table cases and the existing explicit saved-matrix case.
   AWE adoption is in progress; its blanket trim-warning suppression caused the
   first Full guard failure and was removed before the compile continuation.
   Other consumer pins remain unchanged until their scheduled adoption. The temporary three-file policy stash
   `d1658bb68bebf17e660b5a703399e683b6cc5e97` was restored with exact hashes after
   M4 qualification. ImageSharp stays at the owner's requested version.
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
   **Source/notice delivery, October24:** AWE40979f44 documents exact recursive
   source/build inputs and integrated Bink rebuild requirements. NMT08c3fee3
   restores scoped FFmpeg/Michael Niedermayer LGPL-2.1-or-later attribution to
   active MDEC IDCT routines/constants, complete license and readable output/publish
   notices. Known modifications/unknown original import are explicit; n0.8 is only
   a verified comparison reference. Executable C# and existing project settings
   unchanged; static checks/independent source review pass. Actual notice copies
   and matching binary/source/modified-rebuild delivery remain final gates. NoSDK,
   pin changes or inherited edits. Next M6: qualify the assessed analyzer
   replacement, then integrate exact consumer pins/locks and take a Full baseline.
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
   The owner explicitly approved this exact local package on October24.
   `5ffbae38` fixes two missing standalone SDK task inputs exposed by execution:
   the SDK symbol-format default and the existing source projection assets path.
   It performs no restore or build; independent source/installed-task review
   confirms the frozen nuspec still supplies all payloads and dependencies.
   Approved local packaging now passes. Package1.4.0-multitool.source.x64.20261024.2
   is1,369,578bytes, SHA256
   `141dadd080ab8f31eb9b27ee65e42531bc2ed3626209e047132644c797842f70`.
   Archive inspection passes all19 prepared file hashes, source commit, original
   MIT license, frozen dependency metadata and x64-only payload; the only other
   four entries are normal NuGet archive metadata. NuGet also generates its
   standard deprecated-license URL compatibility field. Existing upstream
   framework-group/common-target layout warnings NU5128/NU5129 and missing package
   readme are retained, not suppressed. No upload occurred. A later source-only
   adoption candidate now retains this exact archive in `third_party/Win2D/packages`,
   selects it with an exact version/feed mapping and includes MIT/provenance
   delivery. Source review passes; cache restoration, consumer locks/pins and
   native/published acceptance remain open. The original package/inspection receipt are in
   `TestOutput/deadline-win2d-source-20261024/packages-local/1.4.0-multitool.source.x64.20261024.2`.
   `f85e5f6b` introduced the offline SDK packaging fallback; the corrected direct
   task has now run, while the full promoted clean-source wrapper remains unqualified.
   `7fad9298` adds the pinned source-acquisition entrypoint and separate instructions
   for a fresh checkout. Source review and PowerShell parsing pass; it is unexecuted
   and does not establish clean-checkout qualification. No duplicate source was
   downloaded. The19 previously prepared package input files remain byte-exact;
   existing package approval/version/preparation remain unchanged.
   Next is deliberate consumer qualification of this exact local package. Source acquisition on a clean checkout and final release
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

- **Animation:** Reporter's retained GLB reduced query bound is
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
  cap. The accepted stored-byte identities at8ac5a852 brought Blender vertex149
  below0.0005m. The actual failing vertex155 candidate is now captured (42curves,
  3836keys); rejection-first scheduling at93a18a7b reduced its proof work523to44
  without changing its refused bound0.000523029366320023m. The subsequent single
  full preparation still reached the existing cap at vertex161. Its old detailed
  curves were not captured, so a reconstructed diagnostic must not be labeled the
  old exact candidate. The current common-world comparison is tested against the
  actualv155 descriptor first. A passing reduced query justifies one changed
  bounded preparation; it does not establish an exported clip. Apply the four-hour
  decision/eight-hour approach-change limits. GLB and Blender remain independent;
  complete clips and bounded losses remain mandatory.
- **Domain integration:** existing LIP/TRI/clock/rig primitives do not equal a
  finished immersive viewer. FO3/FNV, Skyrim wiring and required production
  adapter parity are real remaining feature work. The October 25 assessment
  must estimate these from concrete dependencies, not historical feature counts.
- **Licensing:** Shared's current three PS2 kernels are authored hardware-address
  replacements, with donor history retained and scoped 0BSD disposition in the
  notices. All four recorded consumer pins now include the authored replacements
  (3f7611bb is an ancestor of their ca98182f-or-later pins); its separate
  eight-map/992-entry review is recorded with the arbitrary-base XOR/provenance
  limits intact. Obtain
  applicable permission or replace remaining affected implementation with parity;
  owner 0BSD cannot relabel imports. Sonar is replaced in canonical Shared by
  assessed SDK/Roslynator rules at ca98182f; exact consumer adoption and the
  explicitly non-equivalent manual review obligations remain open. ImageSharp 3.1.12's
  current open-source use selects the Apache-2.0 grant, as already recorded in
  the PNG notice and now reconciled in docs/dependency-licenses.md against the
  exact packaged and publisher-versioned license. No paid key or upgrade is
  required for that use. Its security advisories and final notice-delivery
  checks remain open; keep the owner's pin. Pfim MIT and other established grants are not missing-permission
  work. Exact Win2D binary declarations, Microsoft distributed-file terms and
  LGPL-derived Bink and NMT MDEC IDCT obligations remain final-artifact checks.
  Repaired attribution does not close matching binary/source delivery.
- **Platforms and acceptance:** Windows is available; Linux is an explicitly
  scheduled validation batch, never a memory probe. Desktop testing must not
  interrupt gaming. Missing access or results stay open, with an early risk
  report rather than an automatic waiver. No macOS gate remains.

**October25 risk assessment:** November1 is not yet a defensible completion
forecast. The hard-deadline risks are exact animated GLB/Blender qualification,
actual full-actor/dialogue rendering and playback (now including the demonstrated
Skyrim GUI name/model failures), and complete corresponding-source/component
plus Windows/Linux final-output qualification. These remain requirements.
Keep the two current feature batches bounded: NMT's demonstrated GUI fixes and
the reduced animation decision; then prioritize the actor failure and remaining
consolidated application journeys. Windows receiver replacement is now proven,
so the quality track proceeds to component/source delivery and its scheduled
Linux receiver batch. M2 remains dueOct28, M3Oct31; M4/M5 implementation remains
dueNov7, leavingNov8-14 for integrated quality/corrections. Missing any of those
gates triggers an explicit recovery report within the existingNov14 deadline;
it does not extend the date or reduce scope.

## Review evidence and feedback

The existing [review page](http://127.0.0.1:8768/) remains the owner-facing visual,
audio and video review surface. Its catalog and saved answers are preserved.
The Foundation listener was absent on October24 at23:57. The existing service was
started without a window (PID51656); the current record was served byte-exact and
catalog/feedback bytes were unchanged. The separate8767listener was untouched.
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
  gaming are authorized when limits pass. The owner explicitly reopened GUI
  testing October25 while away; this permission persists until withdrawn. Keep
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

**1/6 milestones closed; five remain.** M1 was accepted October24. The current
source table and24-row checklist above remain authoritative; completed slices
below do not imply completion of an entire application or milestone.

Delivered today: the Skyrim source/actor/expression/voice bindings and authored
statistics/inventory generation; BMT FM playback/export, source-bound archive
spooling and cancellation, and original Creation Kit table/link/fill/stacking
presentation. NMT and OTV image migrations and all four consumers' deliberate
Shared policy/pin adoption are committed. Shared's stored-byte animation identities
pass36Core and24Blender cases; its separate JSON/ownership quality correction at
a7b82361 passes28cases and a Full build. Exact commits and limits are above.

Platform progress now includes NMT8f23bde5's current locked Linux source build,
native PNG checks and actual published original-model/bitmap conversions. OTV
ee4ec8a1's Full Windows publish and published help/capabilities/original521-resource
scan passed23:32. Earlier AWE/OTV Linux source checks retain their recorded scope.
BMT's combined Full dialogue build/tests and Windows publish started23:36;
its portable phase passed23:56 and Tests compilation is running. Later phases
are not assigned a pass in advance. BMT Linux, current AWE publication,
remaining platform delivery checks and consolidated native application acceptance
remain open. All four consumer pins areac858b2a; inherited files are preserved.

Parallel source work is restricted to the bounded vertex155 diagnostic and OTV's
six-file indexed-image candidate. The latter is reviewed and ready for63focused
cases plus one original PNG after BMT returns the build slot. It removes actual
ImageSharp image-object use on these paths, but the dependency and other image
contracts remain. The Magick modified-dependency relink/replacement gate remains
open and is not a reason to stop independent implementation.

The revised Windows admission rule uses current commit capacity, including the
allocated page file, with no independent physical-RAM veto. A23:50 check during
active compilation found50.4GiB commit headroom and5.9GiB available physical RAM.
Heavy workloads remain serialized with bounded compiler heaps; no OS/page-file
settings or incidental WSL startup were used. No memory-admission wait is recorded
for the completed batches. Historical labor hours are not inferred from session
elapsed time.

November1 is not yet a reliable forecast. Reporter interval proof, missing
production head-channel evidence, remaining native application/domain acceptance,
distribution/relink obligations and repository-wide quality closure threaten the
schedule. November14 is unchanged. The October25 assessment must turn these
specific open obligations into decisions and dates within that deadline. Saved
feedback and existing visual/audio/video evidence remain intact; these builds and
portable checks do not establish new live-playback acceptance. No public operation
or platform-scope change occurred.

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
