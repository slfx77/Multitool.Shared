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
| 13. M4 Granny/animated conversion (M2.1) | F | Partial / Partial / Named | Preserve complete clips, geometry/skin/material semantics; qualify real GLB and Blender independently against unchanged bounds and work limits. Consolidate existing adapters without replacing them with placeholders. | Oct 30 / Nov 7 | Inherited / - | Reporter position bound above tolerance; bounded investigation needed |
| 14. M4 native scenes/maps/inspection (M2.1, G-NATIVE-FIDELITY) | F | Partial / Partial / Named | Close required game rendering, programmable shaders, streaming/visibility/collision, camera, picking/source reveal, focus continuity and capture/replacement parity. BMT rendering and AWE visual design remain references. | Oct 30 / Nov 7 | Inherited / - | Game-specific parity and consumer interaction |
| 15. M4 portraits (TB4, M4.3) | F | Partial / Partial / Named | Resolve full-actor idle composition, including equipment, before a head-and-shoulders crop; finish cache identity and gallery acceptance. Actors face right, gaze toward viewer only where controls are verified; props isometric front bottom-left. A head-only render or facing check does not close this requirement. | Oct 30 / Nov 7 | Inherited / - | Remaining verified actor profiles and bindings |
| 16. M5 records/actors/inventory (M4.3) | F | Implemented / Integrated / Named | Accept authored/inherited/leveled provenance, winning source, repeatable seeded generation, consistent statistics/equipment/preview and reference navigation. Preserve honest unknown standalone provenance. | Oct 30 / Nov 7 | Inherited / - | Current consolidated domain acceptance |
| 17. M5 voice bindings/export (M4.4-4.5) | F | Partial / Integrated / Named | Accept original named FO3/FNV/AWE bindings, missing/ambiguous matches, originals/export and source replacement. Complete required recorded bindings; no speculative game-layout expansion. | Oct 30 / Nov 7 | Inherited / - | Named binding and export acceptance |
| 18. M5 FO3/FNV immersion (M5.1, G-DIALOGUE) | F | Partial / Partial / Named | Selected INFO/speaker/original LIP and full-actor native facial integration committed at 23e346319; 66 synthetic cases plus real FNV Boone preparation pass. Portable/Tests and Windows Fast builds pass. Accept actual face/body/audio playback, pause/seek/reset, player/source replacement and retirement; finish verified head/gesture semantics. | Oct 30 / Nov 7 | Oct 23 / - | Head channels 30-32 remain raw/unapplied: engine scaling/rotation math proved, actual node/base composition unproved; native/GUI/listening and FO3 real-actor acceptance open |
| 19. M5 Skyrim FUZ/animation (M5.2) | F | Partial / Partial / Named | Selected INFO/FUZ audio at 89040db5d and verified original-Skyrim LIP decoding at 8e79af2df are committed. Decoder passes 24 cases, including independent original voice-file samples, plus locked Fast portable/Tests and Windows builds. Complete exact authored HDPT/NIF/TRI/full-actor binding and engine clock integration, then codec/native playback and replacement acceptance. | Oct 30 / Nov 7 | Oct 24 / - | Actor preparation, actual audio alignment/XWMA/listening and SSE parity remain unaccepted |
| 20. M5 DialogueViews (M5.3) | F | Partial / Integrated / Named | Resolve remaining styling/layout; accept folder/ZIP sidecars, stale references, source reset and original table/text geometry through existing native presentation. | Oct 30 / Nov 7 | Inherited / - | Exact current table styling disposition |
| 21. M6 diagnostics/layering/duplicates (M2.3-2.4, M6.4, M6.6) | F-Q | Partial / Partial / Named | Refresh actionable diagnostics and allowed crossings, repair defects, apply authored type/partial rules, remove superseded copies after parity. Incremental zero-warning builds do not clear historical debt. | Nov 1 / Nov 12 | Inherited / - | Exact analyzer workflow terms; current repository-wide assessment |
| 22. M6 documentation/callables/graphs/performance (M6.1-3, M6.5) | F-Q | Partial / Partial / Named | Finish current authored-method/XML documentation and cost reviews, evaluated dependency/call graphs with exclusions, and required measured bottlenecks using correctness-preserving baselines. | Nov 1 / Nov 12 | Inherited / - | Scope of unreviewed authored code; avoid unrelated optimizations |
| 23. M6 ownership/distribution (M6.7) | F-Q | Partial / Partial / Named | Three authored Shared PS2 kernels at 3f7611bb pass 30 cases and NMT adoption passes 59 affected cases. NMT eight-map hardware review is recorded at be741def with bounded conclusions; historical donor notices remain. Resolve remaining dependency/distribution terms and verify actual released payload obligations. | Nov 1 / Nov 12 | Oct 23 / - | Older consumer pins; remaining imported/provenance boundaries; Sonar workflow terms; exact binary/package disposition |
| 24. M6 final platform/release readiness (R1-3, TB6) | F | Partial / Partial / Named | Current locked Windows publishes/startup plus scheduled Linux source builds and published CLI execution; all applicable app acceptance, package identity, notices and delivery docs. Prepare publication separately. | Nov 1 / Nov 14 | Inherited / - | Earlier gates; public visibility/push remains owner-controlled, macOS excluded |

## Current committed sources and preserved work

| Repository | Main checkpoint | Exact recorded Shared pin | State / evidence boundary |
| --- | --- | --- | --- |
| Shared | `3f7611bbb3c421b0699738dcc93e7d977720279b` (runtime); provenance `be741def90e4fd7551ac7c04f9b8df07c5ad2497` | Canonical repository | Eight inherited dirty paths below preserved. New PS2 composition has 30 passing cases/12 methods and a locked Fast build; NMT adoption passes all 59 affected cases. Other consumer adoption and Full quality remain open. |
| AWE | `e48878a3f0af7310b4dbd5d689d70a0311aba8c4` (runtime `d96115d8`) | `a8c1b056685f29e8dfcc7379baa23f87bd3bae6d` | Pinned Shared build policy is now imported; locked Fast Linux source build/help and five archive CLI checks pass, plus affected Windows build (3m14s,26 warnings/0 errors). All nine common destinations adopted. Prior 287 scoped cases and three Full builds retain their recorded scope; current named mono-waveform/halfseek/navigation and BFBB viewer/gallery facing accepted. |
| NMT | `8b569bcf2e0b13ca706d751bace8f9367470c9ed` (original-source repair `b4516227`; PS2 pin/locators `6167922e`; palette `57cff391`) | `3f7611bbb3c421b0699738dcc93e7d977720279b` | Seven Explore panes and three tools adopted. Generated metadata for three animation JSON exporters passes 13 cases/11 methods and locked Fast Tests/portable/Windows builds. Linux locked source build/help and three animation-inspection commands pass; actual trimmed publication remains open. Original-source/KVAG repair retains 28 cases and original Nokia79/16/456/1463060 assertions. All 47 inherited test/golden files restored byte-exact; all 204 inherited entries preserved, empty index. Restored oracle changes are not accepted. |
| BMT | `8e79af2df04acf7db7dfa894c741d57e9894edac` | `8647b296d90e1f022026b6c94dcc35140080f30f` | Original-Skyrim LIP decoder passes 24 cases/13 methods and locked Fast portable/Tests/Windows builds. Earlier INFO/FUZ binding at 89040db5d retains 30-case acceptance; full-actor FO3/FNV integration at 23e346319 retains 67 cases. New Skyrim full-actor preparation is in progress, not yet qualified. Inherited README.md, CLAUDE.md and untracked AGENTS.md preserved; pin unchanged. |
| OTV | `a7aee6f40cbdb6ec26f7a290fb8a78ae164bee24` (runtime `4dccdefd`) | `22a374b7c464490f2f3b8395f37a1b083f869485` | Pinned Shared build policy is now imported; locked Fast Linux source build/help/capabilities pass (1m20s,54 warnings/0 errors), plus affected Windows build (1m43s,17/0). Seven supported common routes adopted. Bank fingerprint 12 cases/9 methods; final publication 20 cases/13 methods retain their recorded acceptance. Four inherited docs/tooling/release paths remain preserved. |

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

At most **two feature deliverables plus one quality/licensing track** may be active:

1. **M2 builds/shell (Foundation integrator):** M1 closed October 24 after the
   original-oracle candidate `b4516227` passed both locked Fast builds and all 28
   distinct cases/15 methods. Nokia ran separately with explicit-test selection
   after the initial invocation retained 27 passes and did not execute that one
   case; no rebuild or repetition of the 27 passes. Original expected 79 locations,
   16 tones, 456 notes and 1,463,060 frames remain. Exact restoration of 47 inherited
   files and all 204 preserved entries is recorded in the existing
   `TestOutput/deadline-gbc-20261023/original-repair-qualification-shelf.json`.
   Only the verified own stash was dropped. Current tests with restored inherited
   oracle edits are not the accepted candidate. The explicitly scheduled October 24
   Linux batch now builds AWE and OTV from canonical source with locked restores,
   their exact existing pins and isolated Linux outputs. Microsoft SDK 10.0.401
   was installed in the existing Linux cache after the system SDK 10.0.112 refused
   the repositories' 10.0.400/latestPatch requirement; SHA-512 verified and archive
   removed. AWE's first compile exposed the absent app Shared-policy import: old
   Windows-generated obj files entered the portable compile. Two consumer props
   now import their own pinned policy, preserving locks, package versions and Full
   outputs. Both Fast source builds and CLI help pass; AWE's five existing archive
   boundary checks pass (four exact synthetic originals), and OTV emits valid
   capabilities JSON. This is source-built CLI evidence, not published execution.
   Affected Windows builds pass and the two imports are committed at AWE `e48878a3`
   and OTV `a7aee6f4`. NMT `8b569bcf` also passes locked Fast Linux source build/help
   (3m24s,54 warnings/0 errors) and its three animation inspection commands:
   camera custom events, authoring tracks and THPS2X frontend timeline. These use
   tiny authored fixtures, not a real-game animation fidelity claim. BMT Linux
   compilation is queued with its coherent actor candidate. Full publishing
   remains open pending the existing Sonar workflow-terms decision. Continue
   shell/localization acceptance
   when desktop access permits. Do not repeat completed M1 reconciliation or
   open unrelated GBC/SafeDisc feature scope.
2. **M5 dialogue playback (Foundation):** selected INFO/speaker/original LIP,
   full actor/equipment composition, and audio-position-driven native facial
   playback are committed at `23e346319`. Original NIF/TRI identity, complete
   shaped V+K, vertex/topology bindings and actual rigid mouth/eye transforms
   feed the existing N/T/B reconstruction, DQS/LBS, seam stitching and atomic
   upload. Body-clip timing remains independent. The combined Dialogue host
   retires speech before voice/source replacement and uses the current native
   player's position, including same-source player replacement. Source review,
   66 synthetic cases and real Boone preparation pass; actual GUI/native audio
   synchronization is still unaccepted. Next batch actual play/pause/seek,
   speaker/voice/source replacement, hidden-pane and shutdown checks when the
   desktop is available. The explicit 60Hz preview policy is disclosed. Head
   channels 30-32 and verified gestures remain unfinished. The October 24 bounded
   engine investigation recovered the July FNV Scatter at `8230E1F0`: Audio INI
   `fDialogueHeadPitchExaggeration`, `fDialogueHeadRollExaggeration` and
   `fDialogueHeadYawExaggeration` multiply channels 30/31/32, with defaults 2.0.
   `GetModifierValuesAsRotation` at `8244DEA8` reads modifiers 14/15/16, maps the
   positive-FLT_MAX sentinel to zero, clamps to +/-pi/2 after interpolation, and
   calls `NiQuaternion::FromEulerAnglesXYZ` with yaw/roll/pitch. The verified
   half-angle signs are minus/plus/minus; its matrix is
   `Rz(-pitch) * Ry(roll) * Rx(-yaw)`. FO3's helper at `5EBC80` agrees.
   The actual consuming node and composition with animated base rotation remain
   unproved after bounded July/August FNV and FO3 searches. Original MrNewVegas
   and Boone LIPs contain nonzero head channels, so this is omitted motion, not
   an empty-track exemption. Stop that search at this decision checkpoint; retain
   the explicit unsupported status and advance the verified Skyrim profile. Do not
   add an unused conversion API or guessed head transform. Exact consumer proof
   remains a prerequisite within M5, due by November 7; no scope waiver.
   Skyrim response-to-FUZ audio is now committed at `89040db5d`: 30 cases / 20
   methods pass, plus locked Fast Tests/portable (37 warnings/0 errors,3m19s)
   and Windows (39/0,5m15s). The first runner call rejected version-mismatched
   options before tests; the corrected invocation reused those binaries. Original
   FUZ export and raw embedded LIP are retained. The bounded Skyrim source review
   took about five working minutes and independently verified TESV1.1.21.0
   executable/map timestamp51E657AD, image base00400000. Executable SHA256
   `311e71737b597ddc02a8d26d83bb5b0b2896c9041a69f580e1b4de875c4bb8bd`;
   map `fed7f0b964ea752fe677f4c413c37c97b5cad21541755c69c701a66423b288b2`.
   LoadFromStream004BB7C0/Scatter004BBB20 establish revision1 LE, compression
   mask0x1, zero+ushort runs, rows/start frame, optional phoneme count under0x8,
   and17 modifiers under0x4 (forced when0x8 absent). Named tables0158F1A0/0158F158
   independently match the existing16phoneme/17modifier names. ApplyToNode004BBF60
   submits float32 1/30s rows; lead=max(-start,0)/30, initial neutral=min(lead,0.2),
   caller tail0.2. SpeakSoundFunction007BA5B4-5DF delays audio by truncated
   float32((lead+fSpeechDelay)*1000) milliseconds. No product change is credited
   for this source evidence. A read-only witness from the already pinned original
   `malecommoneraccented/dgintimidatequest__0003ff66_1.fuz` proves the size rule:
   FUZ 26,080 bytes, SHA256 `704cdd1ce8c86e621d41772ba2cfda3019c620ec55177df52046c42360e471ba`;
   LIP at offset 12, length 5,140, SHA256 `49420e013ca9c56a43b0880892cc1e05ccd3b5e8a9f4ccabec73f36740a368fa`.
   Header revision 1 / declared 17,980 / flags 0x0D expands to 17,964 bytes, exactly
   declaredSize-16. Rows 136 / start -4 / stored phoneme count 16 give
   `12 + 136 * 33 * 4 = 17,964`, no tail; all 4,488 weights finite. Expanded hash
   `0b661f1fd6f848f5b94bb02eeec6a9eb52a273cbb5f5bfae7277aa75636c7c4f`;
   first-row Aah/Eee/I bits are 3977C773/39F7C773/39D1D8C6. No extracted payload
   copy was created. Existing bounded decoding now accepts the independently
   verified 0x0D/16-phoneme profile and 12-byte body header at `8e79af2df`, retaining
   strict size, finite-value and cancellation checks. All 24 cases/13 methods
   pass (13 new cases/5 methods), including the original file witness and literal
   malformed-input discriminators. Locked Fast Tests/portable:3m25s,37 warnings/0
   errors; Windows:5m06s,39/0. The inspector uses its existing worker/source lease.
   Next is one coherent full-actor preparation change: retain ordered typed HDPT
   morph/extra references, sex-specific skeletons, default skin/outfit and source
   ownership, then compose original baked FaceGen through the existing body and
   equipment path. Missing weight/race/template semantics remain explicit rather
   than guessed. Select an actual original NPC and pin its authored asset tuple
   before qualifying any bindings. The bounded existing-CLI query now identifies
   original installed Skyrim's `HousecarlWhiterun` / Lydia, NPC `000A2C8E`, female
   NordRace `00013746`, weight100, voice `00013ADD`; the authored body/skin/outfit
   tuple is the next real-data prerequisite, not inferred from the voice folder.
   Variable phoneme counts, SSE parity, actor
   queue/head-consumer parity and audio alignment remain open. Keep the Skyrim
   speech gate closed until the required actual actor behavior is proved.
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

The October 24 serial batch is complete: BMT decoder and NMT generated-metadata
portable/Tests/Windows builds and focused tests, AWE/OTV Windows policy builds,
and scheduled AWE/NMT/OTV Linux source/CLI checks passed. All four application
changes are committed; no affected build is being repeated. NMT tested tree is
`5fb764a959400cb440f46307e4eda7d19cab1af7`; all 47 inherited test/golden changes
were restored byte-exact, all 204 inherited entries retained and index emptied.
Only the verified own stash `0cdff3f5` was dropped after restoration. No unapproved
oracle change qualified. BMT's next full-actor source preparation is in progress;
defer its Linux compilation to that coherent candidate rather than rebuilding
unchanged source now. No GUI, Full-quality or publication claim follows.

Earlier NMT repair
Tests/portable: 2m00s,12 warnings/0 errors; Windows: 3m06s,17/0. The tested index
tree is `486e601c48fc87b1c75331636252f92376c50dde`, now commit `b4516227`.
All 28 distinct cases pass with no accepted skips. Ordinary logs and the two XML
results remain under `NeversoftMultitool/TestOutput/deadline-gbc-20261023`.
NuGet vulnerability-service lookup was unavailable; a successful locked build
does not establish a current vulnerability audit. No Full, GUI or Linux acceptance
is inferred from these Fast builds.
The earlier NMT R2 completed
October 23 at 22:00:48 CDT, with all 11 children and recorded resource owners
retired. The failed R1 timeout remains historical and supplies no qualification
credit. Evidence is in the existing NMT
`TestOutput/next-common-image-inspection-20261024/actual-r2/qualification.json` and
`actual-r2-independent-assessment.json`. No extra persistent-terminal proof was
created: automatic approval review blocked that separate terminal command;
ordinary Git checkpoints used the completed recorded results. No SDK rerun.

New coherent qualification: BMT locked Fast test-project build passed in 4m05s
with 45 warnings, zero errors and no changed-file warnings. Its six-class
synthetic run passed 46/46 cases across 31 methods (25 new cases/10 methods).
Shared locked Fast Media.Tests build passed in 1m10s with 57 warnings, zero errors
and no changed-file warnings; PS2 mapping passed 30/30 cases across 12 methods.
Both runs used one build node, serial compiler and the existing physical/commit
admission. Logs/XML are in BMT `TestOutput/deadline-speech-20261023` and Shared
`TestOutput/ps2-gs-hardware-mapping-20261023`. NuGet vulnerability-service warnings
mean no fresh vulnerability-audit clearance. Fast does not qualify Full analyzers,
Windows GUI, native runtime, actual game playback, Linux or consumer pin adoption.
No additional GUI, WSL, broad suite or repeat compile was performed.

Latest application-sized integration: BMT `23e346319` passed locked Fast
portable/Tests compilation (3m28s, 37 warnings) and Windows compilation (5m44s,
39 warnings), zero errors and no changed-file warnings. The first focused run
passed65/66; its synthetic full-actor fixture omitted a material and correctly
produced no renderable scene. The first real Boone run reached complete binding
but incorrectly expected Mouth.Aah motion; existing original-data evidence proves
that mapped morph has zero deltas. Two test-only repairs retained the assertions:
add actual synthetic material properties, and check BigAah motion alongside exact
zero-Aah mouth identity. A Tests-only rebuild (1m38s,29 warnings,0 errors) and only
those two reruns passed. Current composition is **67 distinct passing cases across
48 methods** (66 synthetic +1 real FNV preparation); the original failures remain
in ordinary logs/XML under `TestOutput/deadline-speech-20261023/live-*`.
Production was unchanged after its first successful builds. No fresh GUI sample,
listening, native device, Full analyzer, Linux or release qualification is claimed.

NMT's nine-file GBC reconciliation `2e020527` passed one locked Fast Tests/portable
build (2m44s, 13 warnings, zero errors, no affected-file warnings) and all 30 cases
across 28 methods (1m54s, zero skips). The checks use three original ROMs and the
existing independent image/reference fixtures. The first runner launch rejected
old report-option names before executing tests; its log is retained, and only
the invocation was corrected without rebuilding. Ordinary logs/XML remain in
`NeversoftMultitool/TestOutput/deadline-gbc-20261023`. The other 32 modified test
sources still compile, so this is scoped working-tree evidence, not clean-HEAD
whole-consumer acceptance. No runtime edit, pin change, GUI or Linux run occurred.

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

**1/6 milestones closed; five remain.** M1 accepted at NMT `b4516227` after
source/pin/requirement reconciliation, preserved original-oracle qualification
and byte-exact restoration. Today's committed deliveries include BMT Skyrim
response/FUZ audio binding (`89040db5d`,30 cases), verified original-Skyrim LIP
decoding (`8e79af2df`,24 cases), NMT exact-original fixture/KVAG repair
(`b4516227`,28 cases), generated metadata for three NMT animation exporters
(`8b569bcf`,13 cases), and AWE/OTV pinned build-policy imports (`e48878a3`/
`a7aee6f4`). Affected Windows builds passed; AWE/NMT/OTV locked Linux source
builds and named CLI checks passed. The initial NMT generator-name collision
was repaired before the single final qualification batch. All inherited NMT
changes were restored byte-exact; no changed corpus oracle was qualified.
Existing user feedback and media evidence are retained; no new live/audio,
Full-quality or published-binary acceptance is claimed. The SDK batch has exited;
one bounded existing-CLI original Skyrim NPC query precedes the next actor batch.

Active delivery moves to M2 platform/shell closure alongside the bounded M5
Skyrim profile/actor work; M6 trimming/terms remains the third track. November 1
is still not a reliable forecast. Reporter fidelity, remaining actor/native
bindings, licensing disposition and final Windows/Linux acceptance threaten it;
none has been waived. November 14 remains the hard deadline. Build waiting is
reported as waiting, not implementation effort; no historical per-milestone
working duration has been invented.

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
