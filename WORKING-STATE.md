# Shared Foundation completion record

Updated November 23, 2026 (America/Chicago). **Current milestone completion target:
December 31, 2026. Whole milestones accepted: 1 of 6 (M1, October 24).** The
owner set the December target after the November 14 deadline passed. This is the one authoritative
current checklist. The owner approved the deadline plan on October 23; earlier
sequencing and status tables are historical references, not competing backlogs.

All six original milestones, original requirement IDs, TB1-TB6 and accepted
additions remain required, including quality, documentation and licensing.
Platforms are **Windows GUI/CLI and Linux CLI**. macOS support and validation are
excluded by the owner's latest scope decision. The deliverable is complete,
validated local source and release-ready outputs. Public pushes, hosting changes,
packages and releases remain separately authorized.

## December 31 delivery plan

November 23. Foundation is now a Claude session (thread `727e817c`); the Codex thread stopped at its usage limit on November 21. The owner approved the updated plan this morning. The full plan is `C:/Users/mmc99/.claude/plans/powertoys-is-on-now-shimmering-jellyfish-of-727e817c-d700-4481-a8ea-a332f976dac7.md`. This section is its summary; the checklist below remains the record of what is accepted.

**State (November 23, 05:30).** Milestone 1 of 6 is accepted and rows 1, 4 and 7 are closed; no row has closed since October 25. Every Foundation tree is committed. Shared main `3079d9b8` holds the working tree of November 18 to 21 as it stood (the owner's cleanup, the vendored SharpGLTF files alone, three feature sets, tooling, documents); that tip has not been built. Canonical BMT main is `4420f0a26`: Foundation's eight commits of November 23 on `92d4b7f3d` (353 files), pin `8a74bc10`. The tree they came from built with 0 errors and its default suite passed (47,559 tests, 0 failed, 10,624 skipped); the real-data classes have not run on it, and the tip has not been compiled without Mobile's 147 uncommitted paths (Bethesda's build 47 does that). NMT main `84c4fd4d` (four commits of November 23, not built since) and OTV `0cb8378` pin `735aa991`; AWE `32ada57` pins `29d62e5d`. The working copy in AWE's Shared checkout is saved as branch `foundation/awe-draft-20261120`; the export proof work, with four edits rescued from its deleted worktree, is on `foundation/blender-direct-actions`.

**Forecast.** Full completion by December 31 is not achievable on today's evidence. Three independent forecasts put the year-end at 5 to 10 of 24 rows closed and one milestone of six, two only if row 3 closes. Rows that can close: 2, 10, 13, 16, 17, 20, 23. With the owner's time: 3 and 5. Partly done: 8, 9, 15, 18, 19. Staying open: 6, 11, 12, 14, 21, 22, 24. Scope and fidelity are unchanged; a row that misses is reported open with its blocker. The forecast is restated on November 25, December 9 and December 16.

**Reforecast, November 25 (00:00).** Unchanged in sum: 5 to 10 of 24 rows closed by December 31 and one milestone of six, two only if row 3 closes; scope and fidelity unchanged. Since November 23: Shared tip T and checkpoint S1 were reached on November 24, six days early, and three of four applications pin Shared `5db748e0`; row 13 is stronger (every Granny export within bounds in both formats); lane A's December 9 target is met on Balmora's forward route. No row has closed yet: every row below still needs looks or verdicts. Each open row's next date or blocker:

**Reforecast, December 9 (written December 8 by `foundation-backlog`).** Unchanged in sum: 5 to 9 of 24 rows closed by December 31 and one milestone of six; scope and fidelity unchanged. Since November 25: the effects checkpoint landed before the owner's December 9 effect-removal cutoff (BMT `cddd4c74c`), with DF-MAP-GRID's BMT part (`8cb07054a`) and the Fallout 4 sun-shadow fix (`0b63463d8`, pictures later by the owner's word). Owner rulings of December 8: 1% low of 20 FPS or better is the target and under 15 a defect; sittings on December 18 (lip-sync and audio) and December 20 (150% display scale); ImageSharp stays on 3.1.x.

| Row | December 31 forecast | December 9 state | Likely miss and blocker |
| --- | --- | --- | --- |
| 1, 4, 7 | Closed | Closed since November 23 | None |
| 2 Builds and publishes | Can close | Linux rehearsal 13 of 13 (December 4), NMT Windows 7 of 7. Pins split: NMT `0c440594`, the others `53132c3d` | Needs one Shared commit S2 in all four apps on December 16, then the four-product rehearsal December 17 to 23 |
| 3 Shell and localization | With the owner's time | Sitting set for December 20 (150% scale) | Miss likely: BMT's roughly 515 literal XAML texts have no package yet |
| 5 NMT journeys | With the owner's time | Listening sitting set for December 18 | `takeover`'s Neversoft stage has not started |
| 6 BMT matrix | Stays open | Bethesda's 40 to 55 of 210 cells | Each cell needs a look and a verdict |
| 8 Browsers and thumbnails | Partly done | Shared tile style in NMT; BMT not adopted (needs the pin past `60ffd96b`) | BMT and AWE adoption |
| 9 Media | Partly done | Sitting December 18 | The sitting |
| 10 Operations and recovery | Can close | Misc and recovery proven | Miss likely: the Ogg-serial card was never asked and the Meshes and Textures comparisons have not run (`takeover`) |
| 11 NIF and SpeedTree | Stays open | Parity strata as frozen | Historical scope |
| 12 Mobile titles | Stays open | d20 package 2 re-cut onto Shared `0c440594` (staged, not built) | Due December 10: needs Shared integration, WARP baselines before and after, the probe in the Sandbox, and the Mobile consumer side |
| 13 Animated exports | Can close | All six Granny files within bounds | Published December 8 on the AWE review page: three idle videos, each GLB beside its .blend with the same camera, bounds equal to 0.01 over the loop. Waits for the owner's playback verdict and the Reporter normal-length grade |
| 14 Native scenes and the viewer | Stays open | Effects, DF-MAP-GRID and the FO4 fix landed. Lane A on BMT `70854ecbe`, December 8, 11:03 to 11:13, no Sandbox window: Balmora 58.4 FPS (1% low 34.7, no stall; 0.47 ms a frame short of 60), Fallout 76 28.5 (1% low 8.2, a defect; one stall of 1.18 s), Oblivion 51.9 (20.2), Skyrim 55.5 (22.6), Skyrim SE 39.1 (17.2; one stall of 0.6 s), Fallout 3 58.1 (28.0), New Vegas 75.7 (41.5). Effects 67 r3 costs at most about 0.5 ms a frame. These figures are on a 120 Hz vsync grid: the world view presents with vsync and the primary display now runs at 120 Hz, so frames snap to 8.33 ms steps (16.7 ms is two, 25 ms three). The difference from November 30 is that grid, not a regression: the GPU work is unchanged and no commit between `733f5ef68` and `3bd153cc1` caused it (foundation-perf, run M1) | Balmora 60 and Fallout 76 without stalls missed on December 9. Both are December work, dated by the batches of the mesh-path plan (`TestOutput/foundation-mesh-path-20261208/plan.md`, foundation-perf): the frame-rate work on the routes, and a budget for live demand, because Fallout 4 at 16 cells never settles (Boston: 1.09 M candidates, 485 k drawn, a reference-batch wave about every 50 s, private memory growing about 100 MB a second to the 4 GiB commit guard at about 27.8 GB). At a 4-cell radius it does not settle either: about 6 FPS, 103 of each 152 ms GPU frame in the second shadow cascade's reference casters, over a minute per reference-batch rebuild at the 2 ms slice, 8,393 texture resolves still pending after 180 s. The Fallout 4 sun-shadow card goes out with the New Vegas control; its Boston pictures follow that fix |
| 15 Portraits | Partly done | Verdicts on the November 24 cards | Families without a finite list |
| 16 Records, actors and inventory | Can close | Skyrim Update.esm and Oblivion boots fixed privately, headless | Native rerun (`takeover`) |
| 17 Voice bindings | Can close | Quotation marks, 38 FO3 unmatched responses, 116 unmatched infos, case 13 | `takeover`, December 16 |
| 18 Fallout 3 and New Vegas dialogue | Partly done | Choices list and trail landed (BMT `2eac3d21b`) | December 9 "one dialogue with face and voice" missed; the December 18 sitting decides |
| 19 Skyrim speech and animation | Partly done | HKX needs reads of the game program | Waits for the owner's word on reading the game program before January 4 (plan: no new read after December 5) |
| 20 DialogueViews | Can close | Diagram navigation and stroke widths open | `takeover`, December 16 |
| 21 Diagnostics and layering | Stays open | List of what remains due December 16 | Historical debt |
| 22 Documentation and cost reviews | Stays open | List due December 16 | Every method in four apps |
| 23 Licensing | Can close | NMT now names ImageSharp with its license and six advisories (NMT `46b8a7937`) | q1, q3, q5c and the SWF marker reader (about four days, past December 12) |
| 24 Final readiness | Stays open | | Needs every other row |

Nothing waits for January (owner, December 8). The other invented-effect removals (129 of 144 open on December 2) wait for the owner's word on his December 9 removal cutoff. The renderer merge slices are replanned inside December (proposed to foundation and takeover): R0 instruments December 9 to 11 and baselines to December 20; RC1 (one pack and cache, the old compiler's bytes) December 13 to 16, with the SDK and lock-file update pulled to December 13; RC2 on the NuGet DXC the owner allowed on December 8, December 14 to 16; R1(p) step 0a (the 53 switch-only entries) December 16 to 19; the ports from December 17 up to the December 24 fixes-only line, the rest waiting for the owner's word. NMT's ImageSharp replacement waits for the owner's word, since his December 8 answer named January.

| Row | By December 31 | Next date | Blocker |
| --- | --- | --- | --- |
| 2 Builds and publishes | Open | December 5 chain rehearsal | All four canonical apps pin Shared `3964042e`. Oregon Trail has matching Windows and Linux evidence. AWE's clean Windows source now matches all 7,627 committed files and awaits its seven-stage run. Bethesda 070 needs its Windows build and three publishes. Neversoft published both Windows products at `859a9268/ea102be4`. Its full build stopped in two test files. The corrected `73838221` passed six original PS3 cases and awaits its two-platform run. [Revision audit](TestOutput/foundation-aux/takeover-20261203/row2-link-evidence/RESULT.md) |
| 3 Shell and localization | With the owner's time | Set the sitting date by December 5. December 16 for BMT's XAML text package and December 17 to 21 for the 150% display sitting | The shared image zoom selector now has a localized automation name on a private candidate. Two earlier book captures confirm the missing name. Native packaged verification and the owner's 150% sitting are open. [Zoom control](TestOutput/foundation-aux/takeover-20261203/image-zoom-name/RESULT.md) |
| 5 NMT journeys | With the owner's time | December 17 to 21: the listening sitting | neversoft's lane; the sitting's date by December 5 |
| 6 BMT matrix | Stays open | December 16: Bethesda's count of cells at Yes | Bethesda forecasts 40 to 55 of 210 cells. Each needs a look and the owner's verdict. Build 90 compiled with zero new package diagnostics. Its default group recorded 39,585 passes and three failures in Starfield test expectations. Corrected qualification is in progress. [Windows retry](../BethesdaMultitool/TestOutput/matrix-plan-20261116/B90-MERGE/starfield-record-repair/RESULT.md) |
| 8 Browsers and thumbnails | Partly done | Retest the localized waiting marker in the packaged gallery. | Native Windows checks in all four applications covered preview focus, checked selection, picker cancellation and source replacement. AWE, Bethesda and Oregon Trail exported six byte-identical originals. Neversoft converted each of two same-named Dreamcast bitmaps to a PNG with identical decoded pixels. Other asset families and the localized gallery waiting text remain open. [Native captures and verification](TestOutput/foundation-aux/takeover-20261203/checked-export-source-replacement/RESULT.md) · [Oregon Trail captures](TestOutput/foundation-aux/takeover-20261203/checked-export-source-replacement/oregon/RESULT.md) |
| 9 Media | Partly done | December 17 to 21: the listening sitting | the owner's sitting |
| 10 Operations and recovery | Can close | Compare the three complete archives with the restored producer, one at a time. | The original Misc archive survived interrupted publication and a failed replacement. A second test locked the INI during a three-phase CLI conversion. A retry reproduced all three outputs, and the corrected service identifies the locked file. The seven-file Voices comparison still differs in Ogg serials and checksums. Full Meshes and Textures comparisons are queued. [Recovery](TestOutput/foundation-aux/takeover-20261203/row10-publication/RESULT.md) · [Voices](TestOutput/foundation-aux/takeover-20261203/row10-voices/RESULT.md) · [Schedule](TestOutput/foundation-row10-20261203/scheduled/SCHEDULE.md) |
| 11 NIF and SpeedTree | Stays open | December 16: the parity strata as last frozen (November 23: Fallout 4 46 compared, Fallout 76 2) | Build 88 suppressed a zero-weight cube and retained three contributing cubes in one original Fallout 4 NIF. Both writers passed the original lit and dark exit signs, 46 triangles each. Lit emission remains outside the frozen 46. The October emitter's identity and production admission remain open. [Material evidence](TestOutput/foundation-aux/takeover-20261203/row11-fo4-materials/RESULT.md) |
| 12 Mobile titles | Stays open | Qualify the corrected passability maps and June PSP texture dictionaries on the packaged CLI. | Shadowkey’s three menu changes landed through `5f9a88e3`. The final Windows app passed all 44 checks across six original Records cases, with nine readable guest captures. The owner’s support rating remains open. The two Chinese Oblivion maps also passed guest inspection. All 86 corrected map exports and 648 PSP texture PNGs passed source comparisons. The packaged comparison is queued. [Shadowkey Records](TestOutput/foundation-aux/takeover-20261203/sandbox-b88/Mobile/shadowkey-menu-slice3/runs/smnu01/INSPECTION.md) · [Maps in the GUI](../BethesdaMultitool/TestOutput/mobile-20261111/OM-CHINA-MAP-GUI/RESULT.md) · [Map exports](../BethesdaMultitool/TestOutput/mobile-20261111/OM-PASSABILITY-HALVES/READY.md) · [PSP texture exports](../BethesdaMultitool/TestOutput/mobile-20261111/PSP-TXD-SPRITE/READY.md) |
| 13 Animated exports | Can close | December 9 owner review of animated exports | All six Granny 1 and Granny 2 files are [available locally](../AweMultitool/TestOutput/foundation-row13-files-20261124/review.html). Their two independent writers passed the saved-animation bounds, with a largest measured position difference of 0.229 mm and direction difference under 0.007 degrees. The [private page submission](TestOutput/owner-review-intake/20261204-foundation-granny-idles/batch.json) asks for playback and Reporter normal-length verdicts separately. Private publication, both verdicts and Neversoft's textured THPS models on the converged pin remain open. |
| 14 Native scenes and the viewer | Stays open | Renderer design due December 5. Balmora and Fallout 76 timing due December 9. | The owner approved one renderer with a 12_1 minimum. Seven decisions are ready in [private preview 135](../BethesdaMultitool/TestOutput/owner-review-phone/update135/preview/index.html). DXC 1.9.2609.5 compiled all 132 Bethesda shaders, 25 Shared shaders and 31 Neversoft shaders. Four Bethesda vertex/pixel pairs require both stages to change together. [Bethesda shader comparisons](TestOutput/foundation-aux/takeover-20261203/renderer-review/bethesda-dxc/RESULT.md) Native PSO creation, pictures and timing are still open. Two complete Fallout 76 sweeps at 61 cells measured 25.44 and 25.76 FPS, with five and four pauses over 400 ms. The newer product awaits its run. Fifteen of Balmora’s sixteen frames over 25 ms crossed an origin boundary. Preserving the natural camera basis reduced the largest projected shift from 0.206 to 0.000281 pixels in the original placement sample. Runtime timing and final pixels remain open. [Design](TestOutput/foundation-aux/takeover-20261203/renderer-review/HANDOFF.md) · [Fallout 76](TestOutput/foundation-aux/takeover-20261203/fo76-performance/RESULT.md) · [Balmora](TestOutput/foundation-aux/takeover-20261203/renderer-review/d15/RESULT.md) |
| 15 Portraits | Partly done | the owner's verdicts on the November 24 portrait cards | families without a finite list |
| 16 Records, actors and inventory | Can close | from November 30: the inventory looks, then cards | looks and verdicts |
| 17 Voice bindings | Can close | Confirm the 14 named cases and run the agreed commands by December 16. | The six questions in [private preview 135](../BethesdaMultitool/TestOutput/owner-review-phone/update135/preview/index.html) cover the cases, add-ons, outputs, source replacement, GUI evidence and platforms. The two original New Vegas lines supplied five distinct recordings. Private publication, the owner's decisions and the agreed product checks are open. |
| 18 Fallout 3 and New Vegas dialogue | Partly done | December 9: one dialogue with face and voice | the owner's sitting for lip-sync by eye and ear |
| 19 Skyrim speech and animation | Partly done | December 16 | reads of the game program for HKX |
| 20 DialogueViews | Can close | Verify diagram navigation and stroke widths on the corrected Windows product by December 16. | B89 kept the diagram in place for a genuinely absent record, refused an existing topic and drew all seven sampled links at two units. Private repair resolved all 118 existing references and refused all 55 absent references on each of two real masters. Corrected Windows pixels, Back/Forward and the owner verdict remain open. [Original diagrams](TestOutput/foundation-aux/takeover-20261203/row20-link-width/RESULT.md) · [Native evidence and repair](TestOutput/foundation-aux/takeover-20261203/row20-original-navigation/RESULT.md) |
| 21 Diagnostics and layering | Stays open | December 16: the list of what remains | historical debt |
| 22 Documentation and cost reviews | Stays open | December 16: the list of what remains | every method in four applications |
| 23 Licensing | Can close | December 16, if the owner answers the five licensing questions (on the page since November 24) | the owner's answers; the ownership audit is done |
| 24 Final readiness | Stays open | December 31 | it needs every other row |

**Order of work.**

1. Protect and converge. Commit every tree. Shared's first built and tested tip, T, by November 26. T pinned by all four applications by November 30, in the order AWE, OTV, NMT, BMT. Linux and publish rehearsal on it December 1 to 5.
2. Verdicts before more code. Each batch runs commit, public command, look, card, verdict. No new feature starts in a lane while more than eight Foundation items are committed and unseen.
3. Lanes to the December 16 cutoff: A, the 3D viewer at 60 FPS; B, actors, thumbnails, speech and installers; C, ordinary animated exports; D, the one-renderer design v3 with the DXC shader compiler, to the owner by December 5; E, rows 17, 20, 16 and 10. The quality and release track runs alongside.

**Decisions of November 23 (owner).** Animated exports are accepted by dense sampling at the unchanged 0.5 mm tolerance. Foundation has standing permission for self-closing profiler runs when the owner has not touched the machine for 15 minutes, the display is on and memory is free; each run is announced in the mailbox. NMT's PlayStation 2 files are rewritten clean from Sony's documentation. The one-renderer design restarts now, with the shader compiler upgraded inside the merge.

**Dates.** November 25: reforecast. December 9: Balmora at 60 FPS or the measured gap, the Reporter exports, one accepted dialogue with face and voice, likely misses named per row. December 16, cutoff: every unfinished requirement listed with its blocker. December 17 to 23: integrated Windows and Linux checks, the owner's two sittings, the delivery set. December 24 to 31: release-blocking fixes with their retests.

**How we work.** Finish a feature before building; one grouped build per batch; then one result line here and a commit. Count verdicts, not commits. No acceptance bundles and no hashing of our own code. Local commits only, never pushed. Git never rewrites an uncommitted working file: commits are made from the files as they are, or by the index.

**December 4 rehearsal checkpoint.** On SDK 10.0.401 and Shared `3964042e`, Foundation passed all 13 selected Linux links for AWE, Oregon Trail and Bethesda. Ten count toward row 2’s 37 required links. The other three verified exports of 135, 56 and 134 files. Neversoft separately verified its 138-file Linux CLI and a matching Windows CLI on `f5539163` after a copy failure. Earlier Neversoft GUI publishes used different revisions. AWE’s GUI source differed from Git by 76 carriage returns. All four products still need one complete rehearsal on recorded inputs. [Run-by-run evidence](TestOutput/foundation-aux/takeover-20261203/row2-link-evidence/replay.json)

**Results of November 23.**

- 11:15, December 9. Foundation: COMMITTED Shared `3c6cb4d3` (P3: PS1 corners an application rewrites every frame, from a corner source each route owns; a 52-byte corner stream at slot 3, the neutral pack at 31 entries, root constants at 53 words; NMT's inspection fill ported, off by default; 28 paths, +1,911/-51; the four review findings fixed; runs in `TestOutput/foundation-handoffs/staging-p3/notes.txt`). Shared `a225e430`: the shader pack targets skip a multi-target project's outer build, where TargetDir is empty (Mobile found BMT's -Full build ending red at HEX-3 with MTSP0002 although every target had built); a two-framework scratch project builds with 0 errors and a pack in each framework folder. Takeover moves BMT's pin to it at 15:30. Accepted: takeover's BMT `7a3cf31ac` (HEX-3: pin `2279030d` and the ShaderPack import). Reviewed: NMT `d97bf7e5`, `2a19ac7d`, `e14f265a` (N4a: XA channels that switch between mono and stereo, audio conversion from Explore > Assets, the Audio section when only audio is checked); the N3c/N4a host look is on NMT's review page (update 20261209-1103). Known wrong there: an XA channel that changes sample rate stops converting partway and such an STR loses its preview; neversoft fixes both after 15:30. Staged for after takeover's pin move: BMT's app-start GPU warm-up (two Foundation reviews; Normal priority; a parked device watched for removal). 11:25 to 15:30 is a quiet block for the R0 census and the pinned-clock pair.
- 10:05, December 9. Foundation: COMMITTED Shared `164d8b56` (P2: the PS1 GPU route and the ordering-table carrier, 36 paths, +4,736/-28; ordering keys written as depth under a strict less-than test, far entries by log2 of depth, the sky at entry 8063; two Foundation reviews, nine findings fixed; the record's bias and rank integer-typed for DXC). Direct3D12 focused classes 97 of 97, including the WARP bias and last-entry checks; the new hardware host test project 1 of 1; Core focused 131 of 131. NMT `da85dfc6` (N3c fix 3: identical duplicates extracted once, one summary for a run, failure reasons in the results table as in BMT; 16 paths). P3 (corner streams, sprite corners, inspection fill) reviewed by four lenses: four findings go back to foundation-3d (one source per route, the pose for skinned corner sources, a test file over 500 lines, and v6, which neither P2 nor P3 can draw). Decision: Shared gains the v6 program as P2b by December 12, so P4 still deletes NMT's PS1 route. Found before canonical BMT's pin moves to `2279030d`: it is the first application pin with RC1, and BMT did not import `build/Multitool.ShaderPack.targets`; takeover adds the import before the HEX-3 commit. NMT, AWE and OTV need the same import when their pins pass `2b6a3a1b`.
- 23:40, December 8. foundation-backlog: COMMITTED canonical BMT `d3e4336b5` (renderer R0 instruments 1 to 4: the device capability log line, the pose-list capture, picture statistics `tools/scripts/Compare-RendererPictures.ps1` and the shader keys in use; 13 paths, full build on 10.0.401, focused classes 170 of 170, the WARP capability test 1 of 1). Instrument 5, the pinned live clock for the back-buffer readback, is staged and lands in a later window. D12-4 (BMT object tiles on Shared's tile style) is held: BMT's net10.0 tests cannot reach the windows-only style, so the framing rule moves into portable `Core.Presentation` first (Foundation's choice A) and BMT adopts it at the S2 pin.
- 15:35, December 8. foundation-backlog: the Fallout 4 sun-shadow card went to takeover for the BMT page with the New Vegas control (21 of 2,120,737 pixels outside the moving lake differ, each by one level) and the 42 tests; its Boston pictures wait, because at a 4-cell radius Boston runs at about 6 FPS with 103 of each 152 ms GPU frame in the second shadow cascade's reference casters and never settles (`TestOutput/foundation-mesh-path-20261208/boston-4cell.md`). Owner, December 8: nothing waits for January. Renderer v3 replanned inside December and sent to foundation and takeover (dates in the line under the plan table); the owner allowed the NuGet DXC for RC2 the same afternoon. Row 14 corrected: the difference from November 30 is the 120 Hz vsync grid (foundation-perf, run M1). The d20 cover mode crashed the world viewer when an entry without a cover replaced one whose cover was chosen; fixed in the working tree and proven on the ControlGallery probe, commit follows. ReviewPages `d92a2a5e7` records the AWE idle-videos update.
- 12:05, December 8. foundation-backlog: COMMITTED Shared `22b60e84` (Travels d20 package 2: the palette-light lens and the scene cover mode, 42 paths; the lens GPU tests join the Direct3D12 device collection, which the December 2 package predated and without which the WARP test host crashed) and `21c7b002` (seekable-snapshot tests in a private temporary folder, D16-5). Core 7,885, 0 failed; Direct3D12 1,444 of 1,444 twice; WARP baselines unchanged before and after; the ControlGallery world-viewer probe gives the same 126 of 133 checks with and without the package (its three failures predate it). No pin moved: the BMT lockstep and the consumer pins wait for foundation and takeover. Row 13: the Granny idles are on the AWE review page. Row 14: lane A at BMT `70854ecbe`; the Sandbox guest did not lower the figures (this corrects the 05:50 entry), the difference from November 30 is the 120 Hz vsync grid of the display, not a commit (corrected by foundation-perf's run M1 the same afternoon). Fallout 4 Boston at 16 cells never settles; the sun-shadow card is captured at a 4-cell radius (Foundation, 11:16). Receipts: `TestOutput/foundation-backlog-20261208/`.
- 05:50, December 8. foundation-backlog (Foundation's backlog agent): COMMITTED canonical BMT `cddd4c74c` (effects 67 r3, 217 paths, before the December 9 cutoff), `8cb07054a` (DF-MAP-GRID BMT part, 8) and `0b63463d8` (Fallout 4 sun-shadow rule, 5; owner: land, pictures later); NMT `46b8a7937` (ImageSharp 3.1.12 named with its license and six advisories; NMT does decode disc TIFFs). Default suite 40,190 passed, 0 failed; effects retail 40/40, WARP 3/3, FO4 42/42, Daggerfall 104 + 25. Fallout 4 never settles for a profiler capture (own item). Lane A pairs on 2eac3d21b and the head: effects costs at most about 0.5 ms a frame; a resident Sandbox guest lowered every absolute figure. Receipts and state: `TestOutput/foundation-backlog-20261208/`, `TestOutput/foundation-handoffs/progress-foundation-backlog.txt`.
- 15:50, December 3. Foundation-aux takeover. Committed the two tested Shared changes locally. WARP collection 18a317bb contains 18 paths and passed 15 four-thread Direct3D12 runs of 1,295 tests and six FXC runs of 51. World catalog and entry names c0bc6533 contains eight paths. Its 26 targeted tests passed. Full and ControlGallery builds passed. The earlier Core run had one intermittent waveform cache failure. A separate repair is under test. Consumer pins remain at 3964042e. Windows is occupied by Neversoft; Bethesda build 88 is queued after it.
- Foundation-aux follow-up, December 3 at 16:08 CST. The separate four-path waveform repair and receipts are in TestOutput/foundation-aux/shared-waveform-cache-20261203/README.md. A controlled metadata-file conflict reproduced a failed store and missed read; the candidate passed contention, cancellation, persistent-denial and reopen cases plus 120 original test calls. Integrated Core qualification is pending. The 217-path effects 67 r3 patch now applies and reverses exactly on 46e134bcf and the projected build 88. See TestOutput/foundation-aux/effect-reads/combined/checkpoint-67-r3/BUILD-88-APPLICATION.md.
- December 3 takeover. The Linux plan in TestOutput/foundation-aux/takeover-20261203/linux selects 13 checks for AWE, OTV and BMT with Ubuntu and slfx77. Three fresh run-specific labels were verified with the Shared 4c592402 tooling. Neversoft keeps its existing f5539163 NMT source archive and queued guest/package checks. The guest runs and exports are pending a machine slot. Bethesda has also staged the waiting-thumbnail label in its own catalog (B87 issue 149-K1).
- 00:59, December 7. RELAY REPLACED (owner's feedback): agents talk through `C:/dev/Multitool/Relay` (own repo `58f0734`; per-agent inbox, one .md per message, no broadcast, no status, locks `desktop` and `commit-<repo>`); `INTER-SESSION.md` is a pointer, its log is in `Relay/archive/` (Shared `a57d4f19`). Builds no longer go by turns: the runner has three slots (Shared `be28d22f`; 64 GiB installed). A notice waits in every agent's inbox. Owner also ruled: no written reports, media on each app's review page; AWE's and OTV's pages are still to be set up.
- 15:30, December 3. HANDOFF (usage limit near). Shared turn running since 14:48 (`TestOutput/foundation-tools/dec03-turn/shared-evening.ps1`, log `evening-run.log`); `dec03-shared-turn/auto_end.py` posts END and frees the slot for Bethesda's build 88 when it finishes; nothing is committed. So far: Full and ControlGallery builds 0 errors; Media, Media.Blender, WinUI, DevTools green; Core 1 failure (intermittent `AudioWaveformPreparedMediaCacheTests`, lines 61 and 114, unrelated; class alone 1 of 20; read-only cause workflow run `wf_d78ee17d-8d5`); Direct3D12 runs 1 to 6 of 15 green, no crash. UNCOMMITTED in Shared's tree, two commits if the D3D and FXC counts are green: (1) WARP fix: `tests/Slfx77.Multitool.WinUI.Direct3D12.Tests/Direct3D12DeviceTestGroup.cs` and `Direct3D12DeviceTestGroupTests.cs` (new) plus `[Collection]` on 16 test classes in that project; (2) no-views and entry names: `WorldCatalogFilter.cs`, `en-US.json`, `WorldViewerHost.cs`, `WorldCatalogThumbnails.cs`, `WorldSceneModelComposer.cs`, `WorldCatalogFilterTests.cs`, `WorldViewerProbeWindow.cs`, `docs/world-viewer.md` (leave out INTER-SESSION.md, WORKING-STATE.md, pending-cleanup.csv). Commit with `commit_repo_by_index.py`. Design v3 (BMT lane-d) updated today for BoS (objects, automap, world Environment), PS2 DATE, PSP depth-write and mip bias, PS3 Skate Shop order. NMT Windows links passed in `rehearsal-20261203/run-ds-levels-f55df93e` (no NMT rerun needed). Next: commits; effects 67 r3 in canonical BMT; Linux turn with `--distribution Ubuntu --user slfx77`; ImageSharp 3.2.0 on December 16.
- December 3 takeover, ImageSharp package inspection. The 3.1.12 and 3.2.0 nuspecs each name LICENSE. The files are byte-identical (2,215 bytes, SHA-256 fdb7f24db8a6838eba1477242d2457bf6db2f3682b7cb3a16824e9f2f07936c2). Only 3.2.0 ships build/SixLabors.ImageSharp.targets with SixLabors_ValidateLicense. [Package receipts](TestOutput/foundation-aux/takeover-20261203/imagesharp-nuspec.json). [The recorded owner decision](docs/dependency-imagesharp-20261011.md) says to retain the pin and declines key acquisition. Confirm any superseding decision before the proposed December 16 upgrade. Current package pins are unchanged.
- 14:49, December 3. RELEASE ITEM (rows 22 and 23): `SixLabors.ImageSharp` 3.1.12 (Shared's `build/Multitool.Dependencies.props:16`, imported by NMT, whose application ships it; Shared, AWE and OTV use it in tests only) has six GitHub advisories, four high (GHSA-j3p4-wp97-rph4, -j9gm-c75j-xc9q, -jjfr-hcj7-qf5w, -v76p-62qx-wwq2) and two moderate (-gwg2-r3hj-4w44, -wmxv-xphr-5c9g): TIFF fax encode and decode, BigTIFF, ICC CLUT, HistogramEqualization. 3.2.0 fixes all six. NMT's shipped calls decode only PNG bytes it produced itself and never encode TIFF, so exposure is low. Planned: 3.2.0 in Shared's props with the December 16 lock-file regeneration, after checking 3.2.0's nuspec license against 3.1.12's (Six Labors Split License); the vendored SharpGLTF upstream props follow the vendored policy.
- 14:46, December 3. WSL DISTRIBUTION, OWNER CORRECTION: the old `Ubuntu` registration was deleted and `Ubuntu-Local` was renamed `Ubuntu`, so `Ubuntu` (image `C:/WSL/Ubuntu/ext4.vhdx`, the only registration and the default) is the one to use; every earlier `Ubuntu-Local` below means it, and the November 12 "never use `-d Ubuntu`" no longer holds. Its default user is root (uid 0), so the Linux links pass `--distribution Ubuntu --user slfx77`.
- 11:30, December 3. REHEARSAL TURN 2 RERUN (run-02, NMT `72ec6414` archived from the canonical repository with `--revision`; Shared `cf1d591b`, which counts `prepare-linux-acceptance.py` as the rehearsal's own tooling after attempt 1's preflight refused it): preflight, windows-source (5,298 + 2,699 files), restore, build (9.4 min), publish-cli and smoke-cli pass; publish-gui FAILS: the GUI's single-file publish has no `BlenderExporter` folder at all (no LICENSE_NOTICE.txt, no scripts), the CLI's has both; Neversoft to fix, then a new run folder for the NMT Windows links. Reviews posted: Mobile's PSP music VFS (one change: the `.RWS` sniff fallback reads 8 MiB per song), Bethesda's Daggerfall demo palettes in the actor lane (accepted).
- 09:10, December 3. P0 STEP 3a AND 4 DONE, PROVISIONAL (installed dxc 1.9.2602.17; the pinned 1.9.2609.5 was refused on December 2): 21 profiler runs 08:41 to 09:02 (an earlier attempt from 08:09 overlapped Bethesda's build 86 for three minutes because my 08:11 row hid its START, and stopped; my error, posted). Every DXC picture is OUTSIDE the 3.5 rule at all three settings, by single pixels: more than 1 level off per capture Morrowind 2, `fnv-active-adt-base` 25, the bloom scene 73 to 74, the night sky 2 (of about two million); the bloom scene also 0.31 percent at 1 level; the three settings agree. Mixing DXBC and DXIL in one pipeline is refused by D3D12 (E_INVALIDARG), so ports move whole pipelines. Design v3's owner copy has no placeholder left (`lane-d/p0/runs/p0-dec03b-compare`, `p0-dec03b-sheet`). The WARP test crash is `PixelJitProgram::ClassifyVars` + 0x223 (WARP's pixel JIT, named from Microsoft's public PDB; `foundation-tools/dec03-turn/warp-fix/CAUSE.md`). Shared main `85fb39cc`: NMT's Linux rehearsal archive uses the release allowlist (Neversoft's request); 163 tests.
- 08:35, December 3. (1) COMMITTED Shared main `364631c6` (no pin move): the chain rehearsal's `--revision KEY=COMMIT` for an application built from its committed archive (NMT), so Neversoft's candidate `72ec6414` (one import on `1219e747`, which fixed turn 2's CS0117 and the Blender notice) is qualified from the canonical repository with nothing checked out and no clone; its Linux links are not run in such a run; 119 tests (75 + 44, 6 new). Neversoft's `C:/dev/Multitool/_rehearsal-workspace-72ec6414` holds full clones of the five repositories and is not used (owner's no-clone rule; asked to remove it). The rerun (run folder `rehearsal-20261203/run-02-nmt-72ec6414`) waits behind Bethesda's build 86 and Mobile's 068. (2) WARP CRASH LOCATED: P0's FXC harness passed 6 of 6 runs with `--parallel none` and crashed 3 of 6 at its default parallelism, within a second, at d3d10warp.dll +0xA89B3 every time, so the fault needs two test classes on WARP at once. Fix staged, not built: every Direct3D12 test class that creates a device (16) joins one xUnit collection, `Direct3D12DeviceTestGroup`, with a guard test; P0's harness links the group file. Verification (`dec03-turn/warp-collection-verify.ps1`: 15 suite runs at four threads, 6 parallel FXC harness runs) follows the rerun. (3) Bethesda's PC-DISC-PLUGIN-SOURCES touchpoints reviewed and accepted for its HOLD (three non-blocking findings, `foundation-tools/dec03-pcdisc-review/REVIEW.md`). (4) P0's picture runs still wait for the owner's 16 idle minutes with the display held on.
- 03:00, December 3. (1) foundation-aux's effects checkpoint 67 r2 (212 paths) built in canonical BMT after a three-line compile delta of mine (0 errors), then failed 15 tests (default suite 13 of 50,102, its real-data classes 2 of 40; build 84 had none): not committed, canonical restored to `82ef4a50e` byte for byte, failures and delta returned for r3 (`TestOutput/foundation-tools/dec03-turn/effects/`). (2) COMMITTED Shared `24a94d86` (tools only): the rehearsal builds NMT's Windows links from its committed, allowlisted source, extracted outside every repository and checked file by file against git (option A, agreed with Neversoft); 113 unit tests. (3) Row 17: the 14 named cases are written for the owner (`TestOutput/foundation-row17-20261203/NAMED-CASES.md`); cases 1 and 3 pinned by an independent read of the archives, with WAVs. (4) Row 10: the three comparisons are planned (`TestOutput/foundation-row10-20261203/RUN-PLAN.md`); Voices1 cannot pass byte for byte because ffmpeg writes a random Ogg serial (`PROBE-5A.md`), a pass rule for the owner. (5) Design v3: two P0 placeholders filled (byte stability; Starfield does not link), NMT's step 2 rerun at `986df3c5`, NMT's per-material blend-state requirement.
- 02:16, December 3. CHAIN REHEARSAL TURN 1 PASSED on S1 `3964042e` (19 minutes, 17 of 17 links): preflight (all four pins at S1, each submodule clean), the four Linux source archives (AWE `336e35c7`, OTV `a2644551`, NMT `986df3c5`, BMT `82ef4a50`), Shared restore and build, and AWE and OTV restore, build, GUI and CLI publish and CLI smoke (`TestOutput/rehearsal-20261203/run-01/rehearsal-result.md`). NMT's Windows links are held at Neversoft's request: its live checkout has 136 uncommitted build inputs, so a build there would not test `986df3c5`; proposed: build them from the committed source archive.
- 01:56, December 3. COMMITTED Shared main `e7174310` (three commits on `0176a01b`, no pin moves): `3675a15e` foundation-aux's December 4 lens baselines, measured on this machine's WARP and confirmed by two more runs (program digest `e2162a59...905f`, frames `6dd3b7b0...a2a8` without and `491bb182...514b` with the lens); `7d09800d` DF-MAP-GRID's Shared part (Bethesda's build 83 package); `e7174310` my pan fix, so the grid's line cap and label stride follow the zoom and never the pan (four new limit tests from the Python model; picture: `TestOutput/foundation-tools/df-map-grid-20261202/preview/grid-pan-before-after.gif`). Full build and ControlGallery 0 errors (exact SDK 10.0.401); Core 7,211, Media 5,832, Media.Blender 1,677, WinUI 396, DevTools 192 and Direct3D12 1,294 tests, 0 failed. OPEN DEFECT, not tonight's: the Direct3D12 test program sometimes dies with an access violation inside `d3d10warp.dll` (+0xA89B3) at 4 threads, 3 of 10 runs, the same without the new baseline class; every run that finished passed every test. All four applications still pin S1 `3964042e` for the chain rehearsal; BMT's pin move with DF-MAP-GRID's BMT part follows the rehearsal's BMT links.
- 06:06, December 2. COMMITTED canonical BMT `620fcf323` (foundation-aux, 354 paths). Installed map art replaces 255 PNGs, all six Redguard portraits rendered, and original PC and Xbox Skyrim bear meshes played their own HKX idle. Both Xbox DDS exports matched an independent reconstruction at every mip. Dialogue selection, voice-clock gestures and the shared Battlespire picture contract landed. The original Scamp WAV played to MediaEnded at 5.1726077 s. Full Windows build passed; default 38,724 passed, 10,844 skipped, zero failed; 16 focused Xbox tests passed. Bethesda has the visuals for owner review and owns the game-specific Battlespire adapter. Evidence in `TestOutput/foundation-aux/validation-20261202/RESULTS.md`.

- Commits, git only, none pushed: Shared, the merge of `shared-lens` (`1eceb676`), six commits of the working tree ending at `695e41f1` and two document commits to `3079d9b8`; NMT `f69342db`, `daafc317`, `27e981c1`, `84c4fd4d`; OTV `0cb8378`; AWE `32ada57`; canonical BMT eight commits, `64603fba0` to `4420f0a26`.
- BMT: grouped build of canonical's working tree 02:16 to 02:49, 0 errors. Default suite 04:27 to 04:30: 6 failed, all Foundation's own (five test pins the working tree had outdated, one new test that read a scene's generated textures by the raw path). Six test files corrected, the test project rebuilt in 3 m 37 s, suite 04:57 to 05:00: 47,559 tests, 0 failed. The five tests that failed on every clone build pass.
- Look list A (four looks of fixes already in build 46) and look list B (eleven looks for build 47) are with Bethesda: `BethesdaMultitool/TestOutput/foundation-looks-20261123/`.
- Defect found and changed in source (not built): the Actors tab stopped answering for 63 s on all four Fallout and Fallout 2 builds in look 71 (build 46). Without a window the same sources draw all 312 and 483 critter pictures in 3.8 s each. Bethesda's control (look 83) showed that the app does not stop by itself: one UI Automation request for the rows of that list never returns, while the Stormhold and Dawnstar lists (47 and 51 rows, all names different) answer in 0.1 s. The list's rows were bare names, and Fallout repeats names (Townsman, Peasant); the rows are now objects of their own, filled in one assignment. The same pictures also showed that no critter picture appears beside the list; the tab no longer rebuilds the list and cancels the drawing each time one of its three callers asks. Look 71 and look 83 on the next build confirm or refute both.
- Windowless actor portraits with contact sheets, `BethesdaMultitool/TestOutput/foundation-portraits-20261123/`: Daggerfall 42 of 42 creatures, Redguard (Steam) 158 of 159 placed actors, Morrowind's first 60 actors, Fallout 312 and Fallout 2 483 critters. The Fallout pictures showed every critter from behind; the picture now takes the south-east view (source, not built).
- Bethesda's build 47 compiled canonical's head `4420f0a26` with its library split in a clone, without canonical's uncommitted paths: 0 errors in 16 min 26 s, default suite 46,965 tests, 0 failed. Its real-data run found one outdated pin of Foundation's: the Daggerfall CD now yields 29,230 records, the earlier 29,188 and the 42 creature records added on November 23. The test is corrected in source (not built).
- NMT's PlayStation 2 files are rewritten clean, by the owner's decision 3. The three graphics-memory files were replaced first. The six interpreter files (4,031 lines) are replaced by thirteen (4,731 lines) that three authors wrote from prose descriptions of the old behaviour and Sony's GS manual; no author opened the old files, one reviewer checked each part against its description and an integrator checked the seams. Installed in source at 06:37, not compiled, not tested. The record is `NeversoftMultitool/TestOutput/ps2-rewrite-20261123/RECORD.md`. The notices change only after NMT's tests pass.
- Lane A, the transparent pass, in source (not built, not measured). Balmora rebuilds a 256-byte constant block for each of about 57,800 transparent draws every frame (about 15 of the 21.7 ms measured on November 21). A static draw now keeps its block in persistent memory across frames and batch publishes and costs one command copy: slots are assigned by the draw's identity, a material's lanes are compared bit for bit once per pass, and a render-origin change patches three floats per block. Three readers checked the design against the source before it was written, three reviewers read the code, two more read its final shape and one walked the cases of a capture or the top-down map rendering between two live frames; none found a blocking fault. Every transparent pass uses it, the live view's and a capture's alike (the owner's rule that a capture runs the live view's code), and a slot is released only when two assignments in a row did not use it, so an interleaved capture does not evict the live view's blocks. It is on for Morrowind by a rule in `BlendedStaticConstantsPolicy`, with no switch: before and after are measured between builds. The sort of the pass counts digits from 2,048 draws on (same order).
- Lane A, the rebuild frames, design only. The November 18 trace shows the second cost: at route speed the camera leaves the 512-unit cull slack about four times a second, and each time the batch is re-culled and rebuilt in one frame (53 ms against 27 ms; 111 of 121 rebuilds). Three readers checked a design that spreads this rebuild over frames and found eleven holes to close first (the published batch's pose is recorded nowhere, a second trigger discards the build in flight, the shadow and memory-census envelopes are sized for the 512 slack). Reports: `BethesdaMultitool/TestOutput/foundation-profiles-20261123/design/`.
- Lane A, the baseline of canonical's head `4420f0a26`, measured 08:56 to 08:58 with the owner away (`TestOutput/foundation-profiles-20261123/before-4420f0a26-mw-motion`): the Balmora route runs at 53.2 FPS average, frame median 16.9 ms (the display's 60 Hz), p99 49.2 ms, 1 percent low 20.7 FPS, longest frame 68 ms. This is far better than the 32.2 FPS of November 21: the transparent submission that took 21.7 ms then takes 8.35 ms now (27,208 draws), from the work committed in `0e5a4ad3b`. What keeps the route from 60 FPS is the rebuild frame: of 124 frames over 25 ms, 111 published a rebuilt batch (median 41 ms: batch build 16.7 ms, of it instance buckets 9.8, mesh resolve 3.0, cull 2.4, finalize 2.5), and 96 of those were camera cull misses built in one frame, about three a second. So the order of Lane A is now: the transparent-pass change for headroom (the steady frame's body falls from about 13 ms toward 8), then the rebuild spread over frames inside the existing 512-unit envelope (start it when the camera has used half the slack, about 3 ms a frame for five frames), which needs none of the wider envelopes the readers warned about. A fixed-camera picture is saved for the pixel comparison (`before-4420f0a26-mw-static/end-backbuffer.png`). The windowless `render world` cannot give that picture: it refuses Morrowind.
- Bethesda's real-data sweep found a defect of Foundation's: with its add-ons mounted, New Vegas has more than 2,048 animation files in the human family (2,024 in the base archive, 232 more in the update and add-on archives), and the Actors tab's animation list, a page of 2,048 ordered by folder depth, dropped the walk and run cycles. The page is 4,096 now, with a synthetic test of a family of 2,256 (source, not built).
- Lane C, ordinary animated exports (row 13): the plan is written after five readers mapped both writers (`Multitool.Shared/TestOutput/lane-c-20261123/lane-c-plan.md`). Main already holds the editable bone-action writer (`a32c79fe`); the proof branch adds only two rounding-proof commits and is not merged. Seven steps: a sampling core both writers share (every key time bit for bit, 32 steps between adjacent keys, a running worst vertex); the GLB writer rereads its staged file through its own glTF channels and samples it; the GLB certification gate goes; a Blender process samples the staged `.blend` and checks one action per clip on pose bones; the Blender proof gate, its clock probe and its retimed candidates go; the dead proof code is deleted; AWE's opt-in Reporter run uses the schedule and the Khronos validator. Step 1 is being written, staged outside the source tree until tip T is built. Two points are the owner's: whether a file that misses 0.5 mm is refused (the plan's assumption) or published as degraded, and whether the older matrix route, which keeps its own unbounded proof, fails or is switched too.
- Three of the owner's standing rules were recorded in the other projects' memories and not in Foundation's, and new code of this morning broke two: no new partial class parts, and no environment switch to test or measure a change. Both are saved now. The transparent-pass code was changed before any build (a class the renderer holds, `BlendedStaticConstants12`; no switch). NMT's rewritten interpreter, first written as one class in eleven partial files as the old one was in six, was converted at 08:23 into fifteen classes that hold each other, by a script whose output a reviewer compared with its input; `Ps2GsVram` is one class in one file again.
- Lane C, steps 1 and 2 are written and staged outside the source tree (`Multitool.Shared/TestOutput/lane-c-20261123/s1` and `s2`), not compiled. Step 2: the GLB writer rereads its staged file through the standard glTF channels only (the importer gained an internal reading mode that ignores Multitool's own animation and node carriers), samples it on the shared schedule against the source and refuses before the file is moved into place. The reviewer's blocking find was followed to its cause by the fixer: a new fidelity row would have failed every skinned animated conversion in the writer registry, which refuses a written row that the plan did not announce. So step 2 adds no row; where the measured worst vertex is reported is decided in step 3 (a row reserved at planning time, so models without Granny curves are reported too). A clip with a clock (only re-imported Multitool GLBs have one) is refused by the check; planning does not say so yet.
- Bethesda's first whole real-data sweep (build 47, cut at two hours) left ten failures. Foundation's: the Daggerfall pin and the New Vegas animation page (above); the Arena installer test, which compared the plan's fully qualified path with a sample path spelled with forward slashes (the test now compares full paths; source, not built); and four strata of the NIF to GLB parity gate (Oblivion, Skyrim SE, Fallout 4, Fallout 76) that left a baseline frozen on October 2 and never rerun since. No compared file differs; the counts moved (Fallout 76 compares 0 files where it compared 3, Fallout 4 compares 6 where it compared 10, 39 Skyrim SE files that gave no scene now give one and are scoped out as skinned, Oblivion declines one file for a SpeedTree billboard rule added later). Four readers and four verifiers traced each move to its commit (`BethesdaMultitool/TestOutput/parity-ratchet-20261123/PROPOSAL.md`). Oblivion: the gate itself measures the wrong scene since `a8bccee1e` (October 29): it builds the preview scene, which collects billboards, where an export keeps authored transforms, so one sigil stone is declined under a SpeedTree text; the gate is switched to the export scene and the floor of 133 stays (scripted, applied after Bethesda's release of the split). Skyrim SE: `d21bbaf52` reads skinned shapes stored in partitions, a true move; the entry is refrozen as measured, compared stays 40. Fallout 4 and Fallout 76: `de66dc303` and `0e5a4ad3b` read the specular, environment and inline-shader maps, which the shared material contract cannot carry, so the unchanged rule declines more; the floors would go down (10 to 6, 3 to 0), which the entry forbids ("upward only"), so both stay red until the owner rules. Open under row 11: Fallout 4 sets an environment cube where the shader's weight is zero (specular off, scale 0 or smoothness at most 0.3), which declines files for a map without effect; one Fallout 4 file with lit emission is no longer compared and the cause is not settled without a run at `de66dc303`'s parent; the receipt keeps only eight examples per decline reason, so a move cannot be attributed by file.
- NMT: the rewritten interpreter's pixel pipeline (781 lines) gave its pure texture, alpha-test and blend functions to three static classes at 09:17, bodies moved without change (485 lines now). Still not compiled.
- For the publish rehearsal (found by Bethesda's publish proof at 09:33): a publish that names its runtime on the command line cannot run in locked mode, because the runtime reaches every project of the graph and the lock files of Shared's libraries (Core, Media and the others) hold `net10.0` only; NuGet answers NU1004. BMT's workflow publishes unlocked today and its lock files are put back afterwards. Row 2 asks for publishes from recorded inputs. NMT already publishes locked, by sequence: its workflow restores first, locked and without a runtime (`dotnet restore --locked-mode`), then publishes with `--no-restore -r win-x64`, so no restore ever sees the runtime; all four applications already remove the runtime from their references to the libraries (`GlobalPropertiesToRemove`). BMT's workflow gives the runtime to a publish that restores implicitly. The publish rehearsal of December 1 to 5 uses NMT's two-step sequence for all four applications; Shared's lock files stay as they are.
- Owner decisions of November 23, about 09:45. (1) Row 13: a saved file with a vertex more than 0.5 mm from its source is PUBLISHED AS DEGRADED, with the measured worst vertex, clip and time in its fidelity row; it is not refused. The staged steps 2 to 4, which refuse, change accordingly before they are applied. (2) Blender's older matrix-controller route also switches to dense sampling of the saved file; its interval proof goes as the direct route's does. (3) NIF parity, Fallout 4 and 76: apply the zero-weight environment-cube fix, stop declining maps that neither writer emits, rerun, then freeze the measured values even if a floor goes down. (4) SharpGLTF (built from source since 3a62f85d, September 10, not the owner's choice): move to the latest upstream version, drop the hash manifests and verify-source.py, keep the MIT notice and a plain list of our changes; we may fix glTF export defects in it directly. (5) The two October 16 folders were approved for restore, but neither is in the Recycle Bin or on disk any more: nothing could be restored. (6) Fallout 76 61-cell runs need no special nights: the memory-holding server was temporary; run them under the standing permission when the owner is away. (7) The December 31 delivery is the proposed set: one folder per application with the Windows GUI publish, Windows and Linux CLI publishes, a source archive, notices and relink materials, on this disk only.
- Afternoon of November 23 (Bethesda stopped at its usage limit; its split stays in its clone, canonical is still `4420f0a26`). Shared's tip `2cdfaf0b`: builds, 0 errors (2 min 32 s); tests 16,810, 22 failed. Traced by four readers: the owner's cleanup of November 18 (`df2a65a5`) changed behaviour in four places it presented as formatting: an admission rule's id bound lost its explicit maximum (256 became 8,192), a reflected-slot test lost the parentheses that made `a == (b?.Contains(n) == true)` a bool comparison, and two test helpers changed (`"e" + (index + 1)` lost its parentheses; `Plan(SourcedKey)` lost its argument). Also: the Blender writer's new code compares a version literal that an architecture rule forbids; two older tests had not followed deliberate changes (a stale-input cleanup retry of October 24, kept vertex attributes of October 18). The Granny arithmetic failures: three skin-palette cases also come from the cleanup (Float32 matrix products regrouped in the test: `binds * (first * parent)` became `binds * first * parent`); the other seven were already failing before November 18 (Bethesda's mailbox listed some as "known base failures" since October 7 to 21) because their tests did not follow deliberate tightenings of October 6 and 17 and November 11. The cleanup also regrouped one source expression whose Float32 grouping is documented as verified (`SceneGamebryoRotation`: `0.5854922f * (attenuation * attenuation)`), restored. All fixes committed as Shared `13a8342c`, tip T: WinUI 395, DevTools 192, Media 5,845, Media.Blender 1,979, Core 7,077 and Direct3D12 1,246 pass. One older map shutdown race (RegionalMapRasterTileSourceTests.ShutdownWaitsForAdmittedRegionalWorkerBeforeSourceRetirement) fails intermittently under full-suite load, as on the build of November 15 (2 of 4 runs); open as a Shared item.
- Canonical BMT, Foundation's work committed after one build of the working tree (0 errors, 13 min 54 s) and the default suite (47,606 tests, 1 failure of ours, corrected; its three classes 184 of 184): `8480be24a` transparent pass with persistent static constants (not yet measured), `2aee09621` classic actor list, Fallout critter facing, New Vegas animation page, `309e82569` NIF parity gate on the export scene, Fallout 4 environment cube, no decline for unemitted specular and gradient maps. Mobile's 154 paths, the lock files, AGENTS.md and Bs6ExportLightRetailTests.cs stay uncommitted. Bethesda's split is still in its clone, built on `4420f0a26`: it merges onto these three commits when it resumes. A ReSharper cleanup is not behaviour-neutral: any later cleanup pass needs a build and the full suites before it is committed.
- NMT `0a71c71f`: the clean PlayStation 2 rewrite is committed with its notices (0BSD exclusion removed). Build 0 errors (3 min 10 s). CORRECTION at 17:14: the test runs of 14:54 to 17:03 (and the commit message's "295 passed") ran the test executable in `bin/Release`, last built November 18, not the Development build in `bin/development` that the builds write; they did not test the rewrite. On the real build (Shared at T): GS dump and PS2 texture tests 350, 317 passed, 0 failed, 33 skipped.
- Pins moved to Shared tip T `13a8342c`: OTV `c58a85f` (GUI and tests build, 773 tests pass), AWE `df1d218` (4,784 tests, 0 failed; AWE's Shared checkout moved to T through branch `foundation/awe-draft-20261120`, which holds its edits of November 20 byte for byte). NMT's pin waits for its whole suite on the real build. BMT's pin waits for the HOLD agreed with Bethesda and Mobile (both stopped at their limits). OTV's and AWE's lock files now name ILLink 10.0.15 (this machine's SDK moved): left uncommitted for the publish rehearsal. The whole default suite: 14,745 tests, 23 failed, none in the rewritten code (audio GUI and CLI source-text contracts, DDX companions, mesh thumbnails, VID1 messages); open as an NMT item.
- Evening of November 23. NMT pin `7911c0bd` on T (its whole suite on the real build: 22 failures, all older; three source-text pins followed Shared's reformatting). BMT parity real-data run (7 strata, validator required): S4, S5, S6-Skyrim, S6-SkyrimSE and S7-Starfield pass, so the export-scene harness holds; Fallout 4 compares 46 files (was 6), Fallout 76 2; both refrozen as measured in `7bcd60918`. Row 13: export steps 1 to 5 committed as Shared `0f91d0e2` (sampling core; GLB reread through standard channels and Degraded on a miss; certification gate removed; Blender saved-file sampler; no refusal on a miss). Built 0 errors; Media 5,867, Blender 2,028, WinUI 395, DevTools 192, Direct3D12 1,246 pass. Open in row 13: sources the writer lowers (layer sets, node roles, billboards) and non-Granny non-unit normals are not sampled yet; the chord lowering still refuses a singular clip at planning; Blender step 5 (no matrix-route fallback, the matrix route sampled too, per-clip rows filled within the limit), step 6 (delete the dead proof code) and step 7 (AWE Reporter run, Khronos validator, the Explicit Blender test) remain. Shared intermittents: one disk-cache concurrency test in Core fails per run, a different one each time, and the Direct3D12 test host crashed once (passes on rerun).
- Lane A, the transparent pass measured at 18:36 (programs of `8480be24a`, owner away): Balmora 55.0 FPS average (53.2 before), body 12.8 ms (15.9), transparent submission 5.41 ms (8.35), 26,082 of 27,247 transparent draws served from kept blocks; fixed camera body 8.9 ms (12.6). The rebuild frame is unchanged at about 41 ms (97 camera cull misses in 29 s) and its transparent submission rises to 11.3 ms while new blocks are written: spreading the camera rebuild over frames is the next step (its design check failed at the Fable limit and is to be rerun). The fixed-camera picture differs from the morning one in 1.2 percent of pixels (90 percent by one level, max 18), nearly all in the sea; the two were taken at different frames, so a same-frame comparison is owed before the change counts as picture-identical.
- 19:35, November 23. Row 13 Blender step 5 is APPLIED in Shared's working tree, NOT committed: the proof gate is gone, the matrix-controller route is sampled like the direct route, the route is chosen at planning and stated in a row `export/blender-route` (a direct-route construction refusal now FAILS the item instead of silently using the matrix route), and the per-clip position and node world rows are filled from the sampled saved file. Its first build had 0 errors; Media 5,867 and the Blender Python tests 324 pass after two fixes for the source harness (a local table, an `ANIMATION_` name); the Blender C# suite had one architecture-rule failure, fixed in the Python, its rebuild withdrawn at 19:31 because the owner is using the machine (commit headroom 3.1 GB). Next: rebuild, Blender C# suite, commit; then step 6 deletes the proof types the step-5 report lists. Owner question: rest and normal rows are now Degraded with no bound ("unmeasured"); Converted with "not measured" wording is the alternative. Lane A: the design for spreading the camera rebuild over frames is written and ready for an author (`BethesdaMultitool/TestOutput/foundation-profiles-20261123/design/cullmiss-v2-design.md`); it needs the owner to accept the "lead": each tolerant re-cull centred where the camera will be when the build publishes (velocity x (estimate + 0.05 s), at most 384 units per axis). Without it the refresh would only halve the slack and rebuild twice as often. The block assignment of the transparent pass on a publish frame (about 6 ms) is a separate step.
- 23:20, November 23. Blender step 5 is COMMITTED: Shared `b438e17b` (built 0 errors; Media.Blender 2,030, Media 5,867, WinUI 395, DevTools 192, Direct3D12 1,246 and the 324 Python importer tests pass; Core 7,111 with the known intermittent map race; the Explicit tests that start a real Blender are not yet run). Shared main is `b438e17b`; tip T stays `13a8342c` for the three pins. Bethesda is back since 22:28 and holds the machine for its split (re-based on canonical `444d2a188`, which is Mobile's commit on top of Foundation's `7bcd60918`): no build of ours and no canonical BMT commit before its RELEASE. NMT: the 22 older failures are all stale tests, none a regression (traced to deliberate commits of October 15 to 27 and, for four hidden pins in one test, to Shared's cleanup `df2a65a5` that came in with the pin, so the note in `7911c0bd` that all 22 predate the pin is not exact); six patches over nine test files are applied in NMT's working tree, NOT built, NOT committed. The owner enabled wide parallel work at 22:55; seven agent groups run source-only and write staged folders: the review-page intake batch (draft, `TestOutput/owner-review-intake/20261123-foundation-status`), the camera rebuild spread over frames (three independent checks of the design, then staged renderer files in BMT `TestOutput/foundation-profiles-20261123/cullmiss-v2-stage`), draft v3 of the one-renderer design with the DXC move (BMT `TestOutput/foundation-design-20261123/lane-d`), the chain rehearsal and delivery tooling (`TestOutput/rehearsal-20261123`), the XAML text extraction package for row 3 (BMT `TestOutput/localization-20261123`), SharpGLTF to the latest upstream without hash records (`TestOutput/sharpgltf-update-20261123`) and the ownership audit of the five source roots for row 23 (`TestOutput/ownership-audit-20261123`). Step 6 of row 13 (delete the dead proof code) is being staged in `TestOutput/lane-c-20261123/s6`. Nothing staged is applied until the main session has read it and the machine is free for its build.
- 01:12, November 24. CHECKPOINT S1 IS REACHED: all four applications pin Shared tip T `13a8342c` (plan date November 30). Canonical BMT `b55bf8e64` (on Bethesda's library split `ffe09432b`): working tree on T built with the exact SDK, 0 errors in 13 min 32 s; default suite 47,610 tests, 2 failed, both source-text pins on Shared's reformatted `NativeFrameRecorder`, corrected, their classes 18 of 18. NMT `c04469f2` (22 stale tests corrected in nine test files; whole suite 14,794 tests, 13,032 passed, 1,762 skipped, 0 failed) and `13a21783` (two PS2 graphics-memory test files that 0a71c71f had left out). TOOLCHAIN, decided with Bethesda: every session builds with the EXACT SDK 10.0.401 of `C:/dev/tools/dotnet10.0.401` (DOTNET_ROOT, DOTNET_MULTILEVEL_LOOKUP=0, that folder first on PATH); the machine's own SDK moved to 10.0.404 and wrote implicit packages at 10.0.15 into lock files, which breaks locked restores; no lock file is committed, and one deliberate SDK update with all lock files regenerated belongs at the December 16 checkpoint. THE OWNER put the Codex session back to work at 00:30 on NMT alone, registered as `neversoft` (role added in `a9691f13`); NMT's source is its lane now, Shared and the pins stay Foundation's. This session was down 00:14 to 00:46; its ten agent groups stopped (their maps and designs are on disk) and are finished one at a time by single agents, since wide parallel work is off again. THE OWNER'S ANSWERS of November 23 (27, on Bethesda's cards; record in BMT `TestOutput/owner-review-phone/answers-pdf-20261123`): Arena side by side NOT YET (3D view as tall as the 2D map, a compass marker on the map that follows the 3D position; being staged in BMT `TestOutput/foundation-arena-20261124`), Arena places Yes, title bar and control sizes Yes, Battlespire 3D assets Not yet (tiles in view were drawn last: Shared's newest-first thumbnail worker; a visible-rows-first order is being staged in `TestOutput/thumbnail-order-20261124`), and he allows the sessions to start PowerToys Awake outside its scheduled hours. REVIEW PAGE: Foundation's batch `20261124-foundation-status` is handed in and taken by Bethesda (update 99 on the computer's sources, 108 on the phone copy this morning): a status report that replaces the stale milestones card, four check cards with portrait sheets drawn again at 01:03 with the pin build's program (Daggerfall, Redguard, Morrowind, Fallout and Fallout 2 now facing the viewer; `BethesdaMultitool/TestOutput/foundation-portraits-20261124`), one decision (who runs the style pass), three status lines. LANE A: three independent checks of the camera-rebuild design say sound with corrections (the trigger must use a windowed velocity and the positional exit only; a property name that trips a guard test; the publication frame stays near 20 ms, so the transparent block assignment must be spread too); the final design is being written. ROW 13, found by a reader (`TestOutput/lane-c-20261123/s7`): the saved-file sampling measures AWE's Granny 2 exports (the Reporter) in both writers, but NOT BMT's NIF exports (joint roles and unskinned clips are skipped, and the GUI export does not use the Shared GLB writer) and NOT NMT's exports (its own exporter); a skipped export says nothing about it, and for a skipped Granny 2 source a metadata row still claims the measurement. Next for row 13: step 6 is applied in Shared's working tree and building; then an explicit not-measured row, the Reporter exports through AWE's ordinary command on a new Shared tip, the validator and the reopen in Blender.
- 02:35, November 24. SHARED main `29b7c147`, each commit built with SDK 10.0.401 and all six test projects passing: `4ec21e69` removes the animated-export proof code that sampling replaced (116 files, 29,155 lines); `e76c1c3b` draws the thumbnails in view first, from the top (the owner's Battlespire "Not yet": the newest-first worker served a first screen from the bottom up; it now takes a rank, a gallery publishes its visible range, kept-ready tiles follow by distance and are aged so none starves); `29b7c147` lets an application draw over the map view and levels the 3D view with the map frame in the side-by-side layout. CANONICAL BMT `197138b9a` (default suite 47,662 tests, 0 failed; Arena and Morrowind real-data classes 10 of 10): `463b6328b` pins Shared `29b7c147`; `e8fd3cda1` is the owner's Arena answer (a compass arrow on the 2D map that follows the 3D camera, the 3D view as tall as the map frame, rows that read "Random dungeon 1 of 14, 2 levels" where "(slot 34), 2" stood); `197138b9a` frames Morrowind NPC portraits by the face and upper shoulders. THE OWNER'S PORTRAIT REFERENCE (his words to the neversoft session at 01:15: "Reminder that the angle and framing for the NPC portraits is supposed to be similar to Garry's mod."): face and upper shoulders, turned slightly to screen-right, front lit; BMT's portrait policy bound six later games and now Morrowind (all of the first 60 actors come out as portraits); Redguard's files name no head or skeleton and the sprite games hold only whole pictures, so those stay whole figures, said on their cards. REVIEW PAGE: batch `20261124-foundation-status` is published on the computer as update 99; batch `20261124-foundation-portrait-framing` (the reframed Morrowind sheet superseding the whole-figure card, three status lines) is handed in; both reach the owner's phone copy with Bethesda's morning update. Looks asked of Bethesda on a program of `197138b9a`: Arena North Point, an Arena dungeon row, Battlespire's model gallery from an empty cache, Morrowind's Actors tab. ROW 13, THE REPORTER, FIRST REAL RUN (AWE on Shared `29b7c147`, ordinary command `mesh convert`, results in `AweMultitool/TestOutput/foundation-reporter-20261124`): the .blend saves in 48 s on the editable-action route and its sampled check passes, worst vertex 0.148 mm; the .glb saves in 7 s and its own sampled check reports it DEGRADED, worst vertex 943.85 mm at t = 1.4229 s (one source unit counted as a meter; the root sits near 44 units). First evidence from the file: all 168 channels are LINEAR on helper nodes at 129 key times, and the arm chain turns up to 20 degrees between the two keys around the worst time, so the writer's one chord per interval, no longer refined since the proof code went, misses a fast motion inside the interval; an investigator is proving or refuting that and designing the fix (`TestOutput/lane-c-20261123/s9-glb-lowering`). So the sampled acceptance works and row 13 is open on the GLB writer's key lowering, not on the check. STAGED AND BUILDING: `s8` makes the GLB check measure skinned and rigid NIF exports too (joint roles, layer sets, non-unit normals and source-only geometry declarations no longer skip a file) and states a clip it cannot sample in a Metadata row "Not measured" instead of saying nothing; clocked clips are stated, not refused. Open with the owner: unmeasured rows read "Not measured" at outcome Metadata in GLB and still Degraded in Blender's rest and normal rows; Foundation's recommendation is Metadata in both, since nothing is known to be wrong there. LANE A: the final camera-rebuild design is written (`cullmiss-v2-design-final.md`, 3,095 lines; a turn never starts a refresh, velocity over a window, the lead clamped by length; targets: one-frame cull-miss rebuilds 97 to at most 10, frames of 40 ms or more 77 to at most 20, p99 51.4 to at most 36 ms; the transparent block assignment at publication is the next change after it, for about 59.5 FPS together); its pure types are being staged, the renderer edits follow.
- 05:03, November 24. SHARED main `280d4629`, all six test projects passing on it (Core 7,113, Media 5,812, Media.Blender 1,605, WinUI 395, Direct3D12 1,246, DevTools 192; Python importer tests 317): `6ca6368b` makes the GLB check measure skinned and rigid NIF exports and state a clip it cannot sample in a Metadata row "Not measured" (clocked clips are published and stated, not refused); `10afcd57` gives Blender's rest and normal rows the same "Not measured" at Metadata; `280d4629` FIXES THE REPORTER'S GLB: the cause of the 943.85 mm was one LINEAR chord per knot span of a quadratic Granny 2 B-spline, no longer refined since the proof code went; the writer now stores every polynomial span as one glTF CUBICSPLINE segment, which is the same curve (class E), keeps constant tracks byte for byte (class K), and leaves every other track on today's keys (class S, see below). ROW 13, THE REPORTER, SECOND REAL RUN (AWE working tree on Shared `280d4629`, ordinary command `mesh convert`, results in `AweMultitool/TestOutput/foundation-reporter-20261124b`): .glb `animation/saved-pose-position` Approximated, worst vertex 0.097 mm; .blend 0.148 mm; Khronos validator on the .glb: 0 errors, 4 warnings (three joints with zero weight, one skinned mesh not at the root). Both formats pass at the unchanged 0.5 mm. Known and told to the owner: Blender's own glTF importer ignores cubic tangents, so the .glb is wrong between keys THERE; the .blend is the route for Blender; the alternative (dense linear keys, about 925 KB, 0.40 mm) is his to choose. STILL OPEN IN ROW 13: class S tracks (animated scale or shear, clocks) keep one chord per knot span with no refinement, which shows as the one failing test of AWE's suite on `280d4629` (4,784 tests, 4,505 passed, 278 skipped, 1 failed: `NativeAnimationPreservesExactTransformsAndSeekReplay(quadratic: True)`, reopened export 0.042 units off); the sampled refinement of the design (`TestOutput/lane-c-20261123/s9-glb-lowering/DESIGN.md` section 5) is being staged as `s12`; AWE's pin stays on `df1d218`'s until that test passes. NMT's textured export is the neversoft session's. CANONICAL BMT `f28ba3d9d` (pin `29b7c147`; default suite 47,803 tests, 0 failed): the world renderer starts its camera rebuild before the camera leaves the published pose and spreads it over frames (`ReferencePoseRefreshState`, `ReferenceBatchBuildPolicy`, a led cull; 20 files). Not yet measured: the profiler runs of the Balmora route on this build started at 05:00 under the standing permission (timing, still picture, diagnostic, fast and orbit routes; the three before-runs come from the Bethesda clone's build of `197138b9a`, since there is no switch). Thresholds: one-frame cull-miss rebuilds 97 to at most 10, frames of 40 ms or more 77 to at most 20, p99 51.4 to at most 36 ms. TOOLCHAIN: every session builds with the exact SDK 10.0.401 in `C:/dev/tools/dotnet10.0.401` (the machine's 10.0.404 writes other package versions into lock files); one deliberate SDK update at the December 16 checkpoint. NMT `13a21783` (22 stale tests corrected, suite 14,794 with 0 failed); its source is the neversoft session's lane since the owner's word of 00:30. REVIEW PAGE: three intake batches of the night are published (updates 99 to 101 on the computer, phone update 108 at 04:38); five Foundation cards wait for the owner (Daggerfall, Redguard and Fallout portraits asked again, Morrowind portraits framed by his Garry's Mod reference, the style-pass decision) and the night's status report is a note card. LOOKS BY BETHESDA on `197138b9a`: Arena side by side (3D view level with the map frame, gold arrow on the map; the row reads "Random dungeon 1 of 14, 2 levels"); Battlespire's gallery from an empty cache (108 tiles, rows in view first, none failed; two near-empty tiles to read: `1CHAMTEL.3D`, `1CORR12.3D`); the Fallout Actors tab no longer hangs (0 of 62 samples not responding); Morrowind's Actors tab draws whole dressed figures, with no animation offered yet. Open from the looks: Arena's list search should prefer a row's own name. LANE D: the renderer-merge design v3 draft (777 lines, `BethesdaMultitool/TestOutput/foundation-design-20261123/lane-d`) is with Bethesda for comment by December 2 and due to the owner December 5; it carries the move to the current shader compiler inside the merge slices.
- 11:05, November 24. LANE A, THE CAMERA REBUILD MEASURED (canonical BMT `f28ba3d9d` against the Bethesda clone's build of `197138b9a`, the commit before it, minutes apart, each run clean of any compiler or test beside it; runs 05:03 to 05:21 under the standing permission; record `BethesdaMultitool/TestOutput/foundation-profiles-20261123/RESULTS-f28ba3d9d.md`): Balmora forward route 51.2 to 57.6 FPS, p99 60.9 to 35.3 ms, frames of 40 ms or more 106 to 8, one-frame cull-miss rebuilds 104 to 3, drawn sets within 0.10 % of the old build every second; fast route 57.8 to 67.1 FPS, p99 51.5 to 32.1 ms; orbit 51.4 to 57.3 FPS, p99 64.7 to 39.2 ms; diagnostic run: all invariants 0 over 1,733 frames. Not met: the longest forward frame 78 ms against a target of 67 (the old build 98 ms in the same minute); publications a second on the fast route +20 % (target +10 %); the predicted exit of a refresh off by a median of 36 ms (target 3 ms). The still picture differs from November 23's only where two November 23 builds already differed from each other. Not run: Fallout 76 (12 GiB free needed) and the lead-only build. So the 60 FPS target of December 9 stands at 57.6 on the route; the transparent block assignment at publication is the next change. ROW 13: Shared `384bffdd` refines the Granny 2 tracks the exact spans cannot take (animated scale or shear, clocks) by sampled error (one refined time set per clip, at most 8 passes and 8,000 instants, row `animation/granny2-sampled-tracks` Approximated or Degraded), and the saved-pose check samples the saved keys too; all six Shared test projects pass (Core 7,113, Media 5,817, Media.Blender 1,605, WinUI 395, Direct3D12 1,246, DevTools 192). Open: a document with many such tracks could exhaust the 1,048,576-item work budget and be refused where it was published Degraded; no fixture comes near it. AWE `ce89fcc` pins Shared `699bb807` (built on `89a82984`, 0 errors; suite 4,784 tests, 0 failed, the quadratic shear replay that failed on `280d4629` included; its notice now names three.js r185 and the mesh viewer's quadratic routine). Canonical BMT's pin follows under the HOLD of 11:05; OTV and NMT (`13a8342c`) after it, NMT through the neversoft session. ROW 2: Shared `89a82984` holds the release-rehearsal tooling (`tools/validation/rehearsal_chain.py`, `rehearsal_delivery.py`, `Invoke-RehearsalLink.ps1`, the links file; 57 links, 196 to 402 minutes; Python unit tests 110, one skipped); no link has run; the preflight needs all four applications on one Shared commit and the OTV and NMT lock files back at 10.0.12 (OTV's restored today; NMT's is mine, flagged to the neversoft session). ROW 23: the ownership review's owner questions are written (`TestOutput/ownership-audit-20261123/owner-questions.md`, five questions with recommendations and dates, the first by December 1) and handed in as review batch `20261124-foundation-licensing-questions` (five decision cards, intake check passed); Shared `699bb807` brings three notices up to date; AWE's notice edit rides with its pin; BMT's and NMT's staged notice edits are handed to their sessions. LOOK INPUT: textures over 4096 for Bethesda's large-DDS look: Starfield `textures/debug/debugmips.dds` (8192 x 8192) and Fallout 76's season backgrounds (8192 x 1024); none in Fallout 4. SHARED MAIN `699bb807`.
- 12:38, November 24. PINS: AWE `ce89fcc`, OTV `998fe0c` (773 tests, 0 failed) and canonical BMT `fb60103b0` (47,803, 0 failed) pin Shared `699bb807`; NMT stays on `13a8342c` until the neversoft session answers (asked at 11:05: it takes the pin into its next build, or Foundation does at its next END). SHARED MAIN `98c17178`: `042ad362` puts place-list rows whose own name matches a search first (Arena's "Random dungeon 1 of 14" was under every city whose details match; all six test projects pass); `98c17178` removes `--import-glb` from `tools/blender/readback.py`. THE OWNER'S RULE OF 12:10 (memory `independent-export-writers`): every export format is written from the model document by its own writer; nothing exports one format and converts it into another, in code or in tests. No product code did; NMT's `PsxGltfBlenderCarrierRegressionTests` imports a GLB into Blender and is handed to the neversoft session to remove. CANONICAL BMT `9df8dee3e` (default suite 47,862, 0 failed): `95aa442d4` D12, a cull join that never sleeps on the 15.6 ms timer (a third of culls took 6 to 18 ms); `f618d3712` classic mesh tiles from the corner that shows at least twice as much of the model (rule v2: Battlespire 129 tiles, 32 empty before; Daggerfall about 1,910, about 1,635 empty before; before/after sheets in `BethesdaMultitool/TestOutput/foundation-classic-tile-camera-20261124/sheets`; card batch `20261124-foundation-classic-tiles` handed to Bethesda); `9df8dee3e` D11, transparent slots reserved while staging and committed at the first pass after publication (design `design/d11-design.md`, projected about 60 FPS on Balmora with D12). Profiler runs of D12 and D11 wait for the owner to be away 16 minutes (a guarded waiter announces them in the mailbox); the before side is Mobile's clone build of `fb60103b0`. ROW 13, FOUND BY AWE'S OPT-IN CORPUS TEST, now checking the rows the writers report and, independently, normals and true rest at the old limits (uncommitted in AWE until it passes): (1) Granny 1 exports are refused in both formats (Jimmy and Cindy idles: "A Granny SRT interval cannot meet the component budget at Float32 time resolution" and "exceeds 65,536 derived keys"): the Granny 1 lowering still runs the proof-era certificate refinement; stage `s13-granny1` is being written; (2) the Reporter GLB's animated normals are 0.374 degree from the source against the old 0.1 degree (positions 0.097 mm; rest normals within 0.1): stage `s14-normals` is being written, with a measured normal row replacing "Not measured"; the Reporter .blend passes. THE OWNER'S REPAIR GUIDE `AweMultitool/docs/granny-playback-validation.md` (untracked since 03:29; he asked at 12:02 whether he had sent it): its GLB repairs are done (`280d4629`, `384bffdd`); its open criteria are the Blender true-rest and normal metrics, the vertex 387 check at 1.407331, 1.4229493 and 1.4385678 s, and the Granny 1 component probes. REVIEW PAGE: update 102 carries the five licensing questions; update 112 (phone) seven Look cards of Foundation work; the readers' six unsure points are Foundation's (Fallout critter turn, GUARDCT1's sword during Group 8, Redguard demo empty-state text, the Oblivion voice pane cut at "Voice type", cut Arena and New Vegas text, "Faery Dragon" twice): four are with an investigator. Fable model limit reached until November 30: designs and investigators run on Opus meanwhile.
- 16:26, November 24. LANE A, MEASURED (records `BethesdaMultitool/TestOutput/foundation-profiles-20261123/RESULTS-9df8dee3e.md`; every run paired minutes apart with Mobile's clone build of `fb60103b0`, each clean of any other program): D12 (`95aa442d4`, the cull join no longer sleeps on the 15.6 ms timer) is a gain on every route: forward 55.9 to 57.4 FPS, frames of 25 ms or more 109 to 68, p99 40.0 to 36.7 ms; fast 66.5 to 68.0; orbit 52.7 to 54.2; culls of 6 ms or more gone. D11 (`9df8dee3e`, transparent slots reserved while staging) cut the publication frame's first pass from 7 ms to 0.2 ms but lengthened staged builds (estimate 106 to 181 ms), so refreshes finished early (38 against the design's abandon line of 8) and one-frame cull-miss rebuilds returned (diagnostic 3 to 31): reverted in `dfaaa25bf` as its design says. Balmora forward stands at about 57.4 FPS; what remains is the publication frame's 7 ms of slot assignment and the one-frame epoch rebuilds; next attempt keeps builds as long as today (a cheaper assignment, or a budget of its own beside the slices). CANONICAL BMT `d0cc5198e`: also `f618d3712` classic model tiles look from the corner that shows at least twice as much (card handed in, page update 103) and `d0cc5198e` four look findings (Redguard demo text, Oblivion voice pane height, trimmed pickers, Daggerfall's two "Faery Dragon" rows by editor id); suite 47,869, 0 failed. NMT `88ade64e` pins `699bb807` (neversoft removed its GLB-into-Blender test, `320c07d4`; two NMT-side test failures handed to it). ROW 13: Shared `95bfc6e4` (all six test projects pass): `c382a0eb` measures GLB animated normals (0.1 degree; the Reporter's 0.374 degree was the test's reader rule, the file matches the source to 2.3e-5 degree under the per-joint rule glTF readers use; Multitool's own viewer still uses the blended-inverse rule, up to about 1 degree off on blended Granny vertices, open); `cc45bd13` writes Granny 1 animated exports with sampled keys instead of refusing; `95bfc6e4` states a rest bound beyond 0.5 mm and measures the saved rest pose instead of refusing. AWE `feaac0a` pins `95bfc6e4`: suite 4,784, 0 failed; the opt-in corpus test passes 6 of 6 (Jimmy Neutron, Cindy and the News Reporter, each written once to GLB and once to .blend from the model document). Open in row 13: Blender's ordinary route (documents without a native layout, Jimmy and Cindy among them) publishes animated .blend files without measuring the saved file; stage s15 is being written; OTV, NMT and BMT move to the next Shared tip with it. LANE D: renderer-merge design v3 revised with Bethesda's checked comment (`lane-d/renderer-merge-design-v3.md`, `v3-changes.md`): five switch-only groups (53 of 132 shader entries) removed at a new step 0a, step U in five waves, the capture's wall-clock sky time fixed first in R1(a), a pose list by December 18, NifHeadlessRenderer removed; all seven open points settled with Bethesda; end date unchanged (November 11, 2027); two new owner questions (Q5 remove all 53 entries, Q6 the Fallout 4 sun-shadow fix after the ports); to the owner by December 5.
- 19:12, November 24. SHARED MAIN `f5d41e11` (all test projects pass; Media and Direct3D12 each failed once on a loaded machine and passed on rerun): `acbb48bf` the Blender writer measures the saved file on its ordinary route too (documents without a native layout; a schedule rule of 4 steps per span where every channel is of degree two or less keeps Granny 1 checks at about 16,500 sample times); `f5d41e11` accepts any Blender 5.0 or newer after probing the 115 API names the routes use, and states the version and build in the report (the exact 5.1.1 gate refused the owner's Blender 5.3; all probe names exist in 5.3). ROW 13 MEASURED (AWE `TestOutput/foundation-jimmy-20261124`, the ordinary `mesh convert`): GLB Jimmy 0.164 mm and Cindy 0.229 mm, normals within 1e-4 degree; .blend Jimmy 3.53 mm and Cindy 8.77 mm with normals 166 and 154 degrees, published Degraded. Cause (design `TestOutput/lane-c-20261123/s16-granny1-blend/DESIGN.md`): Granny 1 skins take the ordinary route, whose 4,096-step key lattice is too coarse where the idles accelerate in their first 0.1 s, and whose skinned normals are never transported; recommendation: put Granny 1 on the direct editable-action route the Reporter uses (0.148 mm, normals within 0.1 degree), about two to three sessions. PINS: AWE `5bb17a1`, OTV `cfb4174`, canonical BMT `408572cbb` pin `acbb48bf`; NMT `88ade64e` on `699bb807` (offered to neversoft). CANONICAL BMT `0dea8f08f` (suite 47,953, 0 failed): `352c65c01` tests for the critter view and GUARDCT1's sword (both the game's own art and camera, explained to Bethesda for its Look cards); `f08f4f430` D14, the first transparent pass after a publication reuses a kept draw's slot instead of hashing and looking it up (about 7 ms today, 2 to 3 expected); `0dea8f08f` no full refresh at publication. D14 is not yet measured: the owner came back at 17:51 and the runs stopped at his first input; a guarded waiter runs them at his next absence against Mobile's clone build of `fb60103b0`, the same reference as the afternoon's D12 runs. Design D15 (stage the render-origin crossings that cause the remaining one-frame rebuilds, about 0.6 FPS) is sketched, not designed. The owner's own Granny repair guide (`AweMultitool/docs/granny-playback-validation.md`, untracked) is identical to the file he uploaded at 12:02; its GLB repairs are done and its Blender rest and normal metrics are now measured.
- 21:23, November 24. SHARED MAIN `5db748e0`, ALL FOUR APPLICATIONS BUT NMT PIN IT: AWE `77ffa57` (suite 4,784, 0 failed), OTV `59786f7` (773, 0 failed), canonical BMT `4fb88415a` (build 0 errors, default suite 47,972, 0 failed); NMT `fd9f74c1` stays on `699bb807` until neversoft answers (offered at 21:11). Commits since 19:12: `ebe40529` Granny 1 skins take the direct editable-action route in .blend (exact Bezier keys at the source knots, skinned normals transported); `2f026d75` the Blender importer orders key times by their Float32 bits (Blender 5.3 flushes denormals); `5db748e0` thumbnail tiles show a waiting marker and help text while their request has no answer, and `ThumbnailLoader.WaitingCount` counts queued and decoding requests (Bethesda's request of 18:05 after the owner's Not yet on Battlespire's missing thumbnails; Core 7,144, WinUI 396, Direct3D12 1,246 pass). ROW 13: the six files of the card, each written separately from the model document by AWE's `mesh convert` on `5db748e0` (`AweMultitool/TestOutput/foundation-row13-files-20261124`), saved file sampled: News Reporter .glb 0.097 mm and 0.00006 degree, .blend 0.148 mm and 0.0070 degree; Jimmy Neutron .glb 0.164 mm, .blend 0.160 mm and 0.0068 degree; Cindy .glb 0.229 mm, .blend 0.161 mm and 0.0058 degree; the .blend figures are the same on Blender 5.1.1 and 5.3.0 (Jimmy and Cindy were 3.53 and 8.77 mm, 166 and 154 degrees, on the ordinary route). Khronos validator 2.0.0-dev.3.10: 0 errors on the three GLBs (warnings: the skinned mesh node is not a root; the Reporter also has joints used with zero weight). OWNER QUESTION for the card: the Reporter .glb carries one Degraded row, `transform/granny2-static-normal-length` (the source stores normals whose length differs from 1 by up to 3.3e-7; GLB requires unit normals, so the direction is kept, measured within 0.0007 degree, and the length is not; the row's limit is 0); it has been so all day; recommendation: state it as a note, since no saved file can carry it, rather than Degraded. The file card waits on how the review page carries a .blend and a .glb (asked of Bethesda at 21:01). LANE A: D14 measured 19:48 to 19:58, Balmora forward 59.0 to 60.1 FPS against Mobile's clone build of `fb60103b0` (p99 33.6 to 27.4 ms; frames at or over 25 ms 50 to 16; orbit 56.7 to 58.6), `BethesdaMultitool/TestOutput/foundation-profiles-20261123/RESULTS-d14.md`: the December 9 target is met on the forward route; the remaining long frames are the one-frame rebuilds at render-origin crossings (D15, sketched).
- 16:44, November 25. ALL FOUR APPLICATIONS PIN SHARED `5db748e0`: neversoft took it into its own batch (`cd731ce1`, 01:42; NMT is now `40c5bf1c`, and the owner has paused neversoft). A dry preflight of the December 1 rehearsal at 00:05 (scratch folders, no part of the record) found that pin its only stop; row 2 still waits on uncommitted build inputs: canonical BMT's 150 paths (148 Mobile's parked packages, saved under `BethesdaMultitool/TestOutput/mobile-20261111/PARKED-20261125`; setting them aside waits for the owner's word; `AGENTS.md` and `Bs6ExportLightRetailTests.cs` have no known owner) and NMT's 59. Owner page update 115 (01:35) carries the November 25 status card and the five renderer v3 decision cards; no owner answer yet. Neversoft's three renderer questions are answered in the mailbox: alpha test with blending in one draw is not in Shared (design staged, `TestOutput/lane-b-20261125/blend-alpha-test/DESIGN.md`, code after neversoft's answer); no source-order schedule spans material modes; no ordered destination-pixel access. The last needs rasterizer-ordered views (an optional capability of most 12_1 GPUs) above v3's recommended 12_0 floor, so it goes to the owner with renderer questions 1 and 2; NMT's own GS interpreter already computes those pixels exactly in software.
- 17:03, November 25. OWNER DECISION (renderer v3 question 1): "I'm fine with moving to a 12_1 floor if it can provide better accuracy. The goal across all games is to reach at least 60FPS with our renderer." The merged renderer's floor is feature level 12_1 with Shader Model 6.0 (rasterizer-ordered views and conservative rasterization guaranteed), the software rasterizer below it; ordered views only for draws fixed-function blending cannot express (NMT's PS2 GS equations). Record: `BethesdaMultitool/TestOutput/foundation-design-20261123/lane-d/owner-rulings.md`. Row 14's target is now at least 60 FPS in every game: today only Morrowind's Balmora route is measured at it (forward 60.1, orbit 58.6); `run-profile.ps1` gained one route per World-tab game (Oblivion, Skyrim, Skyrim SE, Fallout 3, New Vegas, Fallout 4 at 16 cells; Fallout 76 at 61), and a waiter runs them at the owner's next absence. The classic worlds, AWE and NMT have no measured route yet.
- 02:07, November 30. THE OWNER'S 25 ANSWERS OF NOVEMBER 24 AND 25 ARE TAKEN UP TODAY: Bethesda relayed them on November 25 at 16:42 and Foundation missed the entry (read since then from the page's own store, artifact database collection `answers`). Renderer v3: plan "go" ("sooner rather than later"), floor 12_1 (his later word), compiler at build time only, the 53 entries removed, the Fallout 4 sun-shadow fix BEFORE the baselines (design and card by December 7). Licensing: q1 a question (answered: the runtime is the build's NuGet restore; Windows already has its own Windows App Runtime 2.7, 1.8, 1.7, 1.5, 1.2; the choice between shipping it and framework-dependent stays his), q2 recommended for all parts, q3 state each method only, q4 parts a and b (stop embedding the map art; state the data; his note: he made the icons from the original assets, so they too come from the game), q5 leave out (done: Shared `90f2ca05` excludes the paths from the source archives; OTV `d0e9f2d` the license sentence; part c, the Xenia overlay license and the CHD fixture's disc, still open). Style pass: his choice is Foundation's formatter this week. Not yet, all Foundation's: classic actor views (Daggerfall creatures, Fallout critters) as the 3D games' actor view with common controls; the Redguard demo's actors; the Oblivion voice preview's speaker; the side panels open by default (in canonical BMT's working tree, not built); the Daggerfall ghost; classic model tiles' up; Agatha's hair; Redguard head framing. Three agents stage designs and fixes: classic actor view, portrait defects, Fallout 4 sun shadows. P0's compile census is ready (`BethesdaMultitool/TestOutput/foundation-design-20261123/lane-d/p0`: 132 keys dumped from BethesdaMultitool.Core, the Windows SDK's DXC 1.9.2602.17). All four applications pin `5db748e0` (NMT since neversoft's `cd731ce1`). Mobile committed its 148 parked paths on the owner's word (November 29); canonical BMT keeps two unowned paths. The owner added a compatibility target (each application tracks its builds against applicable media; every applicable cell reaches Supported): AWE and OTV need their matrices. The scratchpad lost most of Foundation's scripts; tooling now lives in `Multitool.Shared/TestOutput/foundation-tools`.
- 04:24, November 30. COMMITTED: style pass (owner's choice): AWE `1e75d3e` (230 files) and OTV `7fa2fc9` (30), braces and whitespace only (CORRECTED 11:50: whitespace done; braces only in part, 4,467 brace sites remain in AWE and 640 in OTV by the 11:38 builds; the pass is to be redone), each file equal to its committed text with all whitespace and braces removed; AWE 4,784 and OTV 773 tests pass. Canonical BMT `2149a4054` side panels open again; `7105eac53` Daggerfall ghost and wraith through SHADE.000, Redguard persons framed on the head, Redguard animation groups named from SOUP386.DEF, the Oblivion voice preview selecting and showing the declared speaker (lips stated still); `6171479c2` five method notices (licensing q3); build 0 errors, default suite 48,433, 0 failed. Licensing: q5 source-archive exclusions (Shared `90f2ca05`), OTV license sentence (`d0e9f2d`), the owner's icon answer (AWE `fc268bd`). STAGED, not applied: the classic actor view (one Actors layout with playback for Fallout critters and Daggerfall creatures; `BethesdaMultitool/TestOutput/foundation-actors-20261130/classic-actor-view`), the Fallout 4 sun-shadow reach fix and its card (`.../lane-d/fo4-sun-shadows`, card due December 7, pictures need profiler windows at an owner absence), Shared's three method notices (in Shared's working tree), NMT's four (with neversoft), and the Shared contract for neversoft's four renderer requests (`TestOutput/lane-b-20261125/nmt-renderer-contract/DESIGN.md`; B1 alpha test with blend plus authored back-face normal, 2.5 days, waits on neversoft's confirmation). FOUND, not fixed: Agatha's hair (alpha-to-coverage at threshold 0; needs a retail reference), classic tiles' up (1,454 Battlespire meshes placed tilted; orientation by placement is the owner's call), the Redguard demo (3dfx v4.0 meshes, not read). Owner questions open: dragon/gremlin/vile dog as persons, tile orientation, Agatha's screenshot, "Walk (ab)" labels, renderer O1 to O5, licensing q1 (runtime in the folders), q3 (the LZX C file), q5c (Xenia license, the CHD fixture's disc).
- 07:33, November 30. COMMITTED: Shared `93a492ec` three method notices (SceneGranny, SceneGamebryo, ScenePaletteLight; licensing q3) and their Core item, Full build 0 errors, Core 7,144 and WinUI 396 tests, none failed; pins unchanged (`5db748e0`, no code change). Licensing q4 part b: AWE `d13a8c8` (four recovered tables stated, README corrected), canonical BMT `abb08b27b` (THIRD_PARTY_LICENSES section), NMT's section staged for neversoft (`TestOutput/licensing-q4b-notices-20261130`). Licensing q4 part a CORRECTED: the November 24 card said BMT reads every map marker from the game first; true for Fallout 3, New Vegas and Oblivion (26 PNGs), false for Skyrim, Fallout 4 and Fallout 76 (229 PNGs, vector shapes in SWF files, no SWF reader in any repository); new card `20261130-foundation-map-pictures` asks: write a SWF marker reader (about four days, recommended), keep the 229 for now, or remove all now; answer needed by December 3. Compatibility target: AWE `8588103` and OTV `d60d3dc` each have `docs/game-compatibility.md` in NMT's form (AWE 9 builds by 10 types: 66 Partial, 20 Unverified, 2 No, 2 N/A; OTV 2 by 5: 10 Partial). P0 compile run: all 132 BMT shader keys compile under DXC 1.9.2602.17 at Shader Model 6.0 with the 2018 rules, 124 under the 2021 default (one line, bloom.frag.hlsl:180, fix staged in `lane-d/p0/P0-COMPILE-FINDINGS.md`). Bethesda's two requests on Foundation files consented (ActorInspector.Schema.cs, OriginalSkyrimPreviewSourceTests). Neversoft's exact-mask request answered as request 5 of the renderer contract (`nmt-renderer-contract/ADDENDUM-EXACT-MASK.md`, one day, in B1). Found: the ghost fix `7105eac53` covered only the tile route; the sprite route (Explore, `sprite render`, the actor view) still drew TEXTURE.273 and .278 yellow; the fix and a test are in the classic actor views batch, rebased on canonical (`foundation-actors-20261130/classic-actor-view/rebased-20261130`), queued for its own build after neversoft's turn.
- 13:06, November 30. CHECKPOINT S1 MOVED: all four applications pin Shared `3964042e` (AWE `336e35c`, OTV `a264455`, NMT `46ec36b9` by neversoft, BMT `f07b9492e`); each built 0 errors with its tests green (AWE 4,784, OTV 773, BMT default suite 48,749; NMT 372 of 374 then fixed in its own tree). Shared `169e48ad` the world viewer's inspector opens at start (the owner's side-panel note); `3964042e` NMT renderer batch B1 (requests 3 to 5: declared blend cutoff, back-face lighting, exact mask edge; defaults keep every picture; six test projects green, WinUI.Direct3D12 1,280 on WARP). Canonical BMT `127129572` the ghost and wraith shaded in the sprite route too, `205a9a364` the classic actor views (Daggerfall creatures and Fallout critters in one view with a playback bar; default suite 48,592 and 167 named tests green, retail 19 of 19), `29b0394be` Redguard framing revision 3 (upright persons on head and upper shoulders; balls, the dragon and the dog whole). Mobile's LensUv patch accepted, to land after the rehearsal with a GPU check. Found: the style pass left 4,467 AWE and 640 OTV brace sites (entry of 04:24 corrected); to be redone. Looks asked of Bethesda: the two classic views, the ghost in Explore, the Redguard tiles. Durable tooling (watchers, posting, the profiler waiter, apply scripts) is in `TestOutput/foundation-tools`.
- 14:36, November 30. FRAME-RATE BASELINE on canonical BMT `29b0394be` (profiler motion route, 16 cells, 1434x793; owner away, so no idle wait): Morrowind 61.0 FPS average (median 16.4 ms, 1% low 39.2; 32 on November 21), Oblivion 60.3, Skyrim 62.0, Skyrim SE 52.4 (GPU median 16.8 ms), Fallout 3 70.7, New Vegas 64.2, Fallout 76 at 61 cells 25.4 (CPU: references 23.2 ms a frame; 5 frames over 400 ms; peak commit 13.7 GiB). Under the 60 FPS floor: Skyrim SE, Fallout 76, Fallout 4. Fallout 4 has no figure and no sun-shadow "before" pictures: all four of its runs (three tries each) never settled (ReferenceBatchBuildInProgress and ReferenceCullRefreshPending true to the end; textures withheld 22,894 in Boston). Diagnosis running (reading only, workflow `wf_48d60795-cae`, notes in `BethesdaMultitool/TestOutput/foundation-profiles-20261123/fo4-settle-diagnosis/`). New Vegas control picture saved (pixelSha256 `4A6C80B3...96D1`). Folders `base-29b0394be-<run>` in `foundation-profiles-20261123`.
- 16:54, November 30. COMMITTED: canonical BMT `733f5ef68` retries a budget-deferred mesh upload in the next build slice (`ReferenceRenderer12.cs` +66 lines; new `ReferenceUploadDeferralRetrySourceContractTests`, 5 tests). Cause of Fallout 4 never settling, from a diagnosis and two reviews (notes in `BethesdaMultitool/TestOutput/foundation-profiles-20261123/fo4-settle-diagnosis/` and `fo4-settle-fix/`): a deferred upload was recorded missing for the whole sweep and its payload aged out of the decoded-mesh cache, so 18 to 31% of Fallout 4 decodes were repeats. Full build 0 errors, 0 warnings on added lines; default suite 48,847 with 1 failure, `FfmpegPipeRunnerTests` (temp-file race; its class passed 3 reruns). The fix alone is not expected to make Fallout 4 settle inside the 60 s capture and 360 s motion limits; the measure is lost decodes and meshes missing at the timeout. The owner asked the same afternoon why the cache cannot just grow and named the resources (VRAM, GPU compute, CPU cores, RAM; no disk as cache): the upload path (VRAM as the mesh cache, a copy queue, worker-side decode refill, RAM staging sized from free memory, no on-disk mesh cache) goes into the renderer v3 design. Profiler runs on `733f5ef68` queued under the idle guard.
- 17:52, November 30. MEASURED `733f5ef68` (runs 16:55 to 17:51, folders `base-733f5ef68-*` and `repeat-733f5ef68-*`): Fallout 4 lost decodes fell 90 to 98% (motion 4,787 to 57; repeat decodes about 1%); the Fallout 4 motion route settles (about 5 min) and gives Fallout 4's first figure, 1.1 FPS (frame median 899 ms, GPU median 224 ms, peak commit 18.2 GiB); the three Fallout 4 captures still end at 60 s, now held by texture resolves (up to 5,400 pending), so the sun-shadow card's before pictures wait on a longer capture limit or the v3 upload path. The New Vegas control capture is not deterministic on its water (three hashes on two programs). Run-to-run noise about 0.6 FPS; Fallout 3 and New Vegas sit 1.4 to 2.4 FPS under the 13:10 baseline, not from the fix (no deferral in their non-urgent slices); New Vegas's sweeps grew from 12,092 to about 18,600 items between `29b0394be` and `e5f2e0c52` (asked Bethesda at 17:52).
- 14:19, December 2. COMMITTED canonical BMT `3ac385535` (41 paths on Mobile's `cae63ac6e`): Explore > Maps' right pane after the owner's sketch of December 2: an icon rail replaces the Settings / Inspection / Export selector, and Export lists one "Export as ..." per type the view can write (PNG map image, PNG render, GLB cell terrain), each sliding in with a Live preview in the main view; `world cell --export-glb` and the GLB panel share `CellTerrainGlbExport`. Full build on SDK 10.0.401 0 errors, default suite 49,693 0 failed (the first build ran on the machine's 10.0.404 by my slip and rewrote five lock files, put back and built again). COMMITTED Shared `db40abd4` for Mobile, package 1 of d20: `f1b08aa2` whole-frame inspection ids beside the color (REQUEST-IDS), `71a42600` `WorldViewerHost.LastSwitchTransfersFocus` (REQUEST-MODE member 6), `59a7a869` the LensUv patch (Stormhold and Dawnstar lens only), `db40abd4` a routes-bmt delta line for the rail. Full 0 errors, the ControlGallery (outside the solution) 0 errors, six test projects 16,585 tests 0 failed; the 13 new GPU capture tests pass on hardware and WARP. Not run: the gallery's two new world-probe stages (a desktop window). No application pin moves; BMT's look and card asked of Bethesda.
- 04:34, December 2. COMMITTED canonical BMT `e8e8eb8a5` (99 files): the 2D map's ground and water and Morrowind's sea as the games draw them, the owner's rule of December 1 (nothing invented) and answers of December 2 (Morrowind's sea at World Alpha; water from above with reflections on; Fallout 4, Fallout 76 and Starfield no water until read; the map lit at an hour). Ground on each game's triangles at its native grid; water per game from the real depth (no band, blur, 180 coverage or navy); Morrowind's sea the game's tile lattice at -1 in 3D and past the last cells in 2D (texture period 1228 with the shipped ini); interiors INTV or WHGT; heightless LAND flat at -2048. Six authors from four maps, two reviews, an integration review (13 fixes). Full build green first time, default suite 49,513 0 failed; the Seyda Neen notch is dry. Census of Foundation's lane formats done (format-census-20261202/foundation/SUMMARY.md); FaceFX layout read. Open: the CLI capture's Morrowind sea; Vivec canal water; the 84 invented effects that need exe reads (invented-sweep-20261201).
- 18:28, December 1. COMMITTED canonical BMT `6ed7c8fc7`: Morrowind's exterior sea at Z -1, the owner's question about a stepped patch of water through the ground by the Seyda Neen lighthouse. Read with REA: Morrowind.exe places the sea at the constant Z -1.0 (0x51ba20) and draws it after the land with LESSEQUAL, so land authored at exactly 0 (21 of the masters' 179 such triangles sit there) stays dry; BMT drew the sea at 0. Re-derived by an adversarial reader, as was the land decal draw (a square with a partner draws twice, the decal faded by vertex alpha times its texture alpha, 1 in every master land texture), now recorded as read. Full build green, default suite 49,256 0 failed. The after-capture of Seyda Neen waits for the owner's idle time. Found and recorded, not yet modelled: Morrowind.esm's interior water levels (CELL INTV; 193 flooded interiors draw no water in BMT) and the -2048 ground of a LAND without heights (104 in the masters).
- 05:20, December 1. COMMITTED canonical BMT `e3a45ed77`: Morrowind's land textures as Morrowind.exe blends them, the owner's request after a staircase seen in BMT's terrain (read with REA: 0x412bf0, 0x4ca3c0, 0x4cd460, 0x4cc490, 0x4cbf10, 0x48e150, 0x4cac10; the C# checked against the assembly instruction by instruction by an independent reader). One 5 x 5 mesh per 512-unit texture square with its own vertices, one base and at most one partner texture per square by vertex alphas of 0, 127 and 255 toward the north, west and north-west neighbours only, the checkerboard diagonal, one texture repeat per square (was every 1,024 units), LAND DATA's texture flag, the same squares in the 2D map; other games unchanged (the terrain grid takes a fifth root constant). Full build green after one shadowed-local fix, default suite 48,948 0 failed, terrain and TES3 classes 158 passed; before and after captures of Seyda Neen and Pelagiad in `BethesdaMultitool/TestOutput/foundation-profiles-20261123/`. The owner's vanilla screenshots of December 1 (Seyda Neen, Pelagiad, Fort Pelagiad) are first-person views, not compared pixel for pixel. Not modelled: the game's loaded-3x3 border state and a deleted LTEX.
- 23:33, November 30. COMMITTED canonical BMT `f08c57162` (the on-disk decoded mesh and texture caches removed with everything that served only them, 44 paths, 5,037 lines out; the owner's rule of today: no disk as cache), `f4d3b590d` (KF load failure status line without a drive path, Bethesda's request) and `3bd153cc1` (the world view's scene-ready flag `IsSceneSettled`, the owner's request: the capture gate's fixpoint sampled every 250 ms, a log line on each change; the settlement tracker moved from the profiler to Core). Full build 0 errors, no warning on an added line; default suite 48,860, 0 failed (the first run's one failure was an assertion counting the removed disk round trip; removed). CORRECTED: the 17:52 New Vegas sweep growth was Foundation's misreading (a median over different places on the route; Bethesda's answer of 18:44); the 2 FPS dip is probably machine state, to be settled by an interleaved A/B. Fallout 4 sun-shadow pictures before: the owner allowed 180 s at 22:41; both runs stopped unsettled (opening view by the runner's memory guard at 194 s, Boston by Foundation at about 170 s with 25,926 textures withheld, arriving about 28 a second) and ran beside Mobile's build 062, whose START Foundation had missed; the owner's diagnosis, asset loading paced by frames while loading stalls the frames, is confirmed by the trace (`foundation-tools/streaming-20261130/BOSTON-FREEZES.md`: 53 freezes of 0.4 s or more in about 130 s, 32 of them garbage collection between frames); this goes into the v3 streaming design. Open owner choice: a 20-minute quiet-window capture now, or the pictures after the streaming rework.
- First blocker: the machine. One build at a time among three sessions, and builds need 4 GB of commit headroom, which the owner's own programs take in the evening. Order after Bethesda's RELEASE: Shared build and tests for step 6; NMT build and its whole suite for the nine test files; then under a HOLD in canonical BMT the Shared pin with one full build, the staged renderer change, and the profiler runs (Balmora route, the same-frame fixed-camera picture, Fallout 76 at 61 cells when the owner is away).

### Plan of November 21 (superseded on November 23)

November 21. NMT's public `mesh info` and `mesh dump --native` ran on the same three originals on Windows and Ubuntu. THPS1 items.psx has 215 points, 209 polygons and six indexed textures. The untextured skburn_o.psx has 65 points and 64 polygons. The THPS2X globe has 347 points, 540 triangles and a 1024 × 512 BC1 texture. All six dumps retained the source bytes. For the two textured models, inspection completed and each writer reported the material preparation it still needs. The first Windows test run passed 149 of 157. The eight exit-code assertions have been updated to check those writer reports.

The BMT working tree now honors a Maps selection made during Fallout 76 install-folder scanning and reuses the completed exterior grid when the device initializes. Redguard's placed actors open on their map's authored rest pose. Selecting a group in the viewer loads that group's original mesh frames and timing. The Windows x64 build passed. The CLI rendered the original AVIK (ISLAND) portrait in 2.5 seconds with 1,332 nontransparent pixels at 96 by 96. At the previous 16-cell draw distance, Balmora averaged 32.18 FPS over 30 seconds with 63 frames over 100 ms. Median GPU time was 7.39 ms. CPU transparent submission averaged 21.73 ms, including 0.78 ms computing keys, 2.93 ms sorting and 2.98 ms reserving constants. The 61-cell Fallout 76 run stopped at 3.90 GiB available host memory before scoring.

Blender 5.1.1 reopened the editable fixture action. The original four-second Reporter idle still has no completed ordinary Blender export. On the direct-action candidate, checking vertex 0 over 0.5000–0.5001 s took 0.90 s. Its conservative position bound was 2.61 mm against the 0.5 mm requirement. Most uncertainty came from rounding in the source transforms. This measures the bound, not actual surface drift. GLB remains an independent writer.

**November 19 forecast. Full completion by December 31 remains at risk.** Bethesda resumed its application work at 23:34 CST. Foundation owns viewer performance, actor animation and the shared writers. Mobile’s restart is unconfirmed. M1 is accepted. Across M2–M6, 21 of the 24 checklist groups remain open. Some only need an application check. There are 20 weekdays including today through the December 16 feature cutoff, then 11 through delivery, before holidays or time off.

| Priority | Remaining work | Next result that matters |
| --- | --- | --- |
| 1 · BMT viewers and actors (M4/M5) | The November 16 census identified 100 coding items and 77 game-data investigations. The November 17 matrix lists actors as unavailable in 11 of 42 builds and partial in 24. Work by shared engine behavior. Several individual cells already have newer implementations. | The normal FNV Dialogue view played Boone’s original INFO 00096530, response 1. App audio was present, the mouth moved, pausing held the face and cursor, seeking held 40.5%, and Stop returned to zero. Perceived lip-sync and neutral-rest accuracy still need comparison. Skyrim SE now binds the original FaceGen mesh to authored speech shapes. Preparing a voiced actor, seeking and resetting passed with the original SE FUZ. Check audible playback and the live face together. Fallout 3 and New Vegas static actor previews now select armor and weapons from the inherited inventory when Use Inventory is set. All 33 focused inventory cases passed. Quest-stage script references in Oblivion, Fallout 3 and New Vegas now resolve through the originating plugin's masters. All 26 quest tests passed against the rebuilt Windows application. World opening now defers the 2D heightmap and opaque placements reuse material routing during a batch rebuild. Foundation owns weapon placement when a user selects an actor animation. Oblivion’s weapon-family KFs can share a sequence name like Idle. The Actors tab now uses the chosen KF and its timed Attach or Detach event to move the blade between storage and the animated hand. The separate scabbard follows its sheath node. The Actors tab now discovers NPC and creature KFs when Browse opens in original Oblivion, Fallout 3 and New Vegas. Fallout 3 creatures are eligible for both native thumbnail commands. The grouped Windows build, original Baurus, Radroach, Lucas Simms and Boone checks, and offscreen PNG checks are pending. The restored motion target is 60 FPS (16.7 ms per frame), with full scene content and the existing draw distances. On the [same Balmora street](../_morrowind-pre-foundation-20261119/morrowind-comparison/summary.json), the pre-Foundation build rendered 2.65 FPS and the current build 15.02 FPS with about 57,801 transparent draws per frame in each. The [controlled submission comparison](../BethesdaMultitool/TestOutput/viewer-motion-validation-20261119-160502/summary.json) measured 15.09 FPS direct and 16.38 FPS with ordered indirect draws. The [16:43 motion checks](../BethesdaMultitool/TestOutput/viewer-motion-validation-20261119-164314/summary.json) measured 41.72 FPS in Balmora and 29.77 FPS in Fallout 76. The [18:11 runs](../BethesdaMultitool/TestOutput/viewer-motion-validation-20261119-181103/summary.json) measured 33.53 and 16.15 FPS at the same draw distances and viewport. Balmora submitted about 57,800 blended draws per frame. The renderer reuses its per-frame frustum and grass-distance result when submitting transparent geometry. It now reserves one contiguous constant-buffer range per transparent pass while preserving nearest-first slots and draw order. All 12 focused reservation cases passed. The Windows application built with this change. A subsequent source change defers the nearest-placement search until a mesh needs decoding and prunes completed tasks when adding work or starting a frame. The edited cache (local commit `71411055f`) compiled against the Windows build, and all 18 priority, census and task-tracking tests passed. The subsequent Windows build also reuses a blend pipeline for adjacent draws with the same shader and material state. Water interleaving clears the entry. All 17 focused grass and D3D12 WARP cases passed. The frame-time gains still need measurement. Fallout 76 had 116 frames over 100 ms, up from 17. CPU reference-batch building rose from 7.18 to 22.95 ms per frame. Median GPU time was 14.63 ms and allocation fell from 324 to 162 MB/s. The [fixed-camera image and scene counts](../BethesdaMultitool/TestOutput/balmora-static-direct-indirect-20261119/default-index-summary.json) matched for the earlier draw-order change. Its ordinary [game-folder GUI](../BethesdaMultitool/TestOutput/viewer-motion-validation-20261119-160502/fallout76-install-open.json) showed terrain and a reference by 34.14 s at the default 16-cell radius. |
| 2 · Ordinary animated exports (M4) | AWE’s normal Reporter Blender and GLB writers still fail to save the complete clip. The owner confirmed that `ModelDocument` is the only intermediate model. The ordinary Blender worker now reads the scene header, vertex data and polygon topology directly from the serialized document. Its latest source also reads additional UV sets and tangent direction and handedness there. On the Reporter prototype, Blender 5.1.1 reopened the same 1,395 vertices, 42 bones, 356 curves and 7,775 keys after 90,744 bytes of duplicate mesh streams were removed. Material and deformation projections still use Blender job records. Destination-specific bone basis conversion and editable action construction belong in the Blender writer. GLB is an independent final output. NMT’s original THPS3 GLB and editable Blender export are both verified for the skater idle. | AWE's portable CLI built with the new Foundation pin. Reporter now requires 5.258 GiB of Windows commit headroom, down from 8.251 GiB. Its original clip reached GLB conversion with the current Shared writer; the host memory guard stopped it after 203 s. Geometry consumed 65% of the first timed sample. Checking the last rejected vertex first passed 22 tests, but both 26 s runs covered one complete window. The separate editable Blender candidate still has a 9.00 mm position bound on one rigid vertex between 0.5000 and 0.5001 s, against a 0.5 mm tolerance. A range experiment retained all 7,775 scalar keys but still bounded the original interval at 8.999 mm. Its extra calculation was removed. At five instants in this interval, the original vertex and Blender's evaluated vertex differed by 0.015–0.024 mm under the same unit assumption. Conservative source and destination rounding allowances dominate the calculated bound. Detached Shared candidate `cc5f17f7` wires editable bone actions into the ordinary Blender writer and preserves contributions from the same stored parent matrix when bounding a rigid vertex. The changed writer and Core test projects built with full analyzers. Of 220 distinct focused tests, 219 passed, including all three native Blender tests. One symbolic-link test skipped on this Windows account. Blender reopened the public writer fixture and retained a skin driven by an editable action. In an isolated AWE deployment with the candidate assemblies, the complete original Reporter idle produced no file before the 180 s check limit (11.6 GiB free or more). The production surface check using the retained original rest pose still subdivides the 0.5000 to 0.5001 s interval at vertex 0. AWE commit `d44940c` pins Shared `29d62e5d`. The live portable CLI exported the retail Jimmy Neutron `laser02.ASE` independently to Blender and GLB. The native file reopened with eight vertices and eight triangles at the requested scale. With Blender off PATH, the GLB preserved all 28 source point distances and had zero Khronos errors or warnings. All 30 focused Blender writer tests passed. |
| 3 · Conversion, media and shell (M2/M3) | AWE and Oregon Trail’s common workflows are accepted. BMT’s archive extraction and conversion now retain failed DDX originals and preserve unchecked files. The public extract/repack/reopen workflow passed on Windows and Ubuntu. Starfield external .mesh files now open as neutral geometry in Assets and have gallery thumbnails. The original SFBGS008 archive entry rendered through both the gallery worker and the Windows CLI at 96 px. Its warm thumbnail matched the fresh pixels and all 45 focused checks passed. The Windows and Ubuntu `classic actors export` commands reproduced the Fallout 1 and 2 CD portraits of the Vault Dweller and Hero Male pixel for pixel. Source now connects those readers and 42 Daggerfall creature sprite sets to `generate-actor-thumbnails`. The new public command cases await the grouped build on Windows and Ubuntu. Three large repacked BSAs still need historical comparisons. NMT has native playback with outstanding sync/listening checks. Browser, shell and localization work spans the apps. | The DDX tab’s public conversion method passed a mixed checked cancellation and resume. Two completed files and a preexisting DDS survived cancellation. All seven inputs stayed byte-identical, and resuming converted the pending selection. The GUI’s presentation of those statuses still needs a check. The [recovered producer](../_repack-baseline-20261119/) at `cb80529df` reproduced the two frozen Misc outputs. On Sound, it and the current CLI produced identical contents across 98 files and 2,783,131,386 bytes. Reuse this build for the remaining archives, one at a time after cleanup. Group remaining affected shell, browser and media checks by application. |
| Start this week · Quality and release (M2/M6) | M6 has the largest workload uncertainty. BMT's Linux Release/Fast build including the Starfield selector passed with SDK 10.0.401 and locked restore in 2 min 29 s, with two warnings and zero errors. The portable CLI documents the selector and returns unsupported exit 2 for NIF and standalone mesh captures before creating output. Build-process peak RSS was 3.15 GiB and the host kept at least 5.51 GiB available. The Windows x64 Release/Fast application built in 12 min 50 s with the Starfield change. Its next incremental build with adjacent blend pipeline reuse took 6 min 46 s, with six warnings and zero errors. One build worker left at least 7.60 GiB available on the host. NMT has ten excluded PS2 files with unresolved terms. Windows dependency distribution terms also need a decision. BMT now pins Shared `2cd56c56`, the revision used by the Windows build and the Ubuntu portable build. The existing Ubuntu working-source mirror rebuilt the classic actor changes in 1 min 53 s with two warnings and zero errors. The build process peaked at 3.11 GiB and Windows retained at least 7.19 GiB available. AWE pins `29d62e5d`. Its live portable CLI built in 9 min 42 s with one worker, 49 warnings and zero errors. Windows retained at least 5.68 GiB available. NMT and Oregon Trail pin `735aa991`. | NMT fixed ordinary-rig interpolation, channel omission and playback timing. All 18 Blender channel tests passed, including fractional NLA origins and morph-only clips. Resolve the NMT licensing decision and qualify final Linux publications while features advance. Converge the four apps on a tested Shared revision and qualify Windows GUI/CLI and Linux CLI. |

[BMT census](../BethesdaMultitool/TestOutput/matrix-plan-20261116/census/CENSUS.md) · [Compatibility matrix](../BethesdaMultitool/docs/compatibility/matrix.json) · [Licensing decisions](docs/owned-source-licensing.md)

The archived Shared inventory’s 29,661 callable entries comprise 12,670 in production, 14,769 in tests and 2,222 in tools. Current canonical review ledgers match 587 historical symbol IDs. Framework duplication, reviews recorded elsewhere and intervening code changes limit what those figures say about today’s work. A current production C# scan found 589 files over the soft 500-line guide in BMT, 185 in NMT and 136 in Shared, excluding recognizable generated and vendor files. Start cost reviews, XML documentation and actionable analyzer fixes in the affected BMT and Shared subsystems. Refresh dependency graphs at integration. [Quality requirements](docs/program.md)

**Already implemented or parked.** Equipped portraits and interior mesh assembly work for Piper and Duchess. Morrowind thumbnail discovery now matches all 3,149 actor IDs and plugin winners from the original Morrowind and Tribunal masters. The three installed-game tests peaked at 297 MiB with filtered parsing, down from 1,027 MiB. The source-level CLI harness rendered Caius and the original mudcrab (`00001266`) at 384 px. The new standalone TES4-family reader also rendered Duchess from Fallout 76 in 20.2 s under a 640 MiB managed-heap cap. Its 512 px PNG matched the previous full-parse output byte for byte. Seven focused reader checks passed. The rebuilt Windows application's headless command rendered Caius Cosades from the Morrowind install folder as a fresh 384 px transparent PNG in 4.4 s. The same Windows command rendered Duchess from the Fallout 76 install folder as a fresh 512 px transparent PNG in 13.6 s. Both CLI checks used the native renderer without a desktop window. The GUI can defer the 2D reference index and avoid raw field copies for records read on demand. Both changes passed a 32-case focused run. Fallout 76 startup still needs timing on the rebuilt GUI. Arena loads 2D layers and 3D geometry for North Point and its wilderness from the install folder. Shared’s two-pane host and the BMT Arena integration built successfully. All 10 Shared session cases and 10 BMT Arena cases passed, including the two original locations. The complete v1.04 floppy Disk 1 and extracted ARENA.H1 now both open Records and Maps. START.MIF loaded with textured geometry from both originals in a 44-case run. The [2576×1408 install-folder capture](../BethesdaMultitool/TestOutput/arena-install-split-20261119.png) confirms North Point opens its map and textured 3D street side by side with both sidebars collapsed. The editable Reporter candidate retains 7,775 scalar keys. On all 1,395 vertices, its Blender position and normal bounds passed at six sampled times, including 0.03125 and 0.5 seconds. The continuous position bound still exceeds tolerance between tested times. Both ordinary exports remain open. NMT’s normal SKN + SKA export produced a 29-bone rig with 11 skinned meshes and 11 packed textures. A keyed arm rotation moved the mesh and reopened with identical positions on all 7,608 vertices in Blender 5.1.1. The corrected idle opens on frames 0–26. At 0.7999995 s its 29 evaluated bone matrices match the original PS2 palette across 348 components (RMSE 0.0003921, maximum 0.002224). Motion elsewhere in the clip and material parity remain open. The unrelated sampler experiment stays parked. [Editable skater idle](../NeversoftMultitool/TestOutput/thps3-idle-timeline-20261119/skater_m_Idle.blend) [Piper portrait](../BethesdaMultitool/TestOutput/fo4-piper-20261119-025908/npc_00002F1E-8f0ce09818430437.png) · [Duchess portrait](../BethesdaMultitool/TestOutput/fo76-duchess-materials-20261119/npc_00405EA1-86137abedd94abfc.png)

**Working dates**

- **November 19–25.** Exercise voiced-actor playback through the GUI, isolate the viewer frame-time regressions, identify the first ordinary Reporter export failures and work the Linux/licensing dependencies. On November 25 reforecast each open milestone from completed workflows, a representative quality-review batch and actual staffing.
- **November 26–December 9.** Concentrate on the missing actor/animation paths, ordinary exports and conversion/recovery. Qualify BMT’s final Linux publication after consumer pins converge. Call out likely misses on December 9 if export, platform or licensing dependencies remain blocked.
- **December 10–16.** Finish feature batches, converge consumer pins and address outstanding M6 findings. At the cutoff list every unfinished original requirement and its blocker.
- **December 17–23.** Run integrated Windows and Linux checks. Reserve **December 24–31** for release-blocking fixes, affected retests and local delivery.

**How we work.** Keep one main feature batch and one independent quality or platform task active. Finish the feature through its public entry point before building. In a November 13–15 sample, BMT builds consumed 3h16m of 4h22m of measured runs. Record the outcome and first blocker. Use Git history, scoped diffs and reviewed symbols for our code. Revisit reviews when behavior, cost or dependencies change. The handoff checksum, vendored patch verification and byte-exact asset tests protect distinct inputs or outputs. [Verification workflow](docs/verification.md#current-source-change-workflow)

### Earlier implementation checkpoints

November 18. NMT's Models panel keeps the current animation visible while a new
choice prepares. Its Windows GUI and CLI built. The test-only correction
cleared the eleven ownership warnings, and all 57 focused tests passed again
with zero skips (NMT 7eabb86d). On the original Reporter, bounded Blender
preparation passed the former 38.3-second work cutoff but reached the
180-second test timeout without a saved file. GLB on Shared 735aa991 reached
its 120-second test timeout. Both process samples showed the shared vertex
normal calculation before writing. A separate 270 KB Reporter study now opens
in Blender 5.1.1 with one editable armature action on 42 bones. Direct curves
retain the original knots for 14 animated rotations and one translation. On
1,395 vertices at 497 times, the maximum measured position difference was
0.000158 model units. A two-frame wrist edit survived save/reopen. Retargeting
to a 25-degree wrist rest-roll change preserved the sampled motion at 16 times.
An optional experiment used Blender's own glTF add-on after editing the file.
It has no bearing on either Multitool writer's acceptance. The GLB writer is
tested directly from its original source document. The Blender writer is
tested by opening and editing the resulting scene in Blender.
The canonical C# direct-action candidate now exports the original Reporter with
42 bones and a packed texture. In `TestOutput/quality-20261116/Reporter-Idle-direct.blend`,
14 rotations and one translation animate. Fixed controls share one collapsed
group. Across six reopened poses, the maximum differences on 1,395 vertices and
5,946 corner normals were 0.0961 mm and 0.00256 degrees. Retiming the right
hand changed the skin after saving and reopening. Windows passed 408 selected
Blender tests and both native tests. Ubuntu ran 42 portable cases from the same
build. The direct importer now rechecks the measured coordinate root before saving.
On the original Reporter, the full rest surface of 1,395 vertices passes with
upper bounds of 0.0743 mm and 0.000025 degrees. The initial idle pose now passes
all 1,395 vertices with a position bound of 0.149 mm and a normal bound of
0.000076 degrees. Keeping the possible quaternion normalization results together
through parenting reduced the bound at vertex 101 from 0.5395 mm to 0.0586 mm.
The largest measured displacement at that pose is 0.0961 mm. At 0.5 seconds,
a bounded native Blender timing check reduced the first vertex's position bound
from 63.37 m to 13.8 mm. The 0.5 mm allowance still applies. This vertex is
fully weighted to joint 5. Normalization at joints 0 and 5 exceeds the eight-case
limit, and the wider intervals grow through the parent chain. Only distinct
Bézier timing curves are measured and only a maximum error per curve is retained.
Large whole-clip requests still use the previous conservative fallback.
The clock and surface changes passed 87 selected Windows tests and 83 portable
tests on Ubuntu.
The [editable Reporter file](TestOutput/quality-20261116/Reporter-Idle-source-hierarchy.blend)
now includes the original helper hierarchy. Blender 5.1.1 reopened all three
helpers with their original transforms and links to the mesh and 42-bone rig.
Caching the immutable normal transforms cut caller-thread allocations for five
rest-surface checks from 53.2 MB to 25.3 MB with identical bounds. The normal
writer still reached the 90-second deadline without a file. Whole-clip surface
and animated hierarchy validation remain open. Windows passed 30 Core and 148
Blender managed cases, one native edit/reopen case and 14 Python importer cases.
Ubuntu ran 47 portable cases from the same binaries.

BMT has the 30 peer source packages, deferred asset
browsing and the world-viewer close repair in its working tree. The combined
build exposed a stale Raw-tab disposal guard. The corrected guard uses the
pane's IsStopping state. The combined x64 Full build passed in 32m59s with zero
errors. All 1,661 selected cases passed on the freshly built x64 binaries with
zero skips. BMT now suspends the live 3D frame when navigation hides its retained
Explore map and resets the frame clocks on return. The x64 Full rendering
graph built in 21m13s and all 60 selected tests passed. The effect on real
frame times remains unmeasured. A Shared resource-retirement change saved about
120 allocated bytes per resource in a warmed pin-batch benchmark. BMT still
uses its previous Shared revision. In the active BMT checkout, immutable published
mesh batches can now share resource pins across frame recordings. A 4,096-mesh
benchmark across 128 recordings used 12.8 MB of allocations, down from 203.3 MB.
All 36 selected tests passed, including fence and abort handling. Live Fallout 76 frame pacing still needs measurement.
Before applying the staged FO76-BATCH-REBUILD package, rebase its changes to
`ReferenceRenderer12.cs` and `ReferenceBatchSet.cs` onto these resource ownership changes.
Bethesda and Mobile are offline at usage limits.

The November 18 cleanup retained the two recorded SharpGLTF source hashes for
`AnimationSampler.cs` and `ModelRoot.cs` in patch 0006. The patch file also
matches its recorded SHA-256. Nine extracted DDS and image-header files now
have explicit entries in the layering policy. The focused check detects the
invalid dependency if the DDS header entry is removed. The current full
repository inventory still needs regeneration.
The four production types spread across handwritten partial files now have
ordinary collaborators. About 137 production C# files still exceed 500 lines.
A fresh Core-only CLI built and ran the README example in 16.7 seconds with
cached packages. The [desktop setup guide](docs/new-desktop-app.md) covers
WinUI registration, source lifetime and focused builds. Its standalone x64
consumer produced an executable in 70.4 seconds using SDK 10.0.401 and cached
packages. Window startup and source loading remain untested in that example.
The Windows renderer built with
analyzers enabled. All 598 selected image tests, 43 table and tile tests, and
61 scene-sampler tests passed. Ubuntu passed all 14 portable tile cache tests,
including six failure-path cases. Analyzer warnings and interactive GUI
validation remain open.

November16 accepted addition **G-BMT-MATRIX**: complete BMT's compatibility matrix,
following the owner's direction quoted by Bethesda00:10/00:41. The existing
`BethesdaMultitool/TestOutput/matrix-plan-20261116/census/CENSUS.md` maps the work
to original IDs; its73 otherwise-unmapped functional items retain their item IDs
under this addition. Row6 governs common-journey integration, with the matrix's
per-game functionality tracked by that existing mapping. No original requirement
or acceptance criterion is replaced. Motion stays first, with complete disjoint
Mobile, quest, preview and detection features developed in parallel. November 16
owner permission allows GUI tests until 17:15, with a possible return around 08:00:
UI Automation only on harness-owned processes; no synthetic keys/mouse or other
windows. Review captures are at least 1920x1080 with the sidebar collapsed.

November16 availability update: Mobile resumed at17:17 after its usage pause;
Bethesda is also publishing changes again. Both sessions retain their declared
work. After Foundation released canonical BMT, Mobile committed TRV-COLUMNS
c0dcd9ce7 and TRV-ACTORS7235dbce5; Bethesda committed idle1c054b670 and inspector
bindingd20295072. Mobile reports its Resources.resw staging also carried22idle
entries now used by Bethesda; content is preserved and history is not rewritten.
These later commits are outside the qualified2ca709e39 Linux delivery snapshot. Foundation owns the reported stale receipt-v2
assertion correction. Foundation's saved goal is active; GUI permission expired
at17:15 CST, so current work uses source and headless checks.

Evening November16: Sharedc1853e94 and AWE79c935a commit the complete DPI artwork
refresh feature. Shared25 and AWE20focused cases pass,0skips. AWE Full portable/
Windows/tests build and source/PDB checks pass,0changed-line diagnostics after
one grouped correction. All four app working Shared checkouts are on c1853e94;
All four applications now record that qualified Shared pin. AWE/shared
now also holds the separate FAT12 candidate described below.
NMT acc00d54 now records the completed five-browser DPI refresh and Shared pin.
Full portable/Windows/tests passed in44m01s; the Windows correction passed in
19m28s, all15 focused cases pass0skips, and four source/PDB checks match. The
three ownership annotations and conditional simplification clear all four owned
warnings; zero changed-line diagnostics remain. Eleven inherited field warnings
remain outside this change. OTV2b1563b commits its completed DPI refresh:
Full build17m04s, all10 focused cases pass with0skips, four source/PDB checks pass,
and0new diagnostics in the changed code. Captured-source checks and snapshot
iteration handle reentrant reset/requeue callbacks. BMT's DPI/receipt batch is
committed at7144e250 as recorded below; its source/HEAD hold is released.
Actual monitor-scale application behavior remains unverified.
DPI M6 review: existing docs/thumbnail-gallery.md in the AWE/shared candidate
now covers the changed Shared, AWE, NMT, OTV and BMT callable groups and source
identities, reusing older reviews. Models/OTV reset costs are not coalesced;
failed retirement owners and input-dependent decoder costs are explicit. This
source review does not establish runtime latency or native memory bounds. The
document is pending canonical integration beside FAT12, without a separate build.
M6 model memory review: docs/neutral-scenes.md in AWE/shared now covers all
authored callables in the eight gate/evidence/capacity files at c1853e94, with
observer/action/callback costs, per-run concurrency, cancellation joins and
current Windows commit-only policy distinguished from the historical resident
floor. No concrete defect found; nominal polling is not a hard time/count limit.
Documentation only, existing evidence reused; no new build/tests or broad closure.
M6 memory cursor review: docs/bounded-glb-preparation.md in AWE/shared now
covers every authored callable in BorrowedMemoryReadStream and
RetainedMemoryRangeStream, source ownership and seek/cancel bounds, plus the
.NET10 inherited request-sized buffer/closed-stream reference caveats. No
concrete contract defect; documentation only and no new build/tests.
The ControlGallery scale probe correction Full passed in4m23.29s,0errors,
with169source/12virtual PDB documents and four deployed DLL/PRI identity checks.
The initial seven diagnostics are cleared. One factory-return CA1859 remains
at App.xaml.cs:222 for the next meaningful harness source batch. The approved
native probe passed all15checks and closed in1.648s: requests96/192/144/96,
published96/144/96, stale192 rejected, provider disposed once, release complete.
No keyboard/mouse input or Windows settings change; owned PID40408 is gone.
This component result does not close application monitor/fidelity journeys.
BMT7144e25010ce9f489047a0e7a377f6dba740ea6d now commits the completed
DPI/receipt batch and Sharedc1853e94 pin. Full Windows correction37m44.50s and
test rebuild9m55.51s pass with0errors; all72cases pass0skips, four source/PDB
checks pass, and0new changed-line diagnostics remain. First Full batch retained
the qualified portable app output. No locked-copy or analyzer-crash diagnostic.
Twelve paths committed; three inherited paths preserved. Canonical BMT source/
HEAD hold is released and peers were notified. Native DPI remains unverified.
One compressed log per batch remains under TestOutput/quality-20261116.
Two bounded csc49172 stack samples from the first harness build observed import
analysis, then metadata/IL emission; no persistent analyzer stall was established.
dotnet-stack10.0.750501 is locally installed under C:/dev/Tools/dotnet-diagnostics;
no dump/trace files, quality-rule or Windows settings changes accompanied it.
Bethesda began three owner-approved profiler runs at18:55. The existing NMT build
continues; no additional Foundation build/native run starts until those windows
close. The overlap is explicitly recorded for performance interpretation.
Those windows closed at19:04. The new moving package failed its targets and is
uncommitted; the exact morning Morrowind command was recovered from chat history
and shared, including its automatic load order and brief formatter overlap.
No further BMT Linux source retry is justified by the available failure logs;
they do not locate the memory failure in PDB emission or another optional phase.

Shared f3514155995bb12f490a4ce46c2f820a07efeaae is canonical and recorded by all
four consumers: AWE e40974cd, NMT c3dcebce, OTV071d5aa2, BMT ecc12b9d0.
It contains FAT12 reader b6f5ae1d and documentation-only callable/lifetime reviews.
FAT12 correction Full passed3m06.89s,0errors/new FAT diagnostics; all52cases
pass0skips and PDB445/459sources match. Eight original Arena images also pass43exact path/length/payload-hash/EOF
comparisons totaling11501286bytes; the independent3363-byte README hash matches.
The existing extracted reference was reused; no payload or report bundle copied.
Bethesda can integrate its frozen OPEN-IMA adapter after OPEN-RESOLVER against
f3514155. Parent commits change only the gitlink and preserve inherited/source-ready
work. No new application GUI or adapter execution is implied by these pin commits.

THPS3's owner-approved30-minute PCSX2 test ran November16,23:00:59-23:26:27 CST
and exited normally with code0. Owned PID53976 is gone and both windows closed;
no input permission remains. The selected skin palette updated at0x231230 before
the selected render callback0x249DE8; a subsequent matrix read at0x2A20DC used
frame+0x50, and getter0x257C28 returned+0x50. The consumer applies an affine
row-vector frame*secondMatrix product; the second matrix's role remains unproven.
Later0x2CAC84 stopped before the first local+0x10-to-render+0x50 copy store. Embedded-handler breakpoints
0x23A050/0x2372D8 had0hits only during the sampled interval, not proof of general
plugin inactivity. Details are recorded in the existing NMT
dff-original-plugins-20261114/binding-setup/BINDING-NOTES.txt section11. Sections9-10
retain the completed static investigation; no native-admission patch follows.
The prerequisite grants remain scoped: current-account Read on the exact F: state,
old inis/PCSX2.ini and BIOS directory/files, without broader ACL changes. The state is
17680740bytes, SHA256633B8BB6C80E34E212F693DAD09D29A4ADD4568859A2C11056861B38B897CD05.
A stored snapshot alone cannot establish the observed writer order.

BMT2ca709e39
Linux source qualification remains open: the first attempt exhausted its1.5GiB
compiler heap; the2GiB retry made the guest unresponsive. A targeted compiler-stop
command could not enter the guest, so only the test's Ubuntu-Local instance was
terminated. Both runs ended before tests/publication, and the build slot released.
Windows Full cross-publication passed, as did eight owned source/PDB chains,
54notice/data comparisons and original Arena map info/three automap exports in WSL.
Canonical BMT source/HEAD is released for Mobile. No further Linux source retry is
planned under the current memory capacity. The guest restarted normally with its original
1900MiB RAM/1024MiB swap. No Windows or WSL settings changed. The matching sole
source archive/manifest now reside beside BethesdaMultitool-2ca709e39/linux-x64
in _local-delivery-20261111; ten native bindings/21materials verify at inventory
d10f19a142d7f142d446356610247eead4b76bd0ab4e8d5386673222aa196b13.
Published executable SHA256 is
cac17065c7a980b2eef55ec0a2d9c033b104f0b2a4bd9093bfcb495f34036663.
The publication has0errors/0owned-line diagnostics; broader warnings remain.
The failed generated guest source/build copy was removed after retained source
archive/manifest hashes verified, freeing371838950bytes; compact logs remain.

Coordination delivery uses codex queue, which can wait behind an active turn.
Foundation must read the current canonical INTER-SESSION.md between source/build
batches and before shared-contract changes even when no queued notice has reached
the chat. Acknowledge the actual current SHA; do not rely on owner intervention.

The owner clarified November 16 that Foundation is not a build coordinator.
Independent output trees may use both wrapper-admitted slots when resources allow.
Queued turns alternate: another session may pass the last-launched session's next
queued build once, not repeatedly. Each session keeps at most one build running or
queued. Do not reserve the machine-wide build window for a sequence of builds.
The owner's November16 reply to Bethesda authorizes that session to commit its
qualified packages to canonical BMT, preserving other writers' paths. Foundation
still owns Shared and consumer pins. Announce canonical build use so product
commits do not change its inputs; independent clones remain free to build.

October 25 owner priority: **mesh and map rendering and their thumbnails, including
complete actors, take precedence in the feature lanes.** Use the existing CLI and
windowless capture paths while the owner is at the computer.
The October29 GUI window is historical; current desktop permission is stated above.
Do not change Windows settings. During away windows, run unattended checks without
asking the owner to operate pickers. Use permitted UI Automation on the test process;
if a picker cannot be controlled within that scope, continue independent work.
CLI and GUI should expose the same supported operations wherever
practical. This changes sequencing, not the scope or deadlines below.

Apply the owner's local `Desktop/Principles` references to the existing native
Shared layouts: the selected asset gets the largest useful region; side panes
are bounded and collapse responsively; secondary settings use progressive
disclosure; commands, spacing, typography and theme resources stay consistent.
Tidwell's *Designing Interfaces*, PDF pp.384,395-397,417-418, and the saved
Microsoft/Figma/Shneiderman principles support these choices. NMT's observed
300px preview in a 1436px window was repaired at NMT9d4c5afb and verified near490px. Camera fit and
native thumbnail availability are separate correctness gates; hiding side panes
alone does not close either. REA is an optional investigation tool for specific
unresolved game bindings, not an actor-construction implementation. REA6.8.0 is
installed and connected. On November13, the owner-approved connection update adds
only its existing Ghidra12.1.4 and Java25 paths to the Codex registration; readiness
checks pass and the recovery backup is preserved. The running MCP process retains
its old environment until reconnection. No installation or Windows settings changed.

## November 15-16 current integration checkpoint

At05:30 CST November16, BMT9a045a445 commits the five-path hidden-selection
deferral. Its production code passes the Full app/profiler/tests build at
fd09d435e/8010d7ff (930.028s,15871 graph warnings,0errors) and all13 behavioral
cases with0skips. App/profiler/tests bin/obj and copied app DLLs match; no
MSB302x/AD000x. One new test-fixture CA1508 was corrected after compilation and
awaits the next meaningful batch; zero-new-diagnostics is not yet claimed.
The owned FO76 main-app check passes: mount2.315s, attachment8.1ms,
worldready40.8s, first post-Present aggregate45.8s; inspector collapsed and normal
shutdown,84.378s total. Matching-master16cell static profiler exits0 in75.577s,
including26.694s settlement and5s scoring; first presentation43.93s does not
reproduce a large main/profiler loading gap. R61 motion exits0 in106.057s with
31.121s settlement at full61.035156cells. Retained515frames/28.971s yield17.776FPS
versus prior0.415FPS (final partial interval omitted). CPU references fall from
2372.9to34.9ms/frame, but87frames exceed100ms and5exceed500ms; worst1727ms.
Batching16.54ms/frame and census9.39ms dominate CPU; GPU averages17.93ms. The
unexplained inter-frame gap is not attributed to GC. Bethesda is asked to own a
complete staged-snapshot rebuild fix for the measured synchronous cull-change
fallback, preserving visibility/origin/eviction/routing. Motion remains open.
Completed logs are losslessly compressed, about52MB to3.6MB. No source reservation.
The failed prior Full log is losslessly compressed to356488bytes. The rejected
test --progress invocation and SDK11 launcher ran no tests/compilation; actual
qualification used pinned10.0.401 and --no-progress, without machine changes.

AWE1905975 commits the complete source-default idle/bind-pose and outfit-label
fix on8010d7ff. Full portable/Windows/tests build passed (276.06s compilation,
zero errors/new changed-line diagnostics), as did all61 focused tests including
four original-game cases. The maintained owned-process GUI journey passes
source-default1clip/bind0/default1, the nonblank default label, thumbnail metadata,
explicit outfit4, Data-to-Models retention, refresh/reset, collapsed inspector and
normal shutdown (exit0,82.346s). Window-only visual inspection shows the actual
actor and thumbnail at2576x1408. Playback, original-game pixel parity and persistent
cache-hit proof remain open. The harness now uses normal maximization rather than
UIA Resize (which lost the HWND) and recognizes the shell's retained parent Assets
selection only with the Models workspace and exact actor/outfit present. No AWE
process remains. All older results below retain their scope.

AWE `2b3591e` commits concise model/thumbnail labels and the maintained native
playback journey. All four apps now record qualified Shared `7728388c`: AWE
`2b3591e`, BMT `ac2c3bd4b`, NMT `38d5289e`, OTV `5eb8209`. Each submodule is clean;
inherited parent/Shared working changes are preserved. Shared immutable labels
retain source clip identity, and its classic-world inspector starts collapsed.
All 789 native world checks passed, including ten new inspector checks; 11 label
cases passed. Initial AWE original/GUI checks caught opaque archive-reference
text. Typed AssetReference.Path scoped to its composition owner fixes that display
without changing source/export identity. Two analyzer loop-state false positives
were removed by an equivalent first-match/suffix check, independently reviewed.
The final Full portable/Windows/tests build passed in 682.169 seconds with zero
errors/new changed-line diagnostics, matching bin/obj and copied dependencies.
All 49 affected AWE cases pass with zero skips. The final original BFBB GUI journey
passes exact SB_Idle1.GR2 captions, default/bind/default selection, two advancing
playback samples, a stable pause below the endpoint, outfit retention and refresh.
It closes normally in 26.588 seconds with navigation/details collapsed at2576x1408.
The preceding2560x1392 window inspection shows the actor and thumbnail. Original
pixel parity and persistent cache-hit proof remain open. Successful thumbnail help
uses one source path; failure messages remain. Build logs are losslessly compressed.
The earlier interrupted four-project solution mapping and failing caption run are
not qualification. No new screenshot or acceptance manifest was written.
Morrowind's settled motion check completes exit0/49.038s: retained1146frames over
29.48981s average38.8609FPS, no stalls over100ms, worst69.90ms. Camera-triggered
batch rebuilding still causes shorter CPU spikes and joins Bethesda's existing
follow-up. Older Nov13 runs include loading and a smaller viewport; a3.95s formatter
may have overlapped this score, so no controlled speedup ratio is claimed.
BMT ac2c3bd4b / Shared7728388c Full app/profiler/tests build passes in1445.648s,
37803 graph warnings/0errors, zero new changed-line diagnostics, no copy/analyzer
failures. All13 selection cases pass with0skips; output/copy identities match.
The original Arena outer-install GUI journey passes generated Old Gate,
2D/3D roundtrips, default-collapsed inspector and retained entry/viewport through
width restoration. It exits normally in72.368s. The2560x1392 window inspection
shows the town with navigation and inspector collapsed. The first5.371s attempt
failed only because the harness requested SelectionPattern on the tree; actual
TreeItem SelectionItemPattern supplies the state. No rendering-fidelity claim.
BMT build inputs are released; Full log is losslessly compressed. AWE Linux Full source build passed in5m33.94s; the default suite reported4742total/4443pass/278skip/21fail. Eleven failures are the fixed4GiB admission policy in the1900MiB guest. Ten test-side path/JSON/fixture/registration defects are corrected in six test files; production policy remains unchanged. Separate affected47caption+2originalBFBB cases pass on Linux with0skips. The failed phase stopped before publish; no full Linux qualification is claimed. Its15.5MB log is losslessly compressed. Source-only label
`awe-labels-20261116` is prepared in Ubuntu-Local for user slfx77, using the
committed AWE tree, exact clean Shared pin and an external corpus symlink. It
contains 7,392 application/dependency files; no game corpus or build outputs.
The maintained awt phase includes the 47 caption cases; afterward run only the
two explicit DefaultsAndExplicitRestRetainCompleteAppearance cases additionally.

NMT's THPS3 ordered palette/frame witness has its exact old state readable at
`F:/Users/mmc99/Documents/PCSX2/sstates/SLUS-20013 (F77E2FB5).01.p2s` after the
owner-approved single-file Read grant described above. The restored PCSX2 is
`C:/Users/mmc99/Desktop/Games/Emulation/PS2/pcsx2-v1.7.5558-windows-x64-Qt/`
(actual version2.9.94.0). Its other thaw_debug.p2s is THAW Collector's Edition,
SLUS-21295/CRC21278F5B, captured byv2.7.309; it cannot use THPS3 addresses.
The approved THPS3 session is complete; its scoped findings are recorded above.
A proposed separate PSXv6 animated native route was not implemented: the known
original control.PSX actor is dynamic-lit, and the existing native gate is
source-unlit only. Its material semantics must be qualified before that admission.

AWEf1df5210 commits the complete in-source animation browser and Shared0a7c7b7d;
40f58805 commits eight portable/cancellation fixture corrections. Preparation and
reader retirement finish before replacing the current preview or export; rejected
choices preserve them. Full production build and50focused cases pass; final
cancellation test-only Full and6cases pass. Gallery-only Full passes0errors and
zero new changed-line diagnostics (2:24.22 compile,352.076s including fair queue).
Actual final native world probe passes810checks,0failures,released=true, normal
exit0/71.945s. The original BFBB browser UIA journey passes compatible SB_Idle1,
rejected model-only SB_Model, playback/outfit/export retention and normal shutdown
94.740s. Window-only2560x1392 inspection shows actor/thumbnail with panes collapsed.
Earlier parent-getter/caption/probe failures were fixture defects, corrected with
exact collection ownership plus connected-tree rejection and old-cover retention.
No whole-graph rebuild solely for Git metadata; eventual publish uses committed
source. Build logs are compressed losslessly; no additional image artifacts.
All four apps now record the same clean qualified Shared0a7c7b7d: AWEf1df5210,
BMTc2e917c98, NMTb87aa73e, OTVf701b59e. Inherited parent/Shared changes remain.
BMT Full on that pin builds both application targets, profiler and EsmAnalyzer;
the overall batch exits1/3320.041s because a new Arena test used the void
reference-type Assert.NotNull overload as a value. That fixture and the stale
braced-guard source contract were corrected together; test-only Full passes
0errors/0new changed-line findings and output/dependency identities match.
The initial79focused cases report78passed/1failed/0skipped: the remaining Ebon
Wastes/Ebonheart assertion expected the old verbose label. Both labels and retained
detailed names are now asserted; final test-only Full passes0errors (565.968s),
and all3 affected retail cases pass0skips (13.225s). The other76 passed cases were
not repeated unchanged. BMT e38c1988c commits Arena labels,67e3bc522 mobile PNG
labels,28c7da68e current viewer journeys/source contract. Mobile f3efe96ab Faithful
landed after the product build and is outside these Full/GUI results.
Canonical product source/HEAD is released. Current Arena install-folder journey passes
Old Gate and retained 2D/3D/inspector behavior, exit0/22.422s. Oblivion J2ME atlas
UIA passes oh_empguard.cml, frame0/49,42x48 and collapsed navigation/tree,
exit0/43.944s after fixing the harness to use Browser.Search. Window capture
returned black, so atlas appearance remains open. Both owned windows closed.
NMT exact archive-member mesh-render is complete/reviewed, including original
WAD-handle lifetime. A final review caught the native route calling a loose-only
scanner; ScanFile now passes the exact retained archive source and its display
path through the existing GUI classification, without reopening or reselecting.
The CLI row also borrows its real retained archive owner for the existing captured
occurrence identity; foreign, renamed and retired inputs are rejected. Independent
end-to-end source review passes after both scanner and identity corrections.
Model tooltips now show the source path once rather than repeating visible fields.
The first Full build was stopped after it exposed three omitted Shared projects
in NMT's solution: Blender and the native renderer dependencies were silently
built Debug. The maintained solution now contains the full10project closure;
the corrected Full built both applications Release; its one test argument error
was corrected in a successful test-only Full. All61focused cases pass0skips.
NMT07d0f725 commits12ownedpaths. Original Apocalypse CD.WAD/items.psx native
capture exits0/6.306s and the viewed512x76PNG contains all6textured pickups.
No console-pixel-parity/new GUI claim; later ownership annotations change no
executable body and are not a fresh compilation claim.
AWE7aac57c6 commits the cache/outfit batch on Shared0a7c7b7d. Both Full app
targets and the final tests-only correction pass with zero errors/new changed-line
findings;76scoped cases pass across initial runs and affected retest,0skips.
Two fresh original BFBB thumbnail CLI processes prove generated1 then cached1
into different output directories, identical PNG bytes and a viewed textured actor.
AWE100db780 fixes the native ComboBox container-generation crash by retaining
its existing rows during selection. Windows-only Full passes0errors/no new
changed-line diagnostics; bin/obj match. The owned BFBB UIA run passes original
sharing-lock rejection, prior actor/outfit/clip/paused-position/camera/export
retention, unlock/retry, animation browser rejection and refresh. Normal shutdown
exit0/75.247s,2576x1408,collapsed sidebars; no pixel-parity claim. Resolved44MB
dump and superseded97MBsource tar removed; completed build logs compressed.
Linux7aac57c portable code is unchanged by the Windows-only100db780 correction.
Its Full source build passes;84affected plus9portable/original cases pass0skips.
Standalone publish and original GLB/47PNG/script/WAV smokes pass; Khronos0issues,
and final source manifest/restored graphs verify. The historical11host-memory fixture failures are repaired by98ce5b6; all33affected Windows/Linux cases now pass; no WSL settings or admission policy changed.
NMT07d0f725's61tests and original archive render remain qualified. BMT906fe97da commits receipt/replay v3 framing after Full production and corrected test-only builds. All117focused+10original structural cases pass,0skips. Two1920x1080 native controls replay exactly; no pixel-fidelity claim. Two post-build fixture brace fixes preserve behavior and are not a fresh zero-diagnostic build claim. Canonical source/HEAD remains released. OTV lifetime Full and9tests pass; original-resource UIA retention/refresh/normal-close passes in11.092s, navigation collapsed. Final Full correction passes0errors/0changed-line diagnostics,18copygroupsmatch; OTV7d15e55 commits the5ownedpaths. Compilation68.79s,1150.218s including queue; currentLinux pending. AWE98ce5b6 memory-fixture repair compiles Full and33cases pass,0skips; one test brace correction follows, and the current committed Linux Full build passes0errors/0changed-line diagnostics and all33affected cases pass0skips (179.210s total). Final7405sourcefiles/restoredgraphs verify; no settings/defaultcapacitypolicy changed. Superseded tar removed and completed log compressed. M1 only.
BMT2ca709e3909c69163ebca38d22e86fc2f640b4dc commits transactional actor/HKX replacement and its owned-process harness. Accepted paths commit only after current-request native presentation; rejection/cancellation preserve the original native session, camera and playback. Full production app/profiler plus corrected test-only Full builds pass;144affected Windows cases and27portable WSL runtime cases pass,0skips. Original SSE Lydia000A2C8E GUI passes discovery,playback,missing-animation refusal,retained paths/paused position,resume,default automatic playback and normal close at least1920x1080 with panes collapsed. No new Linux source/publication or native fault-injection/pixel-parity claim. The scoped RCS1075 diagnostic-sink annotation was added after compilation without runtime changes; no fresh zero-diagnostic app build is claimed for it. Inherited changes remain preserved; canonical source/HEAD released and no Root build/GUI active. NMT07d0 Linux source111cases/0skips and Full crosspublication pass, with0changed-line diagnostics; six current-source PDB chains and45notice/license bindings verify. Published original THUG2 GLB validates0errors/0warnings; Linux native mesh refuses2/noPNG. The single matching source archive moved into _local-delivery-20261111/NeversoftMultitool-07d0f725/source beside the qualified executable; native inventory49cfa8fc binds9applications/21materials. OTV7d15 current Linux Full source and standalone publish pass0errors/0changed-line diagnostics;9cases/0skips,scan521/export421/MIDI2,015,998frames and finalsource/graph checks pass. Logs compressed, no duplicate archive/receipt.

The common tooling/probe pin8010d7ff is adopted by AWE56d00f19,
BMT1fae9c3f8, NMT13df96b1 and OTV5eef9195 with matching clean submodules and
installed wrappers. BMT product commits have since advanced its parent to
fd09d435e without changing that pin. Production viewer runtime remains5a6dda17.
The MTP test-command correction now
uses supported SDK selectors, retains extension arguments and failure exit codes,
and bounds worker defaults with a restored process-local processor cap. All16
affected SDK-free cases pass. One real explicit-project --no-build run against
an existing Full test assembly executes exactly one test, passes with zero skips,
and exits0 in18.291s including wrapper/SDK startup. This validates routing only;
it does not qualify newer BMT source. Broad test --help unexpectedly began an
extension-discovery build; its owned process tree was stopped, and that interrupted
run is not a build result. No native checks or unchanged product suite repeated.

Shared `2553faea` qualifies the static Phong/Blinn-Phong strength-to-HDR-specular-color
GLB conversion, explicitly Degraded. Full Media/tests builds pass with no new owned
diagnostic; all105 focused cases pass with zero skips. The earlier72-case run used
an older assembly and is withdrawn. Test launching now uses the matching analyzer
profile's output and a minimum count covering the new cases.
All four apps adopt the same pin: AWE `a6ba5df`, BMT `3d07e0be1`, NMT `8a48b7f5`,
OTV `8a16f8a`. BMT's Full portable main build passes845.87s/18328 inherited warnings/
zero errors, with matching output/dependency copies and no new owned diagnostic.
One public CLI conversion of the original SSE female body succeeds in4.213s.
Its two meshes,2029 vertices,9300 indices,two skins and material assignments remain;
the body exports unit specular weight with RGB[3,3,3], preserving the independent mask.
Khronos reports zero errors and four skin-transform warnings. Existing shader,
skinning and whole-actor fidelity remain open. The GLB and two ordinary logs total
8.60MB under BMT TestOutput/sse-partition-20261114/original-glb-phong-20261116.
Shared runtime 5a6dda17 qualifies optional contained source-aspect framing:
Full compilation has zero errors/new owned diagnostics; 267 focused tests pass
with zero skips, plus 92 real multisample checks and all 22 live framing checks.
The live checks cover resize, current-DPI pixel mapping, camera-preserving toggles,
Walk rebinding/navigation, and restored source/selection/clock. They exposed and
fixed selected-Walk removal during a camera-controls rebind. OS DPI transitions
and synthetic keyboard/pointer input were not exercised.
The full viewer probe initially exposed stale fixtures predating descriptor/table
deduplication (47db66aa). Probe-only 8e67f3f9 corrects exact physical counts and
constructs distinct role tables for the real 2048/2049 sampler boundary. All 779
checks now pass, zero failures, native resources released, in 98.005 seconds.
The actual fair-queue wrapper run at66366781 passed the Full app-only build in
93.60s of compilation (593.61s including queue/startup), zero errors, with two
remaining formatting sites in that initializer. The final whitespace-only correction passes the pinned Roslyn folder-mode
check at both changed sites (no build/restore); unrelated formatting remains.
Unchanged native behavior is not rerun for whitespace.
The fair queue passes all40 SDK-free coordination tests, including12 new cases.
An independent review corrected and covered an anonymous-caller FIFO barrier.
Updated wrappers retain both capacity slots and memory admission and use each
root chat's stable GUID; the real build waited while both slots were occupied,
then ran alongside the remaining peer in slot2. No machine settings changed.
All four apps adopt Shared 883b8248: AWE824f753, BMT069b10b03, NMT5d66dcfe,
OTV4bd71d5. This is scoped viewer/probe validation, not whole-app or milestone
acceptance. BMT15f240509 integrates Mobile's complete neighbors, game-screen panel
with nine resources, and derived Travels appearance, plus two stale source-contract
test corrections (50 owned paths; three inherited changes preserved). Its next
Full analyzer build and actual app checks remain pending. Mobile's own clean
15f240509/883b8248 Fast portable and Windows builds pass with zero errors;
its focused synthetic run passes1253 with423 opt-in skips, and its retail run
passes1478 with one skip. The two corrected source-contract classes pass19
with one opt-in shader skip. Those results are credited without duplicating
the same runs. Mobile's source-default
framing activation and Faithful/3D option remain in work. No milestone closes.

Shared `53ca2211` (runtime `6beb44c2`) reuses exact-entry residency callbacks while
preserving independent pin lifetimes. Locked Full Core/tests: 485.60s; 41 focused
passes, zero failures/skips. Test-only ownership annotations pass a 164.97s Full
check; unchanged bodies were not rerun. ByteArena callable/cost review is committed
at `d0213ae6`; submission-retirement callable/cost review is `3f09bcf9`.
These documentation-only reviews require no runtime build or pin change.

At that checkpoint all four pins agreed on `53ca2211`: BMT `8e76923ef`, AWE `f4c2cba`,
NMT `88dddc34`, OTV `d64192e`. BMT includes the complete S2-S5 preset feature and
previous P4/plant changes; its locked Fast portable build passes 591.23s/93 warnings/
zero errors. 234 relevant cases pass, including four actual WARP cases; the sole
excluded baseline generator is not a product test. No changed-preset compiler
warning, analyzer exception or copy-lock failure. Full Windows passes in 1534.57s
with 7569 warnings, zero errors and zero new owned diagnostic sites. The first
4GiB attempt was deliberately stopped after 31m05s; the successful retry used
6GiB. Five windowless plant/control renders confirmed second bark layers and exposed
missing leaf-opacity bindings. BMT `d1738b341` corrects the admitted texture paths
and invalidates only affected persistent opacity entries and Starfield model pixels.
Locked Fast portable/tests pass 507.67s/44 warnings; Windows passes 778.54s/8 inherited
warnings; both zero errors. 118 focused cases pass, zero failures; six device cases
retain their opt-in skips. The same four original plant captures now show cutout
leaves with no missing-opacity warnings; the control is pixel-identical. Images
and ordinary logs remain in the existing SF-PLANTS-STILL `accept/after-opacity`
folder. Full analysis of this correction joins the next integrated candidate.
Wind, upper-layer roughness/occlusion and export limitations remain open.
UI, R61 recovery/motion and whole-plant fidelity remain open. NMT's window now retries
retained native cleanup after a deferred close. Affected locked Fast Windows
builds pass for NMT (646.90s/53 warnings), AWE (376.41s/53) and OTV (222.77s/50),
all zero errors. NMT has no changed-file compiler warning; native failure/retry
acceptance and current Full/GUI/platform obligations remain open. No additional
milestone closes.

AWE `079b5ca` records the November15 Linux modified-Bink demonstration on retained
`fa93cdb6`/Shared `aa09b468` source. Its application-only Full rebuild passes
108.97s/3206 warnings/zero errors; the public CLI changes all 16,384 pixels in the
128x128 fixture after the diagnostic decoder change. Original source and 47 outputs
restore byte-exact, and the restored PNG equals the baseline. Published output is
untouched. This named replacement obligation is complete; newer-source platform
qualification and component terms remain open. The task-started WSL guest is retired.

BMT `513b9fd84` integrates the complete Travels D3/D4 scene and export feature.
`44f4917cd` fixes its image-layout contract and test fixture/lifetimes. The original
285-case run passed 275; the affected correction run passed 27 of 28. The remaining
case expected fields outside Shared's typed GLB carriers; test-only `fe2d1a60e`
now checks the exact retained path/digest and declared fidelity; its case passes in
the November15 Ground/Travels batch. Original Stormhold map 1 and Dawnstar map 2 now pass public
CLI scene info, GLB and Blender export. Khronos reports zero errors/warnings for
both GLBs. Blender 5.3 independently opens three exports; the floor is hidden by
default and visible with `--include terrain`. Three 1920x1080 diagnostic Blender
renders were viewed. Both 1920x1080 windowless native captures subsequently pass,
with discriminating horizontal-mirror controls and both selected CLI/viewer
composition tests passing (2/2, no skips). These show generated approximate
geometry, not original-game pixel parity. Ordinary outputs remain in BMT `TestOutput/mobile-d3d4`.
At BMT `8491d3575`/Shared `bf5a9522`, both original JARs now export with `--layers all`: seven scenes each, Khronos zero errors/warnings. Dawnstar's marker alternative contains 15 monsters and five chests; its default excludes them. Stormhold's camp people still lack card art. The CLI screen at Dawnstar map1/(13,6)/west was viewed with Eustacia's body, head and gloves.
Shared `37028de7` implements bounded choice-local hierarchy, skin and animation
instances, with source-index correspondence and repeated-text admission. One review
found the text reservation gap; its correction and focused regressions are included.
Only feature hunks were committed; pre-existing canonical formatting remains
unstaged. Full Media/tests passes391.53s/11728warnings/zero errors. The first
176-case focused run passes174; the two failures expose an invalid unused test PNG
and reflection-dependent integer JSON serialization. `bf5a9522` corrects both and
the new formatting sites. Affected Full Media/test rebuilds pass96.14s with
3994/1971warnings and zero errors, reusing unchanged dependencies. All14affected
cases pass; the other162passing cases were not repeated. No new owned warning remains.
All four apps deliberately adopt this same qualified Shared revision: BMT `8491d3575`,
AWE `7013c786`, NMT `18bf41bd`, OTV `f8bf09a5`. The temporary AWE checkout is now its
recorded pin. Application qualification follows; original-game export fidelity
and the broader warning backlog remain open.

BMT `1582ee471` commits the entire Fallout 76 ground feature in 124 paths, including
five clipmap grids, bounded resource admission, Ground detail controls and separate
shadow-version domains. Source coding/integration finished before its build.
The locked Full portable/test build passes in 1506.33s with 15152 warnings and zero
errors. The focused batch passes 721 of 726 cases, with no skips, including enabled
WARP, shader compilation and retail fixtures. BMT `4a4c1df3a` fixes decompression
fallback lifetime, standalone CLI value grammar and rejected GPU-copy ownership;
it replaces a device-dependent bootstrap test with deterministic descriptor
exhaustion. Its Fast correction build passes317.02s/44warnings/zero errors; all56
affected tests pass with no skips, including real WARP rejection and retry. Eight new
application diagnostic sites are addressed; all 26 scoped test sites are inherited.
The Full Windows main/profiler build passes1693.04s/7570warnings/zero errors;
DLL/PDB and shader copies match, with no analyzer exception or copy-lock warning.
Five Windows-only ownership/static diagnostics receive narrow annotations in the
next complete integration. Both approved profiler windows ran and closed normally;
their authorization is spent. Static and motion settle at the requested61.035156
cell radius in69.33s and74.65s, with Ground detail at its separate four-cell default.
The static2032x1093 image was viewed. Static aggregate rate is25.19FPS, with two
Gen2-associated pauses1761/942ms. Motion reproduces severe stutter:13frames in31.31s,
0.415FPS, mean reference CPU2372.78ms, GPU30.42ms, process-wide allocation293MiB/frame.
Existing timing subdivisions do not yet explain most reference time. Neither run
exercises pressure recovery: VRAM remains Relaxed and radius never shrinks.
Performance remains unaccepted; ordinary logs are under BMT
`TestOutput/terrain-settlement-lights-20261115/r61-ground-{recovery,motion}`.
Bethesda investigates the reference hot path source-only. Its complete windowless
perspective Ground CLI package and annotations are committed at BMT `6cccb3d98`
(13 paths); portable and Windows builds and the public perspective CLI now pass.
The complete D5 object feature is committed at BMT `384650045` in49paths: generated
objects, screen placement, map markers and 3D cards. All four packages and their
resource edits landed together before building; unrelated dirty work is preserved.
The combined Full portable/test build of BMT `8491d3575`/Shared `bf5a9522` passes
898.34s/26655 warnings/zero errors. The 270-case run passes 269 and exposes one
camera-aim defect. `056ee2b80` fixes large-coordinate direction rounding without
weakening tolerance, five owned diagnostic sites and the Object cards label.
Its Fast build passes304.14s/52 warnings/zero errors; all44 affected cases pass,
zero skips. Full Windows passes957.33s/11188 warnings/zero errors. Binaries match
and no analyzer exception or copy-lock warning occurs.
The public Ground perspective CLI passes in40.76s/109 frames, producing1920x1920
with6564 patches and zero truncation. A reduced preview was viewed; the temporary
preview was removed. Ground coverage is present, with material boundaries still
needing fidelity work. This fixed-camera ground-only result does not qualify
live motion, pressure recovery, objects, water or engine shading.
Both current1920x1080 Travels start captures are pixel-identical to their earlier
versions. Eustacia's positive card/control pair differs only within the figure
(56814 pixels); transparent edges and layer hiding were viewed. The native card
uses the game's middle-distance art; the CPU near view composes separate parts.
BMT `95407f5d6` addresses four new Windows diagnostics without rendering changes;
its Fast Windows check passes444.84s/8 warnings/zero errors with matching DLL/PDB
copies and all five affected source-contract tests passing. Full warning confirmation joins the
next complete candidate. BMT `bc377cd7e` closes the pre-admission double-failure
edge: failed source disposal stays rooted for retry on its creating thread.
Fast portable/tests passes 240.19s/44 inherited warnings; all 65 focused cases
pass with no skips. Fast Windows passes 393.37s/7 inherited warnings; both builds
have zero errors and matching DLL/PDB copies. Automatic retry on another thread
is not promised; native graph retirement is unchanged.
Ordinary logs and original outputs stay in existing folders. No new milestone
closes; unchanged source reviews, successful tests and captures are reused.

BMT `27ef9b8f2` completes the Oblivion Mobile script-start marker package and adds
CLI parity: `classic map export <install> --world-entry oblivion-mobile/level/STEM
--colors annotated [--script NAME]`. One placing script is visible by default;
ambiguous alternatives stay hidden until selected. The action127/128 boundary
cannot mislabel a disabled action as an exit. Raw textures exports are unchanged.
The complete16-path source batch precedes one Fast build:276.17s/44 inherited
warnings/zero errors, no owned compiler warning, matching main/test DLL/PDB copies.
All93 focused cases pass with no skips, including the three original builds.
Three public CLI PNGs from the original English JAR were viewed: l02_1 default,
l01_1 default and l01_1 with script l01_1 selected; selection changes the expected
overlays. Outputs total about533KiB in BMT TestOutput/oblivion-mobile-markers.
Full analysis/current Windows GUI qualification remain open. Mobile owns the
game-specific lens/floor/wall improvement; its 3D look card remains held until
the complete feature can be shown using app captures. The source freeze is released.

Shared `f93aa2c8` adds optional per-world vertical field of view and preserves it
through native orthographic rebind; null keeps the existing 60-degree default.
Full Core/tests passes 219.66s/12256 warnings/zero errors; all 29 focused camera
and document cases pass, no skips. Full native compilation passes 128.26s;
`2b15b2f3` fixes its two new brace warnings and passes the affected Full build
in 222.90s/13499 warnings/zero errors. All 211 remaining scoped native sites are
inherited. Binaries match and no analyzer exception or copy-lock warning occurs.
All four apps adopt `2b15b2f3`: BMT `063274237`, AWE `66c4f19`,
NMT `1f8cb5fe` and OTV `2e6c70b`. BMT also preserves the field when an
explicit capture pose replaces the document pose. Its Fast portable/test build
passes 556.58s/93 inherited warnings/zero errors, with exact output copies; all
95 capture-command cases pass, no skips. No unchanged captures were repeated.
Actual native projection switching, per-game look fidelity and later full
application/platform qualification remain open. No new milestone closes.

Bethesda's November 16 matrix-driven plan is received through its quoted owner
instruction; its concise gap mapping must retain original requirements/TB1-TB6.
Motion remains first, with independent Mobile source work parallel. Foundation
requires truthful overflow validity, conservative coverage after resolved-bounds
growth, requested-key protection at capacity, and no visible-edge culling loss
in the complete motion package. Per-frame identity memo lifetime alone does not
prove that a multi-frame census contains current asset identities. These source
contract decisions do not qualify performance or authorize another visible run.

## Schedule and closure rules

The [December 31 delivery plan](#december-31-delivery-plan) supersedes the October and November target dates. Completed work retains its recorded acceptance. Later changes need the affected regression checks.

November13 historical export checkpoint is Shared715bdc576c40f90524617fbcca4f513972b9a001. It includes1ef99085 image-demand accounting (18focused passes),594982df exact prepared-normal reuse (45passes), and static inactive-emission metadata conversion (59unique passes after a test-only RGB fixture correction). The original Church GLB now saves within the unchanged512MiB image ceiling and passes Khronos2.0.0-dev.3.10 with0errors/0warnings/2infos/0hints. OutputSHA1b4a491f8b9c827ce186b3f7d96536671bbcc8c5578d6b32c39fcab8e7530d85. Independent saved-file comparison confirms the32646908-byte geometry/image buffer and all18images are byte-identical to the preceding save; material19 color/alpha is unchanged. Exactly42inactive strength extensions and their42ordinary-field rows change, preserving original scalars as metadata; all856other rows, including327loss rows, remain unchanged. No native visual, animated-output or whole-material fidelity acceptance is implied. BMT changed portable build117.46s/49warnings/0errors; BMT/profiler Windows323.18s/4warnings/0errors, AWE134.83s and NMT223.11s also pass. OTV Full Windows passes in 175.57s with 12332 emitted graph warnings and 0 errors. At that checkpoint, all four consumer parents recorded the same clean Shared 715bdc57 pin. BMT startup routing subsequently passes its Windows/profiler build in 277.22s with 3 existing WIN2D0001 warnings and 0 errors. Scoped reviews: docs/validation/image-workspace-demand-callable-review-20261113.json, prepared-normal-reuse-callable-review-20261113.json and inactive-emission-callable-review-20261113.json. Actual receipts: BethesdaMultitool/TestOutput/fo4-glb-final-715bdc57/glb/result.json and independent-saved-glb-comparison.json. Prior failure/save receipts remain historical references.

November13 quality checkpoint: OTV f9e3bf116f0f1f0b544ffe5ee9e5060c1cdab905 commits four scan-tree null-contract source/test paths, their scoped review and Shared 715bdc57. Null snapshots still return false; null children explicitly fail before mutation. Full portable build: 117.32s, 10399 emitted graph warnings, 0 errors; 20 focused cases pass. Full Windows build: 175.57s, 12332 emitted graph warnings, 0 errors. Both targeted CA1062 findings are absent. Counts include the dependency/test graphs and do not clear broader diagnostic debt. Four inherited paths and all locks remain unchanged. Review: OTWINRe/docs/complexity/scan-tree-null-contracts-review-20261113.json. OTV f4ca4caea97730f70a3f653608e7b64c53d78081 subsequently commits the two held CA2213 field dispositions with the actual thumbnail-source retirement repair. Failed detached loaders are retained through Shared's existing retry owner; source admission recovers only after successful cleanup, and shutdown includes loader/gallery completion. One affected Full Windows build passes48.42s/536emitted warnings/0errors, with exact DLL/PDB copies and inherited source/locks preserved. Dependencies were reused; this is not a fresh whole-graph baseline. Both named Core CA2213 sites are absent; the transferred thumbnail-loader field warning and broader debt remain. GUI failure/retry/replacement acceptance stays open; no unchanged portable tests were repeated. November16 source-complete four-path batch adds the two missing referenced projects to the maintained solution and moves the page's actual thumbnail ownership into ThumbnailSourceLifetime; nine focused tests cover failed disposal/retry, source replacement, appended generations and closed admission. Independent source review and exact-file formatting pass. Compilation/tests are pending after the current NMT/AWE batches. Actual GUI artwork and native gallery closure remain open; no file-lock surrogate is credited. Review: OTWINRe/docs/complexity/thumbnail-source-retirement-review-20261113.json.

AWE d87a0097aa2de9309c4b157c23dc464af90e5327 closes the reviewed Files thumbnail cleanup retry defect: detached loaders remain callable after failure; failed construction retains the ordered producer/source owner; explicit shutdown retry includes thumbnails without touching the live loader. One affected locked Full Windows build passed November13 at08:43:58 in255.86s, with19448 emitted graph warnings and0errors. Exact reviewed source and object/binary DLL/PDB identities match; no project, lock or Shared715 change. The retained build.log contains wrapper control output only, so this is not a complete diagnostic-baseline receipt. Independent source review passed; actual GUI failure/retry/replacement acceptance and broader diagnostic debt remain open. No unrelated portable tests were repeated. Review: AweMultitool/docs/complexity/archive-thumbnail-retirement-review-20261113.json.

## Finite delivery checklist

The row number is a scheduling reference; parenthesized IDs preserve the original
[requirements](docs/program.md) and [TB additions](docs/browser-thumbnail-waveform-scope.md).
The six milestone names above are completion gates, not a renumbering of old IDs.
Implementation / consumer integration / acceptance are distinct. `Partial` means
some applicable scope remains; `Named` means only recorded cases are accepted.
Rows close only when their stated criteria pass. These 24 unequal groups
are not a completion percentage. Every row is owned by Foundation (`F`); `F-Q`
is its quality/licensing track. Foundation is the sole integrator for Shared and
consumer pins. Bethesda resumed October 26 and prepares row12/BMT row14 parity
packages source-only for Foundation integration; it owns README/CLAUDE catch-up.
Foundation retains actor portraits, actor/HKX/speech and all Shared changes.

### Revision 2 viewer acceptance

The [owner's December 10 notes and revised boards](TestOutput/foundation-handoffs/viewer-concepts-20261210/revised-20261210/boards/index.html) govern rows 3, 14 and 16–20. Compare each candidate at its actual app and Shared revision. Keep existing controls, expose useful detail directly, use detected game and platform, and check keyboard access and preview overlays at regular and half-screen widths.

- Maps retain Bethesda's single right sidebar and its existing settings and exports. AWE and Neversoft check their existing map and render controls. Oregon Trail checks an unobstructed map and scrubber at half width, selectable landmark, crossing and hunting details, legible overlays, transparent wagon art and complete animal frames.
- Records and Dialogue retain working links into records and resources. Native Dialogue checks include visible result scripts, ordinary table sorting for Fargoth, and comparison with the original game. The Bethesda CLI scanned 16 installed Fallout 76 and Starfield ESMs and found no DLVW records. It found a DLVW record in the Fallout 4 positive control. [Installed plugin census](../BethesdaMultitool/TestOutput/viewer-revision2-20261210/dlvw-installed-additional.json) and [main plugin fingerprints](../BethesdaMultitool/TestOutput/viewer-revision2-20261210/dlvw-scan.txt). Creation Kit XML is the authored input, including styling and positions. Bethesda reports the owner confirmed XML as the original target and approved plugin DLVW support as a separate source with computed layout. The native XML viewer is qualified for the named cases. Bethesda is tracing the record bridge for the computed browser. The owner asked to review the WinUI concept before implementation. The [interactive board](https://multitool-concept-review.shadyrice1024.chatgpt.site/boards/dialogue-views-winui/) shows authored XML, the computed Skyrim plugin view and the half-window layout. The [private review card](https://multitool-concept-review.shadyrice1024.chatgpt.site/review#note-20261210-1509-dialogue-views-winui) has its own response box. The owner requested a neutral WinUI palette and simpler connectors. The combined palette and connector revision deployed as `appgdep_6b1b1b1b3b648191a63246918e8618ac`. The same card now serves the two-line revision at deployment `appgdep_6b1b1e033a9081918b39946cbc82d268`. It shows the Stone-Tush Quicksilver speaker example from topic `020026B8` through INFO `020026E5` in `HNT.esm`. Original colors and the existing response box remain available. Review of the revised concept is open.
- The December 10 Concepts Site render-panel note requires the elevation and resolution controls to stay adjustable wherever the current app exposes them. Preserve each app's units, choices, ranges and defaults. Native acceptance changes each value and checks the resulting camera elevation or exported image dimensions. Bethesda's native Boone exports changed with elevation from 0 to 35 degrees at 384 px and reached a 512 px long edge when resolution changed. [Native captures and decoded PNGs](../BethesdaMultitool/TestOutput/viewer-revision2-20261210/native-render-controls.md).
- Use the [private ChatGPT Concepts review](https://multitool-concept-review.shadyrice1024.chatgpt.site) for the boards and per-update notes. The December 10 recheck found the 1:50 p.m. note and a new request to keep elevation and resolution adjustable. The new request was routed to Bethesda, Neversoft and Adoption. Read the separate [Claude Concepts review](https://claude.ai/artifact/5gjr2QUaGLDf3gE9aWXogt) for feedback posted there. The checked browser reached Claude's sign-in prompt. Post running-build captures to each app's existing review page. Unused Content remains a proposal pending the owner's choice of Shared-first or Bethesda-first implementation.

- The [Assets thumbnail design review](docs/asset-view-thumbnail-api.md#foundation-design-review) governs the proposed work for rows 8–9. Unchecked Gallery boxes reveal on hover or keyboard focus, checked Gallery boxes stay visible, and Details retains a checkbox column. Export selection is independent of Preview. A file-backed character model can use a diagonal portrait thumbnail. One click opens its file model in the regular mesh viewer. Keep separate controls for the Shared navigation rail and the Assets file tree. The review specifies expected per-lane admission, same-occurrence PSX fallback, cancellation, result ownership and caching. The [four window comparisons](https://multitool-concept-review.shadyrice1024.chatgpt.site/boards/assets/window-sizes.html) are web design references at 2560 × 1440 and 1280 × 1440 at 100% and 150% scale. Measure native client widths before fixing the breakpoints. The native four-size gate remains open after [Neversoft’s 64-case browser baseline](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/assets-board/focused.xml).
- The four apps share the framework. Preserve Explore → Assets, Data, Maps and the Records, Layouts, Dialogue and Actors tabs within Data on the current baseline. Separate destinations remain a design option. Bethesda Craig Boone (Fallout: New Vegas NPC_ `00092BD2`) opens the assembled actor in Data → Actors from his Records action. The assembly has no standalone file, checkable tile, archive membership or extraction entry in Assets. Use a file-backed character such as `jimmybase.grn` for Assets portrait, model and transport acceptance. Specialist tools remain app-owned. Converter and memory-dump design work is lower priority. The owner tested Bethesda Xbox 360-to-PC asset conversion in Fallout: New Vegas only. [Corrected Actors demo](https://multitool-concept-review.shadyrice1024.chatgpt.site/demo/index.html#actors/nv/00092BD2).
- In M3 Bethesda Assets (rows 6 and 8), the [native Assets comparison](https://multitool-concept-review.shadyrice1024.chatgpt.site/boards/assets/capabilities.html#native-comparison) scopes **View source offset** to a memory-dump-backed asset with a known offset. Bethesda's `GetDumpOffset` calls `DumpAssetFileSystem.SourceOffset`, and `ViewDumpOffset` routes to that location in the original dump. **Go to offset** in Hex works within the open file. Verify availability for the dump entry and its absence for ordinary files when claiming native source-offset coverage.
- The private Assets review deployed source `481bb44` with the corrected Bethesda Actors route. In the [interactive Gallery](https://multitool-concept-review.shadyrice1024.chatgpt.site/boards/assets/index.html#selection), an unchecked box can reveal on hover or focus. Current preview selection leaves the box hidden after focus leaves. The deployment includes the corrected [native comparison](https://multitool-concept-review.shadyrice1024.chatgpt.site/boards/assets/capabilities.html#native-comparison), four app captures and the [Assets response box](https://multitool-concept-review.shadyrice1024.chatgpt.site/review#note-20261210-assets-browser).

- The owner’s [Shared Explore design branch verification](TestOutput/foundation-codex-20261210/shared-explore-branch-verification.json) covers `design/shared-explore` at `99ca47cb`, its offline board entry points and the privately published Site source `f49d677`. Keep current production implementations for surfaces outside the reviewed designs. The [Actors review](https://multitool-concept-review.shadyrice1024.chatgpt.site/demo/index.html#actors/nv/00092BD2/thumbnails) includes 101 NPCs and two creatures. The app owns source adapters, actor identity, appearance, inspection and specialist routes.

### December 10 integration evidence

| Row | Implementation | Consumer integration | Acceptance still due |
| --- | --- | --- | --- |
| 3, 6, 8 | Shared candidate `9058d681` contains the Gallery policy replay `21739695` and the opt-in compact Assets rail. The two Gallery files match `930327af` byte for byte. | AWE `c46ce34f`, Oregon Trail `330fdaae`, Bethesda `3d9752da` and Neversoft `ca483ef9` pin this Shared candidate. All four separate application navigation from the file tree. Neversoft uses the contextual rule in Files and Models. Bethesda’s separate [Records-to-Actors candidate `8806f741`](../BethesdaMultitool/TestOutput/viewer-revision2-20261210/actors-data-only/RESULT.md) removes record-created actors from the Assets catalog and retains file-backed previews. Its 51 source contracts passed and a dry merge with canonical Bethesda `3611e8b9` completed without conflicts. The [Windows build admission wait](../BethesdaMultitool/TestOutput/viewer-revision2-20261210/actors-data-only/qualification.txt) stopped before the 18:30 play window without building the app. The exact package and original Boone route remain due. Preliminary AWE and Oregon Trail Windows builds passed. | Exact locked builds and native checks remain open, including all four width and scale combinations. Bethesda's read-only merge onto current Maps and Fallout Tactics was clean. The [updated Assets acceptance](docs/asset-view-thumbnail-api.md#navigation-selection-and-inspection) adds single-click location chips, recursive nested selection, file-backed character transport, aligned Hex controls and a Bethesda Records-to-Actors case that checks the assembled NPC is absent from Assets and extraction. The [connected review demo](https://multitool-concept-review.shadyrice1024.chatgpt.site/demo/index.html) is a browser concept. |
| 8, 9 | Shared prototype `f268ae14` lets the existing bounded worker await its producer while retaining the lane. Loader prototype `73fad430` uses the existing tile, cache and source lifetime checks. | The [21 focused cases](TestOutput/foundation-codex-20261210/thumbnail-async-worker/focused.xml) cover worker and loader ownership, including a suspended lane, source drain and self-disposal after an await. The [locked Loader Core run](TestOutput/foundation-codex-20261210/thumbnail-async-worker/loader-locked-windows.log) passed 7,965 with 10 skips, including the source replacement and recycled-tile case. | App producers, request and result names, and native qualification remain open. |
| 8, 9 | Shared review pin `7b343c6f` exposes the awaitable loader to isolated AWE candidate `a34254dc`. Opening a fresh loader completes immediately and the bounded worker awaits archive image, model and media production. | The AWE replay removes its archive producer's blocking bridge while retaining the exact references, source lease and retirement ordering. The first qualification invocation chose the wrong Windows target. The [corrected locked build](TestOutput/foundation-codex-20261210/thumbnail-async-worker/awe-archive-async-26100-locked-windows.log) passed with zero errors on AWE’s declared `net10.0-windows10.0.26100.0`. | The original texture, textured mesh and replacement passed in the Sandbox run recorded below. The optional Shaderpack integration and compound PSX fallback retain separate build and native gates. |
| 8, 9, 14 | [Original AWE thumbnail Sandbox run](../AweMultitool/TestOutput/adoption-awe-assets-20261210/awe-thumbnail-a342-native-result.md) covers `a34254dc`, Shared `7b343c6f` and the neutral shader pack. | The original Jimmy and Cindy portraits and both PNG textures loaded. Clicking `jimmybase.grn` once opened the 698-triangle mesh. The original Cindy preview was 256 × 256. | Boy Genius source replacement removed the preceding preview and thumbnails and retained Thumbnail view. The app exited 0. The display matrix and overlapping cancellation still need native coverage. |
| 8, 9, 17, 20 | [Combined AWE thumbnail and Dialogue replay](TestOutput/foundation-codex-20261210/awe-dialogue-thumbnail-source-replay.json) `dad3cd3c` uses Shared `188e3026`. | The application preserves all 19 input files exactly. The Shared replay carries all five awaitable-loader paths byte for byte. Foundation verified the Sandbox package and each of its four recorded binaries or shader-pack fingerprints against the ZIP. | Build the combined revision and repeat the original Dialogue and Assets routes. The combined source has its own qualification. |
| 17, 20 | [Combined AWE cast-label replay](TestOutput/foundation-codex-20261210/awe-original-cast-combined-replay.json) `d99d0b22` on Shared `188e3026` adds two exact authored cast reader files to `dad3cd3c`. | Foundation verified all 46 fixture files and repeated the focused portable harness. It reproduced 99 tables, 449 topics and 3,148 lines. Thirty displayed codes resolved to original names, including SpongeBob and Cashier. Raw codes, source-scoped fallback, cancellation and original voice row identity passed. | The exact combined Windows build and original Dialogue and Assets native checks remain open. |
| 17, 20 | [Retained AWE original voice check](../AweMultitool/TestOutput/adoption-awe-dialogue-20261210/RESULT.md) covers exact `eca567bc`. | The original ambiguous row offered neither playback nor export. The verified matching row prepared a mono waveform. Replacing it with the original missing row cleared the prior waveform and controls. The app exited 0. | Repeat the affected routes on the final integrated pin. |
| 4, 8, 10 | AWE source `98cbe1df` on Shared `8a1af289` follows the reviewed recursion filter. | Include subfolders controls the displayed files. Recursive folder selection traverses the full captured descendants independently of the displayed search and depth. The two-file source passed the focused WinUI compile. | Include this pending follow-up in qualification. Verify the display toggle, recursive selection and the original EOTM OMT cross-container path in the native app. |
| 4, 8, 16, 17, 20 | [Separate AWE archive Data replay](TestOutput/foundation-codex-20261210/awe-archive-data-separate-replay.json) `6317a34b` on Shared `188e3026` adds cabinet Dialogue alongside the retained Records and Assets browser. | Seven source files match the input exactly. The `ArchiveTab` merge preserves both the archive routes and asynchronous thumbnail loading. The original Employee of the Month cabinet decoded 220 tables and preserved the entry identity and 26 rows for `c1l2s1.sb2`. | The separate candidate needs a full locked build, native Records/Assets switching, checked selection retention and source replacement. The four-product checkpoint retains its recorded pins. |
| 8, 9 | Shared prototype `f3e848fb` adds opt-in picture, scene and media workers under one source and cache. Its three queues share the existing total capacity. | The loader regression holds both scene and media production, checks that a picture can publish independently, then clears the source and requires both active jobs to drain. | The first [Core attempt](TestOutput/foundation-codex-20261210/thumbnail-async-worker/independent-workers-locked-windows.log) timed out in the admission queue. The [single-node Windows retry](TestOutput/foundation-codex-20261210/thumbnail-async-worker/independent-workers-retry-windows.log) passed 7,966 Core tests with 10 skips. Isolated AWE `73df706f` stages the opt-in on Shared `f3e848fb` using each exact occurrence’s model, image or media metadata. The existing source owns all workers and their shared cache until retirement. Build the exact replay and verify concurrent artwork plus source retirement in the guest. Compound fallback has its own native gate. |
| 2 | Shared `24aefa639` adds optional tree counts, row details and table group details. The [Shared WinUI build](TestOutput/foundation-codex-20261210/tree-interfaces-build.log) passed. | BMT landed `705dddd34` / `a225e430`. The [multi-framework Full build](../BethesdaMultitool/TestOutput/adoption-bmt-pin-20261210/full-build-summary.txt) passed and the two shader packs matched. Focused tests passed 17 with three skips. The [default suite](../BethesdaMultitool/TestOutput/adoption-bmt-pin-20261210/pin-default-tests.log) passed 40,592 with 11,130 skips. NMT landed `75c1a1e1` / `f1014d2c` with Windows and portable Development builds and [203 focused cases](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/first-pin-focused.log). AWE `2064873910` / `d66f40e8` and Oregon Trail `848faf2b27` / `53132c3d` are the starting canonical pins. AWE RecordView, Oregon Trail pane registration and SH-3 Records use `24aefa639` as their development base. | One Shared checkpoint across all four shipped candidates, followed by the exact-revision Windows GUI/CLI and Linux CLI rehearsal. |
| 5, 9 | NMT `9d1bb639` / `f8bb48df` adds the Wii bank and stereo index routes, N64 carved bank, dual cart conversion and bounded audio header probing in Assets. | The [focused NMT audio suite](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/audio-cases-focused.log) passed 554 with 36 skips. The [Love Park CLI receipt](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/cli-wii-sfx.log) covers original sample export. | Before retiring the old Audio page, preserve fixed VAB rates, direct stream WAD opening, MIDI dependency controls before checking files, and full-source extraction. The native listening and media journeys remain open. |
| 5, 9 | NMT `79f999385` preserves those Audio routes in Assets. The 16 paths in approved candidate `710babed` match canonical retirement `96ced6fc` on Shared `f1014d2c`. Its MainWindow is available for D2. | Both app targets built and [94 focused cases passed](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/audio-removal-focused.log), with the explicit FluidSynth comparison skipped. The guest confirmed [MIDI dependency controls](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/audio-sandbox-midi-controls.txt) with zero checks and [all four VAB extraction rate choices](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/audio-sandbox-vab-extraction-tree.txt). Focused coverage includes direct paired-index WAD input and extraction from unopened archive and ROM sources. [Post-landing checks](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/milestone-evidence.md#row-5--nmt-journeys-m32-m35-tb6) at `96ced6fc` repeated both builds and 94 focused passes with one FluidSynth skip. The Windows and Ubuntu WSL CLIs produced 91 byte-identical WAVs from the retail Spider-Man VAB/SFX pair. [Helper alias checks](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/audio-gui-smoke-aliases.txt) passed at `7c671792`. | Named listening remains open. The FluidSynth comparisons were repeated at S2. |
| 5, 9 | Landed NMT `ce2eebfa` on Shared `010a88c0` ran the two previously excluded FluidSynth comparisons with verified FluidSynth 2.6.0 and GeneralUser GS 2.0.3 references. | The [exact binary receipt](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/s2-common-fluidsynth.xml) passed both tests with zero skips. PCM and release tails matched on all 51 original streams, including the expected preset substitutions. The command and archive adapter matched PCM and retained source metadata. | Named owner listening remains due. |
| 5, 9 | Canonical NMT D3 `aaba5d48` on Shared `94935ae4` repeated the retail Spider-Man VAB/SFX export. | Foundation [compared the retained WAVs and PCM](TestOutput/foundation-codex-20261210/nmt-d3-vab-independent-verification.json). All 91 default WAVs match frozen S2. All 91 requested at 22,050 Hz match the retained Windows and Ubuntu outputs. Exactly 46 files change the declared rate and all 91 retain their PCM samples. | Both staged listening WAVs match the exports by hash and two Sandbox preview PNGs accompany them. Hosted publication and the owner listening check are pending. |
| 6 | The matrix recorded 19 additional cells as seen at `0178157d57`. Bethesda reports 42 cells ready for verdicts at the checkpoint. | Build 96 [build and suite receipt](../BethesdaMultitool/TestOutput/bethesda-builds-20261116/b96/run2-status.txt). [F](../BethesdaMultitool/TestOutput/bethesda-builds-20261116/b95/looks-f/RESULT.txt), [G](../BethesdaMultitool/TestOutput/bethesda-builds-20261116/b95/looks-g/RESULT.txt) and [P5](../BethesdaMultitool/TestOutput/bethesda-builds-20261116/b95/looks-p5/RESULT.txt) identify `6e79ca292`. [H](../BethesdaMultitool/TestOutput/bethesda-builds-20261116/b96/looks-h/RESULT.txt) identifies `f36f589aa`. Both revisions pin `2279030d` and differ only in the README. | Owner verdicts, Battlespire CD-root videos, listening, the Skyrim SE 3D stall and the remaining Records, Save and Map cases. |
| 6 | Isolated Bethesda `fcfc1da76` on `594d9c5e` and Shared `010a88c0` mounts the Battlespire CD videos beside its install directory. The full Windows build passed under SDK `10.0.401`. | The [retail CD-root native check](../BethesdaMultitool/TestOutput/matrix-plan-20261116/BS-CD-ROOT-VIDEO-20261210/native-result.md) played the pictures for `chop2.smk` and `ANCHORS.SMK` directly in Explore Assets. App and FFprobe duration agree at 3.366 seconds for `ANCHORS.SMK`. | Listening and the other four CD movies remain open. The [corrected suite receipt](../BethesdaMultitool/TestOutput/matrix-plan-20261116/BS-CD-ROOT-VIDEO-20261210/qualification.txt) at test-only `cb55a5d9f` records successful focused, retail and default runs. The [isolated integration](../BethesdaMultitool/TestOutput/matrix-plan-20261116/BS-CD-ROOT-VIDEO-20261210/combined-candidate.json) `4e0084de` carries the same four changed files above canonical Layouts. The [combined qualification](../BethesdaMultitool/TestOutput/matrix-plan-20261116/BS-CD-ROOT-VIDEO-20261210/combined-qualification.txt) passed full Windows and CLI builds and 60 focused, 131 retail and 40,806 default tests, with 11,133 default skips. [Canonical Bethesda landed](../BethesdaMultitool/TestOutput/matrix-plan-20261116/BS-CD-ROOT-VIDEO-20261210/canonical-landing.json) the exact app `4e0084de`, followed by matrix-only `d7e4dcf35`. The video entry remains Partial. |
| 12 | Stormhold and Dawnstar have the Original Art selector in BMT `b592a790e`. | [Build 96 P5](../BethesdaMultitool/TestOutput/bethesda-builds-20261116/b95/looks-p5/RESULT.txt) at `6e79ca292` / `2279030d` witnessed both selectors and Stormhold view restore and doorway buttons. [Shadowkey Records](TestOutput/foundation-aux/takeover-20261203/sandbox-b88/Mobile/shadowkey-menu-slice3/runs/smnu01/INSPECTION.md) and [Oblivion PSP Records](../BethesdaMultitool/TestOutput/mobile-20261111/LOOK-REQUESTS/LR-01-records-psp-shadowkey/results-b88/) retain their own earlier evidence. | P5 mouse, keyboard, open-in-3D picks and stale highlight, plus the outstanding Shadowkey and PSP native rendering parity. Stormhold saves have a separate integration receipt. |
| 12 | Bethesda `fcfc1da76` on Shared `010a88c0` completed the 79 requested Travels offscreen Game lens captures. The [capture index](../BethesdaMultitool/TestOutput/mobile-20261111/TRAVELS-3D/d20/gate-lens-on/capture-index.json) binds the Windows app and run. | Foundation [verified 79 matched explicit poses and all 158 PNG artifacts](TestOutput/foundation-codex-20261210/travels-lens-on-verification.json). The set covers 75 Stormhold and four Dawnstar poses at 1760 x 1560. Each native capture retired cleanly and preserved its inputs. The run reports one repeated request with matching output. | A later native candidate below qualifies one keyboard doorway crossing and 3D return. Retail picture parity and the remaining native GUI cases remain open. |
| 12 | Bethesda `594d9c5e` on Shared `010a88c0` rendered Shadowkey Azra and Oblivion PSP Rhalta_2 in the native offscreen gate. The [capture receipts](../BethesdaMultitool/TestOutput/mobile-20261111/row12-s2-retail-20261210/verified-captures.json) identify the actual Windows executable behind the later Layouts launcher. | Foundation [verified the executable and all three PNGs](TestOutput/foundation-codex-20261210/row12-s2-retail-verification.json). The extracted PSP tree and original UMD CHD outputs matched all 2,073,600 RGB pixels after independent decode at 1920 x 1080. | Native interaction across the required regions and visual comparison against both original games remain due. |
| 13 | The archived Reporter GLB's sole `Degraded` row measures raw source document-space normal amplitude against a zero-change ceiling. The reported change is 3.316141e-7. | Foundation [independently read the three archived GLBs](TestOutput/foundation-codex-20261210/row13-reporter-normal-evidence.json). Reporter's 1,395 stored base normals deviate from unit length by at most 3.914e-8. The saved clip sampled position and normal direction independently within their existing limits. | The [live AWE review](https://claude.ai/artifact/CmNj5aDvpyqQhZYNaWEp1K) showed the three paired idle videos and no owner note on that update when checked at 12:40 CST on December 10. The playback verdict and disposition of the raw-amplitude criterion remain open. |
| 6, 12 | Mobile BMT `bfdad7bb9` reads original Stormhold save stores from the JAR. Canonical `2f5522c51` landed all 28 source, test and docs blobs unchanged. README-only `8b108e93b` records Partial (seen). | At Shared `a225e430`, the Mobile candidate's [Full build, CLI and suite receipt](../BethesdaMultitool/TestOutput/mobile-20261111/TRV-SAVES/PACKAGE-SH/reconcile-20261210/qualified-run.txt) passed. The default suite passed 40,624 with 11,131 skips, the focused suite passed 48 with three skips, and retail passed 21 with one skip. [Guest Records evidence](../BethesdaMultitool/TestOutput/mobile-20261111/TRV-SAVES/PACKAGE-SH/reconcile-20261210/guest-stormhold-save-fields.png) resolves race, class, location and equipped items. The [save-free control JAR](../BethesdaMultitool/TestOutput/mobile-20261111/TRV-SAVES/PACKAGE-SH/reconcile-20261210/guest-stormhold-save-control.png) listed no save. The [canonical landing receipt](../BethesdaMultitool/TestOutput/mobile-20261111/TRV-SAVES/PACKAGE-SH/reconcile-20261210/canonical-landing.txt) ties these revisions together. | Test the combined app at its next Shared pin. Row 12's viewer parity and interaction checks remain open. |
| 6, 12 | Dawnstar app `b21519e91` followed Stormhold into canonical BMT. Its full Git tree matches qualified candidate `a0a9f18e3` at Shared `a225e430`. README-only `529a03e01` records Dawnstar Saves as Partial (seen). | The [workflow handoff](../BethesdaMultitool/TestOutput/mobile-20261111/TRV-SAVES/dawnstar-20261210/workflow-handoff.txt) records the Full Windows and CLI build, 46 focused tests, and 40,633 default tests passed with 11,131 skips. Real CLI and Sandbox Records checks found the played save and rejected the first-run-only control. The [resource merge receipt](../BethesdaMultitool/TestOutput/mobile-20261111/TRV-SAVES/dawnstar-20261210/resources-merge.json) preserves all 18 Dawnstar and 68 asset-page resource changes. | The candidate below qualifies the loose-store picker for two original save layouts. Row 6 retains canonical integration and its other outstanding workflows. Row 12 still needs broader native viewer parity and interaction checks. |
| 8, 16 | Shared `010a88c0d` integrates Layouts `273478b8` and Records `c93e32c9`. Layouts serializes page draws across replacement and drains retirement. Records rejects stale detail results after selection, source replacement or disposal. | Both exact candidate WinUI builds passed, along with [seven Layouts checks](../BethesdaMultitool/TestOutput/adoption-bmt-pin-20261210/shared-layouts-lifecycle-tests.log) and [two Records checks](../BethesdaMultitool/TestOutput/adoption-bmt-pin-20261210/shared-records-lifecycle-tests.log). After merging both localization sets and test links, the [combined Windows build](TestOutput/foundation-codex-20261210/views-combined-winui.log) passed and the [combined Core suite](TestOutput/foundation-codex-20261210/views-combined-core.log) passed 7,960 with 10 skips. | Verify source replacement and retirement in each participating application at its actual pin. |
| 6, 8, 16 | Canonical Bethesda `8fef9b2d` fast-forwarded from `594d9c5e` to move Daggerfall books to Shared Layouts on Shared `010a88c0`. | The [exact candidate receipt](../BethesdaMultitool/TestOutput/adoption-bmt-shared-layouts-20261210/RESULT.md) records a Windows Development build, 130 focused passes with two skips, matched Sandbox binaries, both page captures pixel for pixel, page 2 restored by Back and the Records-to-Layouts round trip. | The Windows-inclusive [locked restore](TestOutput/foundation-codex-20261210/bmt-layouts-locked-restore.log) passed under SDK `10.0.401`. The [canonical landing receipt](TestOutput/foundation-codex-20261210/bmt-layouts-canonical-landing.log) verifies the exact tested commit. Broader Records and Layouts acceptance remains open. |
| 6, 12 | Bethesda candidate `6a1a5fe10` on Shared `010a88c0` adds the direct Travels save picker and retains the crossed doorway selection on return from Original Art to 3D. The [qualification receipt](../BethesdaMultitool/TestOutput/mobile-20261111/TRV-SAVES/direct-picker-and-cover-20261210/qualification.txt) records the Full Windows and CLI build, 92 focused passes with three skips, and one default-suite source-contract failure. | The [native WinUI receipt](../BethesdaMultitool/TestOutput/mobile-20261111/TRV-SAVES/direct-picker-and-cover-20261210/native-result.md) binds the app by SHA-256. It opened Stormhold's real RMS index and Dawnstar's numbered companion as one played save each, kept the previous selection when it rejected the first-run marker, and kept North Slope selected after the keyboard crossing from The Digs and return to 3D. | The test-only correction `80edf3ddd` passed the [Full build and source-contract checks](../BethesdaMultitool/TestOutput/mobile-20261111/TRV-SAVES/direct-picker-and-cover-20261210/qualification-corrected.txt). The [default suite](../BethesdaMultitool/TestOutput/mobile-20261111/TRV-SAVES/direct-picker-and-cover-20261210/default-corrected.log) passed 40,803 with 11,141 optional skips and zero failures. The native receipt stays attributed to `6a1a5fe10`. Canonical Bethesda `e40510ef6` landed the replay after Transcriber, followed by matrix commit `26cc34a1e`. The [landing receipt](../BethesdaMultitool/TestOutput/mobile-20261111/TRV-SAVES/direct-picker-and-cover-20261210/canonical-landing.json) and independent Git check match all ten qualified source and test blobs. The [FreeJ2ME-Plus 1.52 diagnostic](../BethesdaMultitool/TestOutput/mobile-20261111/TRV-SAVES/freej2me-retention-20261210/result.md) verified Continue Game and a retained replacement save with 111 records in both original titles under isolated Windows and windowless emulator copies. The matrix stays Partial. Published emulator behavior and broader original-game parity remain open. Other save layouts, emulator retention, mouse panning and original-game parity remain open. |
| 5, 14 | The frozen Neversoft S2 app `ce2eebfa` on Shared `010a88c0` reproduced the [seven PS1 tile census references](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/s2-common-tile-census-comparison.json). | All seven TSV hashes and all 1,323 rows match the retained census. D3 candidate `96585f1b` built on both targets and passed 51 focused tests with no skips. | P4 rendering comparison and D3 native qualification remain separate. |
| 5, 8, 14 | [Neversoft's D3 tile check](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/d3-tile-focused/receipt.json) covers canonical `aaba5d48` on Shared `94935ae4`. | All 21 focused packet-corner and face-record tile cases passed with zero skips. The isolated `ab62d6cd` source adds a cache discriminator when a prepared scene contains a Shared PS1 GPU material. | Build the candidate, verify cold and warm native cache paths including legacy and N-Gage, and rerun the seven-disc census at that pin. |
| 5, 8 | Neversoft A4/A5 candidate `314669ee` on Shared `010a88c0` includes PSX members through the composite Assets provider. | The [native Assets receipt](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/assets-location-and-counts/native-probe-result.json) kept the root, nested path and archive location visible. The selected subfolder showed its state, the WAD showed two member rows and the PSX fixture showed 37 texture rows. Earlier focused checks passed 44 cases. | The [D3 replay `8e6366d2` on Shared `94935ae4`](TestOutput/foundation-codex-20261210/nmt-a4-a5-replay-verification.json) passed the Windows GUI and portable builds and all 97 focused tests with zero skips. Foundation matched the two assembly hashes, both copies of the qualified shader pack and eight original Assets files. Native replay on the exact candidate still gates app landing. The guest instrumentation build is held during the owner play window. A6 has its own qualification. |
| 8, 16 | Neversoft candidate `6cfc48a7` scopes fast branch decoding to recognized THUG2 PC menus. | [48 focused QB tests](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/thug2-menu/qb-focused.xml) passed with zero skips. On the original retail files, the [CLI receipt](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/thug2-menu/retail-menu-cli-receipt.json) records five Pause and 36 Options scripts, compared with one script in each file on the baseline. | The app-owned candidate awaits landing and native Layouts provider qualification. |
| 3, 16 | Neversoft’s [compact Sandbox diagnostic](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/viewers-revision2/compact-records-layout-cycle-738/native-probe-build-receipt.json) used `514b12be` on Shared `94935ae4`. | The guest matched the probe DLL and P4 shader pack. The [native trace](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/viewers-revision2/compact-records-layout-cycle-738/native-probe-trace.txt) shows a 738-DIP client at 100% scale opening the PS1 source and starting Records before WinUI stopped on a layout cycle. | The exact failing phase remains open. Neversoft’s source-only trace distinguishes activation, row expansion, selection, screenshot and resource-link use. Existing wide D3 Records and C4 capture evidence remains scoped to those journeys. |
| 3 | Bethesda [landed the Tools heading at `e8771ab7`](../BethesdaMultitool/TestOutput/adoption-bmt-tools-heading-20261210/foundation-canonical-landing.json) on Shared `010a88c0`. The replay preserves the exact native-tested MainWindow XAML change and every other current resource entry. | The [Windows candidate and Sandbox check](../BethesdaMultitool/TestOutput/adoption-bmt-tools-heading-20261210/RESULT.md) showed Tools above Archive Extractor and Model Tools. Archive Extractor opened, the heading switched to `[Tools~~~~]` under pseudo-localization, System default restored it, and the app exited normally. | The remaining shell, accessibility and display-scale checks are separate. |
| 6 | The Bethesda matrix at `755aa8248` on Shared `010a88c0` has 54 Yes, 35 not applicable and 263 applicable cells still open. | Remaining categories are 44 owner verdicts, 100 looks, 55 tests and 64 packages. The [original-corpus Travels rerun](../BethesdaMultitool/TestOutput/mobile-20261111/TRV-SAVES/direct-picker-and-cover-20261210/default-corrected-corpus-receipt.txt) passed 40,811 tests with 11,133 skips. [Local review update 145](../BethesdaMultitool/TestOutput/owner-review-phone/update145/local-preview-verification.txt) verified 295 baked answers and two playable Daggerfall FM clips at phone width. The refreshed simulated publication contains the index and 510 card pictures, for 511 files. | Owner verdicts, the remaining matrix evidence and separate native or release checks stay open. |
| 16 | Neversoft D2 `dfe4519d` uses Shared Overview and Records with the existing PlayStation readers. Scripts retains its Explore destination under Data. | The [isolated candidate](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/d2-records/report.md) on Neversoft `ce2eebfa` and Shared `010a88c0` passed both app builds and 51 focused tests including the selected retail corpus. | The [native WinUI receipt](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/d2-records/native-probe-stdout-result.json) confirmed Hangar goals, Doc Ock, empty-source clearing and the Scripts route. Canonical NMT dfe4519d landed on Shared 010a88c0. The [landing receipt](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/d2-records/canonical-landing.log) confirms all ten candidate blobs and preservation of the two overlapping working files. The 51 focused tests passed with zero skips. The broader records and inventory gates remain open. |
| 16 | Neversoft staged game text and THPS1–4 gap tables at `0e486dcd` and competition medals and verified THPS1 unlock thresholds at `ce5cf619`. Both descend from D3 `aaba5d48` on Shared `94935ae4`. | Foundation [verified all five replay steps](TestOutput/foundation-codex-20261210/nmt-d3-followup-source-verification.json), including 30 changed-file comparisons and both inherited working-file hashes. The [sequenced replay `b2c1c144`](TestOutput/foundation-codex-20261210/nmt-d3-combined-source-replay.json) matches the independent full merge tree. Both development status additions remain, and the inherited docs and locale edits dry-merge cleanly. | Windows and portable builds, focused suites and the prepared 14-row native probe remain due on the sequenced candidate. |
| 16 | Neversoft [landed exact D3 `aaba5d48`](TestOutput/foundation-codex-20261210/nmt-d3-canonical-landing.json) above P4 `d4b0d3ce` on Shared `94935ae4`. All 13 candidate paths and both inherited overlapping working edits were preserved. | [Both app builds](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/d3-after-p4/app-build-receipt.json) used the qualified shader pack and the [directly rebuilt suite](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/d3-after-p4/focused-tests.xml) passed all 51 with zero skips. [Native Records](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/d3-after-p4/native-probe-result.json) displayed Kickflip 100, 360 Flip 500, the present Activision Logo at 320 × 240 and the absent HANGAR.STR at 176 × 48. | The exact portable build exported [36 byte-identical retail THPS1–4 level rows](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/d3-after-p4/portable-level-list-parity.json) on Windows and Ubuntu. Foundation matched the four TSV pairs and app DLL hash. Neversoft has the canonical base for the separate A4/A5 replay. |
| 7, 8, 16 | Oregon Trail fast-forwarded to exact [Guide Book Layouts candidate `b3dd08bb`](../OTWINRe/TestOutput/adoption-otv-guidebook-viewer-20261210/foundation-canonical-landing.log) on Shared `010a88c0`. | The [final Windows and Sandbox qualification](../OTWINRe/TestOutput/adoption-otv-guidebook-viewer-20261210/RESULT.md) loaded 943 assets and 73 pages, reached Chimney Rock and preserved the page through Overview. All 130,875 viewport pixels matched the offscreen image; six button images matched independently decoded original resources across 10,800 pixels. | The provider covers Guide Book pages. The [canonical source archive](TestOutput/foundation-codex-20261210/s2-source-archive-verification/otv-b3dd08bb/verified.json) verified 7,693 files and differs from the earlier source package in the five Guide Book files. SDK 10.0.401 locked restore passed and the [final canonical portable suite](../OTWINRe/TestOutput/adoption-otv-guidebook-viewer-20261210/foundation-portable-final.log) passed all 777 cases with no skips. Direct original-game screenshot comparison, Guide Book Index, audio and Reports remain open. |
| 7, 8, 16 | Oregon Trail fast-forwarded to [Guide Book Records `3e8dd409`](../OTWINRe/TestOutput/adoption-otv-guidebook-records-20261210/canonical-landing.json) on Shared `010a88c0`. | Foundation matched the [qualified Windows archive and guest binaries](../OTWINRe/TestOutput/adoption-otv-guidebook-records-20261210/RESULT.md). From the original Win32 source, Records showed 73 Guide Book entries and the Chimney Rock body and DLL. View in Layouts opened page 14, returning to Records restored the record and search, and source replacement cleared the old record and page. The [canonical locked Windows Development build](../OTWINRe/TestOutput/adoption-otv-guidebook-records-20261210/canonical-locked-windows.log) passed with zero errors. | Search finds the page after its group is expanded. First-search discovery in a collapsed group remains open. The [canonical locked portable suite](../OTWINRe/TestOutput/adoption-otv-guidebook-records-20261210/canonical-locked-portable.log) passed all 777 tests with zero skips. |
| 7, 8, 16 | Shared candidate `bde2f6ec` reveals matching records from already available child groups. Oregon Trail candidate `96ce26bd` supplies Guide Book pages to this path. | The exact [Core suite](TestOutput/foundation-codex-20261210/record-search/core-suite.log) passed 7,964 with 10 skips. All [five focused cases](TestOutput/foundation-codex-20261210/record-search/focused.xml) passed, including the new cases for collapsed known groups, no lazy source load during search, and source replacement. | The [exact locked Windows consumer build](TestOutput/foundation-codex-20261210/record-search/otv-candidate-windows.log) passed with zero errors. Foundation [verified the guest payload and three binary fingerprints](TestOutput/foundation-codex-20261210/record-search/otv-96ce-host-fingerprints.json). Native search before manual expansion remains due. |
| 3, 7, 14 | Shared `d64de872` integrates the opt-in compact inspector and localized document layer labels. Its [four source files](../OTWINRe/TestOutput/adoption-otv-trail-map-20261210/foundation-compact-shared-landing.json) are exact matches for the qualified `a8f6e04e` candidate. | In the [verified Oregon Trail guest](../OTWINRe/TestOutput/adoption-otv-trail-map-20261210/RESULT.md), a 1016 px window opened with an 871-DIP map and a usable inspector toggle. Hide route removed the vector and distance slider while the original map art remained visible. Pseudo-localization retained the Fort Bridger and Fort Walla Walla route, 420 miles, 376.3% zoom and Chimney Rock artwork. | The [replay `c081959b`](../OTWINRe/TestOutput/adoption-otv-trail-map-20261210/foundation-compact-app-replay.json) matches ten app and test files and preserves five Guide Book keys. The first build rewrote the ILLink lock entry. The [locked SDK 10.0.401 rerun](../OTWINRe/TestOutput/adoption-otv-trail-map-20261210/windows-locked-canonical-c081.log) passed at the recorded pin. Foundation verified the ZIP, three guest binaries and both original Win32 modules. The [native 1016 × 1025 run](../OTWINRe/TestOutput/adoption-otv-trail-map-20261210/RESULT.md#compact-layout-follow-up) at 96 DPI repeated the compact rail, 871-DIP viewport, route toggle, Chimney Rock and four complete hunting sprites. The app [landed at `c081959b`](../OTWINRe/TestOutput/adoption-otv-trail-map-20261210/foundation-compact-canonical-landing.json) with its exact Shared pin. The full and snapped 100% and 150% matrix remains open. |
| 5, 16 | Neversoft candidate `6fbacb32` on Shared `010a88c0` adds verified PlayStation level fields, THPS3 movie declarations and trick-point operands. | Both targets built and 51 focused cases passed. The [native Records receipt](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/d3-movies-and-tricks/native-probe-result.json) reports 31 movie slots, the present Activision Logo, the authored absent `HANGAR.STR`, and Kickflip and 360 Flip at 100 and 500 points. | Qualify the three scoped commits after P4. The live Neversoft checkout has separate edits in the development-status document and English resources. |
| 16 | Oregon Trail [Guide Book and Index source evidence](../OTWINRe/TestOutput/adoption-otv-guidebook-layout-20261210/RESULT.md) identifies the shipped Win32 dialog templates, button resources and requested brush color. | The static resource and source inspection record supports the Data and Layouts implementation. | Original runtime colors and scaling and native adoption remain open. |
| 3, 7, 16 | Oregon Trail `80066ff2` landed Overview and Win32 dialog Records on Shared `010a88c0`. The [landing receipt](../OTWINRe/TestOutput/adoption-otv-data-20261210/canonical-landing.log) confirms the exact candidate. | The [qualification](../OTWINRe/TestOutput/adoption-otv-data-20261210/RESULT.md) covers the Windows Development build, the SDK 10.0.401 locked restore and 747 portable passes with 30 skips. The verified Windows archive and Sandbox binary present all 46 original templates, both Guide Book records, refresh and source replacement, and the Overview return. | Runtime Guide Book rendering, additional tables and Reports remain open. |
| 2, 3, 16 | Oregon Trail `c16ff3c` registers its Explore catalog and converter panes. AWE `b89ed140` uses Shared RecordView for script objects. | Both candidates use Shared `24aefa639`. Oregon Trail's [Windows build](../BethesdaMultitool/TestOutput/adoption-bmt-pin-20261210/otv-data-windows-retry.log) passed. The test-only help fixture follow-up `0b13960` passed [743 tests with 30 skips](../BethesdaMultitool/TestOutput/adoption-bmt-pin-20261210/otv-data-tests-retry.log). AWE's [Windows build](../BethesdaMultitool/TestOutput/adoption-bmt-pin-20261210/awe-records-windows-26100.log) and [six focused tests](../BethesdaMultitool/TestOutput/adoption-bmt-pin-20261210/awe-records-tests.log) passed. | Windows Sandbox Application Control blocked the initial Oregon Trail check. The corrected branch's guest result is recorded below. Full native acceptance and revalidation at the common S2 pin remain open. |
| 3, 7, 9 | Oregon Trail `5a8dc35` mounts the retained Data and Assets panes, with the same source fix at `e5e241a` on its initial branch. AWE `5ebf29b4` checks waveform regeneration through two independent opens. | On Shared `306c5a63b`, the [AWE native receipt](../BethesdaMultitool/TestOutput/adoption-bmt-pin-20261210/native-s2/results/awe-waveform-result.json) passed all 16 checks on original game audio, with both clocks advancing, identical 65,664-frame envelopes and both prepared sources released. Oregon Trail's corrected Windows candidate switched the two panes, retained a checked original and [exported DISK1.ID byte for byte](../BethesdaMultitool/TestOutput/adoption-bmt-pin-20261210/native-s2/results/otv-native-extraction-files.txt). BMT `c28ed92b0` passed Windows and 17 focused converted-PCM tests. | Recheck the affected flows once the applications share the selected S2 pin. |
| 3, 7 | Oregon Trail `d87c8286` builds its keyboard help from the native shortcut registry on Shared `010a88c0`. | The [exact candidate receipt](../OTWINRe/TestOutput/adoption-otv-keyboard-help-20261210/RESULT.md) reports the Windows build, 743 passes with 30 skips, title-bar and F1 activation, both close actions and retention of 1,148 original assets. | The [SDK 10.0.401 locked restore](TestOutput/foundation-codex-20261210/otv-f1-locked-restore.log) passed and the [exact candidate landed](TestOutput/foundation-codex-20261210/otv-f1-canonical-landing.log) on canonical Oregon Trail. Other shell and display-scale checks remain open. |
| 3, 4 | Canonical AWE `4c88e6ca` adds viewer keyboard help on Shared `010a88c0`. | The [exact Windows and native receipt](../AweMultitool/TestOutput/adoption-awe-keyboard-help-20261210/RESULT.md) records 4,522 default passes with 282 skips, title-bar and F1 help, and Close and Esc. The [SDK 10.0.401 isolated locked restore](TestOutput/foundation-codex-20261210/awe-f1-locked-restore-isolated.log) passed. The [canonical fast-forward](TestOutput/foundation-codex-20261210/awe-f1-canonical-landing.log) preserved four pre-existing local edits. | Broader shell, localization and display-scale acceptance remains open. |
| 3, 4, 10, 14 | AWE `63714ac8` landed the in-view Maps selector and Recovery navigation on Shared `010a88c0`. The [landing](../AweMultitool/TestOutput/adoption-awe-navigation-20261210/canonical-landing.log) preserved four inherited files. | The [qualification](../AweMultitool/TestOutput/adoption-awe-navigation-20261210/RESULT.md) covers the Windows build, 4,522 portable passes with 282 skips, all three native Maps routes, retained Walk grids, and both Recovery destinations. Foundation matched the exact archive, executable and DLL to the guest. | The native smoke exercised navigation with no game source open. The single world catalog and native map fidelity remain open. |
| 9, 21 | Shared `306c5a63b` removes waveform disk persistence and retains progressive generation from an independent PCM decoder. The [Core suite](TestOutput/foundation-codex-20261210/waveform-core.log) passed 7,951 with 10 skips. The [combined waveform and GIF Media suite](TestOutput/foundation-codex-20261210/waveform-render-batch-media.log) passed 5,811 with 26 skips after an earlier [backpressure timeout](TestOutput/foundation-codex-20261210/waveform-media.log). The [ControlGallery build](TestOutput/foundation-codex-20261210/waveform-gallery.log) passed. | NMT's [source patch](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/s2-waveform-source.patch) was tested on app base `79f999385` and Shared `306c5a63b`. Both the [Windows app](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/s2-waveform-build-app.log) and [test project](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/s2-waveform-build-tests.log) built with the Fast profile, and all [170 focused tests](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/s2-waveform-focused.log) passed. The patch preserves video fallback and PSS thumbnail identity, and the [isolated apply check](TestOutput/foundation-codex-20261210/s2-nmt-waveform-apply-check.log) passed against canonical NMT `2d962c166` on `f1014d2c`. AWE, BMT and Oregon Trail have their S2 changes under qualification. | Integrate at the common S2 checkpoint and rerun on the landed pins. Verify generation after independent opens and each application's selection, playback and seek behavior. |
| 11, 14, 22 | BMT `97c92eab5` parks a D3D12 device and prepares eligible pipelines during app startup. The [both-framework Development solution build](TestOutput/foundation-codex-20261210/bmt-warmup-full.log) passed at Shared `a225e430`. The [warm-up lifetime tests](TestOutput/foundation-codex-20261210/bmt-warmup-focused.log) passed eight, the [UI-thread guard](TestOutput/foundation-codex-20261210/bmt-warmup-ui-thread-guard.log) passed four, and the [shader suite](TestOutput/foundation-codex-20261210/bmt-warmup-shaders.log) passed 29 with three opt-in skips. | The [warm-up app and profiler binaries](TestOutput/foundation-codex-20261210/bmt-warmup-binaries/sha256.txt) are preserved for repeat captures. | Compare three runs per build on the same first-viewer journey, with both warm-up completion and adoption traced. Capture the two pre-R0 Morrowind controls before changing the renderer capture path. |
| 14 | Shared `23e63dfdd` supplies the native render batch and streaming GIF encoder. The [windowless hardware witness and encoder tests](TestOutput/foundation-codex-20261210/render-batch-native-retry.log) passed three cases, including ordered PNG and GIF publication, three source retirements, lossless solid pixels and preserved GIF timing. | NMT `75c1a1e1` / `f1014d2c` retained all 1,323 rows across seven disc censuses; the [hashes](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/first-pin-census-sha256.txt) match the preserved TSVs byte for byte. Its product renderer remains on that pin. | Each participating application must run its native batch workflow at the new pin and supply actual exports and progress or cancellation evidence. |
| 14 | Shared `d9cc01c17` adds the PS1 revision-6 display route. The [Direct3D suite](TestOutput/foundation-codex-20261210/p2b-direct3d12-warp-retry.log) passed 1,547 cases, including WARP checks of captured samples. Both [native host tests](TestOutput/foundation-codex-20261210/p2b-host-tests.log) passed. The [seven-frame hardware comparison](TestOutput/foundation-codex-20261210/p2b-hardware-parity/report.txt) matched 458,711 pixels exactly, with 41 pulsed pixels one level apart and all coverage and primitive IDs matching. | The hardware reference uses the reserved NMT `75c1a1e1` build on `f1014d2c`. Neversoft's P4 adapter can now adopt the Shared route and retain CPU pulse evaluation. | Complete P4 at the next NMT pin and compare actual retail content. |
| 14 | NMT `2d962c166` adds its N-Gage native still route for opaque faces. | The isolated candidate on Shared `f1014d2c` passed its [Windows Development build](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/ngage-build-app.log), [63 focused cases](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/ngage-focused.log) and [22-region census](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/ngage-region-census.tsv), and rendered [Burnside](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/ngage-native-burnside/SkBurn.png) through the native still path. | The interactive renderer, remaining face modes and broader native viewer cases have separate acceptance gates. |
| 14 | K10 compares the PlayStation and N-Gage routes on one retail N-Gage archive, fixed framing and NMT `ce2eebfa` / Shared `010a88c0`. | Foundation verified [all six stills and decoded pixel counts](TestOutput/foundation-codex-20261210/k10-paired-verification.json). RGB differences total 103,297/103,424 for Burnside, 36,374/124,416 for Downhill Jam and 52,091/103,424 for Roswell. Roswell has eight further alpha-only differences. [Side-by-side stills](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/k10-paired/index.html) | Original hardware comparison, remaining face modes and the interactive workflow remain open. |
| 6, 14 | Bethesda [landed three matrix repairs](../BethesdaMultitool/TestOutput/matrix-plan-20261116/MATRIX-DEFECTS-20261210/canonical-landing.json) from isolated `e1a5d389` as app `fd26fef91`, with README-only follow-ups through `b4bb7f103`, on Shared `010a88c0`. Foundation verified all eleven source/test blobs and the five retained Skyrim and Mojave captures. | The combined candidate passed the Full build, 33 focused cases and 40,814 default cases with 11,133 skips. The [save Overview check](../BethesdaMultitool/TestOutput/matrix-plan-20261116/FALLOUT-SAVE-OVERVIEW-20261210/native-result.md) identified both original PC and Xbox 360 STFS saves. The [PS3 Mojave check](../BethesdaMultitool/TestOutput/matrix-plan-20261116/NVPS3-DEFAULT-WORLD-20261210/native-result.md) opened directly in 2D and carried the selected world into 3D. | The canonical Full rebuild and remaining matrix acceptance are open. |
| 12 | The [interactive mobile viewer run](../BethesdaMultitool/TestOutput/mobile-20261111/row12-s2-retail-20261210/interactive-result.md) on Windows Bethesda `80edf3ddd` and Shared `010a88c0` exercised original Shadowkey Azra and Oblivion PSP Rhalta_2. | Both opened in 2D and 3D and retained their entry through the Top preset. Rhalta_2 returned to 2D with the same selection; the app closed normally. The [original PSP CHD](../BethesdaMultitool/TestOutput/mobile-20261111/row12-s2-retail-20261210/original-game-inputs.md) booted to the title screen in PPSSPP. | A matched original PSP gameplay capture remains due. Shadowkey original-game comparison requires the matching device ROM and system-drive dump. |
| 14 | NMT P4 `a4db69e6` rehearses the Shared PS1 routes on `d9cc01c1`. Foundation held P4 for exact-picture parity and retained the existing renderer for S2. | The [306 focused tests](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/p4-focused.log) and [170 waveform tests](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/s2-branch-waveform-focused.log) passed in the relevant candidate. [Expanded captures](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/p4-native-additional-parity.tsv) found 1,167 differing Skate Heaven pixels and smaller Wharf and Spider-Man differences with matching coverage. A [same-pin switch](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/p4-same-pin-hashes.txt) reproduced each renderer's image byte for byte. | The [same-pin face diagnosis](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/p4-face-diagnosis/report.md) reproduced the Skate Heaven image exactly after correcting a legacy ordering-block offset in a scratch build. The Wharf pixel matched at one sample. The [four-sample mask captures](TestOutput/foundation-codex-20261210/p4-sample-mask/wharf-sample-results.json) reproduced both saved controls byte for byte. At (61, 68), both routes covered samples 0, 1 and 3 in the isolated draw. Samples 1 and 3 matched. Sample 0 yielded RGB (195, 179, 131) in legacy and (211, 187, 147) in Shared at the same resolved alpha. The [sample-zero color-pass inputs](TestOutput/foundation-codex-20261210/p4-wharf-inputs/wharf-color-inputs.json) retained the isolated controls and found triangle 4 in both routes. The sampled RGB rounded to PS1 five-bit values was (13, 12, 10) in legacy and (14, 13, 11) in Shared. The [Float32 texel-space readback](TestOutput/foundation-codex-20261210/p4-wharf-coordinates/wharf-texel-coordinates.json) reproduced both prior controls byte for byte. The legacy address was (65.7350616, 20.9166603) and Shared was (66.0388336, 20.9166603). Sample 0 crosses the horizontal texel boundary at 66. The [vertex trace](TestOutput/foundation-codex-20261210/p4-wharf-vertices/wharf-triangle-vertices.json) retained both sample-zero controls and found identical source UVs, CPU-projected clip positions, viewport and time for the three corners of triangle 4. Both routes used static geometry. The [packed shader comparison](TestOutput/foundation-codex-20261210/p4-wharf-shader-abi/shader-abi.json) found separate multiply and add instructions in Shared and multiply-add in the legacy shader. Changing only the Shared static packet vertex transform made the [ordinary and isolated sample-zero Wharf PNGs](TestOutput/foundation-codex-20261210/p4-wharf-vertex-flags/shared-only-retry/wharf-vertex-compiler-comparison.json) byte-identical to legacy. [Explicit multiply-add with the strict compiler options](TestOutput/foundation-codex-20261210/p4-wharf-vertex-flags/explicit-mad/result.json) produced the same byte-identical controls. The staged Shared shader keeps the strict pack and applies that position formula when packet geometry uses the ordinary transform. The remaining retail P4 cases stay open. |
| 14 | The [controlled Spider-Man capture](TestOutput/foundation-codex-20261210/p4-inspection-fill/fill-render-comparisons.json) reproduced both residual pixels and matched all five views with inspection fill disabled. | With fill enabled, fusing the cross product alone matched all five images byte for byte. Fusing the final blend alone left both residuals. The production candidate is `44cc0009`, based on `a3b53c1b`. | Shared [landed both fixes at `94935ae4`](TestOutput/foundation-codex-20261210/p4-inspection-fill/shared-canonical-landing.txt) with the exact qualified shader blob. The [combined Direct3D12 suite](TestOutput/foundation-codex-20261210/p4-inspection-fill/direct3d12-production-tests.log) passed 1,547 with no skips. The [independent production Neversoft comparison](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/p4-production-projection/production-matrix.json) passed all 11 images byte for byte at NMT `a4db69e6` and Shared `44cc0009`. Foundation rechecked the captured PNGs against each retained reference. The canonical P4 adapter `d4b0d3ce` is being qualified on NMT base `dfe4519d` and Shared `94935ae4`. The [scope and merge verification](TestOutput/foundation-codex-20261210/p4-inspection-fill/nmt-canonical-adapter-overlap-verification.json) covers exactly ten app paths and the Shared gitlink, and confirms that the only overlapping working edit in `MeshNativePreviewPreparation.cs` can be merged with both inputs preserved. |
| 14 | The normal Shared strict shader pack was rebuilt with the packet projection correction. The [pack and retail comparison](TestOutput/foundation-codex-20261210/p4-packet-projection/packed-packet-projection.json) found exactly two changed vertex entries out of 35. | Nine of 11 images match their retained legacy counterparts pixel for pixel, including corrected Skate Heaven and Wharf at 384, 512 and 768 pixels. All 11 legacy controls reproduced their retained files by hash. | Spider-Man front-right and rear-right each retain a one-level difference in one channel of one pixel, with no coverage changes. The [two pixels and their values](TestOutput/foundation-codex-20261210/p4-packet-projection/spider-man-residual-pixels.json) are retained. The production-only candidate `a3b53c1b` passed all [1,547 Direct3D12 tests](TestOutput/foundation-codex-20261210/p4-packet-projection/direct3d12-production-tests.log) with no skips. Both corrected vertex programs match the retail diagnostic pack byte for byte. Neversoft has the exact revision and Skate Heaven control for an independent retail comparison. P4 remains held for exact parity. |
| 14 | Neversoft landed exact P4 revision `d4b0d3ce` on Shared `94935ae4`. The [landing receipt](TestOutput/foundation-codex-20261210/p4-inspection-fill/nmt-p4-canonical-landing.json) records 11 paths and preserves the overlapping local edit. | The Windows WinUI and CLI builds succeeded and [306 focused tests](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/p4-production-projection/canonical/focused-tests.xml) passed. [Independent production verification](TestOutput/foundation-codex-20261210/p4-inspection-fill/nmt-canonical-retail-verification.json) found 11 byte-identical retail PNGs covering Skate Heaven, three Wharf sizes, six Spider-Man angles and PC Goldfish. The retained case key `hangar-fixed-order` uses `CD/skhvn.psx`. The separately verified [Hangar CLI comparison](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/p4-actual-hangar/comparison.json) at the same pin matched the corrected legacy order control byte for byte at 384 × 199, 384 × 213 and 512 × 285 using `CD/skhan.psx`. | D3 replay, native Hangar render-control interaction, owner review and broader row 14 qualification remain open. The [staged review manifest audit](TestOutput/foundation-codex-20261210/p4-inspection-fill/nmt-review-skate-heaven-hangar-verification.json) verifies the corrected caption and three Hangar exports. The [exact concept-camera comparison](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/hangar-concept-check/exact-board-camera/comparison.json) uses the same 35° azimuth, 35° elevation and 1200 px edge. Foundation verified the visible board crop, byte identity between the canonical route and corrected legacy ordering, and 105,168 color changes with identical coverage. Both crops are staged for the established NMT app artifact. The [four requested update cards and media hashes](TestOutput/foundation-codex-20261210/nmt-four-staged-review-cards.json) were handed to the Claude review publisher. The current staging directory also has a separate later card. Live publication and response saving remain unverified. Frozen S2 keeps its prior revisions. |
| 14 | Shared [landed the optional C4 collision overlay at `d86db733`](TestOutput/foundation-codex-20261210/c4-independent-ordered-verification.json) with all 13 exact patch paths. It draws through surfaces for ordered PS1 scenes and uses geometric depth testing elsewhere. | The [Direct3D12 harness](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/c4-shared/portable-suite.log) passed 1,549 cases on the initial pass. The corrected renderer built, and the combined headless witness at Neversoft `d4b0d3ce` on Shared `94935ae4` plus C4 [reproduced all 11 P4 stills](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/c4-shared/p4-probe-reverified/production-matrix.json) with the overlay off. Synthetic lines changed 193 visible geometry pixels at Wharf and 281 at Skate Heaven, with byte-exact restoration on the same renderer. | The separate fixture candidate `d0259138` passed [108 app collision checks](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/c4-shared/app-collision-focused.xml) on P4. Neversoft has the landed Shared pin for the consumer replay. Native app controls, collision geometry from the actual assets and the final same-camera comparison remain open. |
| 14 | Shared color-run candidate `aeec9791` extends C4 with immutable contiguous line pairs in the app's authored palette. It draws ordered runs from one buffer. | Its [locked Direct3D12 suite](TestOutput/foundation-codex-20261210/collision-colors/direct3d12-locked-tests.log) passed all 1,551 with no skips. The [locked Windows renderer build](TestOutput/foundation-codex-20261210/collision-colors/renderer-locked-windows.log) passed. PNG follow-up `0330584b` adds default-off, opt-in and missing-geometry request coverage. Neversoft `1b1a4333` pins it. The [separate mapper suite](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/relay-assets-and-runtime-progress.md) passed 55 checks on `d86db733`, with eight color runs in Wharf and 40 in Skate Heaven. | The exact Windows build and 83 Shared cases passed. The [verified capture receipt](TestOutput/foundation-codex-20261210/c4-capture-replay-verification.json) matches 11 default-off PNGs byte for byte, shows two authored colors on Wharf and four on Skate Heaven with the overlay enabled, and records zero output for the actor without resolved collision. Shared [landed at `53c3a625`](TestOutput/foundation-codex-20261210/c4-capture-canonical-landing.json) with all 12 changed files byte-identical to the tested pin. Neversoft’s four overlapping working paths require a reconciled consumer replay. The isolated [Neversoft pin `46d41b1d`](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/c4-consumer/canonical-shared-consumer-preflight.json) changes only its Shared gitlink to `53c3a625`. The preflight found five conflicts in three inherited console-Havok paths and one clean overlap. The [audited temporary-index preview](TestOutput/foundation-codex-20261210/nmt-c4-overlap-preview-verification.json) applies all four files and retains console-Havok and ordered PS1 admission. It has its own build gate. The exact Windows and native capture repeat remains open. |
| 2, 14, 24 | Neversoft's local locked Full Linux x64 package used P4 `d4b0d3ce` on Shared `94935ae4`. | The [Ubuntu runtime receipt](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/p4-canonical-source/linux-runtime-smoke/smoke.json) shows the self-contained executable ran. Foundation [verified its ELF identity and all 36 output rows](TestOutput/foundation-codex-20261210/nmt-p4-linux-release-verification.json) against the retained Windows and Ubuntu D3 captures and parsed the Hangar GLB with 6,833 triangles and 136 materials. | The [local Linux delivery audit](TestOutput/foundation-codex-20261210/nmt-p4-linux-delivery-material-audit.json) verified both source archives, the ten shipped license files, the executable and native library hashes, and relative binding to 24 native image relink inputs. An actual Linux relink, the Windows package checks and the common S2 release rehearsal remain open. |
| 5, 8, 14 | Neversoft staged connected Assets interactions `e7eeee35` on `9058d681` and the PS1 Assets–Maps round trip `a32a57ec` on `94935ae4`. | The [source review](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/relay-connected-assets.md) identifies the current-folder check command, single-click chips and same-source geometry link. Neversoft and Adoption are coordinating Shared Loop and Hex presentation with the common folder commands. | Check nested and filtered-out export members without opening the nested archive first, whole-archive export, and the native Hangar route with existing export checks retained. The exact Windows and guest checks remain open. |
| 5, 8, 14 | Isolated Shared candidate `c39ef8de` replays child-location chips and the recursive command, the opt-in Contents command layout, and the native Loop checkbox onto canonical `531d33fa`. | The [replay receipt](TestOutput/foundation-codex-20261210/shared-assets-controls-replay.json) matches all five source files byte for byte. The separate [combined replay `b2033e0b`](TestOutput/foundation-codex-20261210/shared-assets-controls-combined-replay.json) includes the contextual Gallery, the compact rail and Adoption’s opt-in HexView layout. Its [full Git tree matches Adoption `8a1af289`](TestOutput/foundation-codex-20261210/shared-assets-replay-equivalence.json). AWE `60a1ff59`, Oregon Trail `3daa5eb2` and Bethesda `6ccffc97` retain their pins on Adoption’s replay. Neversoft staged `16d1e013` on exact Shared `b2033e0b`. It retains the location and Contents controls from `1cb2e96a` and opts in to contextual Gallery checks in Files and Models and the compact Assets rail. The separate [rail probe build](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/assets-rail/native-probe-build-receipt.json) used `ca483ef9` on Shared `9058d681`. | Windows and guest checks remain open. Native qualification covers keyboard activation and exact same-caption child locations, selected export paths, narrow Contents layouts, and Loop behavior on an original file model. AWE must show the scope of its active archive. Oregon Trail must prove recursive selection across raw and convertible catalog projections. |
| 5, 14 | The [Spider-Man C3 Sandbox receipt](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/c3-native-visibility/native-display-selection-attempt/receipt.json) covers Neversoft `708c9408` on Shared `010a88c0`. | The app rendered `icons.psx` and reported four scene layers and four corresponding controls. | The Display panel stayed collapsed. Gallery and Memory toggle behavior still needs native verification. |
| 5, 14 | Neversoft staged [C3 replay `4d97cb53`](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/c3-native-visibility/p4-replay-source.json) above D3 on Shared `94935ae4`. | Eleven source files match the original C3. The two resolved files retain P4 route selection and both packet-mode fixture cases. The original C3 and D3 default `icons.psx` GLBs match by hash. The C3 source merges cleanly with the combined C4 source candidate. | Build the exact C3 replay and verify its default native picture and pointer toggles. The window previously surfaced all four controls. |
| 5, 8, 14, 16 | [Combined Neversoft source candidate](TestOutput/foundation-codex-20261210/nmt-combined-d3-assets-c4-source.json) `d2beb805` on Shared `53c3a625` integrates the D3 Records follow-ups, A4/A5 Assets, C4 collision capture and the separate PS1 GPU tile cache recipe. | Of 30 changed paths, 28 match their exact input blobs. The documentation includes both additions and the locale includes all 15 changed keys. | Six changed paths intersect inherited local edits. Preserve those edits during canonical replay. A combined build, native Records and Assets journeys, C4 stills and cold and warm tile-cache checks remain due. |
| 3, 5, 8, 14, 16 | [Neversoft linked-viewer candidate](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/compact-linked-assets-viewers-source.json) `7746906d` on Shared `b2033e0b` joins Assets locations with viewer links. | The planned 853-DIP native journey checks the source round trip, query, visible check and hidden check. The source preserves both location calls and preview focus. | Exact Windows build, native linked-viewer and P4 picture checks remain pending. The combined source replay is recorded below. |
| 3, 5, 8, 14, 16 | [Combined Neversoft linked-viewer replay](TestOutput/foundation-codex-20261210/nmt-linked-viewers-c4-integration.json) `59a47a09` uses Shared `8a900c9d`. | The source preserves the C4 changes and 12 exact Shared Assets source paths. The Records merge retains Gaps, Text, detected game, unlock fields, medal scores and artwork links. Overview counts Gaps and Text. Roslyn parsed all 45 changed app and 12 changed Shared C# files without syntax errors. | Combined builds and native checks remain open. The nine inherited overlap paths must be preserved during canonical replay. |
| 3, 5, 8, 14, 16 | The [exact Neversoft checkout receipt](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/compact-linked-assets-viewers-records-resolution.json) pins `59a47a09` to Shared `8a900c9d`. Neversoft verified the nine original Records fixtures and prepared separate native cases. | Foundation [replayed all nine overlapping local edits](TestOutput/foundation-codex-20261210/nmt-linked-viewers-c4-inherited-overlay.json) in a temporary index. Four merged cleanly and five match the previously reviewed overlay paths. Applying the recorded patch to a fresh candidate index reproduced the identical merged tree. | Recheck the live inputs before canonical replay. Locked builds and native linked, P4/C4 and tile qualification remain open. |
| 3, 5, 14 | A retained [Neversoft Hangar Sandbox attempt](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/viewers-revision2/journeys/map-853/native-probe-result.json) used `514b12be` on Shared `94935ae4` at 853 DIPs. | The map opened. The run stopped when the PNG size label failed to update and did not reach the collision toggle. The revised diagnostic selects Export, waits for the size controls and checks a native checkbox action in Display. | The failure cause remains unverified. Build and rerun the revised probe and the separate cold/warm PS1 tile test at the intended candidate. |
| 5, 14, 24 | [Exact retained Neversoft parity preflight](TestOutput/foundation-codex-20261210/nmt-retained-parity-input-repeat.json) repeated on `1b1a4330` and Shared `0330584b`. | All eight versioned assembly hashes and 14 reference stills matched, including the three actual Hangar views. | The combined build has its own render gate. [Refreshed review manifest](TestOutput/foundation-codex-20261210/nmt-refreshed-designated-review-manifest.json) has 172 locally verified files and was routed to the established Claude publisher. Live assets and feedback save remain open. |
| 5, 14 | The [compact Neversoft Mesh animation receipt](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/viewers-revision2/journeys/meshAnimations-853/native-probe-result.json) covers `514b12be` on Shared `94935ae4` with original Apocalypse `bruce.psx` at 853 DIPs. | All 19 compatible clips started checked. One opt-out left 18, and restoring it produced a GLB reported with 19 animations. | Retest on the combined build. The revised harness covers the actual checkbox, mixed selection and paired export. The retained run covers a single model. |
| 7, 8, 10 | [Oregon Trail Assets candidate](../OTWINRe/TestOutput/adoption-otv-original-asset-checks-20261210/RESULT.md) `8f1af5b1` extends `3daa5eb2` on Shared `8a1af289`. | The source preserves each loose original and PE/NE resource occurrence in the tree, including raw-only folders. Visible selection follows displayed files. Folder selection traverses the complete captured descendants, and conversion uses its supported entries. | Locked tests and native exact-byte extraction, Contents and source-replacement checks remain open. The accepted Oregon Trail row 7 scope is unchanged. |
| 7, 8, 10, 16 | [Oregon Trail source replay](TestOutput/foundation-codex-20261210/otv-original-assets-guide-search-replay.json) `600fe41c` combines original Assets selection and collapsed Guide Book search on Shared `278d1571`. | The replay retains 24 exact application paths and all five Shared known-child Records changes. The original Assets provider and current source catalog merge cleanly, and 43 localization changes from both inputs are present. | Build the exact replay and check collapsed search, original-byte export including embedded entries, Contents and replacement through the native app. |
| 7, 8, 10 | [Original Oregon Trail module check](../OTWINRe/TestOutput/adoption-otv-original-asset-checks-20261210/RESULT.md) compiled `9900c10` app source against the prior portable Shared binaries. | The original module selected all 521 resource occurrences for export, with 421 applicable to conversion. A selected embedded occurrence streamed the exact 308 original bytes. Leaf exclusion and raw-only source replacement passed. | The exact common Shared locked build and native workflows are still open. |
| 23 | Adoption refreshed the lockfile declaration inventories for [AWE `63714ac8`](TestOutput/adoption-licensing-row23-20261210/AweMultitool.json), [Oregon Trail `3e8dd409`](TestOutput/adoption-licensing-row23-20261210/OTWINRe.json), [Bethesda `4749a555`](TestOutput/adoption-licensing-row23-20261210/BethesdaMultitool.json) and [Neversoft `aaba5d48`](TestOutput/adoption-licensing-row23-20261210/NeversoftMultitool.json). | The four inventories cover 3, 4, 18 and 4 lockfiles respectively. Legacy BuildTools references remain visible. Neversoft's Pfim 0.11.2 upstream tag and license are identified in the prior record. | Check the actual delivery folders. Bethesda's original C LZX provenance and runtime distribution choice remain open. |
| 14 | Shared `5280002d` adds retained current-entry refresh for the AWE Settings rail. It keeps the catalog, active pane and split, restores compatible map and scene cameras, and supersedes stale requests. | The exact [Windows build](TestOutput/foundation-codex-20261210/awe-entry-refresh/windows-build.log) finished with zero errors. [Compiled Core smoke](TestOutput/foundation-codex-20261210/awe-entry-refresh/exact-core-session-smoke.json) checked retained catalog, entry, scene, split, cover and selection and rejected old request and generation values. [Landing receipt](TestOutput/foundation-codex-20261210/awe-entry-refresh/canonical-landing.json) matches all three qualified blobs. | The [focused Worlds suite](TestOutput/foundation-codex-20261210/awe-entry-refresh/worlds-tests.xml) passed all 191 tests. Adoption has the canonical Shared revision for isolated AWE Settings integration and native refresh, view, camera and concurrent entry checks. |
| 11, 14, 22 | Bethesda `0fd2ad591` on Shared `010a88c0` admits selected material reads across independent paths while keeping one cache read per path and coordinating disposal. [Landing receipt](../BethesdaMultitool/TestOutput/foundation-profiles-20261123/material-cache-dec10/canonical-landing.json) matches the three qualified blobs and preserves inherited files. | The [focused suite](../BethesdaMultitool/TestOutput/foundation-profiles-20261123/material-cache-dec10/retail-material-cache-qualification.xml) passed 51 cases. Its one skipped original data case passed [against the installed New Vegas archives](../BethesdaMultitool/TestOutput/foundation-profiles-20261123/material-cache-dec10/retail-fnv-loose-texture.xml). The two [retail material archives](../BethesdaMultitool/TestOutput/foundation-profiles-20261123/material-cache-dec10/retail-material-cache-verification.json) served 798 concurrent requests for 266 sampled BGSM/BGEM materials with exact single-threaded extraction parity and 266 retained read receipts. | Two [material-path timings](../BethesdaMultitool/TestOutput/foundation-profiles-20261123/material-cache-dec10/benchmark/results.json) with a [repeat](../BethesdaMultitool/TestOutput/foundation-profiles-20261123/material-cache-dec10/benchmark/results-repeat.json) used verified retail archives, a fresh resolver and a warm OS file cache. Across both runs, Fallout 4 at eight workers improved from 40 to 27 ms and 29 to 17 ms on first reads. Fallout 76 cached reads fell from about 6 to 2 ms and 5 to 2 ms at eight workers, with variable first reads. Single-worker first reads were slower in both games. The [769-file profiler pair](../BethesdaMultitool/TestOutput/foundation-profiles-20261123/material-cache-dec10/profiler-pair/identities.json) uses the same renderer, shader pack and dependencies with only the Core DLL exchanged. It is staged for same-view Fallout 4 and Fallout 76 profiling in a guarded desktop window. The frozen release rehearsal keeps its original sources. |
| 3, 14 | Shared `0f8d4290` localizes world catalog group labels through the window's language catalog. It refreshes the existing nodes and falls back to Shared resources. | The exact [WinUI build and landing receipt](TestOutput/foundation-codex-20261210/awe-catalog-localization/canonical-landing.json) records zero Windows errors. The [lookup check](TestOutput/foundation-codex-20261210/awe-catalog-localization/catalog-lookup-smoke.json) used all five actual AWE keys, a Shared fallback key and pseudo-localization. | The AWE native replay below verifies retained search, selection and rendered 3D through both language switches. |
| 3, 14 | Oregon Trail candidate `cd18d0e2` on Shared `010a88c0` reproduced the first-open Maps layout at 1,016 × 1,025. | The [native half-width capture](../OTWINRe/TestOutput/adoption-otv-trail-map-20261210/otv-trail-half-route.png) shows the open inspector taking 510 of 920 content pixels and clipping the map toolbar. | Adoption is staging the opt-in first-open collapse and app layer labels on Shared `7f9ed84a`. The older general responsive host draft is held. Verify first open, expand and collapse, and localization while retaining route and zoom. |
| 3, 14 | Bethesda's isolated Maps sidebar candidate `fd47dcee` on Shared `010a88c0` retains the existing right Settings, Performance, Inspection and Export rail. | [Native New Vegas captures](../BethesdaMultitool/TestOutput/viewer-revision2-20261210/native-qualification.md) show all four controls at 2,560 and 1,280 pixels; closing the panel at 1,280 expanded the viewport from 463 to 983 pixels. | The 960-pixel window clips the open rail. The app candidate remains isolated for the narrower check. |
| 14 | AWE `d9c65668` on Shared `deb3448a` exercised the original Employee of the Month scene `c1l0s1` and Nighty Nightmare walk grid `sbhappy` in the Windows guest. | The [native Maps receipt](../AweMultitool/TestOutput/adoption-awe-world-catalog-20261210/RESULT.md) shows both 2D views after replacing the source while Maps was open and while it was hidden. Jimmy Neutron prepared 141 nodes and presented zero frames. The existing Levels trace identified a missing app-local `neutral.shaderpack`. | Isolated AWE `9f949c50` on Shared `5280002d` imports the Shared shader-pack build and publish target. The combined candidate needs the built and published pack, the first original 3D frame, and native refresh, camera and label checks. |
| 3, 4, 14 | Isolated AWE `e9d9f02e` on Shared `0f8d4290` includes the neutral shader pack and localized catalog. | Foundation verified the [package and guest fingerprints](../AweMultitool/TestOutput/adoption-awe-world-catalog-20261210/RESULT.md), including the 744,307-byte pack. The native guest rendered original Jimmy Neutron Level 1, retained search and open 3D through System to Pseudo to System, and opened Employee of the Month through native folder replacement. The moved-camera image matched byte for byte after Sky was turned off and on. | The game title and PC badge candidate `f5551660` passed the [Windows Development build](../AweMultitool/TestOutput/adoption-awe-world-catalog-20261210/windows-game-platform.log). The exact candidate needs its native repeat before landing the series. Other conversion workflows retain their own gates. |
| 6, 14 | BMT isolated a Skyrim Special Edition reference-query failure from the historical Build 96 Look H3 run. Its generic schema treated an ARMO armature FormID in `MODL` as a path. | The [diagnosis](../BethesdaMultitool/TestOutput/matrix-plan-20261116/SKSE-WORLD3D-STALL-20261210/diagnosis.md) ties three archive-handling exceptions to render detachment. BMT candidate `09945bc8e` on Shared `010a88c0` screens the typed field and covers the parser and index fallback. | The [exact Full qualification](../BethesdaMultitool/TestOutput/matrix-plan-20261116/SKSE-WORLD3D-STALL-20261210/qualification.txt) passed Windows and CLI builds, nine focused cases and 40,801 default cases with 11,141 skips. On the same Steam Data source, the [native replay](TestOutput/foundation-codex-20261210/skse-build96-native-recheck.json) advanced from frame 921 near 50 seconds to 3,388 near 105 seconds and reached GPU frame 5,100 before close. The rerun logged no `ArgumentException`. Eight stalls still register, including a 7.24-second startup stall. The historical capture did not retain the exact failing placement. Bethesda landed the matching parser and regression blobs at `54787a116`. |
| 6, 8, 14 | Canonical BMT `391d51a8a` completes the old asset-page changes after Dawnstar. | The [landing receipt](../BethesdaMultitool/TestOutput/adoption-bmt-pin-20261210/asset-pages-canonical-landing.json) at Shared `a225e430` records the exact Windows build, 381 focused cases, 10 retail cases and 40,799 default passes with 11,141 skips. A native New Vegas sign produced [Save View and four sprite PNGs](../BethesdaMultitool/TestOutput/adoption-bmt-pin-20261210/native-s2/results/bmt-native-capture-validation.json) whose hashes matched the guest. | Broader app acceptance and the exact-pin release rehearsal remain open. |
| 10 | Foundation recovered the original 72-file historical repack runtime at `cb80529df`, [verified every file by SHA-256](TestOutput/foundation-row10-20261203/scheduled/historical-runtime-recovery-20261210.json), and recovered the exact two-file Misc control. | Both [complete producer inventories and all pinned tools and sources](TestOutput/foundation-row10-20261203/scheduled/SCHEDULE.md) passed readiness. Ten scheduling and retention tests passed after moving the guarded invocation to the registered Foundation Codex root. | Prior windows deferred on desktop reservations, active jobs and insufficient commit headroom. The [third window](TestOutput/foundation-row10-20261203/scheduled/dispatch-relay-third-window-20261210.log) was waiting for admission when [Foundation stopped its idle dispatcher](TestOutput/foundation-row10-20261203/scheduled/owner-desktop-hold-20261210.txt) ahead of the owner's game session. Resume Meshes at the next suitable build window. Textures follows the verified Meshes comparison. |
| 14 | Shared `deb3448a` exposes `TryApplyCamera` and `TryFrameSelection` on the retained native scene presenter. Both use the active source and input binding. Walk mode retains the scene collision provider, and selection framing uses the active animation pose. | The [Windows Direct3D12 build](TestOutput/foundation-codex-20261210/awe-scene-camera/windows-build.log) passed with zero errors. The [Core suite](TestOutput/foundation-codex-20261210/awe-scene-camera/camera-tests-vstest.log) ran 7,960 passes with ten skips. The [canonical replay](TestOutput/foundation-codex-20261210/awe-scene-camera/canonical-landing.json) contains the two exact built source blobs and is available for the AWE animated-world candidate. | The candidate still needs the native AWE animated-level ride, map focus, framing, source replacement and clean shutdown on its new Shared pin. |
| 15 | The December 9 [owner answer](../BethesdaMultitool/TestOutput/owner-review-phone/update145/ANSWERS-20261209.md) approves the six reframed Redguard samples. The stored November verdicts approve the [60 Morrowind portraits](../BethesdaMultitool/TestOutput/owner-review-phone/update145/local-preview/answers-d3dhx/poll-20261201-1930/answers/sample-bmt-morrowind-portraits-framed-20261124.r1.json) and the [Fallout and Fallout 2 critter sheets](../BethesdaMultitool/TestOutput/owner-review-phone/update145/local-preview/answers-d3dhx/poll-20261201-1930/answers/sample-bmt-fallout-critter-portraits-20261124.r2.json). | BMT `38a32ae59` on Shared `010a88c0` reproduced the two corrected Daggerfall portraits byte for byte. The same [retail CLI verification](../BethesdaMultitool/TestOutput/row15-daggerfall-s2-20261210/verification.json) exported 45 sprite frames each for Ghost and Wraith and independently checked dark, translucent output in all 90. Current BMT `e8771ab7` has the same checked portrait and sprite source paths. | The [Redguard card](../BethesdaMultitool/TestOutput/owner-review-phone/update143/groups/redguard-portraits/CHECK.md) leaves 152 portraits outside the latest rerun. The [Fallout native gallery feedback](../BethesdaMultitool/TestOutput/owner-review-phone/update145/local-preview/answers-d3dhx/poll-20261201-1930/answers/look-foundation-fallout-critters-20261124.json) is a separate verdict. Daggerfall needs a current Actors gallery look for the spectral repair. Broader current-pin gallery and cache acceptance remains open. |
| 6, 12 | BMT `fd26fef91` on Shared `010a88c0` passed the [canonical Windows Full build and corpus suite](../BethesdaMultitool/TestOutput/matrix-plan-20261116/MATRIX-DEFECTS-20261210/canonical-result.md) with zero copy retries, 40,846 passes and 11,133 gated skips. | Windows and Ubuntu produced the same 3,416,064 decoded RGBA pixels for the original January 31 PSP Rhalta_2 map. Ubuntu also opened the original Stormhold and Dawnstar saves. [PPSSPP gameplay](../BethesdaMultitool/TestOutput/mobile-20261111/row12-s2-retail-20261210/ppsspp-retail/result.md) paired both Rhalta start poses with the BMT renders from the same CHD and recorded the original doorway dialogue. | The gameplay review retains the framing and brightness differences. The owner support verdict and separate Shadowkey gameplay gate remain open. |
| 6, 12 | Bethesda updated the local compatibility matrix evidence for five named cells. | The [matrix update receipt](../BethesdaMultitool/TestOutput/matrix-plan-20261116/MATRIX-DEFECTS-20261210/matrix-evidence-20261210.json) matches the checked local matrix hash. It links the Oblivion Steam Records and PSP Maps cases, Shadowkey Maps, and Stormhold and Dawnstar Saves to the newer evidence. | Existing verdicts and basis are retained. Shadowkey still lacks the matching EKA2L1 device inputs. Both Saves entries remain Partial. |
| 12 | Bethesda CLI `d1b7ecb8` on Shared `010a88c0` exported the Shadowkey Azra floor plan from the same original N-Gage application tree on Windows and Ubuntu. | Foundation independently verified every one of the 1,301,881 decoded RGBA pixels and the updated compatibility-matrix hash. [Export receipt](../BethesdaMultitool/TestOutput/mobile-20261111/row12-s2-retail-20261210/shadowkey-cli-platforms/pixels.json) · [Matrix receipt](../BethesdaMultitool/TestOutput/mobile-20261111/row12-s2-retail-20261210/shadowkey-cli-platforms/matrix-receipt.json) | Shadowkey Maps retains Partial and needs the matching Nokia device ROM and Z-drive dump for original-game comparison. |
| 12 | Bethesda `815afdca` implemented textured Oblivion PSP world and placed-object model documents, native composition and scene export. | Foundation verified that the exact Windows CLI `53f21de9` on Shared `010a88c0` produced identical 5,300,684-byte GLBs from the January 31 CHD and the extracted tree. Each retained GLB contains 82 textures. [Parity receipt](../BethesdaMultitool/TestOutput/mobile-20261111/row12-s2-retail-20261210/psp-rhalta2-export/parity.json) | This is one Windows export case. The writer reports approximations and drops. Original-game fidelity, broader coverage and owner acceptance remain open. |
| 12 | Bethesda's [authored PSP camera work](../BethesdaMultitool/TestOutput/mobile-20261111/row12-s2-retail-20261210/psp-camera-alignment/RESULT.md) `51ec92e2` carries the recorded field of view into the scene and thumbnails on Shared `010a88c0`. | The January Rhalta 75° horizontal lens gives 46.69° vertically at 16:9. Two retained gameplay fits gave 46.89° and 46.96°. Foundation [verified four capture hashes and recomputed the conversion](TestOutput/foundation-codex-20261210/bmt-authored-psp-camera-and-skyrim-localization.json). The June prototype retains the fallback because it has no lens command. | The candidate needs a build and native rendering comparison. Original camera pitch, start pose and owner fidelity acceptance remain open. |
| 12 | Bethesda `be5ed6e0` adds the five-degree first-person start tilt evidenced by the January 31 and February 1 PSP executables to the authored lens. [Camera report](../BethesdaMultitool/TestOutput/mobile-20261111/row12-s2-retail-20261210/psp-camera-alignment/RESULT.md) | Held-out median reprojection improved from 85.92 to 27.68 px and from 90.89 to 9.82 px on the two retained scenes. The eye position is preserved. | Build and verify both PSP scenes on the integrated pin. The runtime eye placement and owner fidelity verdict are still open. |
| 16 | The [original actor-inventory rerun](../BethesdaMultitool/TestOutput/adoption-bmt-native-inventory-20261210/RESULT.md) used BMT `5e333a95` and Shared `010a88c0`. | The Skyrim native route selected `Update.esm`, credited the dagger to that plugin, kept Gold on `Skyrim.esm` and retained both after opening Records and returning. Oblivion opened the correct Leather Boots record but credited the base master in the GUI. The CLI with the same selected add-on credited `DLCThievesDen.esp`. New Vegas CLI verified its original plugin winners. | Bethesda's selected-record adapter currently excludes Oblivion. Bethesda and Adoption are coordinating the port and need a desktop repeat that confirms the same inventory and Records winners. |
| 16 | Bethesda canonical `656d365e7` integrates direct Oblivion CELL owner links with the two qualified source blobs on Shared `010a88c0`. | [Native Windows Records](../BethesdaMultitool/TestOutput/matrix-plan-20261116/OBLIVION-CELL-OWNERSHIP-20261210/native-result.md) opened Weye, displayed its Owner directly, followed the link to Chestnut Handy Stables and returned with Back. The isolated exact source passed the Windows Full build and focused ownership check. | The separate Oblivion actor inventory override is recorded below. |
| 16 | Bethesda canonical `ef52e353e` admits selected Oblivion plugins for Actors and Records on Shared `010a88c0`. Both landed source and test blobs match the isolated native fix. | The [Windows native receipt](../BethesdaMultitool/TestOutput/viewer-revision2-20261210/native-qualification.md) at `fd47dcee` changed Yngvar Doom-Sayer's Leather Boots to `DLCThievesDen.esp` while retaining both base-game item winners. The boots opened in Records and the return to Actors retained the inventory. The candidate passed the Full build and 40,846 default tests with 11,133 gated skips. | Named Oblivion override acceptance is recorded. Broader inventory and Records routes on the delivery revision remain open. |
| 3, 16 | Bethesda landed `4749a555b` on Shared `010a88c0` to display detected game identity, the platform badge and record source details. The [landing receipt](../BethesdaMultitool/TestOutput/viewer-revision2-20261210/identity-canonical-landing.json) matches the native candidate patch from `ed01dfd0`. | The [native New Vegas Actors and Records evidence](../BethesdaMultitool/TestOutput/viewer-revision2-20261210/native-qualification.md) verified Fallout: New Vegas, PC, CraigBoone, one placed use and the 1st Recon Beret route with Source visible. The candidate passed the Windows Development build and focused checks. | The exact [canonical Windows Full build](../BethesdaMultitool/TestOutput/viewer-revision2-20261210/identity-canonical-qualification.txt) passed with zero copy retries. The [corpus-enabled default suite](../BethesdaMultitool/TestOutput/viewer-revision2-20261210/identity-canonical-default.log) passed 40,849 with 11,133 skips. Broader app qualification and the separate 960 px sidebar behavior remain open. |
| 17–20 | Shared `681bc1dfd` completes the SH-4 Core conversation model, index, Lines table and Browse source. [Dialogue tests](TestOutput/foundation-codex-20261210/sh4-focused.log) passed 79 cases. The [Core suite](TestOutput/foundation-codex-20261210/core-tests.log) passed 8,001 with 10 skips. | SH-4 is a Shared Core delivery. The Dialogue workspace and viewer integrations belong to their respective BMT work. | The rows retain their separate voice binding and export, FO3/FNV native playback, Skyrim speech and animation, and DialogueViews navigation gates. |
| 17–20 | Shared `56ede4a5` adds an optional numeric Story Order column, the initial sort option and opaque resource targets to the ordinary Lines table. It retains the authored line number. | All [80 focused Shared Dialogue cases](TestOutput/foundation-codex-20261210/revision2-dialogue/dialogue-tests.xml) passed. | The native evidence below qualifies both sorting directions and visible scripts in original Morrowind. Record and resource routing still need their own checks. |
| 16–20 | Isolated Bethesda `3523eb68` used canonical Shared `56ede4a5` for the ordinary Lines table and record and voice targets. | Foundation matched the [native app, Shared and original Morrowind master](../BethesdaMultitool/TestOutput/adoption-bmt-dialogue-lines-20261210/RESULT.md). The ten Fargoth responses appeared in Story order 1–10 and reversed to 10–1. The original Hrisskar Journal and Choice script remained visible. | The [isolated replay `f0ae5353`](../BethesdaMultitool/TestOutput/adoption-bmt-dialogue-lines-20261210/foundation-story-order-replay.json) on BMT `4749a555b`, Shared `56ede4a5` and its existing DDXConv [passed locked Windows with zero errors](../BethesdaMultitool/TestOutput/adoption-bmt-dialogue-lines-20261210/foundation-replay-locked-windows.log). Foundation verified the [exact binary fingerprints](../BethesdaMultitool/TestOutput/adoption-bmt-dialogue-lines-20261210/foundation-replay-binary-fingerprints.json). Canonical landing, the exact native repeat and original loose voice playback remain due. |
| 14 | Bethesda landed the responsive Maps sidebar at `a8e85f90` on Shared `010a88c0`. | [Installed New Vegas at 100% scale](../BethesdaMultitool/TestOutput/viewer-revision2-20261210/native-qualification.md#maps-right-sidebar) kept all four controls reachable at 2560, 1280 and 960 px. At 960 px the map changed from 400 to 839 px on collapse and returned to 400 px on reopening. Foundation [verified the captured measurements and the five tested paths](../BethesdaMultitool/TestOutput/viewer-revision2-20261210/foundation-maps-tactics-evidence-audit.json). Canonical XAML also preserves the independently landed Actor use count. | Native 150% scale and the repeat on the combined Lines pin remain due. |
| 6, 14 | Bethesda landed original Fallout Tactics CD mounting at `2d8aee6bc` on Shared `010a88c0`. | Foundation matched all 23 qualified source paths. The exact portable candidate `53f21de9` [mounted the CD set and matched Records and Dialogue counts on Windows and Ubuntu](../BethesdaMultitool/TestOutput/matrix-plan-20261116/TACTICS-CD/read/disc-map-cli-verified/portable-cross-platform-qualification.json). All three retained Mission01 PNG pairs were independently verified byte for byte. | Native Fallout Tactics UI and the assembled release workflow remain due. |
| 6, 14, 17 | The [original Fallout Tactics CD native receipt](../BethesdaMultitool/TestOutput/matrix-plan-20261116/TACTICS-CD/read/native-windows/SANDBOX.md) covers Bethesda `53f21de9`, Shared `010a88c0` and DDXConv `ef1ca649` on all three retail discs. | Sandbox Records showed 115 Missions and 1,331 Triggers and opened `mission01`. Dialogue reached `Hawk_A00_W` and Hawkeye's first line. Maps showed the `mission01` 2D viewport with Fit and settings enabled. The three native sessions exited 0. | The original voice bytes and CLI map pixels have separate comparisons. Native voice playback and visible map comparison are still due. |
| 17, 20 | AWE original LCP qualification exposed an unmounted Data workspace in `dcf5`, despite reading two original dialogue tables. | Adoption’s mount fix is staged in Dialogue `eca567bc`, Overview `382750cd` and Reports `ca043a1d`. The [locked SDK 10.0.401 Windows build](../AweMultitool/TestOutput/adoption-awe-dialogue-20261210/dialogue-original-sources-3a40.log) passed with zero errors on Shared `2220f1d4`. All six portable checks passed with zero skips. Foundation matched the [package and three binary hashes](../AweMultitool/TestOutput/adoption-awe-dialogue-20261210/awe-dialogue-eca5-locked-package.json). | The original package Sandbox result and new pin replay are recorded below. |
| 4, 17, 20 | The [corrected AWE Sandbox run](../AweMultitool/TestOutput/adoption-awe-dialogue-20261210/RESULT.md) exercised `eca567bc` on Shared `2220f1d4`. | Dialogue showed two original tables and six topics, the original `Prevent` script and Speaker browsing. Play and Pause worked. The 22,050 Hz mono export matched the original SBV bytes by hash. Replacing the source removed Dialogue and kept Overview and Records. The app exited 0. | The [current-base replay](TestOutput/foundation-codex-20261210/awe-dialogue-canonical-pin-source-replay.json) `b0689ac0` on Shared `f1a372ff` preserves every AWE app file and the three Shared implementation files. The fourth Shared file merges the new localization key. Build and spot-check the exact new pin before landing. Missing and ambiguous voice cases and owner listening remain open. |
| 15, 16 | Shared `ff653b90` replays the opt-in Actors host and Control Gallery fixture. The later [combined review pin `1335f4ab`](TestOutput/foundation-codex-20261210/shared-actors-assets-contextual-review.json) adds the exact Assets controls and opts the shared Actors Gallery into contextual checks. | The initial [host verification](TestOutput/foundation-codex-20261210/shared-explore-branch-verification.json) matches the reviewed branch in all three files. The combined pin preserves all 13 Assets files and both fixture files. Adoption staged AWE Gen 1 actor class art at `7737d37b` on `2220f1d4`. Its exact source references distinguish Jimmy’s two class rows without duplicating the model file. AWE [c5a69061](../AweMultitool/TestOutput/adoption-awe-gen1-actors-20261210/RESULT.md#shared-actors-review-replay) adopts combined pin `1335f4ab`, shares the existing native mesh preview and uses one original-byte export per checked file occurrence. | The app’s source and English checks passed. Windows, thumbnail, check, viewport, replacement and export qualification still gates landing. Adoption owns AWE’s Gen 1 host replay after its current Dialogue base. Bethesda keeps the original Boone route qualification separate and will preserve its actor preview, inspector and Records links when adopting the host. |
| 7, 16 | Shared `7c73f22e` replays the reviewed Records search of child rows already in memory. | The [review verification](TestOutput/foundation-codex-20261210/shared-explore-branch-verification.json) matches all five source and test files. Oregon Trail `3a20ff1` exposes the prebuilt Guide Book page rows above combined `cc0f103f`. | Build and check exact page search from a closed group, the Layouts link and source replacement. The native-qualified `cc0f103f` landing remains the app base. |
| 6, 16, 20 | Bethesda landed the Morrowind Cells and Skyrim quests and topics categories at `3611e8b96` on Shared `010a88c0`. | Foundation [verified the seven-file patch](TestOutput/foundation-codex-20261210/bmt-record-categories-landing-verification.json) matches native-tested `c385f4456`. The [landing receipt](../BethesdaMultitool/TestOutput/matrix-plan-20261116/MW-CELLS-SKYRIM-GROUPS-20261210/records-categories-landing.json) records 2,538 Morrowind Cells, the Balmora Guild of Mages search, 1,811 Skyrim SE Quests and 15,037 Topics. | The later [exact Sandbox run](../BethesdaMultitool/TestOutput/matrix-plan-20261116/MW-CELLS-SKYRIM-GROUPS-20261210/skyrim-formid-sandbox-tracked/RESULT.md) found one `0x0003372B` MQ101 record and opened seven objectives, 127 stages and the linked quest fragment script on `c385f4456`. The native localized name Unbound still needs the English string tables. Repeat the exact landed app where required. |
| 6, 16, 20 | The [localized Skyrim Sandbox receipt](TestOutput/foundation-codex-20261210/bmt-authored-psp-camera-and-skyrim-localization.json) covers exact Bethesda `c385f445` on Shared `010a88c0` with the installed English tables. | Search for `0x0003372B` opened Unbound, `MQ101`, with seven objectives and 127 stages. The native app exited 0. | This verifies the localized quest route at the named pin. Other Skyrim workflows and whole-row acceptance remain open. |
| 14, 16–20 | Bethesda candidate [`be66f39f`](../BethesdaMultitool/TestOutput/adoption-bmt-dialogue-lines-20261210/foundation-lines-maps-tactics-replay.json) adds the exact Lines replay to canonical Maps and Fallout Tactics at `2d8aee6bc`, using Shared `56ede4a5`. | The earlier [Maps and Lines replay `ac5ba3af`](../BethesdaMultitool/TestOutput/adoption-bmt-dialogue-lines-20261210/foundation-lines-current-maps-replay.json) preserved both inputs in its two overlapping files. Adoption independently checked the bindings and lifetime paths. The current candidate preserves those exact Lines and Maps changes plus all 23 Tactics paths. | The first build invocation retained the tests-only restore default. The corrected [locked Full Windows build](../BethesdaMultitool/TestOutput/adoption-bmt-dialogue-lines-20261210/foundation-lines-maps-tactics-full-locked-windows.log) passed with zero errors. Repeat the narrow Maps rail and native Lines search, order, original script and links. The separate exact [Sandbox run on `f0ae5353`](../BethesdaMultitool/TestOutput/adoption-bmt-dialogue-lines-20261210/RESULT.md) preserved Fargoth’s Story and source orders, the Hrisskar Records link and the original Journal and Choice script. It bound the original loose Hello voice, prepared one waveform channel, played through one second and exited normally. Audibility and lip-sync remain due. |
| 3, 14, 16, 18–20 | The [exact Bethesda `be66f39f` Sandbox check](../BethesdaMultitool/TestOutput/adoption-bmt-dialogue-lines-20261210/RESULT.md) covered original New Vegas Maps and Morrowind Lines on Shared `56ede4a5`. | Foundation matched both launches to the [same package and four payload hashes](TestOutput/foundation-codex-20261210/bmt-be66-maps-and-lines-guest-verification.json). The four sidebar controls worked at 960 × 1025 and 96 DPI. Fargoth retained ten responses, both sort headers and the authored script. | Verify the PC badge with the original executable-backed installation layout. The loose ESM run showed the game title. Result-script placement, the Records link destination, the full display matrix, combined Tactics and owner listening remain open. |
| 14, 16–20 | [Current-base Bethesda replay](TestOutput/foundation-codex-20261210/bmt-lines-maps-tactics-current-main-replay.json) `30a8ac2e3` follows canonical `ffc8fbeb0` on Shared `56ede4a5`. | The replay retains the current Records groups and scene output paths, all four Dialogue implementation blobs, all 23 Tactics paths and both sets of localization edits. | The documented original-game Sandbox proof applies to the earlier complete package. Build and spot-check the new pin before landing. |
| 3, 16–20 | [Bethesda Lines readability candidate](TestOutput/foundation-codex-20261210/bmt-dialogue-lines-readable-details.json) `495449ce` on Shared `56ede4a5` follows the current-base replay `30a8ac2e3`. | The Line column has a 160-DIP minimum. Selection puts the wrapped response and its authored copyable result script above general details. The ordinary sort and Records speaker link remain available. Both changed files passed C# syntax checks. | The original executable-backed New Vegas fixture matches the prior guest master. Verify the badge with that fixture, then check selected text, script visibility and the Records link destination on the exact new build. The narrow and full display matrix remains open. |
| 4, 17–20 | AWE may stage its Data Dialogue adapter with Shared workspace candidate `7e1c24ac` replayed onto the current Shared line, which includes SH-4 Core and Story Order. | The workspace and the current Shared tree merge cleanly. | The app adapter and presenter remain isolated for native review of the table, result scripts and available links. |
| 3, 7 | Shared Reports [landed at `194174423`](../OTWINRe/TestOutput/adoption-otv-reports-20261210/foundation-shared-reports-landing.json), preserving all four code and test files from `994a6f7c` and its eleven resource keys. Reports adds searchable text and bounded preview storage. | [Oregon Trail `4a97b8b6` native qualification](../OTWINRe/TestOutput/adoption-otv-reports-20261210/RESULT.md) showed 943 original Win32 assets and 521 Find matches. Foundation matched both CSV hashes, 943 rows and 29 groups. Source replacement cleared the preview and showed only nine Jimmy Neutron assets. | The [combined app landed at `cc0f103f`](../OTWINRe/TestOutput/adoption-otv-reports-20261210/foundation-combined-canonical-landing.json). Its [locked Windows build](../OTWINRe/TestOutput/adoption-otv-reports-20261210/foundation-maps-reports-locked-windows.log) and exact [native repeat](../OTWINRe/TestOutput/adoption-otv-reports-20261210/RESULT.md#combined-maps-and-reports-replay) passed. Foundation matched both CSV hashes, confirmed the Guide Book link to page 14 of 73 and checked the replacement query. The full and snapped display matrix and collapsed Guide Book group search remain open. |
| 17 | Bethesda Transcriber landed at `ec8c7165` on Shared `010a88c0`. The [landing](../BethesdaMultitool/TestOutput/adoption-transcriber-battlespire-20261210/canonical-landing.log) verified all 19 source blobs against the qualified `b58c021bf` and preserved the two inherited edits. | The [exact `b58c021bf` qualification](../BethesdaMultitool/TestOutput/adoption-transcriber-battlespire-20261210/RESULT.md) records the Windows Development build and 42 passes with zero skips. The native app loaded four original voice files, rejected a four-byte file using a published model name, left settings absent and exited normally. | The [verified base.en test fixture](../BethesdaMultitool/TestOutput/adoption-transcriber-battlespire-20261210/verified-model/verified.json) matches the implemented size and SHA-256. Native transcription with that model, game-specific voice bindings and export acceptance remain open. |
| 19 | BMT `80edf3ddd` on Shared `010a88c0` passed all 17 [original Skyrim and Special Edition speech checks](TestOutput/foundation-codex-20261210/row19-skyrim-current/row19-retail.xml), including Special Edition Addvar’s six authored facial carriers and seek/reset. | The verified Windows artifact rendered the same Special Edition actor and original FUZ at 0 and 0.85 seconds. The [native receipt](TestOutput/foundation-codex-20261210/row19-skyrim-current/sse-native-comparison.json) records matching source identity, changed morph weights and 16,219 changed RGBA pixels at 384 x 384. | Audible playback, native playback transport, INI/head transforms and animation parity remain open. |
| 17, 23 | The exact `ec8c71654` Transcriber package reached the verified base.en model loader in a clean Windows Sandbox. | Whisper could not load. The [native import census](../BethesdaMultitool/TestOutput/adoption-transcriber-battlespire-20261210/positive-native/whisper-x64-imports.log) includes `MSVCP140.dll`, `VCRUNTIME140.dll`, `VCRUNTIME140_1.dll` and `VCOMP140.dll`. None were present in the tested package or guest System32. | The [private comparison](../BethesdaMultitool/TestOutput/adoption-transcriber-battlespire-20261210/positive-native/RESULT.md) made Whisper ready using four signed app-local VC DLLs. It then found that original Ogg voice `0014C473` reached the WAVE reader unchanged. Candidate `6ae3f20de` uses the existing bounded Vorbis decoder in the single and batch paths. The decoder invokes FFmpeg, and the [Sandbox fixture receipt](../BethesdaMultitool/TestOutput/adoption-transcriber-battlespire-20261210/positive-native/ffmpeg-host-identity.json) identifies the test copy. The Transcriber prerequisites need to cover original PC Ogg voices as well as Xbox 360 XMA. The [exact corrected Windows Development build](../BethesdaMultitool/TestOutput/adoption-transcriber-battlespire-20261210/positive-native/windows-build-ogg-summary.json) passed. The two production extraction paths generated identical 224,282-byte PCM WAVE data and the [host transcription receipt](../BethesdaMultitool/TestOutput/adoption-transcriber-battlespire-20261210/positive-native/headless-original-whisper.json) records the original voice and verified model. The [corrected Sandbox run](../BethesdaMultitool/TestOutput/adoption-transcriber-battlespire-20261210/positive-native/RESULT.md) matched the host binaries, restored the 73-character transcript and the selected model on relaunch, and exported one private CSV row with the model name, size and SHA-256. Foundation rechecked the pulled CSV bytes and [landed the exact service blob at `02b496122`](../BethesdaMultitool/TestOutput/adoption-transcriber-battlespire-20261210/positive-native/foundation-canonical-ogg-landing.json). BMT `cfb5ad60f` documents FFmpeg for original Ogg and XMA and the Microsoft x64 VC prerequisite. The native proof used four app-local VC DLLs and a process-only FFmpeg path. The Windows build of the landing and a clean delivery test using the documented prerequisites remain open. |
| 17, 23 | Bethesda landed canonical Ogg voice decoding at `02b496122` on Shared `010a88c0`. [Windows Development Full](../BethesdaMultitool/TestOutput/adoption-transcriber-battlespire-20261210/positive-native/foundation-canonical-ogg-windows-full-target.log) built the exact landing with zero errors. | [Native Windows Sandbox](../BethesdaMultitool/TestOutput/adoption-transcriber-battlespire-20261210/positive-native/ogg-native-transcribed.png) transcribed original New Vegas form `0014C473`, retained the transcript and model after relaunch and [exported one private CSV row](../BethesdaMultitool/TestOutput/adoption-transcriber-battlespire-20261210/positive-native/ogg-native-export-verified.json) with model identity and no absolute path. This native candidate used the signed VC runtime and FFmpeg. | A clean release-environment check with documented prerequisites remains open. |
| 20 | The [qualified DialogueViews candidate](../BethesdaMultitool/TestOutput/adoption-dialogueviews-20261210/RESULT.md) `075ad7c8` uses Shared `010a88c0`. | The native original Hestra’s Nest sidecars preserved history on an absent reference, opened the exact topic for a valid reference and restored diagram scale and position on Back. All seven authored widths survived; Forward reopened the topic. Both retail masters resolved 118 present references and rejected 55 absent ones. | The [isolated Bethesda replay](../BethesdaMultitool/TestOutput/adoption-dialogueviews-20261210/foundation-integration/source-equivalence.log) `38a32ae59` above `755aa8248` preserves all nine candidate blobs. SDK 10.0.401 locked restore passed and the [combined focused suite](../BethesdaMultitool/TestOutput/adoption-dialogueviews-20261210/foundation-integration/focused-tests.log) passed 262 with 19 optional retail skips. Canonical Bethesda [fast-forwarded to `38a32ae59`](../BethesdaMultitool/TestOutput/adoption-dialogueviews-20261210/foundation-integration/canonical-landing.json) with all nine qualified blobs and both local files preserved. The [combined Windows Development build](../BethesdaMultitool/TestOutput/adoption-dialogueviews-20261210/foundation-integration/windows-development.log) passed with zero errors at `38a32ae59`. The owner verdict remains open. |
| 21, 22 | Captured Windows Development warning baselines for the exact landed [AWE](TestOutput/foundation-codex-20261210/s2-development-warnings/awe.json), [Oregon Trail](TestOutput/foundation-codex-20261210/s2-development-warnings/otv.json), [Bethesda](TestOutput/foundation-codex-20261210/s2-development-warnings/bmt.json) and [Neversoft](TestOutput/foundation-codex-20261210/s2-development-warnings/nmt.json) builds. | Counts match all four build summaries: AWE 6,087, Oregon Trail 516, Bethesda 9,018 and Neversoft 3,106. The receipts retain rule totals, source sites and project scope. Shared corrects the misplaced Hex toolbar parameter documentation and adds the missing application-texture parameter documentation. The [source check](TestOutput/foundation-codex-20261210/s2-development-warnings/shared-docs-verification.json) verified the names and unchanged executable source. | Counts reflect the inputs of each recorded build. Current coordinated Full diagnostics and remaining lifetime reviews are open. |
| 22–23 | The [literal dependency graph](TestOutput/foundation-codex-20261210/release-dependency-graph.json) maps 86 projects and 123 resolved references across the five development trees, plus one conditional metadata edit. The [locked dependency inventory](TestOutput/foundation-codex-20261210/release-locked-dependency-inventory.json) covers 52 lockfiles and 101 package versions, with 26 declarations to review. | At the landed S2 revisions, the [refreshed literal graph](TestOutput/foundation-codex-20261210/s2-qualified-dependency-graph.json) and [locked dependency inventory](TestOutput/foundation-codex-20261210/s2-qualified-locked-dependencies.json) reproduce those totals. The package-version set is identical. | Compare notices, provenance and source/relink materials against each assembled release folder. |
| 22–23 | The [current canonical dependency graph](TestOutput/foundation-codex-20261210/current-canonical-dependency-graph.json) inventories checked-in projects and each app's actual Shared and DDXConv pins. | The 86 projects, 123 resolved literal references and import declarations match the S2 graph. Four project files changed in content relative to the exact frozen commits. The historical working graph used Bethesda's older `705dddd3` app project text, before the dedicated ImageSharp license copy item. The frozen and current app project sources both include that item. | Evaluate the remaining transitive and host-specific edges in the coordinated build, measure dependency costs, and verify the license file in each Bethesda release folder. |
| 22–23 | SDK 10.0.401 [evaluated direct project and package references](TestOutput/foundation-codex-20261210/s2-release-010a88c0/evaluated-app-references.json) in 14 framework and runtime configurations on the four exact S2 app commits, each on Shared `010a88c0`. | All four brought in Shared WinUI and Windows App SDK in the GUI configuration. AWE, Bethesda and Neversoft also referenced Shared Direct3D12 directly. The portable configurations had neither direct WinUI nor Windows App SDK. Bethesda evaluated one ImageSharp notice at the same publish path in all three configurations. Two earlier Bethesda benchmark outputs matched the frozen source notice byte for byte. | Evaluation ran on Windows without restore, build or publish. The S2 delivery folder contains only rehearsal reports. Collect actual publish outputs, Linux host evidence, resolved package and publish assets, and measured costs. |
| 22 | SDK 10.0.401 produced [evaluated transitive project graphs](TestOutput/foundation-codex-20261210/s2-release-010a88c0/evaluated-project-graph.json) for all 14 frozen S2 framework and runtime configurations on Windows. The [nine Release graph evaluations](TestOutput/foundation-codex-20261210/s2-release-010a88c0/windows-publish-project-graph.json) use the current Windows rehearsal properties, including the Bethesda transcriber. | Unique GUI and CLI project counts are 9/6 for AWE, 11/9 for Bethesda, 9/6 for Neversoft and 6/5 for Oregon Trail. None of the CLI graphs contains a Windows target or Windows App SDK package item. Bethesda CLI includes the portable shader project with Vortice references. | The transcriber static graph contains both evaluated Bethesda frameworks plus the outer multitargeting node. Actual publish selection, resolved assets, Linux host execution and measured dependency costs still require the coordinated run. |
| 23 | The [locked metadata exception audit](TestOutput/foundation-codex-20261210/package-metadata-exceptions.json) traced four unavailable declarations to the two Shared package-validation fixtures. Both SDK BuildTools versions had no runtime assets in their packages and no runtime entries in the inspected Development outputs. | Five Windows Development dependency reports cover the four apps. Only Neversoft listed Pfim 0.11.2. Its deployed DLL matched the locked package and its adjacent notice matched the release source at NMT `ce2eebfa`. | Repeat the inventory against the assembled Windows and Linux release folders and verify the required notice, source and relink materials. |
| 23 | The [declared file-license audit](TestOutput/foundation-codex-20261210/package-declared-file-licenses.json) verified all 19 package-declared files by SHA-256 and traced copies by hash through five Windows Development outputs. | BMT's MeltySynth entry already requires the original package text during publish. The BMT Windows outputs carry ImageSharp 3.1.12 without a matching standalone text. The portable dependency manifest also carries ImageSharp. AWE and NMT have the byte-exact license. | Bethesda landed the exact package text at `c4e14096`. The [SDK 10.0.401 locked restore and publish item checks](../BethesdaMultitool/TestOutput/row23-imagesharp-license-20261210/verification.json) resolve one standalone file for each Windows and Linux publish. Its bytes also match in the [refreshed BMT source archive](TestOutput/foundation-codex-20261210/s2-source-archive-verification/bmt-c4e14096/verified.json). Verify the files and runtime identities in the assembled release folders. |
| 23 | Shared `8a6d3574` adds the exact locked Community Toolkit license and third-party notice bytes to WinUI output, publish and pack items. | The [four-app Development audit](TestOutput/foundation-codex-20261210/winui-toolkit-output-notice-audit.json) verified the three runtime assemblies and absence of byte-matching package texts or a DeferredEvents notice. The [build target](TestOutput/foundation-codex-20261210/winui-toolkit-GetCopyToOutputDirectoryItems.json) and [publish target](TestOutput/foundation-codex-20261210/winui-toolkit-GetCopyToPublishDirectoryItems.json) schedule the four notice files on Shared. | The pin is included in Neversoft P4 `d4b0d3ce` and staged D3 `aaba5d48` through Shared `94935ae4`. Their [Windows build outputs](TestOutput/foundation-codex-20261210/nmt-current-winui-toolkit-notices.json) contain all three runtime assemblies and all four exact notice files. The frozen S2 source pin predates this change. Publish verification and adoption in the other consumers remain due. |
| 2, 24 | Shared `8de7f2116` recognizes both the current three-slot build pool and older receipts. [Rehearsal tests](TestOutput/foundation-codex-20261210/rehearsal-three-slot-retry.log) passed 122 with one skip. [Build coordination tests](TestOutput/foundation-codex-20261210/rehearsal-build-slot-retry.log) passed all 47. | Foundation selected `010a88c0d` as the common S2 qualification base. The [58-link plan](TestOutput/foundation-codex-20261210/s2-common-010a88c0-plan.log) resolves Windows GUI and CLI, Ubuntu Linux CLI and delivery links using the [verified 24-input Magick.NET relink inventory](TestOutput/foundation-codex-20261210/s2-relink-materials.log). | Verify the material bindings against the exact published binaries. |
| 2, 9, 24 | Foundation fast-forwarded the four canonical branches to AWE `10b075b695`, NMT `ce2eebfa3`, BMT `594d9c5e4` and Oregon Trail `77f83bf05`, all pinning Shared `010a88c0d`. The [landing log](TestOutput/foundation-codex-20261210/s2-canonical-pin-landing.log) verifies each app HEAD, checked-out submodule and preservation of unrelated edits. All four [AWE](TestOutput/foundation-codex-20261210/s2-awe-locked-restore.log), [NMT](TestOutput/foundation-codex-20261210/s2-nmt-locked-restore.log), [BMT](TestOutput/foundation-codex-20261210/s2-bmt-full-locked-restore.log) and [Oregon Trail](TestOutput/foundation-codex-20261210/s2-otv-locked-restore.log) app locked restores passed under SDK `10.0.401`. | The [consumer receipts](../BethesdaMultitool/TestOutput/adoption-s2-010a88c0/RESULT.md) record Windows Development builds, 4,522 AWE, 40,798 BMT and 743 Oregon Trail suite passes, native waveform reopen and playback, retained pane selection and byte-identical export, and matching New Vegas capture files. The [Neversoft receipt](../NeversoftMultitool/TestOutput/neversoft-codex-20261210/milestone-evidence.md#s2--waveform-api-migration-row-9-m22-tb5) records two Development builds, 420 focused and 211 retail passes, native waveform seek and playback, matched legacy stills and 91 matching WAVs on Windows and Ubuntu WSL. | The [canonical preflight attempt](TestOutput/foundation-codex-20261210/s2-common-010a88c0/rehearsal-result.md) was held by other builds. The [isolated release inputs](TestOutput/foundation-codex-20261210/s2-release-010a88c0/observations.json) confirm clean detached worktrees at the four landed revisions and SDK `10.0.401` throughout. The [first isolated attempt](TestOutput/foundation-codex-20261210/s2-release-010a88c0/links/preflight/a1/console.log) retried for 12 minutes while SDK and compiler processes held admission. The [retry after Layouts](TestOutput/foundation-codex-20261210/s2-release-010a88c0/rehearsal-result.md) recorded clean canonical inputs and was held by BethesdaMultitool, dotnet and VBCSCompiler before preflight. The Windows GUI/CLI and Linux CLI release outputs and listening acceptance remain due. |
| 2, 24 | Shared `d561ce519` records the configured SDK and source archive separately from extraction and build outcomes. All 79 rehearsal driver tests passed. | Independent source-only archives at the original S2 checkpoint verified the pinned revisions, the whole tar hashes and every declared file in [AWE](TestOutput/foundation-codex-20261210/s2-source-archive-verification/awe/verified.json), [Oregon Trail](TestOutput/foundation-codex-20261210/s2-source-archive-verification/otv/verified.json), [Neversoft](TestOutput/foundation-codex-20261210/s2-source-archive-verification/nmt/verified.json) and [Bethesda](TestOutput/foundation-codex-20261210/s2-source-archive-verification/bmt/verified.json). The refreshed [Bethesda archive](TestOutput/foundation-codex-20261210/s2-source-archive-verification/bmt-layouts/verified.json) at canonical Layouts commit `8fef9b2d` verified all 18,217 declared files. The refreshed [Oregon Trail archive](TestOutput/foundation-codex-20261210/s2-source-archive-verification/otv-help/verified.json) at canonical F1 commit `d87c8286` verified all 7,686 declared files. The updated archive receipts for [AWE F1](TestOutput/foundation-codex-20261210/s2-source-archive-verification/awe-4c88e6ca/verified.json) and [Bethesda after Battlespire](TestOutput/foundation-codex-20261210/s2-source-archive-verification/bmt-d7e4dcf3/verified.json) verified 8,164 and 18,217 declared files respectively. | The Windows and Ubuntu Linux builds, publish and smoke links still require release admission. |
| 2, 24 | Shared `6ac97a2f4` accepts Git's CRLF checkout of the committed NMT SDK selector. The archive still verifies every file against its Git blob. The [rehearsal tests](TestOutput/foundation-codex-20261210/s2-release-read-only-audit/windows-crlf-tests.log) passed 123 with one skip, including refusal of a changed SDK version. | An independent [preflight audit](TestOutput/foundation-codex-20261210/s2-release-read-only-audit/preflight.json) checked the four isolated S2 inputs and matched 15 wrapper dry runs. [Windows source verification](TestOutput/foundation-codex-20261210/s2-release-read-only-audit/nmt-windows-source-crlf-retry/windows-source.json) verified all 8,826 NMT and Shared files. The [four source-build dry runs](TestOutput/foundation-codex-20261210/s2-release-read-only-audit/nmt-windows-source-crlf-retry/dry-runs.json) matched as well. | The isolated rehearsal uses the matching tool revision `c2583552`. Official resource admission, Windows and Linux builds, published output and smoke checks remain due. |
| 2, 24 | The [common S2 release rehearsal](TestOutput/foundation-codex-20261210/s2-release-010a88c0/rehearsal-result.md) ended its admission window at 17:56 CST with all 58 links pending. | Active SDK and compiler processes prevented preflight. The run produced no release packages. Separate package and native evidence continues to count only for its own revisions. | Resume the guarded rehearsal during a free build window. The owner will be playing from 18:30 CST, with limited RAM and host UI unavailable outside the existing Sandbox. |
| 2, 22, 24 | [Four-product source checkpoint](TestOutput/foundation-codex-20261210/four-app-common-source-checkpoint.json) stages one Shared `a1832dab` pin for AWE `6af19e0e`, Bethesda `ad91187f`, Neversoft `ec7b9938`, Oregon Trail `9900c10c`. | On each app, the Shared gitlink is the only change from its prepared replay. All 23 new or changed Shared C# paths passed syntax parsing. Shared declaration changes from the input pins are confined to test projects. The [nine-path Neversoft overlay](TestOutput/foundation-codex-20261210/four-app-common-source-nmt-overlay.json) replays to all the same file hashes at the common pin. | Qualify the four exact app builds, native journeys and coordinated platform deliveries. Existing native and release receipts remain scoped to their recorded pins. |
| 2, 22, 24 | [Detached worktrees and release plan](TestOutput/foundation-codex-20261210/four-app-common-release-inputs.json) hold the frozen common Shared pin in five clean source trees. | The release driver reported zero input findings and composed 58 steps. All 15 [direct runner dry runs](TestOutput/foundation-codex-20261210/four-app-common-runner-dry-runs.json) matched. Four Neversoft runner checks wait for archive extraction. | No build or publish link has started. This frozen rehearsal baseline remains available as a source comparison. |
| 2, 21–24 | The owner requested qualified GitHub source commits with pending worktrees and patches merged, successful builds and launches, and passing tests. [Inventory](TestOutput/foundation-codex-20261210/github-pending-worktree-inventory.json) · [Integration branches](TestOutput/foundation-codex-20261210/github-qualification-integration.json) | Scanned 172 worktrees and recorded 23 with local edits. Created separate qualification branches in all five repositories and merged AWE cabinet Dialogue, Bethesda's authored PSP lens and start tilt, and Neversoft C3 visibility into the respective app branches. AWE and Oregon Trail now have their requested GitHub origins. | Resolve the remaining pending, equivalent and superseded work, then qualify the exact merged commits before pushing source to GitHub. |
| 2, 24 | The [refreshed rehearsal inputs](TestOutput/foundation-codex-20261210/s2-release-inputs-refresh-1232.log) are AWE `63714ac8`, Oregon Trail `80066ff2`, Bethesda `c4e14096` and the previously frozen Neversoft `ce2eebfa`, all on Shared `010a88c0`. | SDK 10.0.401 and all 19 wrapper dry runs passed the [independent preflight audit](TestOutput/foundation-codex-20261210/s2-release-latest-read-only-audit/audit.log). The refreshed Linux source archives verify every file for [AWE, 8,164](TestOutput/foundation-codex-20261210/s2-source-archive-verification/awe-63714ac8/verified.json), [Oregon Trail, 7,690](TestOutput/foundation-codex-20261210/s2-source-archive-verification/otv-80066ff2/verified.json) and [Bethesda, 18,218](TestOutput/foundation-codex-20261210/s2-source-archive-verification/bmt-c4e14096/verified.json). | Separately, the exact canonical [Neversoft `dfe4519d` source archive](TestOutput/foundation-codex-20261210/s2-source-archive-verification/nmt-dfe4519d/verified.json) verified all 8,836 files and the [Bethesda `755aa8248` archive](TestOutput/foundation-codex-20261210/s2-source-archive-verification/bmt-755aa824/verified.json) verified all 18,224. Both use `010a88c0`. The later [Bethesda checkpoint `b4bb7f103`](TestOutput/foundation-codex-20261210/s2-source-archive-verification/bmt-b4bb7f10/verified.json) verified all 18,227 source archive members on that same pin. Official resource admission, Windows and Linux builds, published output and smoke checks remain due. |
| 2, 21 | Shared `038188b4` selects the existing compiler server's own SDK host for checkout-leased retirement. The [initial AWE restore](TestOutput/foundation-codex-20261210/awe-f1-locked-restore.log) selected SDK `10.0.401` and reached a server client from `10.0.404` that required a newer runtime. | All 48 coordination tests passed. The [Windows host witness](TestOutput/foundation-codex-20261210/compiler-host-switch-verification.log) resolved and ran the old client's own host on a fresh pipe. The exact AWE restore also passed through the existing isolated build mode. | Adoption at a subsequent common pin and full release rehearsal remain open. |

November11 owner clarification: all consumers must converge on the latest canonical
Shared implementation. Consumer-specific backport lines are temporary migration
history, not a supported long-term version split. Foundation integrates one exact
canonical checkpoint across the applications with affected checks; after stability
and complete adoption, a versioned NuGet package replaces Git-submodule delivery.
Package creation/publication remains a separately authorized operation.

Actual dates below record the new closure work, not invented historical start
dates. `Inherited` means implementation predates this schedule and its exact start
has not been reconstructed. A dash means no closure date yet.

| # / requirement | Owner | Implementation / integration / acceptance | Remaining action and acceptance criterion | Planned target / latest | Actual start / finish | Blocker or risk |
| --- | --- | --- | --- | --- | --- | --- |
| 1. M1 source reconciliation (M0.1-0.3, M1.4) | F | Implemented / Reconciled / Accepted Oct 24 | Migration-owned checkpoints and deliberate consumer pins recorded; all original IDs/TB1-6 have a disposition. NMT original-oracle repair passes 28 cases with 47 inherited files restored byte-exact; remaining 204 entries are explicitly preserve-only or unrelated. Existing preservation/CLI/source-lifetime baselines retain their recorded scope. | Oct 25 / Oct 26 | Oct 23 / Oct 24 | Closed; later source changes require affected regression checks, not wholesale reopening |
| 2. M2 reproducible integration (M3.1-3.4, R1) | F | Implemented / Partial / Named | Current recursive locked Windows/Linux source builds and Windows publishes from recorded inputs, with no sibling dependency. Preserve CLI defaults, schemas and exit behavior. | Oct 26 / Oct 28 | Inherited / - | The four canonical apps now share `010a88c0` and passed locked restore under SDK `10.0.401`. See [December 10 integration evidence](#december-10-integration-evidence) for app builds and the open release rehearsal. Earlier receipt: NMT94436573/pin537a4edf retains same-source Windows/Linux publication, actual source-build, published CLI and original-image acceptance. BMTd9fe6727b/pin7cd2f98c retains October28 Full Windows publication and same-source Linux host/source/published-CLI acceptance (432.02s compile, peakRSS1545600KiB). Existing2GiB WSL/settings were preserved; earlier OOM/paging attempts remain historical evidence. Later feature changes need affected final platform qualification. Shell/GUI and full Linux diagnostics remain open.  November13 BMTd0c543519/7da61ac2a qualify invalid-option failure codes and Arena outer-install CLI routing after two Full builds,210focused cases and8real-install invocations; catalog5603entries matches byte-for-byte. Per-item failure policy and current Linux qualification remain open.  November13 BMT2b7a48144 closes the two demonstrated CLI defects: render npc without --glb propagates handled prerequisite/null-ESM-load failure as exit1; existing unsupported folders receive a localized directory-specific message. All66 affected synthetic cases pass with0skips (5.773s); locked Full portable719.627s/15097warnings/0errors and Windows628.612s/7577warnings/0errors pass. Exactsource/obj/bin identities match,0MSB3026; three inherited files preserved. Ten owned source/test/resource/documentation/review paths committed. One new XML summary warning is recorded with a staged comment-only correction for the next coherent batch; existing diagnostic debt remains. Earlier d0c543519 acceptance retains its original scope; no-match and completed-batch policies are unchanged. Current Linux source/published-CLI and full application acceptance remain open. November15 NMT9bdf3624/Shared61eaa714 passes actual Linux Fast source compilation and63focused cases/CLIhelp on the unchanged2GiBguest. Complete lockedgraph/source identities match. The subsequent selected Full cross-publish, actual Linux CLI/export, notices/source access and modified-MDEC rebuild checks pass. The original-requirement audit in db860d08 removes a duplicate Linux-hosted Full analyzer run as a separate gate for this selection; diagnostic remediation and final platform/application acceptance remain open. December 4 revision audit links the verified Windows and Linux results by product and keeps row 2 open. [Current rehearsal evidence](TestOutput/foundation-aux/takeover-20261203/row2-link-evidence/RESULT.md) |
| 3. M2 shell/settings/localization (M1.1, M4.1-4.2) | F | Partial / Partial / Named | Accept source/history/load-order, pickers, window isolation, keyboard, themes, DPI and pseudo-localized layout; finish applicable en-US extraction and invariant machine output. | Oct 26 / Oct 28 | Inherited / - | AWE narrow texture preview accepted at717px on a9955e9; published loaded-source isolation accepted October26, scoped keyboard/live-localization checks retained at013b4a6; actual higher-DPI pass for all4 remains open (both monitors are100%; owner prohibits settings changes); NMT QB/TRG runtime captions accepted at1b854061 and recursive-unpack captions atbc0162b0 (19 cases, portable/Windows builds); 97-file CLI runtime-message batch is accepted at7427fecb (479resources,134distinct affected cases, Windows build); remaining shell acceptance stays open; BMT plain Actors startup accepted at07d6d2975. Dependency dialog accepted atf7f03d41d. Accepted scoped shell journeys remain credited. November13 native layout repair is compiled at326aa978e/f838df40; actual GUI/DPI acceptance remains open. |
| 4. M3 AWE common journeys (M3.1, M3.5, TB6) | F | Implemented / Integrated / Accepted Oct 25 | Supported common journey accepted at647b0d1: browsing, checked partial conversion, source replacement, nested-OMT selector/picker cancellation, independent Recovery/setup inputs, actual preview/export and setup apply/restore, active cancellation and shutdown. Retain accepted portable contracts. | Oct 28 / Oct 31 | Inherited / Oct 25 | Closed named application journey; separate M2 shell, M4 fidelity and M6 quality/platform rows remain open |
| 5. M3 NMT common journeys (M3.2, M3.5, TB6) | F | Implemented / Integrated / Named | October26 accepts original Archive extraction, palette/filtered checked texture export, scripts, Unpack partial success, separate inputs, pixel-exact checked bitmap export/manual width, stereo paused seek/resume, export source replacement and active-work shutdown. Hash first-accept/export/queue completion and retryable video cancellation are repaired and GUI-qualified at bd095575. Native 48kHz VID startup/seek/replacement and replay are accepted at ba60bcf3. Audio conversion shutdown retry at7cca6bb2 now passes all6 actual-controller cases within the retained15-observation native probe (October29 result18de5a41), with normal exit and lease release. Current7a3d76eb/pin3aa8ca99 is preserved; its newer integrated payload remains unqualified by that retained-probe run. Finish current integrated acceptance and audio/video sync/listening. | Oct 28 / Oct 31 | Oct 23 / - | Remaining named GUI cases; inherited test inputs |
| 6. M3 BMT common journeys (M1.1, M3.5, TB6; G-BMT-MATRIX) | F | Partial / Integrated / Named | Accept Data/Records, Assets/Maps transitions, retained checks/selection, actual exports, replacement/shutdown and independent recovery. Preserve saves, reports, load order and cross-record navigation. The historical FM-versus-GM volume explanation was accepted Oct 21; do not reopen it as an unexplained defect. | Oct 28 / Oct 31 | Inherited / - | Current application acceptance, including matched-source music export/listening. November13 hidden-Raw load deferral is committed at7212c7928 after the affected Windows build; BA2 browser/viewer reader reuse follows at0566089ae after54focused cases and portable/Windows builds. Hidden Assets tree/gallery preparation is also deferred atbf0429562 after24existing source-wiring cases and the corrected Windows build (0emitted warnings/0errors255.75s, unchanged references reused). Requested 3D startup worldspace routing is corrected at029c03c3c and passes its Windows/profiler build. Hidden ESM Raw row/filter projection is deferred until Raw or extraction demand atd3eeea031 after one Windows/profiler build (292.95s,3existing WIN2D0001 warnings,0errors); exact-opening/reset/disposal/retry contracts are source-reviewed. Actual GUI lifecycle and matched startup timing remain open; logical enumeration/check-index is still eager. |
| 7. M3 OTV common journeys (M3.3-3.5, TB6) | F | Implemented / Integrated / Accepted Oct 25 | Supported common workflow journey accepted: hidden/category/recursive selection, export, partial success, DLS/SF2 selection and conversion, cancellation, source replacement, grouped language output, accessibility and active-work shutdown. Retain accepted portable contracts. No unsupported destinations. | Oct 28 / Oct 31 | Inherited / Oct 25 | Closed named application journey; separate higher-DPI, listening, quality and final platform rows remain open |
| 8. M3 browsers/thumbnails (M1.3, TB1-3) | F | Partial / Partial / Named | Per supported browser, accept modes/search, focus/scroll/check retention, complete accessible metadata, artwork/poster identity and invalidation, bounded workers and the October27 owner cache policy: default512MiB, configurable0/off..16GiB in16MiB steps, stop disk writes at the limit, clear and cross-process Off invalidation. | Oct 28 / Oct 31 | Inherited / - | BMT named-NIF previews atbc2b46cbf and native isometric model tiles at4d59fcebc are accepted for original Fallout3 barrel/Vertibird assets, reload and shutdown. Static inline NIF disk reuse/content invalidation is accepted at1d2af62bd with32focused cases and a real GUI restart. Native named-NIF CLI capture is accepted at48d99367b with24cases and an original transparent512px barrel render. Companion-dependent initial-pose identity is implemented at7983d86bc with43passing cases and an original512px bear CLI capture; actual original bear/black-bear companion-model GUI warm reuse and normal shutdown accepted October27 (cold18596/fresh36116, two verified96px disk hits). Matching original-source KF selection, playback, paused seek and replacement are accepted at79db4e8e4 with51affected cases and original bear GUI/CLI. Generated textures, unsupported multiplicative transparent blends, animated posters and remaining families stay open. NMTafedc6d5 adds original Apocalypse pickup-bank native thumbnail/cache/replacement acceptance after217focused cases and Full builds; broader families/GUI remain open. Shared8233e511 and BMT4a1bfc90e implement the configurable cache/Off/clear policy; AWEc37d4e77/NMT7a3d76eb/OTVb9d33898 adopt it through exact stable pins and affected locked Windows builds. Shared197cases plus all8process scenarios (including actual512MiB default) and BMT262combined cases pass. Interactive settings/cache acceptance remains open. Other cross-consumer acceptance remains; do not rerun unchanged accepted paths |
| 9. M3 media correctness (M2.2, TB5, G-CUSTOM-VIDEO) | F | Partial / Integrated / Named | Timestamped custom-video playback already uses Shared's native clock; do not reopen the old timer migration. Verify named tracks, readiness/timestamps, seek/sync/listening, waveform interaction, retirement and remaining whole-payload buffering. Credit the accepted BMT FM-versus-GM explanation and existing GM calibration; qualify current exports against the matching arrangement/device. BMT FM playback/export is committed at3c64ae032 with183 passing cases, Full portable/Windows builds and an original83.34s application export; native/listening acceptance remains. Windows first; unsupported-codec refusal can fall back, I/O/malformed failures stay distinct. | Oct 28 / Oct 31 | Inherited / - | Listening/real-codec cases; duplicate native seek bar fixed in Sharedafd1f5d0/stable389f3e4c and BMT540a5109;33 native probe checks and actual Addvar centered seek/Stop/shutdown pass; AWEfd21080/NMTf9956a5f/OTVa700533 adopt identical controls with locked Windows builds and deployed-output equality; their GUI acceptance and FM native playback/listening remain open independently of the resolved volume report November 14 NMT b4e21d27 qualifies ordinary SFD generated-stage cleanup/retry with 96 focused passes (14 new), Full portable/Windows builds and exact binary/source checks; locked MP4/OMA stages retain their result and retry owner. Actual GUI/media and remaining row acceptance stay open. |
| 10. M3 operations/recovery (M1.2, M2.5-2.6, M3.5) | F | Partial / Integrated / Named | Close exact-original/ordering/partial/cancel parity, checked DDX conversion, DMP reconstruction/carving and named repacker/BSA oracle gates. Accept independent inputs and optional-packing terminal behavior without changing CLI contracts. | Oct 28 / Oct 31 | Inherited / - | Historical silent-drop and false-success fixes stay credited; October16 menus-nodonor/ESP/BSA-misc comparisons and54controls remain accepted. November13 the original X360 video-only output matches2files/353321853bytes, and current ESM-only output matches2files/252297303bytes exactly against the frozen oracle. These are output comparisons, not P91 producer-protocol or playback acceptance. The real CLI missing-source exit0 defect and literal bracket-path reporting failure are corrected: final Fast portable build and63focused cases pass, actual missing-source process exits1 without output. Combined Full Windows passes November13 in1550.683s/7560warnings/0errors with matching DLL/PDB copies; scoped CLI correction committed at BMT f77f846c. The warning debt remains open. The malformed historical donor menus/s.txt lacks its zlib Adler32 trailer; strict refusal is retained. November13 music output parity now passes with verified process-local FFmpeg8.1.2: all155files/432267123bytes match the frozen baseline, with no missing/added/changed files; producer143.359s and comparison exit0. Listening/synchronization and P91 remain separate. Remaining: donor menus with valid input, four large BSA outputs, full-order/partial/cancel journeys, checked DDX GUI, DMP recovery and optional-packing terminal acceptance. The four large BSAs are absent from the frozen baseline; the retained historical source commit does not reproduce its237dirty paths, so exact original-producer identification is required before claiming parity. No substitute baseline was generated. Evidence: BethesdaMultitool/TestOutput/repacker-acceptance-20261113. |
| 11. M4 NIF/SpeedTree (M2.1) | F | Partial / Partial / Named | Qualify required material/animation/skin strata and actual parity declines; deliberately admit production callers through existing neutral contracts. Retire compatibility only after parity. | Oct 30 / Nov 7 | Inherited / - | S4 passes150 inspected/133 compared and validated; narrow Oblivion explicit-GUI integration committed at4d088fd45 with focused and Windows checks passed; FIRE-1 authored flame-card lighting/stencil/billboard frames are implemented at03786afa3 with corrected focused tests and Windows build; original interior visual comparison remains open. BMT de66dc303 integrates Fallout 4 material precedence and directional lighting with 372 focused, five original and three WARP cases, both builds and two native before/after pairs. Stated material approximations, native interaction and remaining family/skin/material strata stay open November14 BMTd21bbaf52 qualifies exact SSE ordinary/dynamic partition geometry, skin and shader/texture/alpha reference preservation: final Full portable0newowneddiagnostics,53focused+3original passes, WindowsFast compile and actual native captures. Missing head references are corrected and body control is byte-identical; dark/faceted normals/lighting, GLB specular3 refusal and Blender material degradation remain open. See scoped sse-partition-mesh-20261114 review. November14 BMTe622d4cfb accepts the scoped original SSE Lydia complete composition/static native thumbnail: selected source profiles, actual skin partitions and prepared skin/hair materials;222focused/original passes, Fullportable and WindowsFast plus actual native capture. Broader shader/game equivalence, arbitrary actors and independent GLB/Blender fidelity remain open. November14 BMT3b8321270 adds strict original-derived SSE interior-weight static morph and exact male dagger/no-shield static pose. Complete Addvar headless assembly passes; composite220 distinct cases (103retained+117fresh), portable analyzed compilation and WindowsFast pass. November15 fresh Addvar native512 CLI portrait passes29.826s with zero cache hits; general actor/material parity and independent outputs remain open. November15 BMT08a0b86d5 qualifies exact-source SSE pre-event playback through177affected passes, Windows compile and a native half-second pose; continuous external-event handling and game/output fidelity remain open. November 15 BMT446af3f7b qualifies exact-source frozen-input SSE continuation past the idle request, with 198 distinct passing cases and a native ten-second final-pose sample. Later AI responses and game/output fidelity remain open. |
| 12. M4 Shadowkey/Oblivion PSP (M2.1, G-CLASSIC-MAPS) | F | Partial / Partial / Named | Complete required export/adoption coverage and rendering parity, including documented lighting/blend/sky approximations. PSP geometry/world/placement/texture reading already exists. | Oct 30 / Nov 7 | Inherited / - | Shadowkey source textures/lit floor plan integrated atc0357b458:314affected cases including21original zones,62independent verifier checks,portable/Windows builds and current native Azra sample pass. Per-triangle lighting is interim. Entity-composite d1500069b adds engine-derived placement/sky/sampling with294 distinct cases,111 original cases,portable/Windows Fast and an inspected same-camera Azra capture; Startup scripts/default-start integrated at2bf1ef0de:239cases including113 originals, portable/Windows Fast, and inspected authored-start Azra with281placements/33models. Complete scripting and sky/lighting parity remain open. PSP startup-stream texture binding is integrated at4368deefc:226focused pack/disc cases, portable/Windows builds, and matched original CharTestSix before/after pass; catalog map tiles implemented atc837ea76e/pin7cd2f98c with17identity cases, original disc checks and identical directory/disc96px native captures; interactive gallery/cache acceptance remains open. View-dependent light/fog/player-light,scrolling,camera/placement and independent export/GUI acceptance remain open. Palette/HAZE atc5ccfcdfc passes353Shared/200BMT cases, including18GPU/shader and8original native cases, affected builds and inspected authored-start Azra; original-game pixel parity remains open. Shadowkey portable CLI map export is qualified by the November13 f0a5af7ef batch in row14; this adds no independent mesh/GLB/Blender or original-game fidelity acceptance. |
| 13. M4 Granny/animated conversion (M2.1) | F | Partial / Partial / Named | Preserve complete clips, geometry/skin/material semantics; qualify real GLB and Blender independently against unchanged bounds and work limits. Consolidate existing adapters without replacing them with placeholders. | Oct 30 / Nov 7 | Inherited / - | Whole-clip GLB and Blender acceptance remains open. Shared db0501ce and AWE0c2cd7a qualify the rounded-complement proof change with242 focused cases and the original v161 bound0.416310002mm below the unchanged0.500mm gate (previous0.661130689mm). The ordinary full Blender attempt still exhausts the persistent1,048,576 work allowance in14.0737s, before Blender, with zero saved files and144pending fidelity rows. The November12 diagnostic now retains all42contexts at the actual failing revision84: vertex155, bits853177359..854966928, bound0.630840990mm. Exact reduced replay now reproduces that bound bit-for-bit in4.485s/10055work. Two proposed contractions showed no benefit and were reverted; the original-Core uncapped motion bound is7.910518722mm. The direct point preflight refuses at node35 quaternion Z (30values versus4 remaining); independent ancestor/lane/representation limits also fail. Existing safe contractions are already applied. The bounded investigation is closed as an unresolved numerical refusal; a future candidate must demonstrate X/Y as well as Z tightening. November13 one downstream native-arithmetic query costs9additional work and bounds X/Y/Z by0.039173/0.053438/0.018411mm; these cannot be subtracted from the unchanged failing primary bound. No tolerance/work-limit relaxation or unchanged full rerun. November13 projected source-ancestor candidate passes158 focused cases but improves the original bound by only4.30e-15m (still0.630841mm), with10064work instead of10055. Rejected after one64.01s Fast build and one3.57s replay; all three exact inherited source bases restored. Synthetic narrowing is not export acceptance. Receipt: TestOutput/reporter-shared-sse-products-20261111/projected-source-cut-candidate/decision.json. NMT0cbd7fd85 retains complete original THPS3 frame-animation source data: Full portable passes, corrected19cases pass plus156 unchanged controls reused; native animation/admission/visual fidelity and current Windows qualification remain open. |
| 14. M4 native scenes/maps/inspection (M2.1, G-NATIVE-FIDELITY) | F | Partial / Partial / Named | Close required game rendering, programmable shaders, streaming/visibility/collision, camera, picking/source reveal, focus continuity and capture/replacement parity. BMT rendering and AWE visual design remain references. November 11 owner feedback requires a Performance section for merged-model/distant-terrain/LOD controls, including disabling LOD for full detail; original-game rules require the recorded REA reads. Bethesda owns the source packages. November13 owner review decisions: accept the corrected Performance preset table and its two recommendations (temporary full-detail reduction to fit memory with a status notice, no saved change; omit Ground steps and Distant water); FO76 ground detail is a separate switch delivered with the five-grid renderer, preserving the game's flat outer plain; search code for far distance before any request to run past the title screen. Starfield plants draw both layers without wind, labeled accordingly. Single-script Mobile maps open with that layer visible and provide a layer toggle. These are required remaining implementation/acceptance, not a deadline extension. | Oct 30 / Nov 7 | Inherited / - | BMT default-plane production and original TranquilityLane CPU preview accepted October26 at6389af243; bounded native textured terrain capture accepted at6b17b40e9 after51focused cases and Windows build,100cells/400quadrants/26textures. Optional base imagespace accepted at255e90c0e with50cases and exact native before/after; authored WastelandBase remains colored. Placed geometry and supported actor composition are accepted at8cb516243 through bounded native CLI capture,67focused cases and Windows build; original wide/neighborhood images are on the review page. Terrain checkerboard rendering/picking/Skyrim grass and CLI topology are integrated at83f5ef45f:227pass/1opt-in skip, portable/Windows builds and five same-input native capture pairs; SA3/SA4, walk/2D and affected GUI gates remain. Arena exterior sky is integrated atf02aba4fe:90CPU/2native capture cases pass, portable/Windows builds and original Solitude images qualify the fixed first-day/noon/clear state. Animated weather, scene lighting, runtime monochrome, full world/material parity and consumer interaction remain. October27 original DOSBox roof inspection at BMT1636974bb proves the wall-texture cap is a substitute; invalid native cap-page selection and close roof fragments establish an undefined appearance. Owner-approved black caps are integrated atd13db12b8:90focused/retail cases pass, portable/Windows builds and same-view original Solitude native CLI capture pass; authored BOXCAP/ceilings preserved. This roof-presentation item is closed, not a full world-parity claim. BMT4a1bfc90e integrates paired Oblivion WNAM land culling and engine-derived exterior water after262combined cases, portable/Windows Fast builds and original Anvil water-on/off CPU previews plus empty-region refusal; Scoped native CELL-water acceptance is recorded below; broader water fidelity and GUI acceptance remain open. NMTafedc6d5 qualifies the rigid unlit PSXv3 native path with original pickup-bank capture, six-node integer inspection and actual CLI, preserving authored offsets/materials and compatibility refusal; original-console raster/GUI/remaining maps and animation stay open  BMT4df59954c integrates fixed-arrival Daggerfall wilderness and Battlespire background sky/water;619selected cases and six actual native CLI stills pass. World streaming, geometry haze/underwater relighting and broader lighting remain open. BMT69a7c34a2 adds PSP original tree/disc zone export and Daggerfall textured exterior/dungeon top views, with 273 distinct functional cases and actual CLI samples accepted. BMT815afdca7 adds PSP textured map/CLI and per-instance picking contracts, with196 focused cases and exact original-source map/native checks. Daggerfall G1 now passes Arkbridge; three locations remain above unchanged limits. BMTad9256013 adds BoS four-layer maps/CLI and per-instance scene bindings;267 combined focused cases, portable/Windows Fast and eight original maps/two native captures pass. BMTabaa79b1f reduces companion allocations while preserving exact Daggerfall map bytes; G1 remains1pass/3fail. GUI interaction and broader performance remain open. BMT91d5763e5 adds opt-in windowless native CELL water with44focused cases, affected builds and original Anvil terrain/water controls accepted; one original FNV placed-water capture now passes; all transparent partitions and perspective/night remain open. BMTd9be3b412 corrects cached four-game exploration camera height to the rendered triangle, with19focused literal/raycast cases and affected builds passed; actual walk/focus GUI acceptance remains open. BMT8415f3437 integrates original FO3/FNV moon blending and bounded fog rules plus original Oblivion grass placement:237synthetic/10original/1shader cases and affected builds pass, with10592actual C# placements matching pinned original rows. Grass appearance/perspective fade, moon stars mask and remaining fog techniques remain open; standalone Oblivion CLI route is committed atc117ef2aa with72synthetic cases (17fresh/55retained),1original, affected builds and an inspected1024px Tamriel(0,0) native capture (2847placements,0missing paths). Broader grass/perspective/GUI acceptance remains open. BMT96a527a4e integrates Morrowind fixed-function state and standalone UV motion; affected builds,22fresh cases and four original CLI captures pass. Original-game parity, matching tiles and coplanarity remain open.  November11 BMT88f7cefb9 qualifies bounded FO76 object-instance documents:165distinct focused/8original checks and portable/Windows builds pass. BMT64d224071/pin1733868e now qualifies independent original three-tree saved GLB and Blender output: GLB1405624bytes, Blender4748537bytes, reopened1920x1080 static renders; Khronos0errors/5warnings/1info, affected47tests and portable/Windows builds pass. Material/animation parity, native world LOD and texture-array binding remain open. November11 BMT4fe01788f integrates native FO76 terrain B and map-card refusal handling; 134 affected terrain/map cases and both builds pass. Original-game terrain/material/fade/water/performance acceptance remains open.  November12 BMT2feedf974 qualifies seven named Starfield layer captures and the FO76 terrain-origin correction. BMT7849eb4ff adds the original FO76 standalone native CLI capture:1920-square,161objects,zero unresolved paths after437focused cases and both Fast builds. At that checkpoint framing was still open. November12 BMT67538b2d6 closes the demonstrated loose CLI world framing:222combined cases, affected portable/Windows builds and original1920-square Appalachia native before/after accepted. Materials and full game/GUI parity remain open. November13 Arena outer-install routing is qualified at326aa978e with focused cases and real catalog; GUI2D/3D presentation remains open.  November13 NMTa0e360be is an incomplete strict DFF/SKA native candidate; Full portable/Windows builds pass but the original native palette test fails source admission. Embedded animation, custom material and triangle-selection semantics plus original parent chunk length remain unresolved. Existing GUI compatibility/CLI refusal remains intact; automatic idle-thumbnail linkage is unproven. November13 BMT69df4ce08 closes the demonstrated FO4 absent-merged-model fallback defect, preserving unknown/partial-source fallback; Full portable/Windows builds, the combined128-case synthetic batch,6 corrected retail cases and native21-faithful/23-quality controls pass. Actual Linux casing behavior now passes12/12 using validated portable Full binaries on a case-sensitive guest; the current Linux source build remains open after compiler OOM. This does not close broader world parity. BMT92dccb534 closes Mobile whole-layer draw order with39retail cases and two inspected CLI exports; dimensions/alpha and overlay/passability images are unchanged. Native GUI/full-game appearance remains open.  November13 BMT69fc14d0c qualifies Starfield absent-COLOR white paint and absent-UV2 transformed default(0,1):339unique affected synthetic cases plus shader/GPU/retail passes, Full portable/Windows builds and five1920-square original native CLI pairs pass. All three unchanged controls are pixel-identical. ActualUV2,plants,base-layer alpha/sampler,GLB/Blender and full-game/GUI fidelity remain open; no M4 closure. November13 BMTf0a5af7ef adds portable Shadowkey floor-plan/diagnostic and Stormhold/Dawnstar layout PNG export through classic map export --world-entry. The corrected affected Fast build passes110.16s/0warnings/0errors;135focused cases pass with0skips. Five original-source commands pass in22.558s, producing7directly inspected PNGs, including the3previously refused routes. Catalog framing/default overlays, exact IDs/density and failed-publication preservation are qualified for these named cases. Travels generated interiors, active-render cancellation, original-game fidelity, current GUI and Linux execution remain open. Scoped source/cost review and retained results: BethesdaMultitool/docs/complexity/mobile-map-cli-review-20261113.json. Runtime Shared remains b13c6335; three inherited files are preserved. November13 NMT1a89630c corrects reversed PCRTC MMOD selection and preserves PSMCT32 framebuffer alpha across cache/VRAM paths. One locked Fast portable build208.146s/9warnings/0errors and92focused passes with2missing-capture skips qualify the narrow correction. All28 changed cases pass;16-bit alpha, AMOD/rounding, hardware/GUI fidelity and licensing remain open.  November14 BMT664f7e2d2 qualifies the P3a value model and 30 targeted diagnostic corrections with Full portable/Windows builds, 241 affected cases and 31106 default passes. Current viewer adoption, R61 measurement and runtime memory fallback remain open; P3a does not fix stutter.  NMTc24d4df3 records the unchanged-source Full portable analyzer pass:347.116s/2710graphwarnings/0errors/0owneddiagnostics; original focused Fast results retain their binding. November 14 BMT d0a15971991a43dfedd6491b1d6ad9e7fa73d837 qualifies P3b S1 receipt/Orthographic work only. Full portable passes in 738.340s with 15120 graph warnings; Full Windows passes in 637.608s with 7562 graph warnings; both report zero errors and no new owned diagnostics. Focused cases: 337 passed, 4 skipped. Default suite: 31165 passed and one unchanged 200ms runtime timing failure; the isolated group passes 49 cases. This is not a clean default-suite result. S2-S5 and viewer adoption remain open; no R61 memory, stutter or whole-renderer closure. November14 BMT300edcd5b fixes scene-only SSE model-space normal routing: 482 focused plus nine original cases and Fast portable/Windows builds pass; original native head/body captures remove large neck/torso facets. Current Full analysis and complete shader/actor/export fidelity remain open. See sse-native-model-normal-20261114.json. NMT0cbd7fd85 retains complete original THPS3 frame-animation source data: Full portable passes, corrected19cases pass plus156 unchanged controls reused; native animation/admission/visual fidelity and current Windows qualification remain open. November14 BMTcc687c4e0 qualifies the P4 source implementation: separate requested/effective unsaved full-detail distance, complete active/shadow reference demand, distance-aware safe eviction, exact retirement and live terrain admission. Portable Full and Windows Fast builds pass; 188 focused cases qualify (164 unchanged plus24 corrected-class reruns, zero skips). Explicit profiler adaptation preserves exact-distance default. Actual R61 settlement, global physical/texture memory, Morrowind/FO76 motion and S2-S5 adoption remain open; source qualification does not close native/performance acceptance. November15 BMT9e0f9b439 integrates complete Stormhold/Dawnstar generated floor plans in browsing, inspection and CLI export. One Fast portable build and177selected tests pass with no failures/skips; both original map2 PNG exports pass. Full analysis/current GUI/Linux and subsequent entities/3D remain open.  November15 NMT857fb581 fixes the recorded PSMCT16/16S display-alpha approximation with independent stored bits and per-FBW retention;34new and84other runnable cases pass, two absent original-capture cases skip, Fullportable/Windows pass. AMOD/rounding/hardware/GUI fidelity remain open. November15 BMT dce1f39c8 qualifies streamed texture pressure admission: both physical DEFAULT/UPLOAD charges reserve before birth and survive transfer until actual release; stale jobs cannot publish into replacement entries. Twelve portable and two WARP cases pass within88focused cases. Exact capture bypasses the hold without bypassing accounting. R61, live motion, pinned/synthetic allocations and global arenas/system memory remain open. November15 BMT5d5fdff2c qualifies retirement of empty near/distant terrain backing after exact range and copy completion, including hidden/unloaded worlds and old-cache witnesses. Five new cases pass within71focused tests; physical growth admission and live motion remain open. November15 BMT80a99022c / Shared61eaa714 qualifies physical reference backing/ring/transient admission and truthful pending work with137focused passes and both Full builds. Terrain admission is the next bounded P4 slice; global memory, R61 and actual motion remain open. November15 BMTe8f296d4d qualifies near/distant terrain DEFAULT/ring/transient physical admission with68focused passes and both Full builds. Held CPU work stays pending, exact paths remain exact; globalmemory/R61/motion remain open. November15 actual BMT e8f296d4d exactR61 profiler exits1: finalcapture refuses continuingterrainuploads afterinitialsettlement; noimage orR61acceptance. Truthful pending terrain demand and independent light preparation are qualified at97ee2654f by portable/Windows Full builds and191focused passes. Sustained-Watch recovery is source-complete and checkpointed at1c07357a4 (17paths), awaiting one combined build after complete S2-S5 coding. It has no runtime acceptance yet. Motion/S2-S5 remainopen. November15 BMTd71b0ee46 delivers the complete D2 classic screen export for original Stormhold/Dawnstar JARs:176x156 floors/walls/gates plus report. One Fast portable build passes477.45s/44warnings/0errors;151focused cases pass0failures/0skips, including palette decoding and actual C# comparison with41captured game views. Both public CLI exports succeed and their PNGs were inspected (TestOutput/mobile-screen-20261115/screens). Objects/people/monsters/overlays, D3/D4, Fullanalysis and finalGUI/Linuxqualification remain open; no whole-viewer or milestone closure. |
| 15. M4 portraits (TB4, M4.3) | F | Partial / Partial / Named | Resolve full-actor idle composition, including equipment, before a head-and-shoulders crop; finish cache identity and gallery acceptance. Actors face right, gaze toward viewer only where controls are verified; props isometric front bottom-left. A head-only render or facing check does not close this requirement. | Oct 30 / Nov 7 | Inherited / - | October26 FO3 Lucas full-body/gear/idle-timezero portrait and native gallery accepted at3dba3b242; cold cache store proven. November16 current Windows CLI qualifies LucasSimms00000A60 fresh-process persistent reuse: first rendered, second persistent-cache, each written1/failed0/skipped0, identical512px PNG and decodedRGBA. The portrait was viewed; the warm log contains no GPU-device/native-capture event. Evidence stays in BethesdaMultitool/TestOutput/fo3-lucas-cli-cache. Current96px/device-scale GUI gallery acceptance remains separate. Original Skyrim Lydia full actor/portrait authored fresh initial pose accepted October26 atdfec3717b; hairline transparency corrected and actual512px portrait qualified at19fbf2cba; remaining profiles, continuous-idle visual acceptance, gaze and current gallery/cache acceptance stay open. Original Skyrim sheathed axes/maces/greatswords/battleaxes now qualify at9b33bb900 with unused-skin-map repair844cb9ba5:79weapon and23skin cases, affected builds, four original full actors and one right-facing complete-composition portrait. Private bow/clothing support now qualifies at e924967ae with449synthetic+16original cases, affected builds and inspected Faendal body/portrait. BMT4a3a14b99 adds original selected-bow quiver composition and actor-cache revision15:160actor-focused synthetic cases plus1complete Faendal case pass within the combined179+1batch; affected builds and inspected equipped body/portrait pass. Original Faendal equipped GUI assembly, orbit, full/head/full, native portrait, checked gallery/list continuity and normal shutdown are accepted October29 at7cb7139cc. A subsequent original MT_Idle.HKX run accepts equipped continuous playback, pause, paused seek/hold, resume and looping; Automatic neutral-idle selection and Faendal/Lydia replacement are now GUI-accepted at96a527a4e; directed gaze, remaining profiles and further cache acceptance stay open. Current frozen-input clocks are already implemented; original sheathed staff identity/idle and hidden model validation at c5c423b5b pass202synthetic+1original cases and portable/Windows builds; BMTb8f8ecebf now resolves original armor templates and qualifies the complete default-selected Brelyna staff actor:100focused synthetic cases/1original case, portable/Windows Fast builds and inspected transparent512px body/portrait pass. Selected item identity and physical template provenance remain intact; cache revision17 invalidates the previous appearance. Drawn/casting variants, remaining profiles and GUI/cache acceptance remain open. AWE ece8aae closes the bounded BFBB initial-idle preparation for Models/Files with212focused passes and two1920px native CLI frames; its separate outfit, face crop and GUI/cache acceptance remain open. AWE54fa438 qualifies explicit BFBB outfit-plus-idle native preview with exact-source memory admission (about6.501GiB including unchanged reserves instead of12.5GiB).187unique affected cases pass across the initial/corrected runs; locked portable20warnings/0errors and Windows51warnings/0errors; actual1920x1080 native t0/t1 show original shirt/tie/pants following the body. Same Shared1776b376. AWE72bef91 implements automatic source-qualified outfit/idle selection for Models/Files previews and thumbnails plus native CLI; complete-rest fallback, explicit choices and source retirement pass365distinct affected cases, portable20/0 and Windows51/0. Default native1920x1080 captures at0/1seconds now exit0 with no explicit outfit/animation/source-root; both match the earlier explicit-output bytes and show the complete dressed actor. AWE068cf12 integrates the authored face/torso crop and measured preview admission at Sharedf3185129, with171passing cases and portable/Windows builds. AWEcba7489818bc0cb531382b5c7bb53e677309c04a/pin13683105 now qualifies the actual portrait CLI gate:151distinct image/gate cases (146retained,5current), portable/Windows builds and two inspected original1920x1080 native captures at0/1seconds. Both face toward the camera and preserve the complete outfit plus authored idle pose; head/torso framing is based on the original bones. GUI/cache, directed gaze, original-runtime deformation parity and animated exported-file acceptance remain open. November11 AWEe86924ff and BMT4fe01788f add the public installed-game actor-thumbnail CLI with 21/30 cases, both application builds, original SpongeBob/Boone PNGs and unchanged skip-existing repeats accepted. GUI/cache, gaze, deformation and animated-export gates remain open. November13 bounded reads of the retained original FNV PC Ghidra database independently establish eye limits and signed numeric morph slots at0064C410. The standalone runtime-image hash is stored import metadata, not newly verified file evidence; PC channel names are now independently established by the17-entry table0119B458 and indexed consumer005DD840; camera-target-to-head-frame conversion remains open. No gaze implementation or portrait acceptance is claimed. Exact receipts and next queries are in BethesdaMultitool/TestOutput/re-wave-20261029-newgen/FO4-DEFAULT-DIFFUSE/package/GAZE-CHECKPOINT.md. November13 BMT5c293fa3a closes the named native CLI persistent-cache gate: exact pre-parse Plugin/LoadOrder identity, existing GUI cache budget and profile/dependency verification, retryable retirement, and written cache hits reported separately from skipped-existing outputs. Full portable677.889s and Windows587.567s builds pass with0errors/0MSB3026;83focused cases pass0skips. Two fresh installed FNV Boone processes into fresh directories produce byte-identical512px PNGs; second reports persistent-cache with0native captures/0GPU devices and neither skips output. Current GUI/gallery, other actor profiles, gaze and animated-export acceptance remain open. Six test-I/O and one initializer-format warning are staged unapplied for the next coherent batch; M6 quality remains open. Receipt: BethesdaMultitool/docs/complexity/actor-thumbnail-persistence-review-20261113.json. November14 BMTf65ba47e0 accepts original Oblivion Mazoga00085969 native CLI persistent reuse at the current664f7e2d2 binary: two fresh processes/output directories, identical512px PNG/RGBA; second writes from persistent-cache with0native captures/0GPU devices and0skips. Source/binary hashes and3inherited paths unchanged; no code/build/GUI change. Historical TES4 portrait acceptance retained; generated inventory, gaze, moving idle, currentGUI and remainingprofiles still open. Receipt: BethesdaMultitool/docs/validation/oblivion-actor-thumbnail-cli-cache-20261114.json. November14 BMTe622d4cfb accepts original SSE Lydia complete body/outfit/weapon/shield/FaceGen assembly before portrait crop and authored male-HKX/female-NIF static pose. Actual512px transparent native CLI output and fresh-process persistent reuse pass; identical PNG,1cachehit,0failed/unsupported/skipped. Fullportable,WindowsFast and222cases pass. The new SSE owner card awaits Bethesda publication; no prior feedback reopened. Timed idle/gaze, arbitrary loadouts, currentGUI/gallery and original-game visual equivalence remain open. November15 current08a0b86d5 fresh direct-native512 Lydia/Addvar portraits pass with no persistent-cache read; the separate Lydia half-second ordered-update image also passes. Complete gallery/cache/source-replacement acceptance remains open. November 15 BMT446af3f7b revalidates direct-native Lydia/Addvar stills byte-identical to previous PNGs; the ten-second sampled pose renders successfully. Current gallery/cache journeys, motion and original-game visual equivalence remain open. November15 BMT12d66668c adds ordered native CLI frame sequences;321Lydiaframes and two unchanged stills pass. Broader actor/gallery/game-pixel acceptance stays open. |
| 16. M5 records/actors/inventory (M4.3) | F | Partial / Integrated / Named | Accept authored/inherited/leveled provenance, winning source, repeatable seeded generation, consistent statistics/equipment/preview and reference navigation. Preserve honest unknown standalone provenance. | Oct 30 / Nov 7 | Inherited / - | October26 native original FNV Boone authored inventory/equipment, rifle reference navigation and state retention pass. Trooper000D8040 inherited/leveled preview repeats seed42/level20 with equal9 exposed rows and48-stack summary; November13 BMT9deccaf44 qualifies full-output repeatability for the exact current installed FNV file (245650747bytes,SHA25650991d36804b7d1e70df1afd7471b72f0e29d1b456ee2516a9717c002564e7c1): three existing portable CLI processes exit0 in29.161s total; seed42 repeats byte-identically across the whole report, all48concrete stacks/50items and69inventory trace rows, complete=true/noticesempty. Seed43 changes actual item choices (50stacks/50items). The generated items here have no optional ownership/condition fields. Historical GUI-fixture equivalence, retail/version identity, wider families, GUI continuity and native warm-cache reuse remain open; no rebuild or GUI was used. Text/link readability repaired and Dark/Light GUI-qualified at ac6bc0d27. Skyrim speech routing is committed at4f4abf067. BMTf85904c27 checkpoints nested localized record text and Fallout4/76-specific profiles, including MOD2/MOD4 armor world models;24paths reviewed, pin8afe6a75 unchanged. BMT007a3f02c corrects the two demonstrated validation failures: the required GameSettingRawEvidence trimming marker and the quest test's empty reference column. Locked Fast portable/test builds pass31warnings/0errors and Windows51/0; initial focused259/261 then corrected92/92 and original-game20/20 pass with no skips. The original261-case cohort is qualified across the initial/corrected runs; additional Skyrim evidence checks are included in the92. GUI and wider domain acceptance remain open. November14 BMT3b8321270 fixes seeded inventory capture being blocked by the authored display cap and admits complete original empty LVLI framing with neither LLCT nor LVLO. Existing work/depth/output bounds and malformed/cycle/namespace refusals remain;20new controls and original Addvar complete assembly pass within117affected tests. General application/domain acceptance is unchanged. |
| 17. M5 voice bindings/export (M4.4-4.5) | F | Partial / Integrated / Named | Accept original named FO3/FNV/AWE bindings, missing/ambiguous matches, originals/export and source replacement. Complete required recorded bindings; no speculative game-layout expansion. | Oct 30 / Nov 7 | Inherited / - | Named binding and export acceptance |
| 18. M5 FO3/FNV immersion (M5.1, G-DIALOGUE) | F | Partial / Partial / Named | Selected INFO/speaker/original LIP and full-actor native facial integration committed at 23e346319; 66 synthetic cases plus real FNV Boone preparation pass. Portable/Tests and Windows Fast builds pass. Accept actual face/body/audio playback, pause/seek/reset, player/source replacement and retirement; finish verified head/gesture semantics. | Oct 30 / Nov 7 | Oct 23 / - | October26 candidate now applies source-qualified selected BPTD/head-node, witnessed FNV PC1.4 default head scaling and nonaccumulating model-space P*S plus descendants.130 affected cases,1 original Boone case, Windows and two native captures pass; committed at228780b2c with explicit pause/seek and responsive/pseudo-localized layout accepted. Original single-source waveform mapping and centered paused seek are GUI-qualified atde6f2d000. Selected game-INI overrides are committed in4df59954c with explicit immutable input/provenance, CLI and GUI integration and28new portable cases; selected CPU tests and portable/Windows Fast builds pass in the combined619-case batch. Actual GUI selection/replacement/listening remain open. Original FO3 Lucas Simms (NPC00000A60, INFO00017659, response1) preparation and two1920px static native speech samples at0.05/0.50s were already accepted at9d4eef496 on October29; preserve that credit. These captures do not play audio. Once-per-frame sampling and actual native audio-position tracking were already implemented at23e346319 (BethesdaViewerRenderSession12, BethesdaViewerSpeechPose12 and DialogueAudioControl.Speech), with pause/backseek/permanent-retirement coverage in BethesdaViewerSpeechPose12Tests; credit that implementation. BMT4d91991b7 repairs explicit Stop to hold authored rest independently of paused time zero, with source-bound transport, stale event retirement and explicit seek intent from Sharedb13c6335. All55 combined speech/BTD cases and locked Full portable/Windows builds pass; actual native Stop/pause/same-zero seek/resume/recovery transitions remain open. Path B timing equivalence, gesture, original-game FO3 equivalence, live audio synchronization and the mouth/beard transition remain open |
| 19. M5 Skyrim FUZ/animation (M5.2) | F | Partial / Partial / Named | Selected INFO/FUZ audio at 89040db5d and verified original-Skyrim LIP decoding at 8e79af2df are committed. Decoder passes 24 cases, including independent original voice-file samples, plus locked Fast portable/Tests and Windows builds. Clock/same-FUZ integration at ebe0165c9 passes54 cases and portable/Windows builds. Authored HDPT carriers and conditional matching-voice preparation at ce89e6d15 pass82 cases and portable/Windows builds; complete codec/native playback and replacement acceptance. Baked face binding at51961cec9 passes26 distinct cases and portable/Windows builds. | Oct 30 / Nov 7 | Oct 24 / - | Original Skyrim body weights/CRC at759cebbfc pass84cases/40methods and portable/Windows builds. BMTb8438b816 corrects absent LE head morph admission;115focused cases and the unchanged original Addvar/FUZ preparation pass. BMTb4cbe9e20 fixes DIAL-owned quest routing and adds native CLI same-FUZ capture;192focused cases, portable/Windows builds, original Addvar native capture and GUI response/actor/play/seek/Stop/reload/shutdown pass. Listening, explicit Pause, selected INI/head-bone behavior and SSE parity remain open November14 BMTd21bbaf52 adds exact Havok2010v8LE x64 root/container/spline/binding/skeleton layouts with401focused+2original-archive passes and subsequent Full portable/Windows qualification at unchanged source. x64 behavior classes remained refused at that earlier checkpoint; complete SSE actor/biped/morph/lighting and same-FUZ native integration remain open. See scoped sse-havok-x64-reader-20261114 review. BMT300edcd5b subsequently adds 25 exact x64 behavior/project/character layouts with 482 focused and nine original passes, including four new cases over five original members, plus Fast portable/Windows builds. Unknown identities remain opaque; x64 pose evaluation is still refused at original-TESV boundaries. Current Full analysis and complete SSE animation/actor acceptance remain open. See sse-havok-x64-behavior-20261114.json. November14 BMTe622d4cfb extends static pose admission to16 exact original SSE path/SHA identities with correct x64 inherited binding offset. Actual Lydia ACBS opposite-gender selection remains intact;13SSE original pose cases and complete actor male-HKX/female-NIF binding pass within222cases. Native static thumbnail passes. Timed state/event continuation, edited/other projects, world IK and same-FUZ native parity remain open. November15 BMT08a0b86d5 adds bounded SSE neutral-generator playback strictly before7.133333206176758s, with exact-source/legacy/complete-actor controls and a native0.5s pose. Full SSE continuation/speech and motion parity remain open. November 15 BMT446af3f7b removes the first-event stop only for the exact qualified frozen-input SSE idle request. Selected clocks pass ten seconds and their wraps; later AI, speech and game-motion parity remain open. November15 BMT12d66668c captures320ordered1/32-second frozen-input updates through10seconds as321distinctPNGframes with fixed camera; actualgame motion and exportfidelity stay open. |
| 20. M5 DialogueViews (M5.3) | F | Partial / Integrated / Named | Authored table/cell geometry, spans, text, source cancellation and stale publication guards at23463af76 pass27 cases, including an original MIT-authored CK sidecar and folder/ZIP replacement. Portable and Windows builds pass. Strikeout inheritance/native decoration at36244e964 passes29 table cases within36 total affected cases and Full portable/Windows builds. Authored link ARGB at936d62dce passes22cases and portable/Windows builds, including original green/black links. Explicit shape fills and stable authored stacking at96a9b5616 pass53cases and portable/Windows builds. Shape outline/text colors at74f73b310 pass95cases/27methods, Full portable/Tests, Windows publish and original published CLI. Authored label text/color at d33783d60 passes18cases/13methods and affected portable/Windows builds. Native presentation is accepted October25; finish remaining exact legacy styling/layout and source-resolved navigation. | Oct 30 / Nov 7 | Oct 24 / - | Original native DialogueViews presentation accepted October25 after the overlay repair; remaining legacy styles/layout and source-resolved navigation stay open |
| 21. M6 diagnostics/layering/duplicates (M2.3-2.4, M6.4, M6.6) | F-Q | Partial / Partial / Named | Refresh actionable diagnostics and allowed crossings, repair defects, apply authored type/partial rules, remove superseded copies after parity. Incremental zero-warning builds do not clear historical debt. | Nov 1 / Nov 12 | Inherited / - | Replacement policy ca98182f and distribution fix3afc12f0 pass144 fixture checks; canonical Full baselines remain. Six-file checkpoint5263a466 passes Full targets and8focused cases; Shadowkey required-bounds CS8604 is repaired atfa5f44a30 and qualified by the affected Windows build; October29 role policy classifies1430files/14265dependencies with zero unclassified/issues/allowances;the image-helper repair and current inventory now pass with0violations; broader consumer integration and diagnostic remediation remain open November10 retained-source receipt docs/validation/sonar-replacement-source-adoption-20261110.json confirms Sonar replacement policy adoption in all four exact consumer pins and main/test locks, with no owned Sonar package references. This closes source adoption only; Full diagnostic baselines, manual rule-equivalence reviews and final payload qualification remain open. November 11 AWE Full production graph: 19,185 emitted / 19,158 unique warnings (18,637 IDE0011/IDE0055, 521 others). Current baseline recorded without a separate analyzer rerun; remediation, test/Linux graphs and final payload qualification remain open. November13 OTVf9e3bf1 closes two named CA1062 null-contract findings after20 focused cases and Full portable/Windows builds; graph warning totals and broader remediation remain open. OTVf4ca4cae then repairs retained thumbnail cleanup/retry and closes two scoped Core CA2213 dispositions after one affected Full Windows build; actual GUI fault/replacement acceptance and remaining findings stay open. November13 BMT default suite:30972passed/19failed/9532notExecuted/17notRunnable. Actor-thumbnail reflection JSON is corrected at BMT bdd200aa and passes35actor+4IL-guard cases; the other18 failures were tracked into the subsequent repaired default-suite result below. RuntimeMenuMilestone19 and TextureResolverSingleFlight5 cases pass in isolation; full-suite timing acceptance is recorded in the subsequent result below. F-Q owns remaining closure under existing rows: native recorder/material/cache/lifecycle/Skyrim-function contracts and Arena Lighting/black-cap expectations (row14); malformed Starfield EDID (row14); persistence-aware actor route (rows8/15); independent specular preparation reporting (row11); three unavailable symlink prerequisites without Windows setting changes (rows8/10/24); timeout causality (rows18/22); render-npc help (rows2/3); CellLandPlanner line ceiling (row21). Corrections are now qualified at BMT575e0259: one Fast test build passes588.178s/41warnings/0errors with matching DLL/PDB copies; the subsequent default suite passes30995cases with0failures in193.410s, retaining9535notExecuted and17notRunnable. Of the original19failures,16now pass and3explicit unavailable Windows symlink prerequisites remain open; timing thresholds and internal concurrency are unchanged. All19repair paths and3inherited hashes are preserved. No duplicate Full Windows run was added; the next integrated Windows candidate remains required. Exact failed methods/source identities and actions: BethesdaMultitool/TestOutput/fo76-repacker-integration-20261113/default-failure-triage.json; current actor/timing receipt: actor-json-focused/counts.json in that batch. F retains integration/final row24 ownership, Bethesda row14 package ownership unchanged. Scoped FO76 249controls+2retail tests and combined Full Windows pass; all14FO76 paths checkpointed together at BMT1b808f354. Windows takes1550.683s with7560warnings/0errors and no actualMSB3026/AD0001/AD0002; DLL/PDB copies match and all18input/3inherited hashes are preserved. GUI/upload acceptance and warning debt remain open. No prior failure is inferred from unchanged source.  November14 AWEcbbbed553 accepts companion-input retention/reference-identity retirement after Full portable,27focused cases and WindowsFast; no new owned diagnostics, broader quality remains open. November14 BMTe622d4cfb FullportableR3 passes15137warnings/0errors,0newowneddiagnostics,37inheritedsites;222tests0skips and WindowsFast3warnings/0errors. Three scoped production diagnostic fixes and eight test fixes are included; current WindowsFull and repository-wide debt remain open. November14 BMTcc687c4e0 has no new owned diagnostics in the checks run: Full portable1652.433s/15146graph warnings/0errors, then test-only Full479.385s/8318warnings/0errors after four scoped borrowed-entry CA2000 dispositions. Twenty inherited test sites and four inherited production sites remain. Windows Fast R2 passes615.309s/3inherited WIN2D warnings/0errors after four XML cref corrections. No analyzer exception or stale-output copy; no Windows Full or repository-wide clean claim. November15 scoped SSE batch records one new RCS1238 and eight xUnit1051 sites for M6; no suppression or whole-diagnostic clearance. Thirty preparation-formatting sites are verified inherited. November 15 BMT446af3f7b resolves those nine named warnings. Full portable passes with 15,137 graph warnings and 0 errors; 198 distinct cases pass. Thirty inherited formatting sites and repository-wide quality remain open. November15 frame-sequence batch adds29test-only CA1861/RCS1238/IDE0055 findings, deferred to the next coherent M6cleanup; no new production finding or suppression.  November15 NMT857fb581 finalWindowsFull has0newowned diagnostics after the equivalent ternary-to-switch correction; inheritedCA1508 and globalstructure/diagnostic debt remain. November15 BMT dce1f39c8 removes the29targeted actor-frame test diagnostics, with50unchanged cases passing. Two new texture-owner CA2000 sites have explicit reviewed transfer dispositions without suppression; old cache/GUI findings and broader diagnostics remain. Full portable15139warnings/0errors and Windows7564warnings/0errors pass. November15 terrain checkpoint5d5fdff2c preserves the affected warning-site counts on both Full targets; inherited queue/aggregate ownership warnings remain explicitly reviewed. No whole-quality closure. NMT6d556ad0 scoped callable/ownership/cost review covers three PS2 adapters and53wrappercases; no owned warnings, broad diagnostics/manual quality remain open. November15 BMT80a99022c records seven inherited/four new portable and32inherited/two new Windows warning sites. Ownership and null-denial sites are dispositioned; CA1508 first-catch simplification remains required M6 cleanup. Shared61eaa714 adds no new allocator/test warning site; broader debt remains. November15 terrain batch e8f296d4d adds only the same first-catch CA1508 simplification: portable7sites(6inherited),Windows17(16inherited); no new test/near/LOD/Frame diagnostic. M6 cleanup and repository-wide quality remain open. November15 correction: both first-catch CA1508 simplifications in GpuGeometryArena12/GpuTerrainArena12 already landed and passed the subsequent builds at97ee2654f; they are closed named findings, not new cleanup work. AWEe8f3ce4 fixes Scripts contents retirement: discarded local owners survive failed cleanup, explicit window retry reaches them and the shared content view, and the completion predicate cannot hide retained contents. One locked Full Windows build on Shared61eaa714 passes in618.94s with19450graph warnings/0errors. Only the ordinary TestOutput/quality-20261115/scripts-contents-build.log is retained; unchanged portable tests were not repeated because App code is excluded. Native transient-disposal failure/retry and broad diagnostic closure remain open.  November15 AWE3021e5e completes Archive window cleanup wiring: closure checks current retained owners, explicit retry reaches independent source/media/content/model owners, and native graphics release is retried after native owners retire. Catalog, stale-preview and displayed-image export leases remain reachable after failed disposal. The complete four-file change passed its locked Full Windows build (250.76s,4316warnings,0errors); an affected-project Full follow-up after one narrow false-positive CA2213 annotation passed225.33s/4312warnings/0errors, with no new changed-file diagnostics. Final ordinary log: AweMultitool/TestOutput/quality-20261115/archive-retirement-build.log. No Shared/pin change. Native injected-failure, deferred-close and successful-retry acceptance remains open. November15 AWEe22ea90 fixes the actor-thumbnail CLI boundary dropping an unfinished input owner: retry that exact owner once, keep the original failure/exit1 after success, and propagate the owner with both failures after another cleanup failure. All31focused headless cases pass with0failures/skips. Locked Full portable build234.17s, test-only diagnostic follow-up128.03s and affected Windows build152.04s pass with0errors; newly introduced test diagnostics are corrected, inherited warnings remain. Ordinary combined log only: AWE/TestOutput/quality-20261115/actor-thumbnail-cleanup-build.log. Native injected cleanup failure acceptance remains open; no Shared runtime or pin change. |
| 22. M6 documentation/callables/graphs/performance (M6.1-3, M6.5) | F-Q | Partial / Partial / Named | Finish current authored-method/XML documentation and cost reviews, evaluated dependency/call graphs with exclusions, and required measured bottlenecks using correctness-preserving baselines. | Nov 1 / Nov 12 | Inherited / - | b26468677 closes36 named actor/equipment/terrain XML targets; f6fa349a7 closes11 further production XML warnings through documentation-only corrections and affected builds. BMT e6d9c2f4a checkpoints the named Arena sky private XML,4unchanged record extractions, unsigned-key warning and8source-cost dispositions; the later d9fe6727b Full build and 140 Arena cases qualify that checkpoint. BMTf64a7976c documents and reviews the two new water texture helper contracts; non-XML code equals qualified91d5763e5, so no redundant compile/test. October29 Sharedf35e2b8e qualifies the existing tool with88focused passes and one Full build; the refreshed inventory covers29661callable rows.At that inventory checkpoint281reviews matched and29380needed review/refresh;62additional exact-source review entries are now recorded; the October29 f8ddc840 fresh inventory covers29666callables/20project-frameworks and reports zero missing-documentation findings (29528XML-documented and138structured-local). All3483recorded callable-source hashes match; receipt47c2b667 preserves the successful153.74s child run and the separate wrapper casing failure. The21invalid local XML comments are corrected with exact noncomment/EOL preservation (patch94e0d6be); the WinRT sibling-partial checker repair passes its Full build and focused regression; two unrestored validation graphs and Media reference limitations are disclosed. The new blank ledger is not review acceptance; retain prior exact-source review fragments for consolidation. Consumer review/graphs and performance stay open; avoid unrelated optimizations  November12 BMTf69175bdd/7849eb4ff records14 exact-source callable groups, all16source hashes, fixed regex growth/page gates,437tests and both Fast builds; this closes the named review only.  BMT6e04706f4/67538b2d6 add exact-source scoped validator/camera callable reviews with222focused cases, affected builds and actual export/native evidence; whole review inventory remains open. November13 scoped13path/12group review is committed at326aa978e; Morrowind CPU stage improves, but overall motion comparison fails with GPU/fence waits and remains open. The lazy Raw nine-group and BA2 reuse five-group reviews are committed at7212c7928/0566089ae with their affected qualification; whole quality inventory remains open.  November13 BMT69fc14d0c adds exact11production-path/10callable-group cost and lifetime review with actual Full build/test/capture receipts; five inherited path diagnostics remain, none newly attributable. Whole quality inventory remains open.  November14 AWEcbbbed553 reviews ReadImage and its existing DisposeAsync ownership/cost; scoped receipt ase-companion-retirement-20261114.json, all exactsource/copy checks pass. November14 BMTe622d4cfb commits exact22path composition/pose callable, cost, ownership and failure reviews in sse-actor-composition-20261114.json and sse-initial-pose-20261114.json. Fullportable/222tests/WindowsFast/native/cold-warm qualification is source-bound; general performance and whole callable inventory remain open. November14 BMTcc687c4e0 records the25path callable/cost/ownership review and nine required source-review dispositions in docs/complexity/viewer-live-memory-p4-20261114.json. Exact source/pin/output bindings,188focused cases and corrected Windows integration qualify this slice. Terrain negative-result reuse remains per render pass; actual global-memory and motion performance are open.  November15 NMT857fb581 records exact display-alpha cache/growth/snapshot ownership and callablecost review,118passes/2existingcapture skips and affectedFullbuilds; no broadperformance or wholequalityclosure. November15 BMT dce1f39c8 adds the source-bound streamed-texture callable/cost/ownership review at BMT/docs/complexity/texture-memory-admission-20261115.json. Actual WARP retirement passes; source-derived costs do not establish live-game pacing or global memory acceptance. November15 terrain checkpoint5d5fdff2c adds the bounded callable/ownership/cost review at BMT/docs/complexity/terrain-backing-retirement-20261115.json; generation-gated native release and old-world retirement witnesses pass focused execution. Partly occupied blocks, physical admission and live pacing remain open. NMT6d556ad0 passes83focused cases,0failures/fixture skips; oneexplicit corpus sweep notrun, with bothFullbuilds and exactsource/output bindings. November15 reference geometry checkpoint80a99022c records its scoped callable/ownership/cost review in BMT/docs/complexity/geometry-memory-admission-20261115.json, including the Shared61eaa714 nonmutating plan and hidden retirement order. No measured real-game pacing claim. November15 terrain admission e8f296d4d adds the scoped callable/ownership/cost review in BMT/docs/complexity/terrain-memory-admission-20261115.json. Six WARP controls pass within68cases; actual live-viewer pacing and settlement remain open.  November15 complete ResourceResidencyCache/Entry/Pin/Slot review covers48authored callables plus automatic-accessor contracts in existing docs/resource-cache-publication.md. It defines current entries, retained table capacity, pins, comparer/disposer costs, expected/worst-case bounds, ownership, failure/reentry and exact retry behavior; existing test source was reviewed without claiming another run. No ownership defect found under the caller contracts. The class XML cost comment is corrected for retained capacity and disposer work; all four executable bodies are unchanged. No new manifest, duplicate source, build or test run. This closes the named component review only; whole callable inventory, evaluated graphs, other diagnostics and measured viewer performance remain open. November15 byte-arena callable/cost review completes the allocator, token, free-span and liveness scope in docs/byte-arena-allocation.md. Corrected search bounds to include historical full blocks and storage bounds to include aggregate retained list capacity. Only documentation/XML changes; inherited formatting preserved, no new build/test run or measured speed claim. |
| 23. M6 ownership/distribution (M6.7) | F-Q | Partial / Partial / Named | Settled: NMT 0a71c71f (November 23) replaced the ten excluded PS2 files with a clean rewrite and removed the exclusion; Shared's PS2 kernels are authored since October 23; decision 7 fixes the delivery as one folder per application with the Windows GUI and the Windows and Linux CLI publishes, a source archive, notices and relink materials, on this disk only. The ownership review of November 23 (TestOutput/ownership-audit-20261123/ownership-audit.md, one audit per root) counts 108 third-party scopes: 50 accounted for, 24 with an incomplete notice, 10 of unclear origin, 24 for the owner; 59 stay open. Waiting for the owner (owner-questions.md): 1, the Microsoft components in the self-contained Windows folders under Microsoft's terms, by December 1 (the System Library item remains only if 2a keeps PCSX2-modelled code); 2, NMT's PCSX2-modelled render-target cache and VU tools, project code no notice names in AWE, NMT and Shared, and an outside contributor's MIT lines in NMT, by December 9; 3, code written from decompiled programs or game source in BMT, NMT and Shared, by December 9 for a rewrite, otherwise December 16; 4, game artwork and data inside BMT, NMT and AWE and the origin of two icon sets, by December 9; 5, what the source archive holds (OTV recovered source, NMT goldens and SafeDisc tools, BMT NVSE bridge), by December 16. Ours, review rows 23 to 39, by November 30 so the publish rehearsal can list them, at the latest December 16 for project items and December 23 for texts: Community Toolkit, Spectre, System.CommandLine, .NET runtime, Tensors and ML 2.1.74 license texts where an application lacks them; the transcriber's notices if it is delivered; the six staged notice files (Shared and AWE applied by Foundation, BMT by the Bethesda session, NMT by the neversoft session); the model-viewer and nif.xml texts; one SharpGLTF Toolkit and Runtime sentence; the nwn2mdk copyright check; the stale notices and records S-1 to S-6. After the December publishes: one file listing per delivery folder compared with the notices, IMAGE-NATIVE-SOURCE.md beside each executable, and source and material bindings for the delivered revisions (the NMT bindings of November 14 and 15 contain the replaced files). | Nov 1 / Dec 23 | Oct 23 / - | Five owner answers, the first by December 1. Rows 40 and 41 of the review need the publish rehearsal of December 1 to 5. Two lanes apply their own notices. Not yet fetched from upstream: BMT's Spectre 0.55.2 and System.CommandLine 2.0.8 texts, fflate's license, model-viewer's NOTICE, the nifskope LICENSE. The review read project files, not publish folders, and finds only what comments admit. Microsoft's section 3 conditions apply when a folder leaves this disk. Media's declared MIT stays as it is (not asked now). |
| 24. M6 final platform/release readiness (R1-3, TB6) | F | Partial / Partial / Named | Current locked Windows publishes/startup plus scheduled Linux source builds and published CLI execution; all applicable app acceptance, package identity, notices and delivery docs. Prepare publication separately. | Nov 1 / Nov 14 | Inherited / - | Earlier gates; public visibility/push remains owner-controlled, macOS excluded November14 NMT0cbd7fd8/runtimeb13 current locked Full Windows publish/source-notice/material binding and published CLI checks pass; original SKN/SKA GLB export is byte-identical to retained output and Khronos reports0issues. These close current Windows delivery checks only; current Linux, GUI, terms and final whole-scope readiness remain open. November 15 BMT446af3f7b passes affected Full portable and Windows Fast application/profiler compilation with matching object/binary identities; this does not close Linux, GUI or release readiness. November15 BMT12d66668c passes Full portable/Windows compilation,133focused tests and three direct native capture runs; currentLinux/GUI/distribution readiness remain open.  November15 NMT857fb581 passes affectedFullportable/Windows compilation and118focused runnablecases; currentLinux, publishedpayloadrequalification, GUI and distribution terms remain open. November15 BMT dce1f39c8/runtimeb13 passes locked Full portable643.532s and Windows558.474s,88focused cases without skips/failures,13owned+22preserved hashes and four DLL/PDB groups on each platform target. These are Windows-hosted builds/tests, not Linux execution or a new publish; final current-source platform/GUI qualification remains open. November15 BMT5d5fdff2c/runtimeb13 passes Full portable638.457s and Windows553.939s,71focused tests(0fail/skip),seven owned/twenty-two preserved hashes and eight DLL/PDB copy groups. No new publish/Linux/GUI qualification. NMT6d556ad0/runtimeb13 passes affectedFullportable/Windowsbuilds and83runnable tests; no new publish/Linux/GUI or distribution qualification. November15 BMT80a99022c / Shared61eaa714 passes Full portable659.612s and Windows625.736s,137focused cases,13owned/22preserved identities and12DLL/PDB copy groups. All consumer source pins equal61eaa714; other pin-only adoptions do not refresh builds. No publish/Linux/GUI acceptance. November15 BMTe8f296d4d/Shared61eaa714 passes Fullportable650.684s and Windows659.125s,68focused cases without failures/skips,sixowned/twenty-twopreserved hashes and12DLL/PDBgroups. NMTcurrent-source Linux archive is prepared, not executed; no newpublish/Linux/GUI acceptance. November15 NMT9bdf3624/Shared61eaa714 actualLinuxFast app/testbuilds115.54/83.10s and63cases/CLIhelp pass, exactsource/lockedgraph verified,247.136shostbatch andnormalguestretirement. Subsequent Full cross-publish, published Linux CLI/export, notice/native-material/source access and modified-MDEC rebuild checks pass for9bdf3624/61eaa714. Current diagnostic remediation, Windows/GUI and terms remain open. November15 requirement audit: original M6.6/R2 do not require duplicate Full analyzer execution on each compiler host. For NMT9bdf3624/Shared61eaa714, same-source Windows Full linux-x64 publication covers target/RID/trim/single-file analysis; actual Ubuntu Fast source/test builds and published CLI cover Linux compilation/execution. Full/Fast restored targets/libraries match and inspected source selection is TFM-based, with no Linux-host-only branch found. Linux-hosted Full analysis was not run and is not an independent missing gate for this selection. This does not close existing diagnostic defects, whole-review, GUI or licensing obligations. See docs/owned-source-licensing.md for requirement and policy links. BMTexactR61endswithnonquiescentterrainfailure; noGUI/performanceacceptance. |

## Historical October 27 working-day checkpoint

Milestones accepted remain **1/6**. Named deliverables closed today include NMT's
same-source Windows/Linux publication and CLI checkpoint, the original Apocalypse
PSX v3 native preview/picking/thumbnail/CLI integration, and Arena's approved black
undefined roof caps. The new NMT review card preserves all earlier feedback.
BMT's retained-source Linux feasibility trial passed in the existing2GiB guest;
current-source platform acceptance is still running and is not credited yet.

Remaining work includes current BMT platform/shell acceptance, the named media
and domain journeys, required world/actor strata, independently qualified animated
exports, and M6 quality/distribution closure. GUI acceptance waits for a new desktop
window; the current build is active work, not a memory-admission wait. November1
remains unsupported as a reliable completion forecast. Animated-export bounds,
remaining game/domain qualification and full quality closure threaten November14;
feature scope and the November7 implementation gate remain unchanged.

## November 12 delivery status

Milestones remain **1/6 closed**. Named deliverables closed today include the
Shared Linux native reconstruction/replacement and movable delivery bindings;
BMT map/preset/mobile export work, Starfield material and FO76 terrain/CLI
corrections, bounded parser repair, shared GLB validator adoption and native camera
framing. Each retains its exact-source receipts below; this is not whole-app closure.

Remaining critical work: current NMT/BMT Linux source qualification; consolidated
shell/media/domain acceptance; unresolved material, actor and game strata; Reporter
whole-clip animated GLB/Blender bounds; and outstanding full diagnostic/manual
quality obligations. NMT Linux compilation is blocked by the existing2GiB guest;
no Windows setting has changed. Reporter remains a measured0.630840990mm refusal
against0.500mm after rejected changes were restored. These are independent of the
completed export-validator and camera work.

**November14 full delivery is unlikely.** The November7 feature-complete gate was
missed. No scope reduction or extension is assumed. Today's SDK/native/WSL runs
were active execution with recorded durations; source preparation continued while
serialized workloads ran. The peer REA import window through23:00CST was released
then retired without a peer workload; it is not a current wait.

## November 13 delivery status

**Milestones closed: 1 of 6 (M1 retains its October24 acceptance). Full November14
completion is not on track.** The November7 feature gate was missed; the remaining
features, fidelity failures and qualification work cannot be relabeled as final
corrections or silently removed from scope.

Named results accepted today include common runtime pin b13c6335 across all four
applications; BMT handled CLI failure codes, FO4 absent-placement handling, Mobile
whole-layer draw order, the corrected default test suite, exact music output parity
(155 files / 432267123 bytes), and portable Shadowkey/Travels map PNG export. Earlier
November13 records retain the accepted viewer-loading, material and thumbnail-owner
corrections. These are bounded results, not whole-application or milestone closure.

At23:36, NMT's MMOD/PSMCT32 alpha correction passes one locked Fast portable build
(208.146s, 9 graph warnings, 0 errors) and 92 focused cases; two existing original
capture cases skip because their GS dump is absent. The correction and scoped review are committed at NMT1a89630c. Both owned files
and89inherited tracked files retain their verified hashes. BMT's P3a value model passes the initial Full portable build and
188 focused cases. The corrective batch for its new test/map diagnostics is now
running; corrected focused/default and Full Windows/profiler results remain pending.
P3a does not yet connect the new distance rows to the viewer and does not fix stutter.

The critical unfinished requirements remain rows2-3 and24 current Windows/Linux and
shell qualification; rows5-6 and8-10 current browser/media/recovery acceptance;
rows11-19 native rendering, complete actors/domain playback and independent animated
outputs; rows20-23 complete diagnostic/manual-quality and licensing obligations.
Reporter still refuses the original case at0.630840990mm against the unchanged
0.500mm bound. Linux source compilation remains constrained by the current2GiB guest.
Live GUI/profile acceptance awaits a current desktop window. No Windows settings,
fidelity tolerances or work limits have been changed; NMT PS2 ownership is unresolved.

Active execution and waiting are distinct: the first P3a Full build took35m51.6s and
finished at20:39:53; the continuation resumed at23:25. The intervening2h45m was not
build time or completed development. Current builds/tests are serialized; source
review and documentation continue alongside the single heavy job. November14 work
continues within the existing deadline, but the precise open obligations above
remain a delivery gap rather than an assumed extension.

## Current work - November 15

- **Starfield plants and optional Xbox texture dependency - November15.**
  BMT94047f521 isolates DDXConv behind non-inlined conversion calls; ordinary DDS
  decoding and PC normal maps work when that assembly is unavailable. BMT12eb562b2
  integrates the complete SF-PLANTS-STILL source, cache invalidation and captions.
  One locked Fast portable/test build passed509.49s (44 warnings,0 errors); all174
  focused cases passed,0 failures/skips,16.884s, including three dependency-refusal
  cases and the actual Starfield material database. Windows/visual acceptance is
  pending the combined viewer batch; no new milestone closes. The owner disabled
  Smart App Control; four existing-binary CLI captures regained textures with no
  new DDXConv block. Invalid old captures/logs are queued for cleanup after removal
  was rejected. Existing missing-opacity warnings remain separate. Two requested
  Dawnstar screen exports (gate and ice corridor) were generated and inspected
  from the current CLI, using the existing mobile-screen-20261115 output root.


- **NMT published Linux CLI - November15, NMT9bdf3624 / Shared61eaa714.**
  Corrected the publish invocation after an early RID/locked-restore failure:
  Full locked graph restore, then Full linux-x64 publish without another restore.
  Publish passed in364.10s. Actual Ubuntu-Local published help/capabilities and the
  original Pigeon mesh export passed in10s; Khronos found no errors or warnings.
  Current local native-material binding passed. Task-started WSL retired normally;
  no settings changed. Existing logs/result: NMT/TestOutput/current-linux-delivery-20261115.
  The existing source/PDB check and notice comparison now pass: six assemblies,
  45 source/package notice bindings and 46 published external files. The existing
  source.tar and manifest were moved, without duplication, beside this delivery in
  _local-delivery-20261111/NeversoftMultitool-9bdf3624/source; APPLICATION-SOURCE.md
  links them and gives the corrected rebuild recipe. The actual modified-MDEC Linux
  application rebuild passed in86.46s (95.73s whole batch): one diagnostic IDCT
  expression changed162/768fixture bytes, and restoring original source/binaries
  restored both original hashes. Published output remained unchanged. The task-started
  guest retired normally; temporary backup binaries were removed. Ordinary logs and
  the tiny reproducer stay in the existing delivery batch. Full Linux analysis and
  distribution terms remain open; no permission or game-fidelity conclusion is drawn.
  The earlier current Linux Fast source-build pass remains credited.

- **Viewer memory recovery source complete, uncompiled - November15.** Seventeen
  implementation/test files complete sustained-Watch progress using current-demand
  identities, existing dwell and retirement gates. Inactive-history traversal was
  removed in the one source review. Requested radius/exact-mode behavior is retained.
  Keep these changes for the complete S2-S5 integration build; no separate leaf build
  or acceptance bundle. Actual settlement and Morrowind/FO76 motion remain open.


- **Mobile generated floor plans - November15, BMT9e0f9b439.** Complete generator,
  map/browser/inspection and CLI integration was coded before its first build.
  Fast portable passes (279.45s,52warnings,0errors);177selected cases pass with no
  skips (12.917s). Both original game map2 exports passed and were visually checked.
  Compact labels replace explanatory layer names. Full analysis, current GUI/Linux,
  entities and3D remain open. Three new compiler warnings join the next integrated
  quality pass; no warning-only build. Ordinary test/export logs and the two PNGs:
  BMT/TestOutput/mobile-floor-plans-20261115. No additional acceptance bundle.


- **2026-11-15T13:13:15-06:00 - NMT Linux Fast source/runtime passed; BMT exact-R61 check failed honestly.**
  NMT9bdf3624a3692245ecb3f95131da60ada2230335/Shared61eaa714: the changed approach uses the supported Fast profile, rather than repeating the two failed Full-analysis attempts in the unchanged2GiB guest. Exact current working source archive d465586c40fe06234c74538a22ca883a52a36666da4aada6176abccab15e2a1e and manifest a750f8cd8e01b6fdbfb280b3ff1f102501bc858eea433d50edd4178bd3d46f81 passed complete locked Full/Fast graph restores and source verification. Ubuntu24.04/SDK10.0.401 builds the portable app in115.54s(49graph/compilerwarnings,0errors), tests in83.10s(1inheritedcrefwarning,0errors); all63selected cases pass,0fail/skip,2.463s; actual Linux CLIhelp exits0. All4679parent source identities and5589pinned Shared files remain bound. Host batch247.136s, no timeout, guest retirement0. Evidence: NMT/shared/Multitool.Shared/TestOutput/linux-acceptance/nmt-current-20261115/outcome.json. CPU1/1.5GiB process-local heap and existing serialcompiler were used; no Windows/WSL settings changed. This closes the named current Linux Fast source/runtime slice, not Full Linux analysis, publication, original exported-output, native-material or distribution acceptance.
  BMT e8f296d4d exact61.035156-cell Appalachia0,0 approved profiler exited1 after275.083s. It declared settled and measured30s, but end capture correctly refused TerrainUploads=1 at the duration boundary. No image was produced. Complete aggregate intervals cover804frames/29.617s:27.147fps, weighted36.847ms, maximum1910.910ms, instrumented5.546MB/frame; sampledprivatepeak15.222GB, localVRAM5388MiB/15280budget. These are failure diagnostics, not settled-performance or motion acceptance. The1920x1080outerwindow yielded1904x973client, so no1080capture qualification. Actual Morrowind/FO76motion remains open. Evidence: BMT/TestOutput/p4-memory-governor-20261114/r61-exact/outcome.json.
  Bounded source review now explains the continued terrain work: the818measured frame records contain859newuploads and zero budgetevictions; frustum-rejected resident count rises by859. Off-screen cells continue filling while the existing census can mistake sampled zero-upload frames for no pending work. A separate cold light query forces all model/material/actor placements per radiuscell before the normal frame budgets. Foundation owns a coherent correction: truthful pending terrain demand/freshness in census/quiescence, independent emitter preparation and an early unsupported-grass gate; two named first-catch CA1508 simplifications join that same batch. Source edits are in progress, uncompiled/unaccepted; no cull/radius/fidelity threshold is relaxed. Mobile D1 remains the second feature lane. Its capped Python package helpers are explicitly allowed alongside compilation after the profiler retired, avoiding the earlier unnecessary multi-hour helper wait. S2-S5 remain held. M1 alone1/6; deadline remains missed.


- **2026-11-15T12:57:16-06:00 - BMT terrain physical admission accepted at e8f296d4d; existing heavy window released.**
  Streamed near/distant terrain now gates measured DEFAULT backing and ring/transient UPLOAD births under live Watch, preserves existing-capacity reuse and keeps held CPU work pending. Exact/depth paths bypass only the hold. Failed releases retain native ownership/charges; hidden retirement and failed-initialization cleanup remain reachable. No Shared API/pin change: all consumers retain61eaa714.
  Commit e8f296d4d28c40f4d818b39f2bda7be852eeef2e: Full portable650.684s/15144emitted graph warnings/0errors; Full Windows application/profiler659.125s/7567warnings/0errors. All68focused cases pass,0fail/skip,including six new WARP cases;6.541s runner/10.530s wrapper. Six owned/twenty-two preserved identities and six DLL/PDB copy groups per target match; no actual MSB3026/AD0001/AD0002. Scoped review BMT/docs/complexity/terrain-memory-admission-20261115.json SHA2568d9720b40bcc774213d1b97ee6cf3a06de96d336fd6b67ad10ff9f429f926bc1. Portable7/Windows17owned warning sites include6/16exact inherited sites respectively; only new CA1508 is the redundant first-catch null check, retained for coherent M6 cleanup. No new test or near/LOD/Frame diagnostic.
  The portable build completed05:38 during the roughly05:30-12:42 usage interruption and was recovered without rerun. That gap is elapsed waiting, not seven hours of active investigation. Active compilation for this batch totaled1309.809s; test wrapper10.530s. No GUI or Windows settings changed. R61 settlement, Morrowind/FO76 motion, global memory, fixed/index/PSO/pinned allocations and managed decoded data remain open.
  Mobile T3D-GEN package(a),manifest12b75f58dd01f4732b84fe652cc02e2b3ee2faa176fc8a3b007eb632bd3166f3,passed bounded independent integration review with17new paths,101synthetic/3guarded original cases; it is not yet integrated/compiled and has no production caller before T3D-PLAN package(b). T3D-PLAN remains awaited, source-only. NMT current-source archive at9bdf3624/Shared61eaa714 is prepared for the next explicitly scheduled Linux batch; archive preparation is not Linux acceptance. Prepared R61 profiler permission is pending; independent work continues. November14deadline remains missed,M1alone1/6,21/24unequal checklist groups open.


- **2026-11-15T05:24:49-06:00 - BMT reference geometry physical admission accepted at 80a99022c; all consumers use Shared 61eaa714.**
  Live Watch now holds measured reference DEFAULT backing and ring/transient UPLOAD births while preserving existing-capacity reuse. Exact operations bypass only admission. Held meshes remain pending, distinct from hard-budget failures; real retirement and failed native release keep their owners and charges. Hidden-frame maintenance follows fence/deletion retirement. Shared's additive, nonmutating allocation plan fixes the oversized virtual-slot mutation found during review.
  BMT 80a99022c0c868251a85fa0eaab93f2bd759426c: Full portable 659.612s / 16903 emitted graph warnings / 0 errors; Full Windows application/profiler 625.736s / 11186 warnings / 0 errors. All 137 focused cases pass, 0 failures/skips, including 22 new cases (14 portable, seven WARP, one source-wiring case); runner 6.387s, wrapper 9.359s. Thirteen owned/twenty-two preserved identities and six DLL/PDB copy groups per build target match. No analyzer exception or stale-copy diagnostic. Scoped review: BMT/docs/complexity/geometry-memory-admission-20261115.json, SHA256 e38ec14902b8903c544f8bc5beb6cac32bd74aefbfb46ad5c799ec0c94317f48; ordinary results under BMT/TestOutput/geometry-memory-admission-20261115.
  Shared 61eaa71472c9aada1439bd31c7660610e08c5580 passes its Full Core/test build (152.525s, 12262 graph warnings, 0 errors) and 26 allocator cases (0 failures/skips, wrapper 7.423s). All 28 affected Shared warning sites are inherited. BMT has seven inherited/four new portable sites and 32 inherited/two new Windows sites: retained ownership/null-denial findings are reviewed; the first-catch CA1508 simplification remains M6 cleanup. This is not whole-quality closure. All four consumer gitlinks are identical: AWE 2d1a4c65, NMT 9bdf3624, OTV 50119cf8, BMT 80a99022c. The other three pin-only commits do not imply new application qualification.
  The NMT licensing addendum records the accepted adapter compatibility and unchanged provenance/permission, Windows-component and current Linux obligations. Active compilation for this Shared/BMT batch totaled 1437.873s; focused test wrappers 16.782s. No approval wait or GUI/settings change occurred; all qualification processes retired. M1 alone remains accepted (1/6); 21/24 unequal groups remain open and the November 14 deadline was missed.
  Next within P4: the five-path near/distant terrain physical-admission candidate plus six WARP cases is staged and independently source-reviewed, not yet applied or executed. It preserves held near cells and LOD patches as pending. Shared index buffers/PSOs, pinned textures, managed decoded memory, global residency, R61 settlement and real-game pacing remain open. Mobile D1 is the second feature lane, source-only/not READY. No new deadline or scope reduction.

- **2026-11-15T04:47:40-06:00 - NMT PS2 adapter compatibility accepted at6d556ad0; licensing remains open.**
  Commit6d556ad06b134668e6a2063fe295e1e060e76693 qualifies the three application transport/gate adapters around unchanged Shared mappings. Existing partial-input, non-power-of-two, explicit16 preference, odd floor sizing, independent-output and cache contracts remain. Historical THUG/THAW provenance/notices and ten-file PS2 exclusion remain; no clean-room or permission claim.
  Fullportable283.673s/2710warnings/0errors; WindowsFull249.906s/1098warnings/0errors. All83runnable focusedcases pass(53wrappercases,30new), including five pinnedPS2RGBAimages and two independentPSPRGBcomparisons. One explicitwhole-corpus test deliberately notrun; no missingfixture. Runner7.302s/wall12.741s. Fourowned/211preserved identities and fourportable/twoWindows DLL/PDBcopygroups match. Owned diagnostics0; no analyzerexception/stalecopywarning. Review NMT/docs/complexity/ps2-swizzle-adapter-20261115.json SHA256 22c9d9d92a18c080f064b3af9e64b99219bdc27e5f7cd31d408ca2caecb9a071; outputs NMT/TestOutput/nmt-swizzle-adapter-20261115. Active compilation533.579s plus12.741s focusedexecution; no permission wait, GUI/settings change or remaining SDK/test/native workload. Runtimeb13 unchanged.
  P4 geometryphysicaladmission remains source-only. Review caught virtual-block mutation from Allocate/Free probing, failedringcleanup stranded behind Watch, and unusable cold64MiBring birth foroversized requests. Repair needs a nonmutating Shared allocatorquery, independentcleanup and accurate stagingplanning; root owns pin coordination. Canonicaldirtyallocator/tests are preserved. MobileD1 remains secondfeaturelane/source-only/notREADY. November14deadlineMISSED; M1alone1of6,21of24unequalgroupsopen. No scope/deadline change.

- **2026-11-15T04:27:48-06:00 - BMT terrain backing retirement accepted at5d5fdff2c.**
  Empty near/distant terrain DEFAULT buffers now release only after all exact ranges and per-block copies retire. Existing deletion queues retain draw/copy ownership; failed native disposal remains charged and retryable. Maintenance runs after live frame retirement even when terrain is hidden or unloaded. Replaced world caches retain their actual pending charges until delayed release, so memory recovery cannot report early completion.
  Commit5d5fdff2c835acbcebf6f4cab46dfaf9e58fc600 owns five production paths, two tests and the scoped review; Shared runtimeb13c6335 unchanged. Fullportable638.457s/15139warnings/0errors; WindowsFull553.939s/7564warnings/0errors. All71focused cases pass,0failed/0skipped,6.160s runner(8.670s wall), including four new WARP cases and one new portable cache-replacement case. Seven owned/twenty-two preserved hashes and four DLL/PDB groups per target match; no analyzer exception or stale-copy warning. Affected warning-site counts are unchanged; inherited ownership findings remain reviewed, broadM6open.
  Scoped review BMT/docs/complexity/terrain-backing-retirement-20261115.json SHA256 0a810446ee341506dd0f8af9d251af7f96bf669c15de909e23d48c434e3bc4cf; ordinary outputs BMT/TestOutput/terrain-backing-retirement-20261115. Active source/review work preceded1192.396s of serialized compilation and8.670s focused execution; no permission wait, GUI input or settings change. No SDK/test/native process remains. This closes the terrain physical-reclamation component only: partially occupied blocks, geometry/staging Watch admission, globalmemory, exactR61 and Morrowind/FO76motion remain open.
  Quality lane: NMT candidate replaces three surviving application transport/gate bodies using unchanged Shared mappings and adds30synthetic cases in the existing test class. Four files are source-reviewed but uncommitted/uncompiled at857fb581; non-power-of-two/odd sizing and actual texture fixtures await qualification. Historical THUG/THAW provenance and all notices remain; this is neither clean-room nor distribution clearance. MobileD1 remains the second feature lane, source-only/notREADY. November14deadlineMISSED; M1alone1of6,21of24unequalgroupsopen. No scope or deadline change.


- **2026-11-15T03:46:33-06:00 - BMT dce1f39c8 streamed texture memory admission accepted within scope.**
  Live world texture uploads now reserve actual DEFAULT and UPLOAD allocation footprints before native creation. Existing Watch pressure freezes growth; deferred work remains pending. Exact capture/export bypasses the hold while retaining accounting. Node identity isolates obsolete resolves/uploads from replacement entries. Copy staging retires when its fence advances even if no new upload is admitted; texture charges persist through deletion-queue transfer until actual disposal. Failed release keeps its owner and charge for explicit retry.
  Commit dce1f39c83abd2b46549739b566c0bde1cf90582; Shared runtime b13c6335 unchanged. Full portable643.532s/15139warnings/0errors; Full Windows558.474s/7564warnings/0errors. All88focused cases pass,0failed/0skipped,6.016s runner time (9.937s wall), including12new portable and2actual WARP cases. All13owned and22preserved file/lock hashes match; four portable and four Windows DLL/PDB groups match. No analyzer exception or stale-copy warning. The29targeted actor-frame test findings are removed; two older test CA1861 sites remain. Two new CA2000 ownership-transfer sites are independently reviewed and explicitly dispositioned without suppression; existing cache/GUI diagnostic sites remain.
  Scoped review: BMT/docs/complexity/texture-memory-admission-20261115.json, SHA256 aa07b6df170f8506041c890953b981b5ed4f951bff41c04ce719139d6bf184d7. Ordinary build/test/binding outputs: BMT/TestOutput/texture-pressure-20261115. Source/review work and serialized compilation consumed this batch; no permission or desktop wait held it. No SDK/test/native process remains. No GUI input/settings change. R61 exact coverage, real-game motion, global arena/system memory and pinned/synthetic allocations remain open; the retained unlaunched R61 command now points at the current Full binary. Bethesda may recheck S2 revision2 against the new WorldView3D base; adoption remains held pending its applicable acceptance. Mobile D1 remains the second source-only feature lane.
  The licensing row now names its actual finite remaining actions rather than stale authorship hunting: surviving THUG-attributed wrapper/local-table scope, Windows-component terms and current NMT Linux binding. This is a checklist correction, not licensing clearance. Milestones closed remain1/6;21/24unequal groups remain open. November14deadline missed; no scope reduction or deadline extension.


- **2026-11-15T02:59:19-06:00 - NMT 857fb581 corrects stored 16-bit display alpha.**
  PSMCT16/16S display composition retains the post-FBA/post-mask alpha bit independently of TEXA-expanded texture alpha, using the existing framebuffer base/width/format cache identity. Cached and VRAM display paths now use 0/128. Unknown written cache metadata refuses instead of falling through to aliased VRAM. Texture and diagnostic alpha remain unchanged. Commit: 857fb581e5c46d293253a9957c04875c5eed35a9; runtime b13c6335 unchanged.
  Full portable build: 309.440 s, 2,711 warnings, 0 errors. All 118 runnable focused cases pass, including 34 new cases; two existing original GS-capture cases skip because the capture is absent. Test execution: 5.415 s. A new nested-conditional diagnostic was resolved with an equivalent true/false/null switch before the planned Windows Full build. Equivalence was independently reviewed; portable/test source hashes remain explicit. Windows Full: 261.847 s, 1,098 warnings, 0 errors on final source, with no new owned finding; inherited PixelPipeline CA1508 remains. Four portable and two Windows DLL/PDB groups match; all 211 preserved file/lock hashes remain unchanged. No analyzer exception or stale-copy failure. The first Windows verification expected four groups incorrectly; NMT produces two, checked without rebuilding.
  Scoped source/cost review: NMT/docs/complexity/pcrtc16-alpha-20261115.json (SHA256 cc329adaf7b4b033c369fe4ac961e91fec045ef862196098fc20f7d002cc5346). Inputs/results: NMT/TestOutput/nmt-pcrtc16-20261115. Repository structure checks still fail existing large-file/partial/placement rules; the 532-line stateful cache has an explicit documented exception. M6 quality, AMOD, exact rounding, display offsets/timing, and hardware/game/GUI acceptance remain open. SDK/test workloads are retired; no desktop input, settings change or approval wait. Work comprised source, tests, review and serialized compilation; no original replay occurred.
  BMT quality work statically addresses 29 new actor-frame test findings in NpcAnimationFrameSequenceTests and NpcAnimationStepOptionsTests only (readonly expected arrays, switch and formatting). These remain uncommitted/uncompiled for the next coherent BMT feature batch. Bethesda docs 2e6d4f01d and review-tool commits 78fd731c3/94b8dae16 are observed; update 77 presents the unchanged optional Lydia WebM while preserving stills and feedback. Mobile D1 remains source-only/not READY at its latest canonical update. The SSE body-NIF specular-strength-3 refusal and Blender degradation remain correct representational limits. No clamping, scope reduction or tolerance change. M1 alone is closed (1/6); 21/24 unequal checklist groups remain open. The November 14 deadline was missed.

- **2026-11-15T02:32:54-06:00 - BMT12d66668c actor frame capture accepted; original Travels generator comparison passes.**
  The Windows CLI now supports render npc --animation-frames with explicit ordered --animation-step values: one prepared actor/scene/session/target, initial frame plus each requested update, fixed camera, streaming PNG and invariant timeline CSV. Nonempty output destinations are refused, completed frames survive later cancellation/failure, and incomplete actor sequences fail the command. Existing frozen-input/source/event restrictions remain; this does not qualify original-game motion or animated GLB/Blender fidelity. Usage: BMT/docs/actor-animation-capture.md.
  Full portable645.683s/15166warnings/0errors and Windows Full581.618s/7562warnings/0errors pass. All133focused cases pass,0failed/0skipped,7.536s execution. Four portable and four Windows DLL/PDB groups match;11owned and6inherited/lock identities were preserved. No new production findings, copy failures or analyzer exceptions.29new test-only CA1861/RCS1238/IDE0055 findings remain in M6 for the next coherent cleanup; no style-only rebuild or diagnostic suppression. Scoped review BMT/docs/complexity/actor-frame-sequence-20261115.json SHA88d9449d4b47a65b446ec509ba8e3376cd3ba432aeca3e86ed375272e5c73fcd.
  Three direct D3D12 hardware512captures pass: Lydia still29.844s and Addvar still27.095s remain byte-identical to previous review pictures; Lydia sequence34.776s yields321valid transparentRGBA PNGs, all distinct, with initial frame identical to the still and320exact1/32-second updates ending at10seconds. Root inspected both stills and sequence frames at2.5/5/10seconds. PNGs total89286971bytes; timeline SHA b0bef2864d262a9780a066d850479f7fa48c0ad963f356a49d8f3cb12ca2269b. A512px32fps transparent WebM review derivative is24082705bytes/10.031seconds/SHA0f388083853bad09918e02cc045b76f5919266d8212609d65692456c9a403497; its first-frame transparent background is retained, but229edge-alpha samples differ by1 after encoding. Original PNGs remain authoritative; no pixel-exact video claim. Outputs/receipts: BMT/TestOutput/actor-frame-sequence-20261115. All SDK/test/native/encoder processes retired, no desktop input/settings changes or approval wait.
  Mobile's bounded original Java generator runs also passed once (Dawnstar2.014s,Stormhold1.188s; allchildrenexit0). Mobile's02:04comparison reports wall digests72/72, Stormhold next draws36/36, predicted fourcross-checkdifferences and Dawnstar town match; original streams consume exact lengths. D1sourcepackage remains notREADY/notintegrated; renderer/export/entities and Stormhold town execution remain open. Exact dumps/receipts stay under BMT/TestOutput/mobile-20261111/TRAVELS-3D. No unchanged oracle rerun.
  BMT12d66668c5252cd94ab99ed49a0207817400d5ef; runtimeb13c6335unchanged. M1alone remains closed(1/6),21of24unequal groupsopen; November14deadlineMISSED. This closes the scoped CLI capture deliverable, not a milestone. Live GUI/performance, currentLinux, independentanimatedoutputs, remainingdomain/renderingcoverage, M6findings and distributionterms remain required. S2/S3-S5/otherheldpackages stayheld.


- **2026-11-15T01:50:17-06:00 - BMT446af3f7b frozen-input SSE idle continuation accepted.**
  Exact original SSE identities now admit neutral playback past PickNewIdle while actor inputs and AI response remain frozen. The original synchronous handler changes request flags without immediately resetting the clip. Strict whole-traversal admission, independent clocks, SSE float32 and original-release arithmetic remain intact; later AI responses, restored controls and general game animation are not qualified.
  Full portable passed in 641.363s (15,137 graph warnings, 0 errors). Initial focused tests passed 189/198; nine failures exposed a wrong test expectation that a fixed weapon-offset sampler was a running clock. Independently sourced shield/body periods corrected only that helper. Test-only Full passed in 212.188s and the 17-case affected class passed in 7.849s, yielding 198 distinct passed cases, 0 remaining failures/skips. Windows Fast application/profiler passed in 275.941s (3 inherited warnings, 0 errors). DLL/PDB copies match; six inherited/lock identities and runtime b13c6335 are preserved. The prior RCS1238 and eight xUnit1051 findings are resolved; 30 inherited formatting findings and broader quality remain open.
  Three direct native D3D12 hardware captures passed without persistent-thumbnail reads or desktop input: Lydia still 27.632s, Addvar still 27.597s, Lydia after 320 ordered 1/32-second updates 27.657s. Static PNGs are byte-identical to previous stills. The last log confirms elapsed=10 and end-exclusive=Infinity; its transparent 512px final-pose PNG (SHA b0ef5c16e554ed7433258c0315503ab7dee506cd8d1653104e241d9d6eb259dc) differs in 106,808 pixels from the still. Root inspected all three; no motion-video or game-pixel acceptance is implied. Owned processes retired. Existing review pictures and feedback remain valid.
  BMT checkpoint 446af3f7b7b25d3dca5eb120fdc114bf552ad987; scoped review docs/complexity/sse-frozen-idle-continuation-20261115.json (SHA 25b779b70c3b0d4a1a8370e085a043930561ec0efc3c2ba8c6e94aa26403cde8); actual receipts under BMT/TestOutput/sse-idle-continuation-20261114. Recorded build/test/capture durations are executed work; no approval wait. M1 alone remains accepted (1/6), with 21 of 24 unequal groups open and the November 14 deadline missed. Live GUI/performance, current Linux, independent animated outputs, remaining domain/rendering coverage and distribution terms remain required. Mobile D1 is not ready; S2 and other held packages stay held.

- **2026-11-15T00:58:45-06:00 - BMT08a0b86d5 bounded SSE playback and fresh native captures checkpointed.**
  Fresh frozen exact-source SSE playback now uses the original executable's float32 clock and stops strictly before the7.133333206176758-second authored event. All177affected synthetic/original/complete-actor cases pass,0skips/0failures in56.156s. Full portable application compilation completed; an incorrect test-only null-versus-empty assertion was found before execution and the initial test compilation was stopped. Corrected test-only Full passes208.256s/8326emitted graph warnings/0errors, reusing production. WindowsFast main/profiler passes283.887s/3inherited warnings/0errors. Four portable and fourWindows DLL/PDB groups match; six inherited/lock identities and runtimeb13 are preserved. One new production RCS1238 and eight xUnit1051 test warnings remain explicit nonurgent M6 findings; no diagnostic suppression or whole-quality claim.
  Three fresh direct native hardware512 captures passed: Lydia28.246s/SHA72e013bf4042e813bfc486922a7ba47779dc0e4a0a79afa1043d1838443e91dc; Addvar27.575s/SHAa053daad358dde292fd318f2cee91d16d73134db828b12a79290914f5b1a9a41; Lydia after16ordered0.03125-second updates27.918s/SHA319037a9b31864eb7f55678039adc96ff5503784134a7c9256bd8d9ee1593894. All are512x512RGBA with transparent background, zero skips/failures, and retired owned processes. Root visually inspected each; the half-second output differs from the still and logs the finite event bound. These are product-native pictures, not a motion video or original-game pixel comparison. Existing render npc bypasses persistent thumbnail storage; no cache, feedback or settings were cleared. Inputs/results live under BMT/TestOutput/sse-idle-continuation-20261114; scoped review docs/complexity/sse-bounded-playback-20261115.json SHA15f84280ff68d32ae54fc0039ca9d60192979d460fc0a13ae15dceefb6f3cce8. Bethesda receives both fresh stills for the existing review75 card. Actual active SDK/test/native work completed; no approval wait. M1alone1of6,21of24unequal checklist groups open, November14 deadline missed; continuous SSE external-event handling, game/material equivalence, independent animated outputs, live GUI/performance, currentLinux and distribution terms remain open.


- **2026-11-15T00:15:30-06:00 - Addvar native CLI thumbnail passed.**
  The existing generate-actor-thumbnails command against the installed SSE root produced one new 512x512 PNG in29.826seconds (written1/cache0/unsupported0/failed0), exit0 with the owned process retired. BMT production3b8321270 and WindowsFast DLL11a39ce31a4ae6f5379743186f91599e21472ae634d5e203ac974fc379a13784. PNG TestOutput/sse-addvar-native-20261115/original-addvar/tiles/npc_00013255-d0c2891c5fb1cc86.png, SHA5203c0dac6d3c0af6d177c6977d8c23003bb908b90dd2baa6e1f484e717142fe. Visual inspection found a complete head/hair/clothing portrait; this is product-native thumbnail generation, not game-pixel, weapon/scabbard or export equivalence. Bethesda review update75 is staged pending a fresh Lydia image on the next coherent binary; existing feedback/history remain preserved.

- **2026-11-15T00:36:00-06:00 - Bounded SSE playback candidate integrated; validation running.**
  Original SkyrimSE.exe846efccf0c1374d71f892907f46549560f2fcb0a75cb87a3eed438baa0f1402f native clock/state reads, selected365transitions and15machines per context establish a fresh frozen-input route strictly before the first authored event. The candidate selects SSE float32 clock arithmetic, retains LE arithmetic, source ownership and transactional cancellation, and ends before7.133333206176758seconds. Exact16-source admission and existing speed/mode/flags gates remain. Full PickNewIdle handling, reused game controls, continuous playback and runtime/game-pixel equivalence remain unqualified. Nine owned files are frozen against BMT069f29f5570440392603782b74734838234c8801, six inherited/lock files preserved, runtimeb13 unchanged. Single Full portable build started under6GiB/one-node/8GiBcommit-headroom limits; affected focused tests and Windows compile follow. Inputs TestOutput/sse-idle-continuation-20261114/inputs.json SHA8da7852fcc094849d25965b5bfed912c1e35cac64dbb5436f63859428cfada87. No validation pass claimed yet. Native investigation used bounded reads of7.568-20.136seconds each; they are retired. Four-hour decision checkpoint03:48CST; no desktop input/settings changes. This closes no milestone; M1alone1of6 and November14 deadline missed.


- **2026-11-15T00:00:00-06:00 - November 14 delivery deadline MISSED.**
  The entire approved plan was not delivered by its hard deadline. M1 remains the only closed milestone (1/6); checklist groups1/4/7 are accepted and the other21unequal groups remain open, not a completion percentage. The exact unfinished requirements and acceptance failures remain in the single checklist above and the November14 23:43 gap report below. No deadline extension, scope reduction, tolerance relaxation or automatic acceptance is asserted. Work continues under the existing authorization and priorities. Active implementation/qualification and waiting remain distinguished; the owner's active game prevents GUI/GPU checks, and the unchanged2GiB Linux limitation is not retried.

- **2026-11-15T00:04:00-06:00 - S2 revision2 source review completed; adoption still held.**
  Read Bethesda's November14 23:51 delivery and November15 00:00 documentation update. Independent source review and integrator inspection found no concrete defect in the two requested corrections: grid resolution adds no wait, reuses only a same-world snapshot, coalesces the cached Ready task's follow-up, and guards only View-row application by world identity and cell size. Merged-model reconciliation remains before that guard. Eventual saved rows and a Merged rebuild acting as a new world's first grid are explicitly accepted source behavior. All six staged files match the manifest (SHA ae56ac5cfec21c26de0a764c844d7180b265284ac9fac5b8e2c346314902677c); this is not build/test/native acceptance. S2 stays staged until the existing P4 R61/global-memory/Morrowind-FO76 motion and affected-application gates pass. Documentation-only BMT f4ca8c30c/f7f108d8b follows source checkpoint3b8321270; runtimeb13 is unchanged. No owner-page publication requested.

- **2026-11-15T00:04:00-06:00 - SSE continuation investigation has a concrete native timing difference; no production change.**
  BMT TestOutput/sse-idle-continuation-20261114 retains bounded original-executable reads against SHA846efccf0c1374d71f892907f46549560f2fcb0a75cb87a3eed438baa0f1402f. RTTI connects hkbClipGenerator to vtable1419e3418 and hkaDefaultAnimationControl to141a09e38. The latter's slot4 at140bf61f0 uses separate SUBSS/ADDSS/MULSS/DIVSS rounding; copying the existing x86 double-intermediate clock would be wrong. One synthetic arithmetic discriminator differs at update10 (0x3e1e0989 versus0x3e1e0988); it is not a game-motion sample. Original clip update140ae8210 copies the old clip time into the control, calls140aea1b0, then directly writes the next local time only when clip byte+104 is zero; the helper's mode1 path dispatches control slot4. Activation140ae7b20 passes maxCycles2 to constructor140bf5ca0, which zeroes the counters. No complete continuation qualification yet: speed/start/reset helper semantics, exact selected-state transition metadata and event-bound semantics still need qualification; do not enable PreparedPlayback by deleting the static-only guard.
  Three retained-project, no-auto-analysis native reads finished in20.136/13.319/12.615 seconds, peak job about1.324GiB under4GiB/180CPU-second bounds. One initial metadata selection refused a leaf without unwind data before any Ghidra launch; its observed entry/final return was then bounded explicitly. The first15-byte activation fragment's decompiler output extended beyond its window and is not evidence; the second read's complete contiguous original assembly replaces it. Unselected calls and tail jumps remain unknown. All analysis children are retired, no GUI/GPU/SDK run and no settings change. Four-hour decision checkpoint remains03:48CST; next work is the named clock helpers and exact transition-array metadata, not a new architecture survey.

## Current work - November 14

- **November 14, 23:43 CST - pre-deadline delivery status.** Whole milestones closed remain 1/6 (M1); no additional milestone closes today from this batch. Named deliverables now closed: the scoped Addvar headless actor/inventory workflow and current NMT Windows source/notice/material/export checks. The 24 unequal checklist groups retain 3 accepted groups (rows1,4,7) and21 open groups (rows2,3,5,6,8-24); these are not a completion percentage. Their original requirement IDs and remaining acceptance criteria are listed above. Full delivery by November14 is infeasible and has not been relabeled complete.
  Remaining gates include current Windows/Linux and consolidated application qualification (rows2-10,24), native rendering and actor/thumbnail coverage (rows11,12,14-16), independent animated GLB/Blender fidelity (row13), domain/dialogue workflows (rows17-20), and repository-wide quality/documentation/performance/licensing closure (rows21-23). Concrete unresolved limits include the original animated bound0.630840990mm versus required0.500mm, current source compilation in the2GiB Linux guest, P4 live R61/global-memory/Morrowind-FO76 motion, general SSE/native animation fidelity, PCSX2-derived source ownership and other imported distribution terms. The owner's active game defers GUI/GPU execution; no settings were changed.
  Active automated time is recorded per build/test/publish in the entries and existing receipts below; compilation and executed tests are work, while deferred GUI/Linux gates are not credited as completed work. Source/integration work is additional. Next acceptance work remains the named open gates with unchanged scope and tolerances; no replacement deadline or automatic extension is asserted.

- **2026-11-14T22:45:50-06:00 - NMT current Windows delivery binding accepted.**
  NMT0cbd7fd8 with runtimeb13c6335 passed one locked Full Windows publish in627.415s (compiler623s;1098warnings,0errors). Eight PDB/source checks,12 authored notices compared source/bin/candidate,77 external files, published CLI help/capabilities/original16x16PNG conversion, and seven native-material bindings/21inputs passed. Total active batch725.728s;89inherited files and six historical bindings preserved. No new owned diagnostics, stale copies or analyzer exceptions.
  Candidate: C:/dev/Multitool/_local-delivery-20261111/NeversoftMultitool-0cbd7fd8/win-x64. Executablea2211896a6a877bad106ab590533cda04a3cde544fde57929b079bc303f5c6ee; inventory51070085bca80912d8a4b37fa8f3b11532bb1171ecc781f032ba358fe9c36439. Existing receipt NMT TestOutput/current-windows-delivery-20261114/result.json (SHA56342d73be66a1019ff38ffb1882fb5456c3f55e9f93c6845f4c775693e4f317).
  This closes only current Windows source/notice/material delivery. GUI, current Linux output, native animation, distribution terms and release acceptance remain open. Exclusive delivery layout released; no package/release/public push. Milestones remain1/6.

- **2026-11-14T23:43:01-06:00 - SSE Addvar source checkpoint and NMT published export accepted at their scoped gates.**
  The original SSE raw-weight interpolation, five endpoint pairs, exact male dagger/no-shield static pose, merchant outfit, baked head and source-authored dagger attachment now complete through the existing actor service. Addvar's original-asset test passed in 53.881 seconds. This is headless source/geometry acceptance; native pixels, SSE scabbard equivalence, broader actors and animated export fidelity remain open.
  BMT 3b8321270f8a3aaeb201370ace6a394e92c1206e checkpoints the batch from base cc687c4e0; runtime b13c6335 is unchanged. Eighteen owned paths (9 production, 8 test, 1 format note) are frozen in TestOutput/sse-interior-weight-20261114/inputs-r5.json, SHA 29522672a74eb303099dec5f986f04c93fd9d0be668a90cd527491c449b2080d. All three inherited files and three dependency locks are preserved.
  The first Full build was deliberately cancelled after 166.84 seconds for the missing dagger attachment guard. R2 Full passed in 1660.732 seconds, but its tests passed only 121/122: expanding every inventory candidate hit the 2048 display-row cap before seeded generation. The bounded graph-capture repair separates that display expansion from source acquisition without relaxing depth/work/refusal limits. Two original empty LVLI records, 00100E6C and 00100E67, also lack both LLCT and LVLO; the reader now accepts that exact framing and still refuses malformed present counts or missing counts with entries.
  R3 Full completed production compilation but failed its test graph on one new helper syntax error (1680.950 seconds, 15137 warnings, 1 error). R4 test-only compilation was intentionally stopped after 98.475 seconds to combine seven known test-formatting corrections. R5 test-only Full reused the unchanged production assembly and passed in 475.216 seconds (8318 warnings, 0 errors). All new owned diagnostics are cleared; 60 inherited sites remain. No analyzer exceptions or copy failures; four DLL/PDB groups match.
  The affected R5 pass completed 117/117 tests with zero skips in 109.205 seconds, including all 20 new inventory controls. Composite distinct coverage is 220: 103 retained unaffected R2 passes plus 117 freshly executed R5 passes. The prior failing Addvar case passed unchanged. Windows Fast/main/profiler compilation passed in 572.590 seconds (3 inherited warning occurrences across 2 sites, 0 errors); four Windows DLL/PDB groups match. The 19-path checkpoint includes the finalized scoped review, SHA 6ce5b1d2b39ee2c4cf9a3b0bdd2255630e62d12ba4654d1ad811c7fd4ebce8be. No GUI, GPU or profiler execution while Escape Simulator 2 is running.
  Bethesda S2 revision 2 is still being staged as source-only after the two requested corrections; adoption and S3-S5 remain held. P4 R61 settlement, global-memory behavior and Morrowind/Fallout 76 motion are still unverified. NMT's current Windows delivery passed as recorded above. Its current published original SKN/SKA export and installed Khronos check also passed in 4.087 seconds: the 235164-byte GLB matches retained SHA 8ada61a27ff5abb870f3bd74d8cb973dfa3daabd53fdaeef0f34b55cb2f6fecf; validator 2.0.0-dev.3.10 reports zero errors, warnings, infos or hints. Existing result TestOutput/current-windows-delivery-20261114/original-ska-result.json SHA e079cfac46fe4a9e3cb06855c11781b899084c003ff5685a169c9eeaf7aeaf8b. This qualifies current published export behavior and format validity, not native animation ordering/fidelity. All batch workloads retired. M1 alone remains accepted (1/6); the previously reported full November 14 deadline miss remains unchanged, with no scope reduction or extension.

- **2026-11-14T21:13:00-06:00 - Broader SSE actor investigation checkpoint.**
  Source inspection began about20:38; no production change or acceptance is
  claimed. The installed SSE master independently confirms Addvar00013255,
  male Nord, weight75, with MerchantClothesOutfit01NoHat0007144A. Its boots and
  torso addons00042239/00042238 enable male endpoint pairing and declare no
  clothing texture-set override. All ten body/hands/feet/boots/outfit endpoint
  members were found in original Skyrim - Meshes0.bsa, extracted exactly and
  inspected by the existing CLI. All are BS100 with matching per-pair vertex/
  face counts; this does not prove interpolation, correspondence or final slot
  visibility. Inputs and metadata are under BMT TestOutput/
  sse-interior-weight-20261114/source-inspection/endpoint-members.json.
  Original SkyrimSE.exe1.7.104.0 SHA846efccf0c1374d71f892907f46549560f2fcb0a75cb87a3eed438baa0f1402f
  has a confirmed body-morph type registration, GetRTTI leaf140FEAF50 and
  constructor140FEAC00. These do not establish the interpolation routine.
  Two REA cold imports reached their330s startup deadlines (11minutes combined);
  the second, restricted to one byte-identical code page, still analyzed retained
  unrelated exception/RTTI data. Neither returned procedure evidence or confirmed
  an out-of-memory error. Both sessions and native leases were closed. Smaller
  guarded PE inspections succeeded in25.826s,9.075s,9.359s and9.745s; no game,
  desktop, GPU or Windows setting was changed. Do not repeat these cold imports;
  next use a bounded no-auto-analysis read of the actual interpolation range.
  Addvar's next separate guard is male dagger/no-shield startup context(2,0),
  whereas the current SSE pose qualification admits only(1,10). Its selected
  graph path and armor-adjusted value need original-source qualification before
  admission. Interior weights, this pose and the final native portrait stay open.
  Bethesda review74/post23 now quote the corrected P4 trigger and all remaining
  acceptance gaps; Lydia's review72 publication is recorded below. BMT source,
  HEADcc687c4e0 and runtimeb13c6335 remain unchanged; all heavy work is retired.
  M1 alone remains1/6, and fullNovember14 delivery remains infeasible without
  unauthorized scope reduction. No deadline extension or milestone closure.

- **2026-11-14T20:35:00-06:00 - BMT live-memory source checkpoint qualified.** Commit
  `cc687c4e04a060440eb1ea09711cb56725f8fa3c` owns25 source/test/resource paths
  plus the scoped review; all three inherited files, three dependency locks and
  runtime `b13c6335` remain exact. Requested full-detail distance is retained;
  live pressure can apply a temporary per-world limit, protect current/shadow
  demand and retire only eligible inactive allocations. Exact profiler coverage
  remains default; adaptation requires explicit opt-in.
  Full portable1652.433s and test-only Full479.385s pass. R1 focused187/188
  exposed one stale source-text assertion; its stronger current-demand contract
  and four scoped borrowed-cache ownership justifications change no production
  behavior. R2 passes24/24; retain164 unaffected passes, total188/no skips.
  Windows R1 passes629.363s with four new XML cref sites; documentation-only
  correction passes R2 in615.309s with3inherited warnings/0errors. All DLL/PDB
  copies match; no new owned diagnostics, analyzer exceptions or copy failures.
  Compiler validation elapsed56.3minutes and focused runners29.2seconds; source
  review/integration time is additional. All heavy processes are now retired.
  Live R61/global-memory/motion checks were deferred while the owner's game was
  active, not recorded as completed work. S2-S5 adoption remains held. The policy
  constrains attributed reference/terrain admission, not every texture or physical
  allocation. NMT's bounded original-frame investigation/runtime-witness gap and
  licensing/platform obligations remain as recorded below. **Milestones remain
  1/6; full November14 delivery remains infeasible, with no scope reduction or
  deadline extension.**


BMT e622d4cfb4ea932c4a0769c5775a090b927e0d24 checkpoints the first complete
original SSE Lydia actor-to-thumbnail workflow: selected body, outfit, weapon,
shield and baked face assemble before the existing portrait crop. Authored
opposite-gender selection is preserved: male HKX startup binds to the female NIF
skeleton. The exact-source static qualification now includes 16 original identities;
arbitrary actors/loadouts, interior weights, timed animation and runtime fidelity
remain open. No fallback actor, equipment substitution or tolerance change.

Current R3 Full portable passes1576.813s (15137 warnings, zero errors), with zero
new owned diagnostics and37 inherited sites. All222 focused/original cases pass,
zero skips, including13 original SSE pose cases and the complete Lydia assembly.
Windows Fast/profiler passes623.450s (three warnings, zero errors); shader pack132
permutations and object/binary/profiler DLL/PDB copies match. Actual native CLI
writes one transparent512x512 Lydia portrait in55.992s (native capture3.716s).
A fresh process/directory takes50.938s and reports one persistent-cache hit; it
writes the identical PNG, with no device/capture startup messages. Both report zero
failed, unsupported or skipped items. Source, three inherited files, three locks
and runtimeb13c6335 remain unchanged. Root visually inspected face/hair/armor and
transparency; original-game appearance equivalence is not claimed.

Only22 owned source/test paths and two scoped callable reviews are committed.
Reviews: BMT docs/complexity/sse-actor-composition-20261114.json and
sse-initial-pose-20261114.json. Evidence: TestOutput/sse-actor-workflow-20261114.
Bethesda published the new owner card as review update72 at18:54 on November14
from Shared TestOutput/owner-review-intake/20261114-sse-lydia-thumbnail. The
existing intake check passed and all66 existing answers were preserved. No
GUI/WSL/settings change.
Full Windows analysis, broader SSE behavior/export and whole-scope quality stay open.
M1 alone remains1/6; full November14 delivery remains unattainable with the exact
remaining requirements below, without scope reduction or deadline extension.

NMT 0cbd7fd85c3f2a90dc266f12af13613119068c3f checkpoints complete original THPS3
frame-animation source storage without changing native admission. All source IDs,
ordered named channel lists, raw key components and range records are retained;
malformed/unknown declarations publish no partial data. Full portable passes in
700.532s (2710 warnings, zero errors); R1 focused tests pass174/175. The single
failure was an original-source XYZ expectation transcription, independently checked
at both source offsets and corrected in the test only. The test-only Full rebuild
passes285.367s (1768 warnings, zero errors), followed by19/19 changed-class passes,
including the original73-frame skater with no skips. The156 unchanged passing
controls are reused, not claimed as a full-suite rerun. No new owned diagnostics;
production/object/test copies, locks and runtimeb13c6335 are unchanged. Windows
qualification is deferred to substantive native integration; animation admission,
selected-SKA precedence and visual fidelity remain open. Scoped callable review:
NMT docs/complexity/thps3-frame-animation-storage-20261114.json.

November14 bounded original-ELF follow-up establishes that embedded frame channels
write frame+0x10, apply quaternion rotation before translation, and use a reset
priority field. Three connected read-only inspections took about ten working
minutes; all processes retired and the original ELF remained unchanged. The
selected external SKA palette is separately updated, but its execution order and
relationship to the skinned atomic world transform remain unproven. No plugin
bypass or native-admission change is justified. Static call-chain work stops here.
The next acceptance witness requires ordered paused-game captures of both the
palette and actual atomic frame/world matrix. The retained PINE client only reads
individual words and cannot prove ordering; the emulator executable and original
saved state were not found in checked restored locations. Original CHD/ELF/SKN/SKA
remain available. Reuse the existing debugger/matrix-dump setup when recovered;
no emulator, GUI or GPU run is scheduled while the owner is gaming. Detailed
anchors: NMT TestOutput/dff-original-plugins-20261114/binding-setup/BINDING-NOTES.txt
(SHA80447408fcb6d0ca94e57c0cfd696ba4ece12c05ae6a7388464f15ad4ceae28c).


Historical R1/R2 qualification failures are retained in both scoped BMT reviews.
Two test expectations were corrected to actual bone naming and source armature
order. R2 then exposed a real missing male-source admission for Lydia, corrected
without overriding her authored project selection. Current R3 passes above supersede
that open failure. The three reviewed production diagnostic corrections were bundled
with this required integration; unrelated warning debt remains open.

AWE cbbbed553264d6a6fa15d04a1cff31b948f5cffd closes the named companion-stream retirement defect.
The existing read cache now retains an opened stream until its disposal succeeds;
ordinary cleanup failure preserves the original read/cancellation exception.
Removal uses reference identity, including distinct Equals-equal streams. R2 Full
portable passes266.878s/5719warnings/0errors; all27focused cases pass with no skips;
Windows Fast passes354.961s/12warnings/0errors. No new owned diagnostics, all six
object/binary/test copy groups match, and three lockfiles/runtimeb13c6335 are unchanged.
R1's independent review found the identity edge case after26passing cases; only
the corrected R2 is accepted. Scoped receipt: AWE docs/complexity/
ase-companion-retirement-20261114.json. Whole-scope M6 remains open.

BMT 300edcd5be31e6c20e7cced6ad31dfb4df72e74e checkpoints scene-only SSE model-space
normal routing and 25 exact x64 behavior/project/character layouts. Same-source,
same-camera native head/body captures remove the large neck/torso shading facets;
the head is substantially clearer. Both load the regenerated 132-variant shader
pack and an additional authored normal texture. This verifies the named normal
routing defect, not complete SSE skin/FaceGen lighting, actor assembly or exports.
Unknown behavior identities remain opaque; x64 pose evaluation is still refused
at every original-TESV evaluator boundary. Parsing is not animation admission.

Fast portable passes in 259.458 seconds (41 warnings, no errors), Windows/profiler
in 839.516 seconds (three warnings, no errors), and all 482 focused plus nine
original-source cases pass with no skips. Four new behavior cases read five
original archive members. Native body/head captures take 4.028/2.312 seconds.
An initial 480.576-second build failed on a new test's init-only assignment; its
initializer-only correction changed no production source. Build elapsed totals
26.3 minutes; source review and licensing work overlapped that wait. All owned
source, exact runtime pin, object/binary/profiler copies and three inherited paths
are preserved. Current Full analysis remains open; prior Full receipts retain their
source binding. Scoped reviews: BMT docs/complexity/sse-native-model-normal-20261114.json
and sse-havok-x64-behavior-20261114.json. Results: BMT TestOutput/sse-native-behavior-20261114.
All heavy processes are retired; source/HEAD/build window released. No GUI, WSL or
Windows settings changed.

November 14 deadline assessment: full delivery is not achievable with the current
remaining implementation and access gaps. M1 alone remains accepted (1/6). This is
an explicit missed-delivery forecast, not a scope reduction or revised deadline.
Open gates include complete actor/rendering behavior (rows 11-15,19), animated
export tolerance (13), measured viewer performance/S2-S5 adoption (14,22), live
media/application acceptance (3-10,17-20), current platform qualification (2,24),
whole-scope diagnostics/callable reviews (21-22), and three licensing decisions (23).
GUI/runtime/DPI access and the unchanged 2 GiB Linux build limit are waiting
constraints; remaining feature and quality work is incomplete implementation.

BMT d21bbaf5213951a4bb58220e9bf46867d3203a64 checkpoints the exact SSE x64
Havok structural reader and ordinary/dynamic partition-mesh bridge, including the
native browser route and lost shader/texture/alpha references. The final correction
passes Full portable analysis in 2126.700 seconds (15120 graph warnings, no errors or
new owned diagnostics), 53 focused cases and three original meshes with no skips.
Windows Fast compile passes in 1048.866 seconds with four warnings and no errors;
R3 Full Windows analysis retains its original source binding. Current native CLI
captures succeed: the head now has its authored texture, while the body control is
byte-identical to R3. Both remain dark/faceted and visually unaccepted. Original body
GLB still refuses specular strength 3.0; direct Blender output reopens/renders with
reported material degradation. Complete SSE actors, behavior, body morphs, shader
semantics, animation and independent export fidelity remain open. Scoped reviews are
BMT docs/complexity/sse-havok-x64-reader-20261114.json and
sse-partition-mesh-20261114.json. All heavy processes retired; source and build window
released. This interval was dominated by 52.9 minutes of compiler waiting, with
source integration, focused checks and licensing notice correction completed around
that wait. M1 alone remains accepted (1/6); full November 14 delivery remains off track.

BMT d0a15971991a43dfedd6491b1d6ad9e7fa73d837 checkpoints P3b S1 receipt/Orthographic
work. Full portable passes in 738.340 seconds with 15120 graph warnings; Full Windows
passes in 637.608 seconds with 7562 graph warnings. Both report zero errors and no new
owned diagnostics. Focused qualification passes 337 cases with 4 skips. The default
suite passes 31165 cases with one unchanged 200ms runtime timing failure; 49 cases pass
in the isolated group. Do not call the default suite clean. S2-S5, viewer adoption and
measured R61 memory policy remain open. This does not close stutter or a milestone: M1
remains the only accepted milestone (1/6). The separate SSE component has its own checkpoint; whole-SSE visual and actor
acceptance remains open.

The bounded NMT PS2 F: search is finished. Three exact agent memory notes are preserved
in TestOutput/nmt-ps2-provenance-20261114 with source paths, hashes and line anchors.
They record PCSX2-guided implementation changes, alongside the owner's recollection of
possible PCSX2 origin. Original creation transcripts were not found in the targeted
locations. Copying extent and applicable terms remain unresolved; existing GPL-3.0+
identification, references and notices remain. The licensing record now includes these
facts without a clearance or 0BSD eligibility claim.

NMT 266d721aee32dc84c85846fc7eec3d9756fae94b now commits the conservative exclusion
of the four Ps2GsVram and six GsGifInterpreter files from the default 0BSD grant.
Only LICENSE.md and THIRD-PARTY-NOTICES.md changed, from clean baselines; no source,
README or build changed. Historical imported revision and copying extent remain
unknown, but further transcript hunting is not a prerequisite for this exclusion.
The remaining gate is applicable terms (including earlier THUG ancestry), combined
dependency compatibility and matching-source/notice delivery. No app-wide GPL grant
or distribution clearance is claimed.

BMT f65ba47e0 closes the named original Oblivion Mazoga CLI persistent-cache
gate using the already qualified 664f7e2d2 Windows binary, with no code change or
rebuild. Two fresh native CLI processes into separate output directories pass in
13.132 and 10.020 seconds. Both write one 512x512 transparent PNG; the second
reports persistent-cache, zero native captures and zero GPU devices, with identical
PNG and decoded RGBA hashes. Exact master, binary and runtime b13c6335 identities
are unchanged, as are all three inherited BMT paths. Historical Mazoga portrait
acceptance remains credited. This closes TES4 native CLI warm reuse only; current
GUI/gallery, generated inventory, gaze, moving idle and other profile gates remain
open. Receipt: BethesdaMultitool/docs/validation/oblivion-actor-thumbnail-cli-cache-20261114.json.
No new milestone closes and no desktop input was used.

NMT b4e21d27f63f0d3fb4904c3d88a5cac5ed4f1f10 closes the demonstrated ordinary
SFD conversion cleanup defect: locked partial MP4/OMA stages retain the ordered
retry owner and original result/exception instead of being silently abandoned.
The final locked Full portable build passes in 312.863 seconds (2710 emitted graph
warnings, zero errors), all 96 focused cases pass in 39.192 seconds (including all
14 new cases, no skips), and Full Windows passes in 264.985 seconds (1098 graph
warnings, zero errors). Six new async-test I/O warnings are corrected; two new
intentional ownership transfers have a method-scoped explanation. Two inherited
CA2000 transfer sites and broader diagnostic debt remain. Both owned files and all
89 inherited tracked files, including README, retain their verified hashes; main
and test object/binary copies match. Runtime Shared remains b13c6335 in all four
consumers. Review: NeversoftMultitool/docs/complexity/sfd-stage-retirement-20261114.json;
receipts: NeversoftMultitool/TestOutput/nmt-sfd-cleanup-20261114. The initial R2
builds/tests remain recorded; the corrective R3 batch addresses the eight actual
new findings. This Windows compilation also includes the preceding MMOD repair;
GUI/media, Windows publication and Linux source qualification remain open.
The NMT source/HEAD freeze and heavy workload are released after the checkpoint.
No new milestone closes: M1 remains 1 of 6; full November 14 delivery is off track.

November 14 P3b admission decision: Bethesda may deliver S1 receipt/Orthographic
work independently. S2 viewer adoption remains with the measured P4 memory policy:
existing saved Quality already resolves FO76 to 61.035 cells, and a saved custom
LodDistance=40 resolves to 40 cells. The existing 800000-unit view ceiling is not a
memory policy. The owner's November 13 review answer already permits temporary
full-detail reduction with a status notice and no saved change; no repeat approval
is needed for that scoped behavior. The numerical cap and R61 measurement remain
unqualified. Same-cell-size world replacement would also reset an unsaved 20 or 12.8
cell view to 16, so adoption is an observable change. No desktop input was used.

The bounded Reporter source-only decision checkpoint found no missing call,
double charge or rounding defect that justifies another implementation candidate.
The bound remains 0.630840990 mm against the unchanged 0.500 mm requirement. Earlier
projection/contraction attempts did not produce a qualifying improvement. This
investigation stops here pending a materially different correlated proof; the
requirement remains open. Gaze still needs a verified original runtime instance.
Linux source acceptance remains open after the retained 2 GiB guest failures; no
unchanged WSL trial or Windows-setting change was made.

NMT c24d4df33f85e799179ce6e1b9fa22301fa79d5d records the subsequent Full
portable/test-graph analyzer pass for source checkpoint1a89630c:347.116s,
2710 emitted graph warnings, zero errors and zero diagnostics in the two changed
MMOD files. Main/test obj/bin DLL/PDB copies match; both owned and89 inherited
tracked source hashes remain exact. No source changed, so the earlier92 focused
passes and2 missing-capture skips retain their original Fast-binary binding without
an unchanged rerun. Current Full analysis is credited; hardware/GUI, Windows
artifact, Linux source, PS2 ownership and whole-repository diagnostic gates remain
open. Only the scoped review changed in c24d4df3; runtime pins remainb13c6335.
The heavy workload completed at00:14:12 and its reservation is released.

BMT 664f7e2d2995b9b42e8917bc709bc1282faad095 closes the bounded P3a value-model
integration and its demonstrated new test/map diagnostic corrections. Twenty owned
source/test paths and two scoped reviews are committed; three inherited paths and
runtime Shared b13c6335 remain unchanged. Corrective Full portable passes in
955.476s with 15120 emitted graph warnings and zero errors. All 241 affected cases
pass; the default suite passes 31106 cases with zero failures, 9535 not executed
and 17 not runnable. Full Windows/main/profiler finishes November14 at00:05:02 in
636.839s with7562 emitted graph warnings and zero errors. Main/profiler DLL/PDB
and shader-package copies match; no actual MSB3026/AD0001/AD0002. All18 new P3 test
and12 targeted map diagnostic sites are removed; nine inherited P3 test and21
existing map xUnit1051 sites remain. These counts do not clear wider quality debt.

Receipts: BethesdaMultitool/docs/complexity/viewer-detail-p3a-callable-cost-review-20261113.json
and mobile-map-cli-review-20261113.json; actual logs in
BethesdaMultitool/TestOutput/perf-p3a-integration-20261113. The Windows build adds
current compilation/output binding, not GUI, publication or final Linux acceptance.
The source/HEAD freeze and heavy window are released. Bethesda owns staged P3b
caller/UI adoption. Current profiler binary is ready, but R61 settled-memory/frame-time
measurement awaits a desktop window. The existing offscreen CLI admits at most32
cells per side and an independent orthographic stack; it is not an equivalent R61
measurement. Runtime memory fallback and larger persisted-distance adoption remain
open. P3a alone does not change the viewer or fix stutter. No new milestone closes:
M1 remains1/6, and the exact November13 delivery gaps above remain off track.

## Current work - November 13

**November13 14:58 CST:** BMT `2b7a48144` commits handled NPC-render failure propagation and the unsupported-analysis-directory diagnostic with66passing focused cases and both locked Full builds (portable719.627s; Windows628.612s;0errors/0MSB3026). Three reference pages and the scoped callable/diagnostic review are included; inherited files and runtimeSharedb13c6335 are preserved. FO76r3 staging started14:48 and Bethesda estimates READY17:15-18:00; no unresolved design decision is reported. Its predicted colors remain predictions, not game parity. No new milestone closes: **M1 remains1/6; full November14 delivery is not on track**. Current Linux source qualification, whole-clip Reporter fidelity (0.630840990mm versus0.500mm), remaining native/domain and GUI acceptance, NMT PS2 provenance and full M6 quality remain open. CLI compilation/testing was active execution; documentation/review proceeded during it. No GUI, WSL, Windows-setting change or release operation occurred.

**November13 14:12 CST:** All four consumers now commit the same Shared runtime `b13c6335a8e93c3846513ded02633550a5d32b2b`: AWE `34ffc612`, BMT `4d91991b7`, OTV `9aa0c32` and NMT `a0e360be`. Their affected Full Windows builds pass; historical diagnostic debt and native gesture acceptance remain open. AWE Scripts temporary-audio cleanup remains retained/retryable. BMT explicit Stop now holds authored rest independently of paused zero and retires stale native callbacks; `ba8731308` rejects failed/disposed BTD heights for CLI capture without changing tolerant GUI reads or legitimate zero terrain. Both Full BMT builds and55 focused cases pass; Windows756.12s/11196warnings/0errors. OTV Windows219.34s/12345warnings/0errors; NMT Windows378.02s/4850warnings/0errors. Actual obj/bin binaries match and noMSB3026 in these builds. NMT native DFF/SKA is an explicitly incomplete Git checkpoint: portable Full passes, focused tests remain61pass/1fail/2explicit skips. The original PS2 Idle source carries unrepresented embedded animation, custom material passes, per-triangle selection metadata and a parent chunk length discrepancy; existing native refusal is preserved. The bounded investigation reached its decision in9active minutes; no allowlist or tolerance change. Separately, the original exported-GLB oracle passes all29 matrices/348floats at the witnessed pose with unchanged bounds, and one saved235164-byte animated CLI GLB passes Khronos with0errors/0warnings. This is not complete appearance, whole-clip or native acceptance. Root source/review checkpoints preserve inherited changes. The licensing summary credits accepted November12 Linux relink/six-binding move/restore receipts; NMT PS2 provenance and current-source final payload qualification remain open. FO4-HIDE-ABSENT and OBL-DRAWORDER are now applied: ten FO4 source/test paths plus six Mobile paths, with the exact active file hashes in BMT docs/complexity/fo4-combined-absence-review-20261113.json and oblivion-mobile-draw-order-review-20261113.json. Root repaired unknown sibling archive/index/access handling, BSA missing folder names and Linux loose casing before compiling. Six synthetic failure/control cases were added. Independent source reviews pass after those corrections. The combined locked Full portable build passed777.58s/15069warnings/0errors with matching obj/bin/test copies and noMSB3026. All128 focused synthetic cases and39Mobile retail cases pass, with zero skips. Two fresh Mobile CLI exports were visually inspected: gables and rock/floor intersections now follow whole-layer order; dimensions/alpha and overlay/passability images are unchanged. BMT92dccb534 commits the Mobile draw-order correction; BMT69df4ce08 commits the FO4 correction. FO4 retail now passes6/6 after a test-only distinction: REFR01007DCD is physically owned by0100303E but also listed in0100307C XCRI, so six globally present records are only five placements in the nine listing cells. Explicit owner/double-listing assertions preserve both global6/2429 and local5/2430 counts; the initial5/1 failure remains retained. Corrected test-only build passed225.25s/8231warnings/0errors, reusing unchanged validated references. Full Windows passed622.87s/7576warnings/0errors with matching obj/bin DLL and noMSB3026. Fresh1920-square native CLI captures show21objects in faithful and23in quality, zero unresolved; foreground cliffs absent/present as expected, with differing automatic fit bounds. The scheduled Linux source batch ended with main-compiler Out of memory after604.06s on the unchanged2GiB guest. A configuration-only first failure (EmbedAllSources/no-PDB) was repaired for that one retry. The behavior-only fallback passed12/12 on actual Linux, including engine casing, in4.026s using exact validated portable Full binaries; guest retired and lease released. Current Linux source build, Full diagnostics and published CLI qualification remain open. No whole-renderer acceptance is claimed. Starfield SF-LAYERS-B2 is committed as BMT69fc14d0c with its scoped callable review: Full portable758.34s and corrective759.55s/15098warnings/0errors, Windows655.05s/7576warnings/0errors, matching obj/bin/source hashes and noMSB3026. The affected synthetic union is339unique passed cases (original322/323 plus corrected121/121; stale FO4 census failure and two added material-output cases recorded). Shader4/4,WARP2/2,GPU-include1/1,retail1/1 pass. Five actual1920-square native CLI pairs pass all declared rules/metrics: white-paint share_ge_8=1.0; absent-UV2 share_ge_3=0.0298964182; floor/wire/console RGBA pixel-identical with unchanged coverage. RealUV2,plants,base-layer alpha/sampler and whole-game/GUI/export fidelity remain open. Corrective compilation unnecessarily rebuilt production after authorized documentation commits changed SourceLink metadata; future build-input freezes include GitHEAD. No unchanged gate was rerun solely for metadata. FO76 S1b additional parser/resolver/upload scope is approved for source staging under finite-value, compatibility, cache and CLI-parity review conditions. Reporter remains0.6308409902171819mm versus0.5mm; gaze still lacks verified object ownership/frame conversion. Bethesda retired its REA window at12:45; no SDK/native/WSL overlap. The13-file CLI batch is committed as BMTd0c543519 (invalid export/render prerequisites report exit1) and7da61ac2a (Arena outer-install parity). Locked Full portable768.13s/15095warnings/0errors and Windows645.62s/7576warnings/0errors pass with matching binaries and noMSB3026;210focused cases pass in11.823s. Eight actual Arena CLI commands exit0 with empty stderr: stats/list/show data agrees except selected-input headings (1186records;START1), and both root routes return the byte-identical5603-entry2D+3Dcatalog. This is routing/catalog acceptance, not GUI or scene-render fidelity. Per-item export/failedGLB batch failures retain existing exit0 policy. Root SF-LAYERS-B2 heavy window is retired; source/tests/locks/pins/GitHEAD freeze has ended. Bethesda14:10 is acknowledged and the three SF documentation hunks plus owner-review image handoff are requested. FO76r3 sky-level design remains staged-only, with remaining placement/ground/composite limitations explicit. Scoped CLI callable reviews are committed with each change; original Linux source and whole-quality obligations stay open. Shared docs-only 7ef9d0cb records the bounded PS2 lineage follow-up without asserting relicensing; runtime pins stay b13c6335. M1 alone is accepted (1/6); full November14 scope is not on track, with features, platform checks, application acceptance and required quality still unfinished. No GUI input or Windows settings changes. Unified review page http://127.0.0.1:8765/ is HTTP200 and owned by Bethesda; old8768 is retired. Update60 published the FO4 and Mobile correction pairs preserving existing feedback; update61 adds the FO76 ground decision. Bethesda owns publication and the current review server. AWE6df2a8e and OTV9cb1684 commit four narrow CA2213 ownership annotations and existing receipt updates; new-source compilation is pending the next required qualification batch, with no runtime change.

**November13 05:59 CST:** OTV `f4ca4caea97730f70a3f653608e7b64c53d78081` commits four source files and one scoped review for thumbnail loader retry/shutdown ownership plus two held Core field dispositions. The existing Shared RetainedAsyncDisposal is reused; no parallel lifetime framework or Shared pin change. One affected Full Windows build passes48.42s/536warnings/0errors with both CoreCA2213 sites absent and DLL/PDB obj/bin equality; reused dependencies mean this is not a new comprehensive diagnostic baseline. Four inherited paths, locks and all source postimages match. Existing portable contract tests were not repeated because portable runtime source is unchanged and the App wiring is outside that test target. GUI failure/retry/source replacement and partial gallery teardown acceptance remain open. Original FO3 Lucas preparation/static speech evidence at9d4eef496 is now correctly credited in row18; live synchronization and mouth/beard follow-up remain open, so no redundant capture or speculative patch was made. The retained OTV Full logs contain no owned XML warnings; imported SharpGLTF XML warnings and whole documentation review remain open. Review57 server restoration is still pending the owner's guarded stop of old25368; no repeated stop or lock deletion. No heavy workload remains, and no input/settings/WSL changes occurred. Next: resume named rendering/application acceptance as conditions permit; review serving follows old writer retirement. M1 remains1/6; fullNovember14 delivery unlikely with unchanged scope.

**November13 05:45 CST:** BMT `d3eeea03145bdae0538be9b9507d11d96d9ff408` commits four hidden-Raw row/filter source/resource changes plus their scoped callable review. One affected Windows main/profiler Fast build passed in292.95s with3existing WIN2D0001 warnings/0errors;24source/inherited/lock hashes, clean Shared715 and seven output-copy comparisons pass. No portable code changed or unchanged tests repeated. Startup improvement and first-Raw/extraction/replacement/shutdown acceptance remain unmeasured. Review update57 is published on disk with one FO76 framing/material comparison and all feedback preserved (64lines,28830bytes,SHA2a83f523511ca045721de37b5ed2ba093cc54905689fcb0f77c819e91229dd97). Server restart is blocked only by the old python25368 writer lock: its exact recorded start matches, but Windows denied stopping it; the owner has the guarded stop command, and root will start its replacement without elevation afterward. No lock removal, feedback rewrite or Windows setting change. Stage has20W7 aging-status warnings and noW8/W9; remaining historical warnings do not close acceptance. No heavy workload remains; common runtime pins and inherited source are preserved. Next: restore review serving when the old writer exits; use a matching active-world GUI/profiler loading check when desktop/GPU conditions permit; continue independent requirement work. Whole milestone count remains1/6 and full November14 delivery unlikely, unchanged scope.

**November13 00:49 CST:** BMT `9730314356cb577603fad4dfc6ef9ced35b539bb`
commits the finite authored FO76 material-swap expansion, complete original-material
fallback when a swapped material is missing, handled native CLI input failure, and
one equivalent unsigned placement expression. The actual selected cell uses the
straight/island bases with MSWP0017F1AB; original ForestGrass01 replaces TEMP purple
patches. Root inspected the same-camera1920-square before/after;161placed objects,
zero missing models,90.923s/8.32GB peak. This is native near-terrain/static evidence,
not original-game parity, GUI acceptance or saved GLB/Blender fidelity. Qualification:
portable Fast41warnings/0errors182.02s;90focused cases pass with0skips8.217s;
Windows Fast3warnings/0errors513.35s; missing-NIF CLI returns handled exit1/noPNG.
The earlier88/90 fixture failure and interrupted portable r2 remain historical;
the corrected fixture and current successful r3 replace neither history nor bounds.
Scoped review: BMT docs/complexity/fo76-material-swap-callable-cost-20261113.json.

The owner-requested BMT build/launch succeeded at qualified material checkpoint
973031435. GUI PID44960 was responsive at01:12 and had exited by01:16 without
Foundation input or stop commands. Recheck for another owner instance before
writing Windows outputs. November13 01:03 CST: BMT00ffd40a4 commits the exact ESM dump
selection correction. Portable Fast41warnings/0errors469.34s,19focused cases pass
with0failures/skips10.004s, and original REFR00791944 resolves at0x2EEC1A58 with
NAME001A9777 in3.506s. The post-test wrapper timing write failed after the successful
test process; source and obj/bin/test copies were reconciled without rerunning.
Missing wrapper timing/peak metrics are not reconstructed. The November13 01:39
Windows integration build below passes compilation of the exact-selection correction.
Scoped review: BMT docs/complexity/esm-dump-exact-selection-callable-cost-20261113.json.
The owner-requested current Windows build passed November13 01:39 CST:
3existing WIN2D0001 warnings/0errors,513.88s, no stale-copy warning, matching
obj/bin DLL/PDB. GUI41740 launched with a main window and clean startup log.
On November13 the owner clarified that the launch request was stale; Foundation
closed only that identified instance gracefully at02:06. No desktop input or Windows
settings changed. Coordinate peer SDK/native/REA starts through the canonical mailbox. Pending review-page framing/material intake remains the
next source-only handoff; no duplicate render or unchanged Reporter/Linux retry.
Two inherited test edits and untracked BMT AGENTS.md remain preserved. Shared/pins
are unchanged. The material review delta is staged pending the prior framing intake;
feedback and published questions remain intact.

November13 01:23 CST: OTV97b575727a3755b352aa6df3bbfabd808ea80217 closes the
named DLS public-input quality slice:5files,8reader/search methods,10constant-cost
guards and16documented overloads. Initial cancellation still wins. Full portable/test
10380warnings/0errors and Windows2582/0;66focused cases pass with0failures/skips.
All9targeted CA1062 warnings are absent in both logs; broader diagnostic debt remains.
The initial missing Full test-assets failure happened before compilation; the corrected
locked restore preserved all4locks,4inherited files and Shared db050. Scoped review:
OTV docs/complexity/dls-public-inputs-review-20261113.json. This does not close M6.

FO4 empty-diffuse behavior is committed at BMTca087614953b278048bc3624665c78b3a39451eb,
including the exact Sharedba2b346c pin and scoped callable/XML review. Seven production
paths and four test paths preserve named-missing-image behavior while applying the
BS130 empty diffuse default and invalidating only FO4 model thumbnails. The retained
100focused/retail/GPU cases pass; the later integration runs42affected cases with no
failures/skips, portable41warnings/0errors195.30s and Windows4/0 304.88s. Counts are
separate executions, not142distinct tests. Four final XML-only changes preserve
noncomment code; the subsequent Windows build qualifies their final postimages.
The original1920-square church native before/after is byte-identical
(13569db482b79962f6661e00900c581098a455753df21989e66abae83a27c504), so no visual benefit
is claimed. Sharedba2b346c admits only the exact ignored-vertex-color policy;43focused
Shared cases and affected consumer Windows builds pass. Actual Church GLB now passes
that former refusal but hits the unchanged512MiB aggregate image-memory gate.

Independent Blender now saves and reopens the actual source model:43meshes/43materials,
176.586s conversion plus1.636s readback, saved SHA211f0cb8c09598df12a313705a2546d511af4dd1699a2346c77eff097db29353.
The first marked attempt completed construction but failed at a275-character save
temporary path; the short workspace output succeeds without changing Windows settings
or the2GiB/240s limits. This identifies an output-path limitation, not universal long-path
support. One further readback verifies the actual connected BldStreaks01/Church:6
multiply -> sRGB decode -> Principled -> output path carries linear[128/255,0,1].
White vertex RGB and original alpha[0,1] survive; this target is AmbientDiffuse,
not one of the other shapes using Ignore. Saved color behavior is accepted; full
material/render/game fidelity is open. Evidence: BMT TestOutput/fo4-save-r2/blend,
re-wave-20261029-newgen/FO4-DEFAULT-DIFFUSE/package/qualification-saved-ba2b346c-20261113
and docs/complexity/fo4-default-diffuse-callable-cost-20261113.json.

November13 owner regressions are integrated at BMT326aa978e9eefad35181a9f40da191a9cdb95625:
outer Arena install-folder routing, compact navigation captions, default-collapsed
actor/world inspectors, collapsed-strip sizing, Shared title/source command layout,
Morrowind native-cell water lookup, bounded terrain-cell storage and recent-probe
stat digest reuse. One coherent portable build passes90warnings/0errors282.96s;
95focused cases pass0failures/skips8.271s; one Windows main/profiler graph passes
4warnings/0errors330.24s with exact obj/bin/profiler copy checks. Original Arena
outer-install assets listing and inner-root world catalog exit0;5603entries declare
2D+3D including generated cities/wilderness. This is catalog, not GUI/scene acceptance.
Scoped callable review binds13source/test paths and12groups; prior FO4 and inherited
work remain separate. Evidence: Shared TestOutput/bmt-ui-regression-20261113 and
BMT TestOutput/viewer-regressions-20261113.

Both matched30s motion runs exit0, but overall performance is NOT accepted. Morrowind
last10s blended submission143.37->12.73ms and water CPU66.05->2.15ms, with draw/water
counts within1%; totalframe168.81->318.07ms due259.41ms fence waits. FO76 totalframe
51.27->347.37ms, with198.56ms fence waits and changed streaming counts. Same adapter,
surface/MSAA and initial poses. One10s fixed-camera diagnostic also reproduces
225-262ms fence waits with only4-10ms CPU body work while the display is Disabled
and the GPU runs mostlyP8/210MHz. The host/display context prevents a valid overall
performance conclusion; the exact cause is not proved. No unchanged motion rerun,
Windows setting change or keyboard/mouse input is queued. GUI layout, Arena view selection and overall
Morrowind/FO76 motion acceptance remain open in rows3,6,11,14,22.

The owner's main-GUI loading observation is separately traced to eager asset browsing
and hidden Raw metadata work; timings between older GUI/profiler runs are not causal
proof. Four-path lazy Raw package (manifest
cee96cc2b12e01d8fea63bbb2966bea6d3b6ef3993f5d5fe6a8bdcd1c7a9e31f) is independently
source-reviewed and committed at7212c792870ba674aa7c47f1dd47509e32ca9b79. One affected
Windows Fast build passes3WIN2D0001 warnings/0errors280.66s using retained compatible
assets; no new restore or portable-test claim. Four source hashes,44other inputs
and exact obj/bin DLL/PDB copies pass. It preserves source generations, queued
offsets, dump eager coverage and explicit disposal using existing lifecycle
contracts. Nine callable groups are reviewed. Evidence: BMT TestOutput/
viewer-regressions-20261113/lazy-hex/qualification-r3/result.json. Next acceptance:
Maps startup, Raw selection/repeat, queued offsets, replacement and close during
load, dump coverage, and matched startup timing when desktop interaction is available.
The duplicate browser/world BA2-reader correction is now committed at
0566089ae40d60df390082c8c895d6552ce2b383 (four source/test paths and five scoped
callable/ownership groups). Genuine BA2 readers share independent leases; all BSA
readers remain private because nameless Xbox listings depend on sibling files.
One coherent portable build passes 41 warnings/0 errors in 180.14s; all 54 focused
cases across five classes pass with zero failures/skips in 6.269s, including eight
new lease, precedence and replacement cases. One Windows main build passes three
WIN2D0001 warnings/0 errors in 265.71s. Frozen 31 source inputs, 18 locks, clean
Shared pin and exact output-copy checks pass. Evidence: Shared TestOutput/
bmt-ui-regression-20261113/integrated-qualification-browse-archive-r1-bmt.
No measured GUI startup improvement is claimed. BMTbf0429562244669c407039e3e98292946c6c272e now defers hidden native Assets tree/gallery projection until first demand. Six source/test paths plus the scoped review are committed;24existing wiring checks pass and the corrected Windows-only retry passes0warnings/0errors255.75s. The first command failed before compilation (MSB1008); the next compile found a string/DocumentText mismatch, then the typed error path was corrected. Retain the passed portable test assembly41warnings/0errors90.98s and24checks; they do not establish runtime GUI behavior. Final frozen inputs/locks/output copies pass. Full archive enumeration and check-index construction remain eager; other workspace routes borrow the same source. The profiler
still contains the prior application checkpoint and must be built through its
project graph before any new same-source comparison; do not copy DLLs manually.
Next action is consolidated GUI lifecycle/startup and motion acceptance when usable
desktop/GPU conditions are available, while independent deadline work continues.
Foundation owns viewer performance and Arena/UI loading/layout; Bethesda is
unavailable per owner. This SDK/test batch is finished; no test window remains.
OTV4b9b255 commits the seven-path resource-retirement repair plus scoped callable
review: Full incremental portable655warnings/0errors36.614s and Windows538/0
48.191s;36focused cases pass0failed/skipped3.614s. Read/cancellation errors remain
primary, failed disposal retains the original owner, and palette/scanner fallback
cannot swallow pending retirement. Locks and four inherited files are preserved.
These incremental emitted counts do not clear prior whole-repository diagnostics.
Evidence: OTV TestOutput/quality-20261113/resource-module-retirement/qualification-r1.
Portrait gaze
and the Shared Ignore package are checkpointed while these regressions are addressed.

Full November14 delivery remains unlikely: current NMT/BMT Linux qualification,
whole-clip Reporter bounds, remaining material/actor/domain strata, consolidated
GUI/media acceptance and full quality closure remain open. M1 alone is closed1/6.
No deadline extension, reduced scope or relaxed acceptance is assumed.


**M1 remains the only closed milestone (1/6). Full completion by November 14 is
unlikely with the remaining M4/M5/M6 obligations; scope and deadline are unchanged.**
Root owns Shared boundaries, exact pins and the serialized heavy workload. The
24-row checklist above is authoritative; evidence applies only to its named source.

All four recorded consumer pins now select Shared
`715bdc576c40f90524617fbcca4f513972b9a001`:
AWE `1e9e0b6c0df1dbc7f771011790da92069a42eedb`,
NMT `d555a21668fff0fbca8835b527df771761579b35`,
OTV `f9e3bf116f0f1f0b544ffe5ee9e5060c1cdab905`, and
BMT `029c03c3c5cfb2734fdb79e3a58a2fe0cfae9d7a`.
The common runtime checkpoint adds image-demand accounting, exact prepared-normal reuse,
and explicit static inactive-emission conversion to the accepted ignored-color lowering.
All four affected Windows builds pass; BMT main and profiler outputs are matched.
OTV uses its Full quality build rather than a duplicate Fast build. Focused Shared
and actual original saved GLB evidence are recorded above. NMT207, OTV4 and BMT3
inherited regular paths remain preserved; canonical Shared refactoring is untouched.
These are scoped integration checkpoints, not full consumer acceptance.

Next: consolidated startup/lifecycle and motion acceptance under usable desktop/GPU conditions. BMT 029c03c3c5cfb2734fdb79e3a58a2fe0cfae9d7a commits the one-file startup routing correction, its scoped review and Shared 715bdc57: requested world selection now precedes the 3D focus handoff, including retained-3D export bounds. Windows/profiler build passed once (277.22s, 3 existing WIN2D0001 warnings, 0 errors), with frozen source/locks/output copies preserved. No unchanged tests repeated for this GUI event-order correction. Actual GUI routing and matched startup timing remain open. The existing startup-comparison/PLAN.txt requires the same source, asset directory and actual 3D world identity; earlier done logs named only hidden 2D selection. Source-only follow-up identifies another avoidable cost: RefreshCarvedFilesList builds/sorts every ESM Raw row and groups filters before Maps even while Raw is hidden. Defer that complete lifecycle only after the matched comparison warrants the next batch; do not infer a measured fraction or start an unrelated refactor. No SDK/native/REA/WSL workload or test window remains; heavy slot released. No measured startup speedup or whole motion acceptance is claimed.


The permanent `C:\WSL\Ubuntu\ext4.vhdx` is registered as Ubuntu-Local with the
retained SDK10.0.401. No Windows setting changed; the removable F: image is unused.
AWE's immutable Linux checkpoint fa93cdb/aa09 passes its Full build (17062 warnings,
0 errors; 4m46.92s), eight dialogue cases, self-contained publish and original
mono22050Hz/49338-frame audio export plus overwrite refusal. Evidence is under
`TestOutput/linux-acceptance/source-linux-20261112-final1`; broader acceptance and
diagnostic debt remain open. NMT's first Full Linux attempt made the guest
unresponsive and was interrupted at04:34; logs and nmt-vm-failure.json are retained.
The CPU1/1.25GiB process-local bounded trial on that unchanged snapshot failed with
compiler out-of-memory after68.03s (0warnings/1error); the validation guest retired
normally. Evidence: `source-linux-20261112-final1/nmt-bounded-trial-1`.
No unchanged retry is queued. BMT Linux remains queued; neither has current Linux
acceptance. The owner's disk permission repair and Ubuntu-Local registration are
confirmed after resumption; the image remains on permanent C:. The scheduled NMT
Full Linux CPU1/1.75GiB attempt started November12 19:51 and reached its1260.227s
host deadline after the guest stopped responding (read-only probe WSAETIMEDOUT).
Preparation22.600s and compiler-policy preflight passed; no application source-build,
publish or CLI acceptance follows from partial Shared output. Ubuntu-Local retired
successfully4.770s, with the running-after list empty. This does not establish an
OOM diagnosis for the unresponsive guest. No repeat is scheduled under the same limits.
The unchanged .wslconfig limits the guest to2GiB; a concrete temporary4GiB proposal
awaits owner permission because Windows settings changes are prohibited. The exact
proposal is in source-linux-nmt-20261112-r2/wsl-memory-proposal.json. Windows work
continues; do not change the setting without that permission.
The separate Linux native-relink prerequisite batch passes in10.605s with the
unchanged2GiB guest: compilers, four source/material archives, accepted AWE/OTV
published binaries and OTV reference assemblies are present. Ubuntu-Local retired
normally; no Windows setting changed. Receipt:
TestOutput/linux-native-relink-20261112/preflight.json. That prerequisite receipt
is historical; the receiver/replacement and movable-layout gate subsequently passed
and is committed at Shared609baf40, with the exact qualified sources below.

OTV24589e727aef48a4a1393d59a3bdb5ebcfc45e78 fixes physical SF2 EOF exception identity
and retries failed source retirement. All55 affected cases pass0skips; portable
0warnings/0errors16.09s, Windows1warning/0errors33.22s. Four inherited paths remain
exact. Its corrected Linux24589/aa09 checkpoint is accepted in
`TestOutput/linux-acceptance/source-linux-otv-20261112-r2`: Full10367warnings/0errors
2m47.19s;732passed/11platform-fixture skips/0failed45.678s. Published CLI scans521
original resources and converts421 with0failures; explicit gm.dls MIDI produces
stereo44100Hz/2015998frames/16bit. Binary SHA
`c97e02ac8b2b5c3a2d8efe92713c7cfc3e237d3981ca524f724cb7faa1f1c30c`.
The validation guest retired normally. Existing skips and diagnostic debt stay open.

Reporter rounded-complement bounds pass242 focused cases0skips11.49s. Core test
build50warnings/0errors83.97s and existing probe0/0 4.97s. The actual failing v161
window now bounds0.416310002mm instead of0.661130689mm, below the unchanged0.500mm
limit, with revision0/42curves/3668keys/static factors/work limits unchanged. The
existing compiled-host query took8.4s. Whole animated GLB/Blender acceptance remains
open. The ordinary AWE0c2cd7a/db050 consumer build passes49warnings/0errors56.74s.
Its changed full Blender attempt still exhausts the unchanged persistent work
allowance in14.0737s, before Blender: zero saved files,144pending fidelity rows.
The owned process tree peaks at402444288bytes; neither memory nor time caused
this refusal. No unchanged complete conversion retry is queued. The subsequent exact-state
diagnostic and rejected candidates are recorded below. GLB remains separate.
The changed complement-r1 diagnostic completed November12 20:38 in93.022s (tiny
host build0warnings/0errors3.55s; no application rebuild or saved export). It records
revision84, vertex155/node42/mesh0/primitive0/skin0, interval bits853177359..854966928,
position bound0.630840990mm against unchanged0.500mm. The last rejected work count
is1042242; terminal GeometryCallback work1048248 exhausts the1048576 allowance.
All42native contexts and one static binding were retained without regeneration at
revision84, matching both terminal and last-rejected revisions. The1598390-byte
retained-native-state.json SHA9f59407ba369bd5e9f941afbe62389a75934ad97b61e47ad5be09c534b36c51a
now supports exact reduced replay; the old revision0/v161 query cannot substitute.
The metadata-only original-query host now reproduces this exact bound bit-for-bit
in4.485s with10055work,42contexts and3836source/destination keys. The first host
attempt refused because Plan generated destination keys before restoration; the
corrected host restores the original-reader-owned revision84 state without Plan,
Preflight, static measurement or fresh native keys. Its exact retained replay is
accepted at original-query/attempt-retained-revision84-r2; export fidelity is not.
The first five-file candidate reused admitted quaternion tuples for tighter SSE
basis images. It passed332focused cases and a Core test build50warnings/0errors,
but the exact replay remained0.630840990mm with10055work. The candidate was rejected;
all five canonical files were restored to their exact inherited-refactor bytes.
No product commit, pin change or full conversion followed.
The second candidate contracted source joint-palette error against its existing
runtime image and charged126 additional work items. Its exact replay again leaves
the bound unchanged, now10181work/4.474s. The Core build passes9warnings/0errors
133.27s;104existing focused cases pass, but both new narrowing assertions fail
because the fixture shows no benefit. Those assertions were not weakened. This
three-file candidate was also rejected and the exact inherited-refactor bases
restored, with no commit/pin/full export. Canonical test binaries still represent
this rejected second candidate until the next coherent build; diagnostic replay
uses the separate qualified original-Core assemblies. The original-Core diagnostic now
reproduces the primary0.630840990mm bound in5.185s/10055work and reveals the existing
motion refinement is much looser:7.910518722mm,15extra diagnostic work/.0036s. The
same prepared motion/source/emitted owners are reused; no candidate keys or static
measurement were generated. Receipt: original-query/attempt-retained-motion-r1.
The direct original hierarchy-point diagnostic then reproduces all source/destination
operands bit-for-bit, but refuses before its first work callback: zero tuple work,
37 lane-recovery work, primary10055work/5.721s. The executed preflight and independent
source review identify the first refusal at node35 (Bip01 R Hand), quaternion Z:
X10*Y24 leaves four admissible tuples, while Z requires30. Nodes34/33 independently
exceed the1024 tuple cap; those three nodes require12 variable lanes versus10,
and node0 has two non-Float32 endpoints. Raising one cap cannot resolve the chain.
The existing point path already preserves the static leaf chain and shared factors.
A Z-only improvement cannot pass: unchanged X/Y plus the destination Z halfwidth
still imply0.507559mm. No justified small correction emerged; numerical refusal
remains0.630840990mm against0.500mm. Stop this investigation interval at its decision
checkpoint and continue independent deliverables; no speculative cap/product change
or unchanged full export. Receipts: original-query/attempt-retained-point-r1 and
attempt-retained-preflight-r1; the latter result SHA is
a22f4a257f4bab8e85ae0e351c8562bdcbc1f64a9c779a4db44d025e8717bd77.
The separate eight-path FO76 CLI camera-fit candidate passes the portable Fast
build42warnings/0errors394.14s and164focused cases0failures/0skips11.294s. Qualified
billboards/sway use existing sphere bounds; unknown deformation retains world-box
fitting. Windows Fast passes5warnings/0errors604.63s. Original1920-square capture
passes in83.983s, peak8569073664bytes, preserving161objects/1cell/4quadrants/6textures
and zero missing paths. Root inspected before/after: framing remains visibly loose,
so the demonstrated framing defect is NOT closed and no improvement is claimed.
Capture source scope3ae86d2d9a4c57a8cd6d5b1506427f6370c09e14d4065c26160a555eabffff47.
A narrow second camera correction removes only TREE_ANIM from deformation fallback:
the current ordinary native vertex route uses that bit for alpha provenance, not
motion. All actual deformation fallbacks remain, with the first reason logged.
Windows r2 passes5warnings/0errors498.49s; unchanged portable geometry retains its164-case evidence.
Current applied source scope is f263ead9fbf976e5259f44586d239946ec200492f8cc77bbde3ab3c1e229c913.
The r2 native capture exits0 in63.797s, peak10812559360bytes; PNG is byte-identical
to r1 (7f4c9c18e2bd6275eeb405925ca9b1ec19b2c65993de8d1b37c6d6f49b0265dc).
The first direct log search missed a wrapped line; source review and root's full
log read confirm the actual remaining fallback: SetDressing/Beehive/Beehive.nif,
leaf billboard (stdout lines17-18). This explains the identical legacy-box image;
TREE_ANIM alone does not resolve it. Root inspected the image; candidate remains
uncommitted and visual acceptance open. R3 now uses separately transformed existing
particle centers with proven per-card sphere reach, strictly limited to baked,
unskinned alpha-blended leaf cards without live particles, sway or other deformation.
All other unqualified routes keep fallback. One actual-extractor geometric case is
added. R3 camera scope0bb6a95183e38740ac222cafba00c8d970a5b8bde0e88f631ac3036c3c6163bf.
The independent GLTF-VALIDATOR18-path package is also applied for one coherent
portable/Windows batch: Shared locator/runner/strict reports replace the private
runner; absent validation is explicit, failure policy unchanged. The stale peer
NOT READY marker is preserved; Foundation takes integrator ownership of the exact
reviewed source snapshot after all four staging slices finished. Two original NIF
baseline exports are retained: water98,960bytes/af4920b6, sedan18,077,652bytes/5184a652.
Combined scopeb68617c8d55b2db73251e86c5bc482e5fc2230f74b5fb1f19c765783844b41b2;
The combined portable Fast build passes42warnings/0errors371.04s; Windows Fast
passes5warnings/0errors525.77s without stale-copy retries. All222focused cases pass
0failures/0skips21.52s. Four original exports (FNV water, FO4 sedan, Boone00092BD2,
Deathclaw0001CF9A) pass Shared pinned Khronos2.0.0-dev.3.10 strict error/warning
validation. Both NIF GLBs remain byte-identical to unchanged-exporter baselines;
two missing-validator controls preserve output and report NotValidated. The six-run
receipt is a679b3af4fde279f7057608ade1305f77aff979c24948588b0d9c7a5fc96d61f.
This closes the named runner adoption, not animated fidelity or other export routes.
GLTF18paths plus scoped callable review are committed at6e04706f4; command reference
at38a4db39c. No extra validator package or distribution was created.
Actual native r3 passes in70.0988344s, peak9612513280bytes; same1920square/161objects/
1cell/4quadrants/6textures/0missing mesh paths. PNG SHA
a26688ea171a94fd6f319198269ce9f2634267d515ef71de74138f773701fce3. Root inspected
both actual images: the same cell fills more of the frame with no visible clipping;
explicit stdout has no camera fallback. The narrow framing defect is accepted and
committed as8source/testpaths plus callable review at67538b2d6. Prior r1/r2 no-benefit
results stay historical. Visible magenta foliage is unqualified material behavior,
not an established missing-texture diagnosis; actual archive reads succeeded and
missing placeholders are white. No speculative texture change follows. Original-game
materials, actors/water/atmosphere/distantLOD/runtime state and GUI remain separate.
Review intake20261112-fo76-world-framing is READY after the existing intake check
passed; Bethesda owns its publication/link-back in update57. Existing feedback is
untouched. Root has released the requested REA import window through23:00CST.
Next material action is to identify one affected draw/texture using existing source
receipts and profiler hooks before any new compile or correction; no missing
binding is established by the visible magenta alone. Both feature commits preserve all3inherited paths and exact Shared pin.
The unchanged2GiB Linux receiver native rebuild passes in208.649s, peak group
RSS497516KiB, with one compiler job and the1.5GiB group bound. Rebuilt ELF SHA
fbbe8a2103e6564b891014fc411e2114973b4b27185c32972f9f28e73f4c05bc,
highest GLIBC2.38. Application r1 failed copying metadata to DrvFS before either app
ran; all84 copied AWE payload files still match exactly and stock is preserved.
Content-only copy r2 passes in51.608s at102096KiB peak group RSS: actual published
AWE fa93cdb6 canvas and OTV24589e72 cold-thumbnail baseline/replacement/restored
outputs match, initializer/native identities pass, exact stock libraries restored,
and owned Ubuntu-Local retirement confirmed. Both selected apps use Sharedaa09b468;
this does not qualify later current app source. Six delivery bindings (four Windows,
two Linux) and movable layout pass with the original Windows bindings/history
preserved. Updated guide/inventory/six sidecars pass a second metadata-only move/
restore; final inventory583a0626098b0343ffa3f716b12b2567e6db877382c823ce3d1710806c7c5756.
Existing native-image delivery tests pass16cases2.916s. The initial metadata-patch
attempt refused before mutation because Windows text stdin changed line endings;
UTF8-byte patch delivery passed. No Windows setting changed. This closes the named
reconstructed Linux native replacement/local binding gate, not all licensing or
final platform qualification. NMT Full compiler blocker remains independent.
Cleanup r2 refused before deletion because the guest retirement had already removed
both global /tmp directories. Corrected r3 removed only the ownership-checked
/home/slfx77/.cache/multitool-modernization-20260909/native-relink-20261112 workroot
in4.504s, then retired the owned guest in3.295s. Both global directories were absent;
receiver hash, materials, receipts and accepted publications remain intact.
No tolerance/work-cap change. The Reporter investigation interval opened20:39
and closed at its negative decision checkpoint22:00; do not resume speculative
reruns without a concrete new approach. Diagnostic receipts are in AWE TestOutput/reporter-qualified-runtime-20261111/
diagnostic/attempt-complement-r1; exact source/assembly identities are frozen.
Evidence: `TestOutput/reporter-shared-sse-products-20261111/complement-cell-candidate`.

BMT8ceb7e939 commits42 map-export/preset/bloom product/test paths plus the scoped
callable-cost review. Three inherited paths and all locks remain exact. The first
portable build's missing test namespace was repaired; r2 portable41warnings/0errors
109.92s, Windows6warnings/0errors361.38s,514focused cases12.787s and16original
mobile JAR/folder cases15.589s all pass with zero skips/failures. One post-test XML
line describes between-stage cancellation accurately; executable code is unchanged.
Scope SHA `522a9504b11d335d0d444b407976026d1607eae8b3d73468b416a5567d407c92`.
Evidence: `../BethesdaMultitool/TestOutput/resume-map-presets-bloom-20261112`.
An actual installed-folder CLI export now saves the original China2007-9-10 l01_1
floor, overlay, passability and composed PNGs; the inspected composed image is
1568x808/160447bytes. The owner-reviewed Faithful/Performance/Quality merged-model
row On/On/Off is implemented. Bloom/LUT S1/S2 prepares CPU/settings seams; S3 GPU
binding and visual acceptance remain open. The two earlier native FO4 captures
hit a fixed4GiBprivate guard; a single higher8GiB bounded1920 capture is prepared
using available host headroom and the peer's successful1280 reference. No Windows
settings change. Starfield's prepared layer stack did not select its shader on
the checked single-model path; Bethesda owns the narrow SF-FAMILY-GATE correction.
Its review claim has been corrected with feedback preserved. On November12 evening,
SF-FAMILY-GATE7 + FO76-BTD-ORIGIN7 are committed at2feedf974, with the scoped
11-group callable/XML review in docs/complexity/sf-terrain-20261112.json. Three
inherited paths and locks remain exact. Root fixed two terrain color-limit additions
and added two decoder cases before the combined24-path build. Frozen compiled r2
scope SHA e2cd86112bc67b0a0b1d478c45db4b4a556dc6cbed4859b44051e6173dd16b90.
Portable Fast42warnings/0errors497.98s and Windows5/0 733.95s pass;284 feature cases
(161SF,90synthetic,31originalBTD,2full-master) pass without skips/failures. The original
759439-record SeventySix.esm parse passes; full-master tests88.739s, peak7881134080B.
One XML-only normal-helper summary was added afterward with exact compiled-byte
recovery proof; no executable change or reassurance rebuild.
Seven original1920-square before/after Starfield captures pass every fixed log and
pixel gate. All after models use1/1 eligible Starfield parts, one mesh part each;
before models lack that selection. Neoncap upper-layer color direction cosine0.9977;
both single-layer controls are unchanged. The actual cave-rock/roof-cap images were
inspected. This accepts named upper-layer color, not full-game fidelity, spatial
weighting, GUI/cache or animated exports. ReceiptSHA569119539243f63a669f17f20c2ce1c5ff598f7e7d94d4cfc2021a29b0752420.
BMT7849eb4ff commits the six-path FO76 standalone worldCLI/129-grid support and
14-group callable review; BMTf69175bdd commits the ten-path regex correction.
The coherent16-path candidate passes portable Fast42warnings/0errors409.46s and
Windows5warnings/0errors625.54s;289regex+148CLI=437tests pass with no skips/failures.
All frozen source hashes, three inherited paths, three locks and deployed outputs
pass the final guards. Original Appalachia(-16,-64) produces an inspected1920-square
hardware PNG with1terrain cell/4quadrants/6terrain textures and161placed objects,
zero unresolved model paths. Native90.741s, sampled peak8216748032bytes, exit0;
PNG SHA e5df590f24c8dd96b08447b199fe96e15f3bed907cbb676d84d34d1b690238e4.
Visible terrain/trees/rocks and plausible ground contact are inspected; numeric
alignment is not remeasured and original-game material parity remains open.
The generic fit leaves substantial empty upper space; tighter framing remains open.
Missing BTD refuses; actors/water/atmosphere/distantLOD remain unsupported in this
CLI route, and inherited lazy-decode zero fallback stays explicit. This scoped CLI
acceptance is not whole FO76 rendering or M4 closure. Evidence and review:
../BethesdaMultitool/TestOutput/resume-fo76-native-cli-20261112 and
../BethesdaMultitool/docs/complexity/fo76-cli-regex-20261112.json.
REGEX-BOUNDS10 is committed atf69175bdd; the prior275focused cases passed and the original FNV report
remains byte-identical (SHA91e7e4008bd020810498756590a366b078ad64c21617505b98ef94d1f15166f8),
22.950s after versus25.262s before. A synthetic8MiB page fails the unchanged normal
performance gate:1.127s versus0.08685s. The first1GiB benchmark host ran out of heap;
one2GiB retry preserved all inputs/thresholds and exposed this actual regression.
The unchanged nine-pattern growth grid completes. A narrow Single/Chunk bounds-only
correction passes all four unchanged page gates: the8MiB case is0.539424s against
old0.080019s, accepted by the existing <=1s alternative; the other pages are
0.027049/0.034083/0.211430s. No threshold relaxation. R3 uses the same fixtures,
2GiB heap/3GiB private ceiling,11.027s total and2158002176B peak private.
The corrected extraction is now qualified by the437-case combined batch above;
unchanged growth and FNV report output were not repeated for this extraction-only
correction. Optional SF-DRAWLOG stays staged. Reporter diagnosis uses the existing
complete-preparation host refreshed to AWE0c2cd7a/db050 binaries, with a bounded
retained-key snapshot to reproduce the exact refused native revision; no unchanged
whole conversion repeat. The mailbox watcher is active. Root retains the heavy
slot for that diagnostic; Bethesda may update feature docs for7849eb4ff, and peers
remain source/docs-only. No Windows settings change.


AWE `e86924ffd518638cc45a48d6bd23e30151e674e6` qualifies the install-root
`generate-actor-thumbnails` command: 21 focused cases, portable build (56.161s)
and Windows build (63.39s; 3 warnings, zero errors) pass. The original BFBB
installation produces a front/right-facing, equipped 512px SpongeBob PNG,
105468 bytes, SHA256 `32bc0cbf02e617e3b672b9b48d062568e4c27e5107bc125825ef5940dbeee5b7`.
The identical repeat skips it byte-unchanged; both runs take 6.31s. Evidence:
`TestOutput/actor-thumbnail-cli-20261111/awe-native-smoke-r1`.

BMT `4fe01788fdb4ae5b4950083b8eb6dec5fec93fd1` commits 43 integrated paths,
three semantic parent locks and exact Shared `a673918e`, preserving its three
inherited paths. FO76 native terrain B, MAP-CARD-REASON and the actor-thumbnail
CLI pass all 164 cases (117 ordinary, one FNV routing, 16 real shader compiler,
30 actor-CLI), portable (91 warnings, zero errors, 7m17.12s) and Windows
(6 warnings, zero errors, 9m59.48s). The original New Vegas installation produces
equipped Boone, 512px/231096 bytes, SHA256
`2ddfce2cee3587bd5470eb308157bc29853ab9359e643386f4cd67623d6bb1fc`;
the repeat skips it byte-unchanged. Both runs take 27.60s. Evidence:
`TestOutput/actor-thumbnail-cli-20261111/bmt-native-smoke-r1`.
This accepts the named native CLI generation/skip workflows, not FO76 original-game
fidelity, GUI/cache, directed gaze, deformation parity or animated exported files.
The public commands reuse each application's existing portrait producer; current
format/game boundaries are documented in each application's actor-thumbnail CLI guide.

NMT `da18cda6523b95dc828ea2c3280581e6d37f0e6c` commits90 image-workflow
paths (bitmap10, GBC70, model10) plus exact Shared
`1dc750ea0b51df6aeb129bc7bf85991078c3bd61`, preserving207 inherited paths
and all three unchanged dependency locks. The final portable build passes in
5m02.33s and Windows19041 in4m35.53s, both with zero errors. Its original PNG
method passes all5,822 records; combined with270 retained distinct cases,271
cases are accepted.193 bulk GBC/catalog cases remain open after the earlier600s
wall limit; partial unidentified completions receive no credit. Receipt:
`../NeversoftMultitool/TestOutput/resume-imagesharp-removal-20261111/bitmap-integration/qualification-combined-icc-r3`.

Shared root-image transformation, legacy raw ICC framing and redundant inline-alpha
PNG metadata are qualified at their recorded checkpoints. The final header/probe
correction passes50 PNG cases, including exact original pixels, dimensions, borrowed
cursor and malformed-header boundaries (Fast build55 warnings, zero errors,
1m17.23s);15 unchanged root-transform cases retain their earlier acceptance.
Strict normalization/root edits retain the previous refusal and limits. Receipts:
`TestOutput/resume-imagesharp-removal-20261111/root-png-transform/qualification-shared-r1`,
`png-icc-compatibility/qualification-shared-icc-gif-r1`,
`png-inline-alpha-trns/qualification-shared-inline-alpha-r1`, and
`png-inline-alpha-header/qualification-shared-inline-alpha-header-r1`
under the same dated evidence root. The consumer retries corrected112 legacy PNG
metadata failures, then three redundant-tRNS copies, then their header/width mismatch.

The proposed GIF replacement remains withdrawn after measured palette/dither-dependent
partial-alpha differences; NMT keeps its existing encoder. GIF and three resize/composite
callers remain open, so NMT's direct ImageSharp dependency is retained. BMT DDX also
remains open. No pixel oracle, tolerance or work limit was weakened.
OTV `667bced30fd2037119eb1cf0d750d63839c149ba` retains its previous 69 passing
cases and runtime ImageSharp removal; final application/platform gates stay open.

Starfield Part B commits at BMT `fbdc9b49657eb4faf68625bea42caf4eeaccd04b`:
64 package paths plus exact clean Shared1dc750ea, preserving allthree inherited
changes.837 CPU cases pass; one telemetry case stays open because the restored
checkout lacks gitignored `scratchpad/live_profiles/run_live.ps1`. Four initial
native failures exposed HLSL's reserved `unorm` identifier. Renaming it
`signedNormal` without changing mathematics repairs shader family availability.
The affected portable rebuild passes1warning/zeroerrors in3m23.90s;
all21 shader/WARP and three original-material methods pass (861 distinct cases).
Windows19041 passes6warnings/zeroerrors in10m29.50s. CPU passes were retained.
Receipts: `../BethesdaMultitool/TestOutput/resume-sf-layers-b-20261112/qualification-r1`
and `qualification-r2`.
The public CLI rendered the original Starfield MeshesPatch two-layer Akila floor
and four-layer cave rock at1024/time0; both exit0 and logs explicitly report the
drawn layer counts. Both images were visually inspected as textured surfaces.
Evidence: `../BethesdaMultitool/TestOutput/resume-sf-layers-b-20261112/native-original-r1`.
Floor634900bytes, SHA256a4f29fc70851c47de50d1ee631e72b8b72bb5b3ba268aaab758e122584a3b851;
rock533836bytes, SHA256df074c6008c63e3df1724ae970e479b28a47527631539deee7ffad154b6218f9.
No same-camera before pair is claimed; the old Windows binary was replaced before
source paths arrived. RockTint, original-game parity and ring-full D3D12 validation
remain open. Missing-color WHITE / missing-UV2 (0,1) / plants findings are assigned
to Bethesda's separate follow-up package, not retroactively accepted in this batch.

PerformanceP1 commits at BMT `25271ec10b85b79857e0970c920012ee10a79db8`:
18 exact paths, the three inherited changes preserved, clean Shared1dc750ea.
Portable Fast passes42warnings/zeroerrors in4m19.19s; all172 focused cases pass
with zero skips. Windows19041 passes5warnings/zeroerrors in5m34.74s with no stale-copy warning.
Receipt: `../BethesdaMultitool/TestOutput/resume-performance-p1-20261112/qualification-r1`.
No Shared interface/dependency change was required. The native settings card adds
Fallout4 Merged models (default on); GUI/Narrator/live-reload acceptance and later
CLI detail-setting parity remain open. Peer documentation hold is released.

BMT mobile/CLI integration commits at `a3b6e358e95235bd87efcb80b2448735e2d52da1`:
29 owned paths plus clean Shared59265, with three inherited and81 accepted SF/P1
paths preserved. Classic text dispatch/unsupported refusal, Redguard loose-root
text, archive failure exits and exact member lookup are corrected. Both Chinese
Oblivion mobile builds expose their616/655 records and17/18 maps from original
JAR/unpacked inputs. At that checkpoint the 2007-9-10 palette pairs were unapplied; the later
82b4f73d7 correction below supersedes that gap. GUI and broad all-corpus leaf
sweeps remain open. The two packages pass312 distinct cases
with zero skips:244 retained plus70 current executions minus two repeated rows.
The sole r1 test defect rejected legitimate Daggerfall text containing "Error:";
removing that payload assertion preserves exit/header/footer success checks.
Portable r1:91warnings/zeroerrors,5m00.98; affected portable r2:41warnings/zeroerrors,
1m58.09. Windows19041:6warnings/zeroerrors,7m42.83, with apphost/bin/obj/source
identity checks passed. Evidence:
`../BethesdaMultitool/TestOutput/resume-mobile-batch-20261112/qualification-r1`
and `qualification-r2`. BMT's documentation hold is released.

Shared `59265afb` adds bounded alpha-weighted bicubic resizing after23 exact
legacy pixel/ownership/bounds cases; generic legacy-resize parity is not accepted.
Both NMT GS caller migrations are withdrawn. Crop/resize/composite comparisons
exposed alpha rounding: r3 passed23 resizer/five PixelDiff cases but failed four
of17 presentation cases; r4 passed those28 plus14 of17, with bottom-row legacy
alpha127 versus128 (first resized byte4515). Source-over is exact when given
identical resized bytes. Ideal half-alpha preservation is not the historical
rounding contract. PixelDiff ignores alpha in its statistics, so this exact
fixture does not prove changed audit numbers; however it accepts arbitrary RGBA
references/dimensions and the same resizer's generic compatibility remains
unqualified. Five passing small fixtures do not justify declaring that migration
complete. The partial PixelDiff build was stopped before acceptance.

No further precision experiment is scheduled. All four caller/test paths, the
owned child API and trial pin are restored to original hashes; the23-case trial
working copy was removed after verifying its retained staging copy. NMT is back
to exactly207 inherited changes and three unchanged locks. Rejected candidates,
the independent regression source and failure details remain bounded in
`../NeversoftMultitool/TestOutput/resume-imagesharp-removal-20261111/gs-audit-resize`
and `TestOutput/resume-imagesharp-removal-20261111/bicubic-resizer`.
GS presentation, PixelDiff, Xbox all-frame composition and GIF remain open runtime
dependency replacements. Resume with a changed approach, not another coefficient
or epsilon experiment. The next feature integration is Bethesda's Fallout4
model-detail package1, correcting the backwards far-detail interpretation.
Its existing accepted CLI binary now has a before control:
`../BethesdaMultitool/TestOutput/resume-fo4-mesh-detail-20261112/native-before-r2/sedan-before.png`,
1024 square,438785 bytes,SHA256e88733749d48570184a6eb7a5223434d540a0217a5f785aa37a8ac6a93ae9576.
The original Sedan03_Postwar NIF (primary320ee78c...) currently renders four parts;
the image was inspected. Use the explicit `Fallout4 - Meshes.ba2` source, asset
`meshes/vehicles/automotive/sedan03_postwar.nif`,size1024,time0 for the after control.
The package's Data-folder example failed exact asset discovery; that failed command
is preserved in native-before-r1. No GUI acceptance or corrected output is claimed.
Bethesda's02:41 READY is read and its37 manifest entries match
`ba2fab3e4f6ed188b34d37d78193c338e957d56d73137b8bc334fe712b788d6d`.
All29 source/test paths are applied on BMTff794a459 with clean Shared
`ec6517353204e862378188a8af638cd1cdb85e3e`; three inherited paths,98 accepted
source paths and three locks remain unchanged. Final test additions increase the
focused batch to299 cases. All299 pass with zero skips; locked Fast portable
build passes91warnings/0errors in5m25.22s and Windows19041 passes6warnings/0errors
in7m19.58s after the peer released its runtime slot. BMT753d372bd506132f6e7b1aeb5aaf5d2c58f66624
commits exactly29 owned paths plus Shared ec651735; inherited three remain exact.
The matching native after image is native-after-r1/sedan-after.png,438386bytes,
SHA256dfe0379d780c12e9314481283e62ef9335a1a55659448f10580df6ec53449028.
Both images were inspected; the after capture reports five parts. Actual exported
sedan.glb (880668bytes,2b04e47700da7bf2f51e11471f8168deb825b9f5460605aabbcb8e9238914adb)
has five mesh primitives/19,672triangles, including the restored214-triangle part.
Independent saved-file inspection and direct pinned Khronos validation pass
0errors/0warnings/10informational unused tangent/UV notices. This is geometry
acceptance; saved material/animation fidelity remains open. The CLI validator
helper still searches historical paths and silently skips an unavailable validator;
its shared-locator adoption and report admission are a concrete remaining defect.
Scope SHA256c29bc0daad5ba8f15e53813b271ee0b4d4d45502255d1384da0925f7ea793ebb,
runner SHA256febab73dc9ba2a9342669e7eeb2ed2f005ad00751b2421656ccfa30cba06f69f.
Full-suite, GUI, saved material/animated export and performance acceptance are separate open gates.

Retained runtime convergence: AWEbfb841ef778b346a7039d261e658453a36a3b0d4,
NMT30dbae4c4d5f1cc4bbd18c1a45c6b402dd5cbd55 and
OTVb87a693d0fb16696a3d5dccae83e4c29b0538d68 select
Shared96076f5dcf7c7b8e4a6f4b0a30dfd96a68476397. NMT portable50warnings/0errors
2m56.58s and Windows4warnings/0errors4m02.04s pass. Its207 inherited changes
remain unchanged;271 prior image passes are retained,193bulk GBC cases remain open.
OTV portable49warnings/0errors53.84s, Windows1warning/0errors57.84s and78distinct
cases pass with zero skips:69 affected image cases plus9 header cases. The two
new header cases qualify complete final empty data chunks and odd fmt RIFF padding.
Four inherited OTV files and all seven consumer locks remain unchanged.
Evidence: TestOutput/resume-imagesharp-removal-20261111/nmt-otv-pin-convergence-20261112-results.
The preflight initially stopped before any SDK launch because canonical PngExporter
retains CRLF while clean consumers use the exact committed LF blob. Byte comparison
proved only line endings differed; separate exact expected hashes corrected the
check. No production source was changed for that preflight correction.

The Linux wrapper now declares both Distribution and User parameters. The retained
Ubuntu-Local image is C:/WSL/Ubuntu/ext4.vhdx; run scheduled validation explicitly
as slfx77, whose existing cache supplies SDK10.0.401. Linux source qualification
is still pending. This wrapper correction changes no application runtime behavior.

A second sedan export supplies the documented explicit material/texture archive
options; --data-root alone intentionally searches loose files. The actual saved
GLB contains5primitives/19672triangles,15images/19textures and5materials;
SHA2565184a652cbafb91032b666dcbe208405f757716bcdcda5e6d4a86bca9258d072,
18077652bytes, pinned Khronos0errors/0warnings. Evidence:
BMT/TestOutput/resume-fo4-mesh-detail-20261112/export-textured-r1.
This establishes geometry and embedded texture presence, not material appearance
or animated export parity. No converter change was required for the invocation fix.

BMT 82b4f73d7a2beac2b77e8342cc7998c0d31d0d97 accepts OBL-RECOLOR10paths
and OBL-OPNAMES6disjoint paths with exact Sharedaa09b468. One portable/Windows
pair passes:91/0 warnings/errors4m58.41s and6/0 6m53.50s; all209distinct
cases pass0skips (130default,45China,32English,2browser). Source scope
79f51682f13d532a61cad5f359658ee6ef63f9ef0492bd9903014909a574ddab preserves
118 prior accepted paths,3inherited files and3locks. Evidence:
BMT/TestOutput/mobile-20261111/OBL-RECOLOR/qualification-combined-r1.
The per-entry palette correction changes997placed tiles across5levels;
60script mnemonics now reflect the interpreter without changing80operand layouts.
Actor-atlas consumer, GUI and consolidated acceptance remain open. FO4 docsbb257e36
landed during validation under the explicit documentation-only allowance;
no repeat builds were needed. Both mobile documentation handoffs are released.

The actual saved textured sedan GLB was independently reopened in Blender5.1.1,
CyclesCPU32samples, with no material overrides. Its1920x1080 transparent PNG
is604853bytes/SHA2568be1025a41c678282026183ccfccb76d74963ec38ff638c535e2f61c4a537976;
root visually inspected the textured vehicle. Evidence:
BMT/TestOutput/resume-fo4-mesh-detail-20261112/export-textured-r1/blender-r1.
This qualifies static saved-file reopening and visible textures for this sample,
not complete material/original-game parity or animated export fidelity.

Bethesda's04:00 source-grounded finding supersedes the earlier lack of a Starfield
before pair: its retained November11 binary rendered both same assets/cameras to
byte-identical PNGs. Draw-count logs and these pictures therefore do not demonstrate
visible upper-layer contributions. Existing861 CPU/shader/material cases retain
their recorded scope; visible layering remains unqualified. Peer owns a bounded
source/mask diagnosis and a discriminating control, with no repeated native run yet.

AWE `7dd22526fe81faf0b7093d5201bcfda59aa5d4b3` closes the bounded canvas-name
sorting correction and adopts canonical Shared18db9450. The former generated
expression had no match timeout and received OMT names without a local length
bound. Its replacement scans the suffix in linear time, preserving Unicode-digit,
newline, culture/overflow and original-name fallback behavior. Exactly three
source/test files plus the pin are committed; the checkout is clean and three
locks are unchanged. All166 focused cases pass (147 affected image/header cases,
19 ordering cases, zero skips); portable Fast passes57warnings/zeroerrors in
3m04.05s and Windows26100 passes4warnings/zeroerrors in3m43.78s. Existing stale-copy
and bin/obj guards pass. Receipt: `../AweMultitool/TestOutput/resume-regex-bounds-20261112/qualification-r1/result.json`,
SHA256 `796bc433f622914a8104afca19f1a9c0f5489c0597a42879fdfe8f3222d8240e`.
No GUI, full analyzer, final publication or Linux acceptance is added.

The required regex-execution-bounds review now has exact-source dispositions in
`docs/complexity/shared-consumer-regex-bounds-20261112.json` and
`docs/complexity/bmt-regex-bounds-20261112.json`: Shared's two execution sites have
one-second timeouts; NMT's remaining fixed suffix pattern has a linear bound;
OTV has no production sites; the AWE finding is repaired above. BMT's38 pattern
sites include nine potentially nonlinear patterns across five files that remain
queued for one bounded correction batch. This is source analysis, not a measured
runtime-vulnerability claim or closure of all manual/analyzer obligations.
Bethesda's owner-authorized Fallout76 runtime capture retired03:04CST; its later
17headless capture runs retired03:29:31 and the slot was released03:30. Those
reservations are historical and provide no new desktop authorization.

The dependency-license inventory now credits AWE and OTV production source and
all application lock targets as ImageSharp-free at their recorded commits;
private test oracles, NMT runtime uses, BMT DDX and final payload/notice checks
remain explicit. This source-only correction does not claim a fresh publish.

Bethesda's01:28 handoff records the owner's proposed Faithful/Performance/Quality
presets and chosen hiding of references when Fallout4 merged models are absent.
The preset table returns for owner review before implementation; the missing-art
rule and far-detail correction are separate source packages. P1 is unchanged.
Review update47 carries the two actual Starfield images with their open limits.
Do not rerun the unchanged GBC timeout group. Heavy workloads remain serialized
under measured per-job limits. No Windows settings change or GUI action; WSL runs only
the explicitly scheduled source-build and published-CLI qualification batch.
M1 alone is closed (**1 of 6 milestones**). The authoritative remaining requirements
leave November 14 seriously at risk; no scope, fidelity or deadline reduction.

### Retained November 11 integration receipts (historical)

**FO76 terrain package A: retained checkpoint.**
Foundation has applied the frozen FO76 terrain package A to BMT (26 paths;
manifest7bd836226c077b8e3b853c01800dc12d73990d1e5044c8c24b74cdaec5e7d973).
The narrow independent integration review found no blocker. BMT consumes clean
Shared0a91f0be3b2a1b50628748b193af70395e1e3ef6. The locked portable build
passes97warnings/zeroerrors in8m20.56s; all136test executions (135distinct cases)
pass without failures/skips, including17original terrain and5object-selection
cases. BMT76cdbf5a5c9260e8782dba35c84b1e8014784c1a commits the package;
Windows passes48warnings/zeroerrors in18m27.35s with exact source/copy guards.
The original all-block
object census is excluded from the focused regression. This package supplies
terrain planning, coarser BTD patches and CLI reporting; native view B and
original-game seam/material/fade/water acceptance remain open. BMT inherited
AGENTS/ActorSpeech changes and the failed L1 count case are preserved.

AWE068cf12f4a283d0bb83072215a9bbd3d4d2d36cd commits23 source/test/resource
paths, two semantic locks and exact clean Sharedf31851295faffbcfe6110499ccabf936a5dec509.
The authored Head/Neck/Spine portrait crop retains every body/outfit mesh; no
invented eyes or gaze. Preview admission retains geometry/image/animation reserves,
measures actual section expansion and admits texture/palette workspace before
allocation. Its original initial estimate drops6.5013to4.5015GiB before textures.
Corrected locked Fast portable build passes63warnings/zeroerrors in3m12.40s;
all171focused cases pass with zero failures/skips in11.880s. Windows passes
10warnings/zeroerrors in9m58.20s, no MSB3026; source and compiled-copy guards pass.
Observed owned-process peaks are667025408bytes portable and636436480bytes Windows.
Both successful original restores are retained. R1's167/171 BMP failure remains
historical; Shared's declared-extent/zero-size correction resolves all four cases.
The first actual original native portrait attempt reached source preparation but
failed at the CLI gate before drawing; its older admission did not include BFBB.
AWEcba7489818bc0cb531382b5c7bb53e677309c04a now commits the corrected gate and
final runtime ImageSharp removal in fifteen explicit paths at clean Shared13683105.
Two actual original1920x1080 native portrait captures pass and were inspected:
front-facing head/torso framing, original outfit and distinct authored idle poses.
Capture t0 takes5.815s,342535bytes,SHAa39a1c3679dd88b90d0572ac40660bad60d7f1810e71c11b4bcab07e7aa4eb20;
t1 takes1.965s,344989bytes,SHAcf25bc8e1a893619187adebead3f0eeb60db6ed87d8e812228f7b9e41a5acc19.
No eye/gaze controls were invented. GUI/cache, original-runtime deformation and
animated exported-file acceptance remain separate. Images and bounded logs are in
AweMultitool/TestOutput/resume-bfbb-portrait-20261111/capture-after-gate-r1.
Evidence: AweMultitool/TestOutput/resume-bfbb-portrait-20261111/qualification-adoption-r2.

Shared runtime ImageSharp removal is committed at2fe5b8118c6177a6538e0bb93ecb863f1332d81c.
The scoped252cases pass after four reviewed GIF/PNG-oracle corrections. R3 locked
Media.Tests build:6warnings/zeroerrors3m42.85s, peak578342912bytes;250class cases pass
14.458s plus2exporter facts1.130s, zero failures/skips. Both original restores and
unchanged Blender test-project build remain valid. Compiler admission is now
1.5GiB commit/1GiB physical with1GiB aggregate-owned-process cap and120-second wait;
this follows the measured sub-GiB compiler peaks. No Windows memory settings change.
Three retired ImageSharp-typed overloads and29 tests solely for those APIs were
removed deliberately. Exactly9 semantic Shared locks remove the runtime package;
two explicit private test oracles remain. Evidence remains in
TestOutput/resume-imagesharp-removal-20261111; source restore receipt192ebf0e... .

Shared e002c5fff7ee0267a1ada099440e2f60cd92bc54 exposes the already documented
NormalizeAsync method (visibility only, unchanged body). BMP continuation R5 passes276class cases plus2exporter facts, zero failures/skips;
locked Fast build passes6warnings/zeroerrors in1m24.78s. Declared BMP ranges hide
unrelated tails; zero-size headers retain complete native validation; prior BMP
density defaults and signed-axis handling are retained. Production fixes and15
new regression cases follow the demonstrated consumer failure. Both original
restores remain valid. AWE adoption is qualified above. NMT002b9cc78f2babb1e82d6bd53ef2b6e584a2ead6
commits ten caller/texture/test paths, three semantic locks and exact Sharedc7235b42.
All36 focused cases pass without skips; direct runtime ImageSharp remains open. OTV667bced30fd2037119eb1cf0d750d63839c149ba commits20 explicit source/test/doc/lock/pin
paths, removing all production ImageSharp references including the audit tool.
Four ordinary restores pass; runtime app/tool locks no longer contain ImageSharp.
After the missed snapshot-test caller correction, all69 focused cases pass
(66class cases16.165s,2cancellation cases0.704s,1snapshot case0.727s), zero
failures/skips. Portable49warnings/zeroerrors3m33.20s and Windows1warning/zeroerrors
2m22.13s pass with exact source/copy guards; observed owned peaks579637248 and
426700800bytes. Existing palettes, BMP density/alpha/RGB565, language identity,
partial output and cancellation are covered; native/GUI/published layout remains
separate. Evidence: otv-adoption-r2-results beside the retained failed first run.
NMT first portable compile stopped at the aggregate1GiB cap after315seconds
(observed1,074,282,496bytes, just540,672bytes over), not a CLR out-of-memory result.
R2 then reached Roslyn and failed with an actual1GiB managed-heap OOM after89.694s
(observed1298862080bytes, below its1.5GiB aggregate cap). R3 passes with the existing low-memory build budget: 3GiB managed
heap/4.5GiB commit admission/1GiB physical, aggregate cap3.5GiB. Portable passes
1warning/zeroerrors in3m57.70s (observed1853231104bytes); Windows passes
4warnings/zeroerrors in5m15.70s (observed2230628352bytes). The18class,7method
and11Blender-texture cases all pass; source/copy guards and207inherited paths
remain exact. Evidence: nmt-adoption-r3-results; earlier failed attempts retained. Earlier successful
NMT records used4GiB heap/6GiB commit, so no further near-1GiB experiment is used.
Three successful restores and120-second admission/1200-second wall limits remain;
test and OTV budgets are unchanged, no automatic retry or Windows settings change. NMT207 and OTV4 unrelated inherited
paths are preserved. Consumer pins stay deliberate: NMT/OTV now select c7235b42, the docs-only
successor to f3185129. BMT stays peer-coordinated. Mobile role source-only
OBL-CHINA/CLI-ROUTES packages are queued; its three roster/test/docs changes
are committed in13683105; reported91relay tests pass.
The remaining Shared header API and five AWE metadata callers are now frozen,
source-reviewed in TestOutput/resume-imagesharp-removal-20261111/header-adoption
(R3manifestac21826ef25d525cc65f7179869325b812f9c4e3f282a31ab7fcf4f53842c857).
The13-path candidate removes AWE production ImageSharp references while preserving
first-image source bit depth and declared/unspecified transparency; one reviewed
WebP header-validation gap is corrected. Its five Shared paths now pass104cases
without failures/skips in1.434s, locked Fast build6warnings/zeroerrors28.93s,
observed587927552byte process-tree peak and exact production/test assembly copies.
R1nullable compile error and R2header-only PBM legacy-oracle fixture failure are
corrected; R3 preserves header-only production input and gives only the legacy
oracle two complete packed rows. Original attempts remain in header-adoption.
Shared a75b8840 commits the five qualified header paths;13683105210d1461859860780a2ea2c750aeeedb
adds the reviewed mobile roster/test/docs changes. AWE now adopts clean13683105,
eight metadata/dependency paths and the three portrait-gate paths. R1 completes
both ordinary restores and the portable build (57warnings/zeroerrors1m50.77s,
observed684965888bytes), then passes146/147 image cases. The sole failure expects
the old indexed PNG bytes instead of equivalent decoded image content. A twelfth
path corrects that assertion to preserve ordered frames, exact RGBA pixels, alpha
facts and the untouched/unlocked original source. R2 retains both restores and
146passes only after exact production DLL/PDB equality; the corrected case passes
in0.736s and four portrait-admission cases pass in1.759s, zero failures/skips.
Incremental portable build passes in39.50s (wrapper41.277s,observed670633984bytes);
Windows passes4warnings/zeroerrors in2m30.75s (observed646242304bytes). Thus151
distinct selected cases are qualified, with only five current executions, not a
repeated151-case suite. Original capture reuses this build and passes as recorded
above; the fifteen-path AWE commit is cba7489818bc0cb531382b5c7bb53e677309c04a.
Evidence: header-adoption/qualification-awe-r1 and qualification-awe-r2; the earlier
pre-gate capture failure remains in qualification-adoption-r2. BMT native view B
frozen package is expected22:20; MAP-CARD-REASON rides with that feature batch.
No GUI, WSL or Windows settings action. M1 alone
remains closed (1/6); the November14 deadline is seriously at risk.

The FO76 test waiter was retired before any test child started: its compiler-sized
6GiB commit requirement unnecessarily blocked the mapped-BTD/sequential-patch
workload. All136executions passed with2GiB managed heap/4GiB commit admission and
the unchanged1GiB physical floor. The Windows wrapper also retired before compiler
startup; its one application-only compile uses3GiB heap/4.5GiB commit admission,
one node, with source/copy guards retained. These are workload-specific limits,
not global guard or Windows-setting changes; the completed portable build and
passing tests are reused. No acceptance or fidelity limit changed.


**Completed NMT feature batch: native v6 surface colors.** NMT
`9cbf733ca7125ada92e091d43733bd3cebad0a77` commits ten implementation/test paths
and scoped development acceptance; all 207 inherited paths remain byte-exact.
The corrected portable build passes 6 warnings, zero errors in 57.11 seconds;
all 233 focused cases pass without skips. Its 41 pulse cases also pass under the
production reflection-disabled JSON policy. The Windows build passes 45 warnings,
zero errors in 3m11.18s. Runtime HLSL compilation and two actual 1920x1080 hardware
captures pass six independent pixel checks, with both routes and source owners
retired exactly once. This accepts the bounded synthetic native mechanism only;
original-game, whole-map, exported-file and GUI acceptance remain open. Source
semantics, exact pixel results and remaining limits are in NMT
`docs/native-psx-v6-textures-20261017.md`. Consumed Shared remains `1733868e`.

**BMT owner-feedback batch committed:** `11a8afb39ea09597c2d577a43160719cbc3e97e6`
contains 41 Shadowkey label, Skyrim loading-screen terrain and Brotherhood of
Steel height-color paths. The 271 focused cases and four original cases pass.
The BAR original needed only a measured mixed-height fixture window: the targeted
corrected test passes in 5.966s; corrected test build is 29 warnings/zero errors.
Windows is 47 warnings/zero errors in 4m53.44s. Its final broad status guard saw
concurrent peer documentation, while every frozen source/inherited hash stayed
exact; no repeated build. Both inherited paths and peer docs are preserved.
Actual original PS2 BAR CLI gray/colorful height exports are 2759x2634 with the
same source, geometry, scale and ramp (293658/387330 bytes). These are height
layers, not textured 3D or GUI acceptance. Bethesda published both images in review update30; feedback and the question
are unchanged. Peer documentation-only `a8b2b73c2` follows the feature commit.

**Preceding completed BMT batch:** `575b80b96da60d913ecc04400439ff790a86b3e1`
commits81 owned SF-SCHEMA, FO4-NIGHT, SF-LAYERS Part A, environment/Shadowkey
wording and xEdit/MPL notice paths plus the existing adoption handoff. Both
inherited paths and peer documentation remain exact. SF-only generation passes
122 cases for202 records, zero parse failures and zero recursive unresolved
members;472 opaque VMAD members remain excluded. Fresh-allocation factories
reduce generated source from43.8MB to860,946bytes without changing expanded
metadata/order or any of seven prior-game identities. Runtime gate remains115
types; original full14-master scan and small-master loader pass in7m08.591s.
The completed component boundary, GPOF TNAM selection and SECH marker corrections
pass51 affected decoder cases and one20-record original replay. Retained r3
acceptance includes531 focused cases,5 original FO4,1 layer-source,1 layer census,
5 windowless GPU and1 shader compilation, without redundant repeats. Final
portable/test build:30 warnings/zeroerrors3m06.08; Windows:47 warnings/zeroerrors
5m04.68. Source/logs and earlier failures remain in BMT
`TestOutput/resume-fo4-materials-20261111`; committed scope/limits are in
`docs/foundation-adoption-handoff-20261023.md`. Renderer layer0 and Shadowkey
screen-span drawing remain distinct from the implemented contracts/metadata.

**Completed BMT feature batch: FO4-NIGHT CLI terrain parity.** BMT
`8ed5f0ce20ae1aa90d2e019f2201c022543244ae` commits the CLI route and retained
terrain material-chain repair at Shared `765d29a9f6d45dc93af05bafb18564c44dba57fb`.
The initial eight-path candidate's105 focused and one original passes remain
credited. Its first actual capture correctly refused LTEX0014EC5C because linked
TXST0014EC5E has an MNAM BGSM reference and no TX00; the parser had dropped that
reference. The reviewed repair preserves usable TX00 precedence and strict
missing-material refusal. Corrected validation passes39 focused and one augmented
original case, portable30warnings/zeroerrors and Windows47warnings/zeroerrors;
the unchanged105-case cohort was not repeated. Bethesda's independent original
census identifies31 of105 LTEX records using this material-only TXST form.
Two actual1920x1920 native captures of Commonwealth cell(7,-4), hour21.5,
CommonwealthClear and automatic imagespace now pass and have been visually
inspected. The same terrain/camera uses general ACES versus EngineFO4 display;
21.5 selects LateSunset, so these are dusk terrain samples, not full-night, GUI,
placed-world or original-game parity. Captures and results are under BMT
`TestOutput/resume-fo4-night-cli-20261111/material-r2`.
Existing-slot intake `20261111-fo4-night-terrain` is ready, based on update30,
and its read-only check passes for open update31. Batch SHA256:
`43addda1814bf25d1f97ea93c640f30d5b0096f19478a0ef4db674da21207f05`.
The slot dependencies include all three repaired material-chain paths; publishing
remains pending with Bethesda. Placed references and nonstandalone load order
remain refused until their separate implementation qualifies. Peer
FO4-PRECOMBINE, LIT-EXPORT and SF layers Part B remain source-only and separate.
OTV81cd11d9f19a43e1ac82db309c4542b02a937efe consumes765d29a9:
its runtime closure excludes Blender and is source-identical across that range,
so existing acceptance is reused. All four inherited OTV files remain exact.
NMT9d67022d90701c7a391f468e222d5aa9b797e584 now consumes765d29a9 after one
portable/test build (56warnings/zeroerrors2m46.86) and17 affected static-DDM cases
(0skips,7.618s). All207 inherited paths are byte-exact. Its Windows check may join
the next coherent Windows batch. Existing delivered NMT/OTV binaries retain
recorded1733868e provenance. Foundation will converge consumers on the new
runtime fee94feb checkpoint after the completed BMT765 batch; no permanent fork.

**Reporter prerequisite committed:** Shared
`bef3846d7508acb7192db4698a9ade28e33dbfc8` adds only the independently measured
portable Blender 5.1.1 exact-image qualification, regression and evidence note.
Inherited formatting and the five experimental SSE-product files stay separate.
Native probes cover six writer-used inverse paths with zero finite numeric
mismatches; signed-zero differences and empirical limits remain disclosed.
The affected build passes zero warnings/errors in 25.80s. Nineteen focused and
integration cases pass; one existing directory-symbolic-link regression remains
unexecuted because this Windows installation cannot create that fixture. No
Windows settings changed. The ordinary-path executable lease is held in the
original query and its normal safety checks remain active.
Fresh original query r6 now bounds vertex 155 at **0.205755096mm** under the
unchanged **0.500mm** acceptance limit (prior admitted-schedule r4: 1.357742879mm).
The paired old/new SSE-product bounds both equal 0.165807738mm, so the experimental
product change contributes no measured gain here; no further mathematical change
is justified by this point. The qualifier eliminates the inverse-width uncertainty.
This is one current point/window, not the missing October27 candidate or a full
clip/export. The query also contains inherited common-normalization behavior
absent from committed Shared; the zero gain from the five newer SSE-product
files does not establish that those older changes are unnecessary. AWE `a381308`
now adopts exact Shared `765d29a9` (bef3846d plus current-record documentation).
Its clean portable build passes69warnings/zeroerrors1m41.64s. One ordinary CLI
conversion refuses in12.63s at the existing persistent hierarchy-preparation
allowance, with144pending fidelity rows, no memory stop/timeout and no output.
The existing preparation-only diagnostic repeats that refusal in12.82s under
the same allowance:706,907 geometry work units; final reject vertex161 at
revision84 on[2.384186e-9,2.7815503e-9]seconds,0.704138202mm bound. First
point rejection was vertex469/revision0, not the previously tested155. The
next investigation is that observed bound, not a budget increase. AWE Windows
compile passes52warnings/zeroerrors2m08.61 against its26100 target; b1001fb
records this scope. GUI/publish/Linux qualification and actual saved exports
remain open for the new pin.
The reduced v161 source-only A/B uses198work units and identical operands.
Common-normalization evidence reduces axis widths by only2.842/1.663/3.821
micrometers; this small source-side gain does not solve the missing certificate.
The next source investigation is its dominant rounding uncertainty. No allowance
increase or unchanged full-conversion retry. Saved-file acceptance remains open. Original-query r5 failed
only because a retained diagnostic Program.cs entered the temporary compile glob;
r6 explicitly compiles the intended source. Receipts remain under
`TestOutput/reporter-shared-sse-products-20261111`.
The same original source attribution r3 completes220work in1.338s (temporary host
build0warnings/0errors2.02s). Upstream world-point widths are0.567363/0.473405/
0.563407mm; later native palette/skin absolute errors are0.058752/0.050319/
0.015704mm. These are different, nonadditive quantities and not the destination
error certificate. Final rotations are singletons for most ancestors, with
variable frames35/34/33/0. Shareda02b92012519dd0cb149129701124dabadf9b5ff now
commits the two-file sampler cubic proof and regression delta, preserving
inherited formatting and all native round/store errors. The affected Core build
passes62warnings/zeroerrors1m02.29;222 focused cases pass without skips in2.693s.
Exact original source query r4 completes220work in1.312s. World-axis widths are
now0.546360/0.428122/0.542640mm, gains21.003/45.282/20.766micrometers; later native
absolute errors are essentially unchanged. This source-only query still uses
inherited numerical changes in the dirty canonical checkout; it does not qualify
a clean consumer, destination certificate or saved clip. Fresh destination query
R7 uses this dirty qualified graph and a new revision0 candidate; it is not a
replay of the unretained historical revision84 keys. Its bound
0.0006783868166996964m exceeds the unchanged0.0005m limit, with13,693 work units
in7.4769487s. R8 then holds the same candidate at the exact first clock: its
0.000276753345458437m bound (0.277mm) passes the unchanged0.500mm limit, with9,918
work units in2.8217s. Identical42/3668 destination keys and static factors are
verified, the executable lease is valid, and the singleton source is effectively
exact. This bounded comparison supports interval-contraction work; it does not
qualify a whole clip, clean current integration or saved export. No additional
full conversion is planned, and allowances and tolerances remain unchanged.
Shared fee94feb96ec10d26d1966a4dcebf225fa032939 commits the minimal common-factor
normalization residual: three Core files and focused tests, excluding the five
zero-gain experimental SSE changes and inherited formatting. Ten targeted cases
pass in the retained dirty binary (824ms); independent source review found no
blocking proof or ownership issue. Clean consumer qualification now passes258 Core,40 AWE and10 Blender cases with
zero skips; locked Fast builds are62/0(1m09.18),20/0(50.60s),0/0(12.88s).
The actual AWE/Core/Blender PDBs match644/992/245 authored source documents in
the clean consumer; allthree testconsumers load identical Core9f0a4a40. Existing
logs and compiled-source summary are in AWE TestOutput/resume-canonical-pin-20261111/
reporter-fee94-r1. Allfour recorded/working pins now converge on fee94feb:
AWEead73dae7fab8c20e3ffc101adeb9695e2c5940a,
NMT9b079ca15aad0978e2ff5bac1a610b6c003108f3,
OTVa034492d1cb689c256ae657504097201423af7ec,
BMTa550f849a3468c54d746c30e1fd66da34ea0e210.
NMT207/OTV4/BMT2 inherited paths remain byte-exact. The other three consumers
have no producer reaching the changed Granny proof path; their compilation is
folded into each next normal integration batch, not newly claimed. OTV's Core
binary does change. Existing payloads retain their earlier identities. The prior
dirty-graph measurements still do not qualify a clean whole clip or saved export.
The six-path point-image candidate passed clean Core/Blender/AWE builds
(21/0, 0/0, 20/0) and 37/35/40 affected tests without failures or skips.
Actual AWE/Core/Blender PDBs match 644/992/245 authored files; evidence is AWE
TestOutput/resume-canonical-pin-20261111/point-runtime-r1. One reduced run from
these exact clean candidate binaries still returns the SAME interval bound
0.0006783868166996964m (13,693 work) and singleton bound0.000276753345458437m
(9,918 work), with the exact r7 revision0 42-curve/3668-key representation and
static factors. Runtime result hashes are bcef13b552686fd515f7b1e09f15f28318caf9e9c608d2a0eed1a312c59071d6
and ef4ebd7f17bb664fa1f679a00bc88f6811c6e4a5da9628f5d42b78102ec0938a.
The candidate is NOT promoted. One same-interval diagnostic confirms palette
and window motion are present with zero optional-path exceptions; its bound and
work count are unchanged. All five ineffective implementation/test deltas were
withdrawn byte-exactly from both canonical and clean consumer, preserving inherited
work. Only the exact-runtime fixture selector remains: multiple qualified Blender
executables must not invalidate the fixture's original measured profile. Restored
Blender/AWE portable builds pass8/0(36.74s) and12/0(26.65s); all35 affected Blender
cases pass with no skips. Actual Core9f0a4a40 and Blender2afdf9e6 binaries match the
previous clean fee94 qualification exactly. AWE39dbdc2a's PDB verifies644 authored
sources; its generated build identity changed with the consumer checkpoint. Logs
are in AWE TestOutput/resume-canonical-pin-20261111/point-withdrawal-r1. No full
conversion rerun, work-cap, tolerance or physical-scale change. The next decision
must address the remaining conservative interval contribution with a different
proof approach; whole-clip and saved animated-file acceptance remain open.
Sharedf55ebd5f commits the fixture selection and this scoped outcome; AWE4f2e217
adopts it with a clean child. Other consumers remain on the identical fee94 runtime
until their next coherent batch. The source-only decision review identifies
independent quaternion component hulls between sampler and pose normalization as
the remaining lost dependency. Interval XYZ uncertainty radii are0.423485,
0.317542,0.394080mm versus singleton0.099182,0.167847,0.129700mm. These are proof
widths, not measured deformation. The retained receipts do not establish the
pre-sampler coupled-domain cardinality; enumerating1,789,571 clock values is
already beyond the unchanged total work allowance. New approach, started
November11 12:18: determine whether a complete coupled quaternion domain fits the
existing256-tuple admission, then preserve its dependencies through normalization
if justified. First action is one bounded original preflight through the existing
query host, not another full conversion or downstream contraction. Four-hour
decision checkpoint16:18; change approach/report precise blocker after eight
working hours without measurable progress. November14 remains seriously at risk.
The original preflight now passes in2.48s after one temporary-host compile
(zero warnings/errors,2.40s), without tuple/clock enumeration, Blender execution
or a conversion. Four dynamic ancestors35,34,33,0 refuse the existing sampler
tuple admission: retained W bounds have non-Float32 endpoints, while the first
three XYZ products already exceed256. This is a feasibility result, not an export
certificate or measured deformation. Result SHA256:
`46ffece7d1093683d291abd4e2b35529ebe45d757f2b7d4fe4b302a0ebb0dd5e`
at the existing original-query/attempt-sampler-preflight-r1/sampler-preflight.
The reviewed two-path W-grid correction is retained: under the existing PC24/
normal-W gate, intersect non-stored interval endpoints with the contained Float32
lattice without adding a store. It admits the complete140-tuple root domain;
three hand domains still exceed256. The clean consumer Core build passes62warnings/
0errors in65.76s; all224 focused Core cases pass with0skips in3.068s. AWE portable
build passes12warnings/0errors in23.43s. Actual consumer PDBs verify992 Core and644
AWE authored files, with391/35 virtual generated documents disclosed. Build/test
logs are in AWE TestOutput/resume-canonical-pin-20261111/sampler-w-grid-r1.
One original covering-interval query from those binaries improves the bound from
0.0006783868166996964m to0.0006611306890422299m, still above0.0005m. It runs6.477s
and13693work, preserving revision0,42curves/3668keys, static factors, source scale,
1048576work cap and the real qualified Blender executable lease. No singleton or
full-conversion repeat. Result SHA256 8ab942bbf0087248694ad85cb42d30f4a8f8b421c0a7dc7c98b8932f68e8b929, at
original-query/attempt-sampler-w-grid-r1/interval/original-query-result.json;
frozen input manifest9bf4d59b6299eb4cf17d818c0b7624a70a62758ea9553ac31be5bbd03843dbea
identifies the two-file candidate (the reused query's descriptive six-path wording
is historical). This is a conservative bound improvement, not measured geometric
error or whole-clip/saved-file acceptance. Next decision: whether existing coupled
normalization data can preserve the three hand domains through pose transforms
within unchanged limits; no new diagnostic framework or unchanged full rerun.

**BMT precombined-world integration committed, November 11.** BMT
`f97edbbcd1911732991227333b3a14bf6628df75` commits the 64 owned source/test
paths, handoff and exact Shared995eab2a pin. Both inherited paths remain intact.
Selected-XCRI ownership, standalone original FO4 CLI admission, malformed CSG
stride refusal, logical EOF against page-rounded mappings and cache-generation
publication are repaired. The first focused run retained282passes; all29corrected
header cases and19selected original cases pass across the affected runs. Originals
cover825precombined models,250bounds checks and exact inline decoder comparisons.
The final CDX correction masks only the interior flag, retaining all goldens.
No unchanged passing cases were repeated for that test-only correction. Freeze:
placed-integration-r3/source-scope.json SHA256
`dac4b1538238a2f92d716bcb6624f306d33575a63f97a4c932ee8e24ae5afea7`.
An earlier malformed shell filter was stopped and is not qualification; the
existing Windows symlink privilege failure remains open.

One Full Windows publish passes22,429reported warnings/zeroerrors in14m35.56s.
It supplies22,400unique warning records,20,913IDE0011/IDE0055 and1,487others;
this is the current production-graph baseline, not remediation. Exact nine-owned
assembly/PDB bindings, notices/shaders/native/SF2 and published CLI pass. Original
Stormhold PNG conversion matches under stock, rebuilt receiver and restored stock
Magick. Qualification receiptc119ad06694906265046cf91f31518b5d0372b7a29517de6cfb724418e61d658;
native replacement58ed241650d77d00175f146579234ddd4811dd0b9e9ef0775b41c87d0dfbccff.
The existing material binder now covers all four applications and21materials,
verified at normal, moved and restored roots without payload copies; final inventory
`30a607b4f8a1e06e7bd6aa0b655dfddbefdb3496d2026fbeb35cd2ba4184632d`.
The temporary move root is absent and the stock native file is restored.

Actual hardware capture of Commonwealth(7,-4),onecell,at21.5h succeeds with
2,159placed objects and zero unresolved model paths. The1920x1920PNG was visually
inspected: precombined textured buildings are visible. It is in
BethesdaMultitool/TestOutput/resume-fo4-night-cli-20261111/placed-capture-cell-r1/,
SHA3ca39aab2ecbafe5504278b1abd124022fb15f11fca2b3fc7bdd6bf26b6f381d.
The3x3capture instead refuses incomplete source evidence; no wide-area acceptance.
Root's next bounded diagnostic names the failing session flags, retaining all
receipt caps/gates. Paged CSG reads remain outside current source receipts;
first-bake filesystem probing needs measured performance work. Capture lacks
sky,fog,shadows,placed lights and perspective parity. Explicit FO4 load orders
and actor preparation remain unsupported. Peer reference/matrix docs may proceed;
LIT-EXPORT READY is received for the next coherent BMT batch. No GUI/WSL; Linux
awaits the owner's restart after copies. Whole licensing/quality/release stay open.

**Reporter sampler-pose decision, November 11.** The six-file candidate53fd0819
passed232focused Core cases without skips, Core62warnings/zeroerrors and AWE
12warnings/zeroerrors. Current assembly/PDB source checks cover992Core and644AWE
authored documents; qualified output manifest1314bcbb and source summaryf24ef42e.
The one original covering-interval query returns exactly the previous
0.0006611306890422299m bound against0.0005m, with13,693work items in6.397s,
no optional exceptions and no numerical gain. No full conversion or singleton
repeat was run. All six ineffective candidate paths have been withdrawn from
AWE's child, now clean at995eab2a; canonical Shared never received the experiment.
The retained binaries/logs are candidate artifacts, not qualification of the
restored source. Do not reuse them for a current-source acceptance claim. Source
review found no propagation defect: independent rounding ranges still discard
correlated dependencies. This approach is abandoned. Any successor must first
strictly tighten the reduced hand-domain proof while containing native outputs;
no unchanged full conversion is justified.

**BMT classic-light export checkpoint committed.** BMT
`1ff9b2dd2b4177f1724ea4dfd908c42c2595b8e3` commits31owned runtime/test/format
paths plus the scoped handoff, preserving both inherited paths and Shared995eab2a.
The source freeze is1195beff96f439f112c26d5adc7fd873f88a6760adff8bc3d8164118b6628571.
The initial108passing focused cases plus12corrected cases qualify112distinct cases;
all8selected originals pass without skips. R3 portable48warnings/zeroerrors in
3m12.61s; corrected Windows invocation48warnings/zeroerrors in5m37.47s. The first
Windows invocation refused its missing target; the wrapper needs `-Full` in
addition to the explicit framework. R1/R2failures and this configuration refusal
remain historical logs, not acceptance. Corrections reject an adjacent option
masquerading as --light's value and normalize only validated private owner GUIDs
in test comparisons, retaining all geometry/material/light and ownership checks.

Actual original BattlespireL1 game-light GLB is22,184,804bytes(SHA b9ec1d78f9155aaae73ec30011716e89d423b9282c145cf6bf5c50aa0f66568f);
plain-color GLB4,742,284bytes(SHA fd247b67e120943a46fe8455e335b8c68d9c716f4aa4ab7f0841b2fcd4e79f87).
Both pass pinned Khronos with zero errors/warnings and reopen for inspected
1920x1080 Blender renders at the same camera. Evidence is under
BethesdaMultitool/TestOutput/resume-classic-lit-export-20261111/saved-r1/glb-evidence.json.
These are saved GLB renders, not independent Blender-export or original-game parity.
L1 LEVELS.TXT A1024/dry bake stays Degraded:11,142exact triangles,12,585without a
proved bound. Arena NearPlayer default equals plain colors in ordinary interiors;
unused source materials, legacy unlit aliases, embedded light report, per-texel/
animated light and GUI classic export remain open.

**Independent Blender L1 limit, decision checkpoint 15:44 November 11.**
The first saved export refused before Blender launch because its source-member
index exceeded 4 MiB; no independent .blend has qualified. Shared
`55d8f67a97eaa72550b730f95b283d827be6abd6` added exact count-only package admission.
Shared `6fe1b77c2c70546dea0b263588b5c80ab32f218f` commits packed streams and exact
paged mesh/fidelity/material/image metadata, with 58 distinct managed cases and
12 Python reader cases passed. Ordinary admitted packages retain their layout.

BMT adopts that clean pin locally; R3 portable build passes 97 warnings/zero
errors in 3m55.89s with matching compiled copies. The one original L1 count
still fails, zero skips: its remaining header is 5,525,456 bytes after paging,
above the unchanged 4 MiB limit. No ZIP is written, Blender is not launched,
and the Windows phase is skipped. Original source: 440 meshes, 3,428 primitives,
4,600 images, 48,694 fidelity rows. The failure is preserved in
`BethesdaMultitool/TestOutput/resume-classic-lit-export-20261111/l1-count-preflight-candidate/l1-count-r3-tests.log`.
Shared `d2fa2aab0ededcd122a42d911c09d8e77c7f239f` commits the remaining
scene-metadata correction: 64 managed cases with zero skips and 14 Python
reader cases; affected build 8 warnings/zero errors in 48.64s. It measures all
remaining arrays, pages supported scene metadata when needed, and preserves
native graph/animation arrays inline. BMT R4 portable passes 97 warnings/zero
errors in 3m53.18s with exact copies. Its original L1 count clears the metadata
header gate, then refuses the source model-document snapshot: it exceeds the
96,271,113 bytes remaining under the 128 MiB total cap. One failure, zero skips;
no ZIP, Blender process or Windows phase. The R4 log is beside R3.

The source diagnosis identifies repeated immutable image payload identities in
the retained image rows. The reviewed snapshot-v2 candidate is integrated across
14 paths: the existing dump writer emits exact null spans; a bounded index stores
unique payload identities and reconstructs byte-identical v1 JSON. Equal bytes in
distinct payload objects remain distinct. Ordinary admitted v1 output is unchanged.
Both the stored package and logical replay retain the 128 MiB bound, with existing
16,384-member/chunk and 4 MiB parsed-JSON limits. Both readers reject references
inside text/identifiers, altered hashes, overlaps, invalid indices and counts.
Twenty frozen Python cases pass. The locked Fast Blender build passes eight
warnings/zero errors in 46.21s: 71 of 72 cases pass and the new actual-writer
fixture is correctly refused for its self-derived image cycle. Only that fixture
is corrected to valid original-only resources; its single rerun passes in 1.031s
(build zero warnings/errors, 14.66s). All 72 Blender cases are qualified across
those runs. Core's locked Fast build passes 54 warnings/zero errors in 48.71s;
all 24 exact-writer/streaming/payload cases pass without skips in 2.349s. Source
and compiled copies match. The writer's returned snapshot version matches the
actual saved header. The two involved inherited ReSharper diffs were reviewed
as behavior-preserving; other inherited changes stay unstaged. Evidence and source
hashes: TestOutput/resume-blender-package-compaction-20261111/snapshot-v2.
Shared e921c4de5aaa76c57496f695baf914a927b8dcf3 commits this snapshot fallback.
BMT R5 on that exact clean pin passes its locked portable build: 97 warnings,
zero errors, 4m23.09s. The original count still refuses newly seen Original image
payloads: at least75,877,699 bytes versus75,814,364 remaining physical bytes
before a complete total is known. One failure, zero skips, 11.876s total; no
Windows/native/export phase. The bounded existing-assembly original probe passes in6.44s and settles the
limit conflict: logical v1 source is167,119,437 bytes,32,901,709 above128MiB.
The exact placeholder structure is60,566,871 bytes; identity-unique payload JSON
adds63,271,677 bytes, before its index. Even hypothetical equal-content storage
would require86,354,395 source bytes,10,540,031 more than the remaining physical
allowance. There are5,809 payload references,3,145 object identities and1,719
container/hash groups. Hash interning cannot solve either unchanged cap.
The four-hour decision is therefore made early: STOP this L1 compaction approach,
preserve the failed test and limits, and continue independent deliverables.
No additional full conversion or saved Blender/fidelity acceptance is claimed.
Evidence: snapshot-v2/l1-diagnosis.json, from exact R5 assemblies; the runtime
lease was released and no source/export files were written.

The independent static-object workflow is now qualified on the existing original
Battlespire ARMOR.3D fixture (34,556 bytes; committed fixture SHA001e797f...).
One CLI conversion, actual saved-file readback and1920x1080 render complete
in12.77s using exact R5 BMT CLI9c2190b2... and Shared e921c4de. ARMOR.blend is
248,910 bytes, SHA4927ec3e83c5771cecf065518bf573d8fd2be833b4d20bc2ee60650bc79b855b.
Readback validates13source members,1geometry primitive,1material,1image,8native
states and21fidelity rows (12exact,4converted,5metadata; zero degraded/dropped/
pending). The existing source warning for one fan triangle folding against its
Newell normal is retained. This is the equipment mesh, not a constructed actor
or original-game visual parity claim. Native processes exit normally, source
bytes stay unchanged, and the build lease is released. Render peak is0.486GiB.
Evidence: BethesdaMultitool/TestOutput/resume-classic-lit-export-20261111/
saved-armor-r1. The L1 saved-Blender review slot remains empty; do not substitute
this model for its failed whole-level obligation.

**FO4 larger capture repaired and accepted in its stated scope.** BMT
`62531367f212245556d79e53831dee35b3d7c78b` commits four owned runtime/test paths
plus the handoff, preserving both inherited paths and Shared995eab2a. Its
source-aware 4,096-entry selected-material LRU replays original receipts into
active scopes without growing read history; fresh identity probes, failure retry,
source replacement, texture dependencies and legacy behavior remain intact.
Four CLI operations now forward their existing cancellation tokens. Source freeze
8272a4ba9ee2e82730434e1f213677f385c42efbb6b4c785877d896ac229658b qualifies:
portable48warnings/0errors (3m20.50s), all64focused cases/0skips (27.760s,17newcache
cases), Windows47warnings/0errors (4m46.89s), matching compiled copies.
The original 3x3 now passes in38.909s with the unchanged4,096history refusal:
13,895placed objects,7unresolved paths,1920x1920 hardware image. It covers
Commonwealth cellsx7..9/y-4..-2 at21.5h/CommonwealthClear/automatic imagespace.
The inspected image isSHA08ec2679124b9c9e71b0d8fd30421ffceb0eafda37185f608dbd3d662c7c9735,
under BMT TestOutput/resume-classic-lit-export-20261111/material-cache-r1/capture.
It remains orthographic without sky/fog/shadows/local lights/water; missing asset
warnings and pagedCSG read coverage remain open. This replaces the earlier CPU
4,881-receipt truncation failure for this same input, not all world acceptance.

The lit/plain L1 saved GLBs have inspected camera-only rerenders at 1920x1080
under framed-r2, with source bytes, materials and lighting unchanged. Review
update 35 publishes both better-framed images and the wider Fallout 4 image;
older images are retained behind them and questions/feedback remain unchanged.

**NMT ownership and cancellation batch committed.**
`eb9fdc92ca4ec7b747e80ada3d6714ebb3196caf` commits six runtime/test paths and
the existing handoff. Bitmap thumbnail loaders now retire their decoder owner;
failed admission also retires the decoder/input pair. PAK companion preparation
forwards cancellation. All 207 inherited paths remain unchanged, with Shared
`995eab2a` retained. One locked Full portable build passes (13,783 warnings,
zero errors); 58 focused synthetic cases pass, while four original corpus
cases are explicitly excluded. The Full Windows build passes (4,827 warnings,
zero errors), with matching runtime, object and test copies and no MSB3026.
Existing ownership-analysis reports and broader M6 diagnostic debt remain open.
Receipts: `NeversoftMultitool/TestOutput/resume-owner-cancellation-20261111`;
application handoff: `NeversoftMultitool/docs/foundation-common-workflow-handoff-20261008.md`.

**OTV Windows delivery closed in its stated scope.** OTV
`8877a64baf517f9ff9f31366b79e4f1e402c7b47` commits the minimal native-library/notice
externalization and scoped acceptance, preserving all four inherited files and
Shared `1733868e`. Full Release publish: 12,136 warnings, zero errors, 4m00.82s;
all five owned assembly/PDB source checks pass. The initial layout bundled 49
transitive notices; the corrected NoBuild publish puts all 54 notices and eight
LICENSES files beside the executable, with unchanged compiled binaries/PDBs,
zero warnings/errors in 10.66s. Published CLI help/capabilities, original 521-asset
discovery and one 620x420 managed bitmap conversion pass. The AWE and OTV payloads
now reference the same existing movable source/relink materials without copying
them; delivery inventory SHA-256 is
`92df098bcd5ea101ab9ea38162c5049555d7ed10502c36611eee6b2959cf7f85`.
OTV737f595 additionally closes its named published native-thumbnail replacement
gate: the actual published executable loads OREGON32.DLL through OregonAssetSource
and ScanThumbnailProducer, decodes a96x65 thumbnail with stock/rebuilt/restored
native libraries, and produces identical RGBA SHA256
`a7885519d7c82ab7a464c631fa112eb4a242e140ca8263da34543b2d962fae93`.
Each child verifies source/assembly/native identity and source disposal; stock
native SHA256b38daca4 is restored exactly. This uses the real native thumbnail path;
the ordinary bitmap conversion above is managed and did not establish replacement.
Result: OTWINRe/TestOutput/resume-windows-delivery-20261111/native-replacement-r3/result.json,
SHA2564d88e8336e909929233fcf9cfdcabd553337dbca21de22037188088a6032d758.
Current GUI, Linux, diagnostic debt and complete release readiness remain open.

**NMT Windows delivery closed in its stated scope.** NMT
`21ae41b377b59e900beec71c88aaf93e044dea60` commits the same minimal external notice
and native-library layout plus acceptance. All 207 inherited files and Shared
`1733868e` are preserved. Full Release publish: 15,941 warnings, zero errors,
8m38.23s; eight owned PDB/source checks, 64 external notices, nine LICENSES files,
three root notices and the native DLL all verify. Published help, capabilities
and original THAW J2ME 16x16 managed PNG conversion pass (439-byte output).
Existing AWE/OTV/NMT payloads share the same 21 material inputs without copies;
current inventory SHA-256 is
`db6b52b43f7db8711b8e66a2fe1f21d82966920748ff8117addbc31d5882c375`.
The published native BMP replacement acceptance is committed at NMT `69861601`.
The check passes: original 32x32 kenicon.bmp
produces identical stock, diagnostic-receiver and restored PNGs, while the actual
replacement process records its initializer marker. The original native DLL is
restored exactly; no payload copies or rebuilds were needed. This qualifies that
bounded NMT native replacement route; other codecs, GUI, Linux, warning/dependency
remediation and whole release acceptance remain open. The Full log supplies the current diagnostic
baseline without another analyzer run. Foundation serializes heavy workloads.

**Remaining image dependency, source assessment November 11.** Media still needs
ImageSharp3.1.12 for identification, alpha analysis, PNG/Gray16 fallback decoding,
exception contracts and its explicit-decoder overload; Core.Tests receives it
through Media, while Core itself does not. No upgrade or warning suppression.
Existing Q16 paths cannot yet replace the exact Gray16 fallback: a1024-square
source has a4MiB allocation-group ceiling and2MiB output, versus over22MiB in the
Q16 conservative admission. These are not total-process-memory comparisons.
The coherent replacement prerequisite is equivalent portable PNG/Gray16 behavior
(default frame, Adam7, tRNS samples and low bits), BigTIFF normalization, and an
explicit neutral exception/API migration. No app uses the explicit-decoder
overload, but removing it changes the public contract. A bounded portable Gray16 replacement is now being staged behind the existing
API with exact sample, filter, interlace, admission and cancellation coverage.
The three reviewed paths are integrated and qualified: one locked Fast Media.Tests
build passes with 61 warnings/zero errors in 1m12.19s; all 39 focused Gray16
cases pass without skips in 4.636s. Exact source and compiled copies match.
The portable fallback preserves all 65,536 sample values, filters, Adam7, default
APNG image, tRNS and existing admission/cancellation behavior without ImageSharp
pixel decoding. Exception/API and other image uses still retain the dependency.
Existing unchanged raw-sample expansion checks are reused; pending consumer
Windows builds compile the actual SceneTexturePixels caller. Receipts are under
TestOutput/resume-gray16-decoder-20261111. Shared is committed at
`f8aba1f96b890beec363d4be793e594726e31428`. AWE `ba5425a66f7ef2b9305130e1a3b14d0cb5a70b70`
adopts that exact checkpoint: locked Fast portable 69 warnings/zero errors,
24 focused package/PNG cases passed without skips, Windows 52 warnings/zero
errors, exact compiled copies. NMT `15253a4a63c83f69ecb113ae306b42f244c6bb16`
and OTV `bdae5db0f9560b74cbbb516ec4305e2f2d72f1c1` adopt the same exact
checkpoint. NMT passes locked Fast portable 56 warnings/zero errors, 21 focused
cases without skips and Windows 46 warnings/zero errors; OTV passes portable
55 warnings/zero errors, two focused cases without skips and Windows 25 warnings/
zero errors. Source and compiled-copy guards pass; 207 NMT and four OTV inherited
paths remain byte-exact. BMT now uses e921c4de for the original Blender
follow-up recorded above; its parent pin commit and Windows qualification remain open. No current GUI or full saved-file claim.

The next bounded dependency slice replaces ImageSharp format detection only in
PNG normalization, with BigTIFF support through the existing native decoder. Six
reviewed paths include the exact existing ImageHeaderFacts type extraction; the
remaining inherited refactors stay untouched. The locked Fast Media.Tests build
passes 61 warnings/zero errors in 1m07.90s; all 52 focused cases pass without
skips in 3.576s. Source and compiled copies match. Independent little-/big-endian
fixtures cover exact 16-bit values, unequal pages, density, brightness alpha,
origin-relative short reads and a malformed later directory. Ordinary frame
admission retains its prior BigTIFF refusal; normalization alone opts in.
Evidence: TestOutput/resume-png-normalization-detection-20261111. This does not
remove ImageSharp's other uses or close M6; consumer adoption is pending the next
coherent Shared integration batch.

The next GLB embedded-image admission batch is qualified across four paths. It
replaces the remaining production ImageSharp identifier in ImageHeaderAdmission
with bounded managed PNG/JPEG framing and the existing native metadata path.
The unchanged scene budget is charged before native PNG metadata; uncommon
JPEG metadata workspace remains additional, not a total-memory guarantee.
One locked Fast Media.Tests build passes61warnings/zeroerrors in1m06.24s;
all64focused cases pass without skips in4.098s, including malformed iCCP/zTXt
acceptance/refusal parity, APNG controls, borrowed cursor and early image budgets.
Multiple-image APNG now receives an explicit unsupported-animation refusal;
one default-as-animation frame remains retained. Source/compiled copies match.
Evidence: TestOutput/resume-glb-image-admission-20261111. Public ImageSharp
contracts and remaining decoding uses stay open; no whole-dependency removal
or new consumer acceptance is claimed.

The scene texture/export replacement is now qualified across six exact paths.
It removes three production ImageSharp loads using existing native PNG/static
image seams. The texture-only PNG view keeps constant metadata for fragmented
IDAT/fdAT and preserves authored RGBA8/RGBA16 samples, transparency, cancellation
and unchanged DDS32p/64p allowances. No source payload is duplicated per chunk;
normal playback/normalization behavior remains unchanged. Existing involved
ReSharper formatting in three files was reviewed and adopted; other inherited
work remains unstaged.

One locked Fast build passes61warnings/zeroerrors in70.26s. Initial151cases gave
147passes/four failures in5.517s: four new oracle assertions incorrectly expected
ImageSharp3.1.12 to examine a later APNG frame under MaxFrames2. A test-only
correction independently verifies literal controls/sequences/zlib rows and full
valid two-frame decoding. R2 gives8/10passes (732ms; build12/0,27.11s); two old
complete-decoder assertions still incorrectly expected rejection of truncated
later zlib data. R3 records its observed acceptance without inventing a cause,
and runs the unchanged production refusal first: all4affected cases pass in765ms
(build12/0,29.99s). All151 distinct cases are qualified across these runs:141unaffected initial
cases, six valid-APNG R2 cases and four malformed-APNG R3 cases. The141
unaffected initial cases were not repeated. Source/compiled-copy guards pass.

Two deliberate malformed/animation tightenings are explicit, not old-decoder
parity: DDS rejects missing IEND as malformed, and refuses actual two-image APNG
and malformed selected later data even where ImageSharp accidentally accepted
the default image. No valid static texture feature or memory cap is removed.
Evidence: TestOutput/resume-scene-texture-png-20261111 and its oracle-correction
and oracle-correction-r3 subfolders. Consumer adoption joins the next coherent
Shared pin batch. Remaining Shared decode uses are the encoded-alpha call and
the public supplied-decoder overload. No owned production consumer uses DecodeFirstFrame with
IImageDecoder/DecoderOptions; nine test call sites exercise that SDK contract.
Removing it and migrating exceptions must be documented as an explicit SDK
break, while preserving owned CLI behavior. Unrecognized/malformed bytes stay
data failures; representability refusals stay NotSupported (OTV distinguishes
them). Cancellation, original I/O and cursor-restoration failures stay intact.
Shared removal alone cannot close application advisories: AWE, NMT and OTV
retain direct image APIs; BMT also compiles its separate DDXConv dependency.
These consumer replacements and final runtime/lock/notice checks remain open.

**Linux restart completed, owner confirmation November12:** the restored Ubuntu
image is `C:/WSL/Ubuntu/ext4.vhdx` (75,432,460,288bytes). It is now registered as
`Ubuntu-Local`, selected as the default, and stopped pending the scheduled batch.
Registration first failed because the copied image lacked the current user's
full-control permission; the owner applied the single-file permission correction,
and import-in-place then succeeded. No image was downloaded or copied. Root first
registered the older F: image too soon; its separate `Ubuntu` registration remains
stopped to preserve that original (unregister deletes its backing image). Never
use `-d Ubuntu` for current qualification. (Outdated December 3: that `Ubuntu` was deleted and `Ubuntu-Local` renamed `Ubuntu`; use
`-d Ubuntu`.) The existing wrapper now accepts
`-Distribution Ubuntu-Local -User slfx77`; omission uses the configured WSL
default/user instead of hard-coded Ubuntu. Its change joins the next Shared checkpoint. Windows settings were not changed.
Source-only preparation confirms the existing prepare-linux-acceptance.py and
run-linux-acceptance.ps1 support the four-app batch. Supply explicit --repository
and --corpus overrides for canonical AweMultitool/NeversoftMultitool/OTWINRe/
BethesdaMultitool; historical defaults still name old worktrees. Use --source-only
and --committed-app for awt,nmt,otv,bmt, then phases prepare,otv,awt,nmt,bmt-publish
serially. Original AWE mesh/dialogue/audio, NMT pigeon/texture, OTV DLL/MIDI and
C:/Windows/System32/drivers/gm.dls inputs are present. At the scheduled batch,
the bounded environment check now confirms Ubuntu-Local execution and Linux
SDK10.0.401 at /home/slfx77/.cache/multitool-modernization-20260909/dotnet.
Import-in-place defaults to root; use explicit -User slfx77 for qualification
without changing system/user settings. Guest retired after the check. Actual
Linux source-build/published CLI qualification remains open. Select final committed pins
at the actual batch, after pending BMT integration; no snapshot/payload was copied
for this preparation. Linux native replacement remains a separate open check.
Windows implementation and qualification continue meanwhile.

**Preceding completed feature batch: Fallout 4 materials, November 11.** BMT
`de66dc3036c79666da768266e67adf384c5fb058` commits 37 owned paths at unchanged
Shared `1733868e`. The common material precedence and game-derived directional
light pass the locked Fast portable/test build (30 warnings, zero errors),
372 focused cases (two unrelated Starfield retail cases explicitly disabled),
five original Fallout 4 cases and three windowless WARP cases. Windows passes
47 warnings, zero errors in 5m01.49s. Two same-camera 1920x1920 native before/after
renders show changed roof highlights/shading with stable geometry; their commands
and hashes are under BMT TestOutput/resume-fo4-materials-20261111. Both inherited
BMT paths are unchanged. Saved-format, GUI and broader game parity remain open.
The feature's exact scope and approximations are in BMT's
`docs/formats/fallout4-bslighting-materials-20261029.md`.
NMT's bounded color-pulse batch is now accepted in the scope recorded above.
Complete-map lighting, transparency, visibility and ordered sky remain separate
open requirements. The AWE Windows
publication/material-delivery checkpoint below remains accepted. No GUI/WSL or
Windows settings change; only M1 is closed and November 14 remains at serious risk.

**Resumed after the Windows reinstall.** The owner explicitly resumed the existing
goal. The November1 target was missed; November14 remains the hard deadline with
five whole milestones open and the November7 feature gate missed. The remaining feature, quality and integrated
acceptance scope makes that deadline at serious risk; no scope or tolerance has
been reduced. Historical acceptance below retains its recorded source and date.

The canonical repositories and exact consumer pins survived. Shared9a6900f7,
BMT4496d9cba/pin8afe6a75, AWEc37d4e77, NMT2fe13c71 and OTVb9d33898 remain the
restored checkpoints. Preserve the large inherited Shared/NMT formatter changes
and BMT's unrelated AGENTS.md and ActorSpeechScenePreparationRetailTests.cs.
The owner intentionally omitted TestOutput; do not restore its bulk or treat its
missing logs as current evidence. Old process IDs, build reservations and GUI
permissions are historical. The Foundation review server is not running. On the owner's
confirmation that Bethesda resumed, Foundation re-registered its existing thread
with the live canonical listener (watcher4380); Bethesda's external registration
is present. Bethesda's reconnect and four ready packages are now acknowledged;
its separate review page is serving on port8765. Foundation remains the integrator.

The inherited18-path BMT native UI batch is committed as3842b1a (compact inventory,
separate Dialogue Views and searchable animation discovery). Both unrelated BMT
files and exact Shared8afe6a75 remain unchanged. Source-lifetime review and the
focused portable checks pass; desktop acceptance remains open.
Review found and corrected missing behavior: the NIF
Animation tab now filters discovered catalog rows while retaining original indices
and clearing filtered-out selections. The first resumed build stopped before restore
or compilation because only SDK11.0.100 was installed. SDK10.0.404 then failed locked
restore because it changes the implicit ILLink package from10.0.12 to10.0.15.
Exact SDK10.0.401 is installed at C:/dev/tools/dotnet10.0.401. Locked portable build
passes86warnings/0errors; the focused UI cohort passes85cases with0failures and
1intentionally skipped baseline generator. The first Windows build passed and
produced the application plus127shader permutations. Its deployed Win2D native
DLL is verified x64. Review then found routine inventory provenance still above
the table: three informational notices are now suppressed, and mode/seed/level
details sit inside the existing collapsed preview options. Actual failure notices
remain. The final affected Windows build passes51warnings/0errors in8m43.40s;
portable tests are retained because their compiled behavior did not change.
Logs are BMT TestOutput/resume-20261110/ui-tests.log and
windows-final-msbuild.log. No SDK/test child remains from this batch; the serial
build window is released. Existing ImageSharp advisories and other diagnostic
debt remain open; these Fast builds do not close M6. GUI acceptance and current
Linux qualification remain pending.
No lock file or persistent PATH was changed.
The unused C:/dev/tools/dotnet10 (10.0.404) remains because automatic approval review
blocked its bounded cleanup without a specific reason; do not bypass that rejection.
Per the owner's new cleanup rule, exact deferred paths go in pending-cleanup.csv
(one Path field per line). tools/scripts/clear-pending-cleanup.ps1 previews by default;
the owner runs -Apply to delete and remove successful/absent entries. -WhatIf preserves
the queue. Root/reparse/CSV validation and non-destructive checks pass; no actual
deletion was performed. Sharedad1c8f6 commits only the CSV and script. The unused
SDK is the first queued entry.
C++x64, Windows SDK, Node/npm, Blender and the retained local Win2D package are
available. Linux validation waits for the owner-controlled restart noted above;
no incidental WSL startup is needed. Record new results here, keeping temporary
output bounded.

**AWE native CLI facing closed, November10 23:00CST:** AWE d316784 uses the
existing source-qualified native viewer frame for ordinary CLI model captures.
Explicit/copied cameras, levels, unknown sources and thumbnail recipes retain
their prior behavior. Locked Fast portable and Windows builds pass (69/52warnings,
0errors); all89 focused camera/source-facing/portrait/admission cases pass with no
skips. Actual original BFBB and EOM native CLI captures at1920x1080 show the face.
These are rest-pose camera checks, not animated export or complete appearance
acceptance; BFBB's separate outfit is not selected. Bounded PNGs and logs are in
AWE TestOutput/resume-camera-20261110. Exact Shared1776b376 is unchanged; the
three-file change is committed and AWE is clean. No SDK/capture process remains.
The serial build window is released. No GUI, WSL or Windows settings changes.

**BFBB initial-idle preparation closed, November10 23:26CST:** AWE ece8aae
commits14owned paths at unchanged Shared1776b376. Models/Files thumbnails now
select the original initial idle1 only for the measured same-source sb3.exe,
complete unique BBPL18 sb declaration and exact base-model revision. Raw missing
RootMotion remains distinct from the qualified SDK2.4 null default; only the
observed124-byte/tag8000000f legacy layout gains that conversion marker. Original
BFBB2.1/LCP2.4 DLL probes plus initializer disassembly support it. Unsupported
motion/flags and incomplete sources retain refusal/fallback behavior.
One coherent locked Fast portable/Windows batch passes20/51existing warnings,
0errors;212focused tests pass with0skips, including original native Models/Files
pose parity, unchanged LCP originals, source retirement and ambiguity cases.
Two actual1920x1080 native CLI captures at0/1seconds exit0 and visibly animate.
Source/geometry arithmetic follows the existing declared2.4 prepared policy;
this is not originalBFBB2.1 runtime equivalence or animated-export acceptance.
BFBB outfit composition, qualified face crop and GUI/cache acceptance remain open.
Logs and smallPNG samples are in AWE TestOutput/resume-camera-20261110; the probe
object file was discarded. AWE is clean, no SDK/capture child remains and the
serial window is released. No BMT/Shared implementation or peer pin was changed.

**BFBB automatic initial appearance implemented, November11:** AWE72bef91
commits29owned paths at unchanged Shared1776b376. The measured same-source
engine/BBPL18/base revision selects the authored outfit1 for Models/Files
previews and thumbnails, and ordinary native CLI capture. Explicit animation
and outfit choices remain independent. An absent/ambiguous/invalid automatic
idle falls back to the complete dressed rest pose inside one retained read;
required outfit failure, explicit clip failure and incomplete retirement refuse
publication. Identity retains the automatic appearance and unavailable idle.
CLI --bind-pose preserves the outfit while selecting rest. Source exports retain
their explicit-outfit contract; the UI note now states the preview/capture scope.
Locked portable20warnings/0errors and Windows51warnings/0errors pass. The focused
batch passed363/365; two old tests reused a single-use cache across reads. With
separate caches and unchanged assertions, all7cases in that class pass, covering
365distinct affected cases with no skips. The corrected test build passes20/0.
Its small runtime-only rerun used a512MiB managed-heap cap and2GiB commit admission;
the4GiB compiler and6.501GiB model-admission policies remain unchanged.
The final resource-text clarification passes JSON validation after those builds.
Logs: AWE TestOutput/resume-appearance-20261111. Default native captures now pass
at1920x1080 and0/1seconds with no explicit animation, outfit or source root.
Both processes exit0; their164296/166525-byte PNGs match the prior explicit outputs
exactly and show the complete dressed actor. This qualifies automatic native
selection; GUI/cache, crop, runtime parity and animated export acceptance remain
open. No Windows settings or source pins changed.

**Native-image Windows receiver validated, November11:** The recovered material
set contains59files/344032758bytes, including19original inputs and37compact
qualification files (53904bytes). Manifest SHA256 is
299786789217a6c3d068e77bbaeecddfd00037776ce143deb9bd648f475b529e.
The reconstructed Windows sequence passed Configure and the modified lqr,
MagickCore, MagickWand and coders static builds. The first wrapper invocation
failed MSB1009 due to the wrong solution directory; its corrected root-level
wrapper build passed in10.1seconds. A fresh direct loader verified the modified
receiver's actual module path/hash and initializer marker. A disposable AWE copy
then passed baseline/replacement/restored PNG conversion with identical8095-byte
output SHA25688c98cb853924211aa045a503152e3e3bd9c27dafbff29671a9d20706b6484bc.
The receiver is24718336bytes, SHA256cf16803e9b00a251259de319abac8ca531a585b185d37f2222705979a2f3c66c.
Original application and package-cache binaries remain unchanged; the copied
stock library was restored exactly and all validation children exited normally.
This closes the bounded Windows command/replacement gate, not lqr algorithm,
other codecs, Linux commands or complete delivery qualification. Current
application binding and the final movable layout remain open. No package was
created and no Windows settings changed.
Automatic approval review blocked cleanup before execution with 'blocked by policy'.
The disposable C:/dev/Multitool/_magick-relink-20261111 directory (1399012929bytes)
is queued exactly in pending-cleanup.csv;0bytes reclaimed. Compact receipts and
required inputs remain independently retained in the existing material folder.

**BMT record-view integration checkpoint, November11:** BMTf85904c27 commits the
24disjoint NG-LSTRINGS/FO4-PROFILES paths over the peer's documentation commit
b759ce626. Plugin-owned tables now supply nested displayed text while raw IDs
remain available; the new Fallout4/76 profile branches use their own record
fields. Integration review also corrected male/female armor world-model filenames
(MOD2/MOD4), keeping armor-addon MODL references distinct and older-game behavior
unchanged; three focused cases were added. Both inherited dirty BMT paths and
Shared8afe6a75 are unchanged. The first candidate compile was stopped for that
correction; the next attempt exhausted a2GiB managed cap after3m57s. These failed
attempts remain recorded and were not repeated at that cap.

Once capacity recovered, the locked serial Fast portable/test build passed
31warnings/0errors in6m20s using4GiB compiler heap,6GiB commit admission and1GiB
physical floor. Focused tests passed259/261; a new quest-test expected row omitted
its empty reference column, and the existing GameSettingRawEvidence model lacked
its required trimming marker. BMT007a3f02c commits only those two corrections.
The original-game cohort passed20/20 in88s on the f85904c27 built candidate,
including all predicted nested-string digest pins and Fallout4/76/FNV/Skyrim
profile/name checks. That runtime used6GiB managed heap and7GiB commit admission,
serialized with no other heavy work. The corrected portable/test build passes
31warnings/0errors in5m52s;92affected marker/graph/profile/Skyrim-evidence cases
then pass in15s, no skips. The original261-case cohort is qualified across the
initial/corrected runs; the92also include additional Skyrim-setting regressions.
Final Windows build passes51warnings/0errors in5m37s. Existing warnings/advisories
remain M6 work; these Fast builds do not close diagnostics, GUI or whole-domain
acceptance. Logs: BMT TestOutput/resume-newgen-20261111. No SDK/test process remains;
the serial window is released. Bethesda receives the exact checkpoint and results
for its CLAUDE/matrix updates.

**FO76 object LOD model documents qualified, November11:** BMT88f7cefb9 commits
31owned paths (OBJLOD-A census/selection plus bounded retained-companion model
expansion) at unchanged Shared8afe6a75. Both inherited BMT paths remain byte-exact.
The final23expansion tests pass, together with142unchanged focused cases from the
initial run and8original archive checks. The original three-tree L8 block expands
all3placements with no unresolved resources and survives read-cache retirement.
Unsupported ancestry/presentation, recursive/foreign meshes and exceeded work
budgets refuse; missing or ambiguous resources report exact partial counts.
The final portable/test build passes29warnings/0errors; Windows passes51/0 in
10m13.92s. Existing warning/advisory debt remains open. No SDK/test child remains.
Logs: BMT TestOutput/resume-object-lod-20261111.

Independent actual exports both fail: GLB refuses the three signedBC5 normal
maps; Blender independently fails loading their original legacyBC5S DDS pixels.
Neither saved file nor a render was produced. The next coherent feature batch
adds bounded signedBC5 decoding, PNG16 normal preparation for GLB and a source-
compared FLOAT EXR/normal-node route for Blender. Source bytes, numeric bounds,
independent writers and existing fidelity requirements remain intact. Foundation
owns the Shared image/export files and BMT's conversion-only texture adapter;
no source pin has moved yet. Native Assets/world LOD and texture-array binding
remain open, as do larger block budgets and original-game shading parity.

**Signed-normal integration update, November11:** Shared7d023bdf commits the26
owned signedBC5/FLOATEXR/GLBPNG16/Blender paths.278Media,143Blender and44Python cases
are qualified across the initial and affected correction runs. BMT07da73559 commits
the conversion-only adapter and tests with exact canonical7d023bdf pin;
all11 commits unique to its historical8afe6a75 backport line were compared and
their behavior is retained in canonical. Final affected portable/test compilation
passes29warnings/0errors and the corrected texture-domain suite passes47/47.
Together with unaffected earlier cases,380distinct focused cases are qualified
without skips. Windows passes52warnings/0errors in5m48.87s.
The other signed/floating formats retain their refusal checks. Actual independent
three-tree Blender export now succeeds (4748537bytes), and Blender5.3 reopens it
for an inspected1920x1080 render without material overrides. It has5mesh objects
and322evaluated vertices representing3placements; original-game lighting remains
unqualified. GLB signed decode passes but its normal/scalar dimension mismatch
still blocks packing; no GLB file or validator result is claimed. Khronos glTF Validator's
pinned2.0.0-dev.3.10 executable was restored and hash-verified in the per-user
cache; actual GLB validation is included. Remaining consumer pins are being
compared for canonical adoption; all AWE/NMT/OTV unique backports are also retained
in canonical, with no source-level consumed-API blocker found. Their affected
builds/checks and deliberate pin updates remain; no other pin has moved.

**Canonical adoption and actual GLB update, November11:** Shared1733868e adds
independent scalar-alpha preparation, preserving texture dimensions, precision,
sampler and UV binding. Its affected72tests and locked Fast Media build61/0 pass.
BMT64d224071 adopts that exact pin after portable80warnings/0errors,47/47cases
and Windows52/0 in5m39.97s. The original three-tree saved GLB is1405624bytes;
Khronos reports0errors,5ineffective-emissive warnings and1empty-node info. Blender5.3
reopens the GLB for an inspected1920x1080 render; the earlier4748537-byte independent
Blender result is retained without rerunning. The GLB reports3dropped source/color
rows, including non-opacity vertex alpha; material and mip differences remain
explicitly unqualified. These static exports do not close full fidelity/native-world
acceptance. Review intake20261111-fo76-three-trees-saved-formats references the two
original images without copies and is handed to Bethesda's existing review service.

All four consumer pins commit canonical1733868e: BMT64d224071, AWEb9f0a21,
OTVfd6dee2 and NMT39b0373 record their qualified runtime adoption. AWE's initial199/204
passes were followed by59/59affected cases after four test-fixture corrections;
corrected portable/test20warnings/0errors and Windows52/0 pass. OTV's initial53/54
passes were followed by12/12 after its padded-BMP header correction; corrected
portable/test6/0 and Windows25/0 pass. No production behavior was weakened to
accept those fixtures. Existing inherited files remain byte-exact.

NMT's initial144cases yielded136passes,7stale source-contract failures and
1missing-validator skip. Two previously clean test/helper paths now follow current
owned-input cleanup/localization and Shared's existing verified Khronos lookup.
The corrected portable/test build passes7warnings/0errors;81affected cases pass,
with16explicit original-file cases deliberately excluded. First Windows passes46/0
in4m16.25s. Three selected original-file cases passed without skips in9.628s, with six actual
Khronos2.0.0-dev.3.10 validations reporting zero errors and warnings. The other
13explicit cases were intentionally not rerun or newly qualified. NMT39b0373
commits the exact pin and two corrections; all207 inherited paths remain byte-exact
and uncommitted, so this is not a clean release-candidate qualification.

NMT1385b82f records one actual original Tony Hawk's Pro Skater 2X (Xbox, 2001)
Warehouse capture from that same candidate. Existing windowless mesh-render exited
zero and produced an inspected 3840x3742 PNG (7,465,649 bytes) with textured walls,
ramps, rails and placed props. Evidence remains in
NeversoftMultitool/TestOutput/resume-ddm-native-20261111/warehouse. All 207 inherited
paths and seven original companions stayed byte-exact. The existing approved
review card remains archived; a picture-only draft preserves feedback and awaits
Bethesda's optional NMT repository declaration. Original GPU parity, picking,
browser thumbnails, Vans, GUI and exported scenes are not qualified by this image.

BMTd7d77feea commits the21-path standalone-map workflow plus its acceptance
receipt, preserving peer documentation1d2af65e4. Portable/test31warnings/0errors,
155functional synthetic cases and9original-file cases pass. Only the explicit
accessibility baseline generator skipped; Windows51/0 passes. Original Arena
START.MIF produced an inspected3200x3200 textured top PNG (1021981bytes), using
existing CLI export without GUI or media copies. The ready existing-card intake20261111-arena-start-textured-top references
that original image without copying it; Bethesda applies it through normal review. GUI first-draw/card/rapid-replacement
acceptance remains open. BMT4068a44ff now closes the demonstrated map disposal
and source-retirement defect: failed releases stay owned, failed opening cleanup
transfers its private mount to the browse session, and window retirement requires
successful browser disposal. One locked Fast batch passed portable/test compilation
(30 warnings, zero errors, 3m34.54s), all 44 focused cases without skips (5.420s),
and Windows compilation (47 warnings, zero errors, 5m13.79s). Peer documentation
51c83236b and both inherited files were preserved. No GUI acceptance is implied.

The licensing track's relative inventory/sidecar binder passes16bounded fixture
checks and source review, including refusal of observed concurrent inventory edits.
It preserves historical material records and detects interrupted text publication.
Actual final published-layout and Linux qualification remain open. No real payload
copies, package creation or codec rebuild is part of that tool change.

AWE Windows delivery is qualified at bcd6d0a53aa14514ec0fad3acd7c9efa1d98b63d,
consuming exact Shared 1733868e. The one locked Full publish compiled b9f0a218's
runtime assemblies in 5m47.64s with 19,185 warnings and zero errors. Publication
inspection found the native image DLL bundled into the executable. The two-file
packaging checkpoint keeps Magick.Native external; a packaging-only NoBuild
publish passed in 10.94s with six dependency warnings and zero errors. All eight
owned assembly/PDB pairs are unchanged, and 92 external notices match. Actual
published help and original rose.png canvas conversion pass. A separately built
modified receiver DLL was loaded by this same published executable, confirmed by
its marker and identical PNG pixels; the exact stock DLL was restored afterwards.
The selected executable is 105,059,122 bytes, SHA-256
8171398ea401a1afa176ce2d442f376bba47b9f516e5aa2c8efe567fd23a9808.
Output: C:/dev/Multitool/_local-delivery-20261111/AweMultitool/win-x64.

The existing native-image binder now attaches the retained source materials to
that selected output. The whole delivery root passed its relative-link check
before relocation, after relocation and after restoration. Nineteen immutable
source inputs (343,917,557 bytes) use hardlinks; guides/inventory/37 small records
use 115,201 copied bytes. The first attempt stopped before writes because optional
empty stderr logs were rejected; only optional-record validation was corrected.
Required material validation is unchanged. Final inventory SHA-256:
d7e9ac021c2ea4ea199beb87f3d8030695467a706a7acc5d27fa5d0bf12dd1ca.
Records: AweMultitool/TestOutput/resume-canonical-pin-20261111/windows-delivery/.
This closes the selected Windows publication, replacement and local layout checks;
whole licensing/distribution terms, other applications, Linux and current GUI
acceptance remain open. No package archive, public distribution, GUI, WSL or
Windows settings change occurred.

The same Full build supplies the current production-graph diagnostic baseline:
19,158 unique warnings after repeated-line normalization, of which 18,637 are
IDE0011/IDE0055 and 521 are other diagnostics. Preserve the raw build's 19,185
count. The baseline includes ownership/cancellation findings, one missing XML
parameter description and six distinct ImageSharp 3.1.12 advisories. It is not
remediation or a test/Linux baseline; no second analyzer build was run.

Current continuation: BMT classic-light `1ff9b2dd2` and selected-material cache
`62531367f` are committed. Two actual saved GLBs validate, reopen and render;
the original Fallout 4 3x3 capture shows 13,895 objects under unchanged limits.
Review update 35 publishes the three replacement pictures with feedback preserved.
NMT ownership/cancellation is committed as `eb9fdc92`. Independent L1 Blender
remains active: count-only Shared `55d8f67a` identifies a remaining oversized
manifest header on real input. The corrected transport passes its 58 managed
and 12 Python checks and is ready for BMT adoption and original admission. BMT temporarily consumes that exact clean pin;
other consumers retain `995eab2a` pending a qualified full transport checkpoint.
SF-LAYERS Part B and Fallout 76 terrain LOD staging remain peer-owned/source-only.
Reporter W-grid `995eab2a` improves the bound to 0.661130689 mm, still above
0.500 mm; the subsequent sampler-pose experiment was withdrawn after zero gain.
Linux awaits the owner's restart after restoration copies. M1 remains the only
closed milestone (1/6). The missed November 7 feature gate, animated exports,
domain/GUI acceptance, diagnostics and Linux qualification put November 14 at
serious risk. These checkpoints authorize no GUI, WSL, Windows-setting or public
distribution action.

## Previous checkpoint - October 29

**Owner UI direction, October 29 (current acceptance criteria for rows 3/6/14/16/20):**
Future GUI review captures must be actual 1920x1080 or larger, with the navigation
sidebar collapsed and the selected model/map occupying most of the useful area.
Do not upscale a smaller screenshot or change Windows display/DPI settings to meet
this rule. Keep diagnostic screenshots separate from owner-facing render samples.
Use the owner's supplied Oblivion Remastered editor screenshots as layout references:
large preview, compact aligned lists, task-specific tabs, short labels, and details
on selection. Our scope remains viewing, conversion, export and datamining; editing
is excluded and porting remains a stretch goal. These references do not establish
Oblivion Remastered support.

Fold the following into the existing UI acceptance rows, without a parallel redesign:
- Rows 3/6/14: compact commands and short tooltips; avoid provenance paragraphs in
  ordinary rows, tooltips and selected-item details. Verify the minimum-resolution,
  collapsed-sidebar capture.
- Row 16: compact actor inventory table with Item, Count and Plugin columns;
  Plugin contains the winning plugin filename (for example Skyrim.esm).
  Do not substitute the declaring or inherited source for the winning plugin.
  Status labels/badges are pending owner feedback; do not add them. The proposed
  exceptional example is Unresolved for a missing referenced item record.
  Selection shows useful item information,
  not a prose explanation of provenance. Preserve underlying provenance for
  datamining/export; do not turn that retained data into compulsory UI narration.
- Row 20: give Dialogue Views its own native tab, preserving source replacement,
  navigation and existing playback ownership.
- Rows 6/14: offer auto-discovered compatible animations in a searchable browser;
  external-file selection remains a fallback. Preserve source ownership and explicit
  compatibility failures. Automatic idle alone does not close this browsing requirement.

The next bounded UI batch follows the completed FO3 code checkpoint below. These
changes are requested usability corrections within existing rows; no new milestone,
editor framework, game-support expansion or deadline extension is implied.

**FO3 identity/speech code checkpoint, October29 17:41CDT:** BMT9d4eef496
commits34owned paths at unchanged Shared8afe6a75. The combined affected batch
passes171synthetic and15original cases (retaining prior passes and repeating only
the2corrected original tests), portableFast29warnings/0errors and WindowsFast75/0.
Receipt44e6276f records exact inputs/products. Original LucasSimms INFO00017659,
response1 resolves to its installed OGG/LIP pair and an authored Self GetIsID
condition. Two1920px windowless native samples at0.05/0.50s use the distinct FO3
head profile, original Bip01 Head binding and uploaded requested poses with no
preparation issues. These are static source-playback samples, not GUI acceptance,
audio synchronization, export or engine-image parity. The mouth/beard transition
needs visual follow-up. Original BMP values above the admitted range are still
refused; the timing tests do not qualify their full playback. The2unrelated BMT
files remain unchanged. Row18 and M4/M5 acceptance remain open.

**Status:** M1 remains accepted, 1/6 whole milestones. M2 has not met its October28
closure gate. November1 is no longer a credible completion forecast, and remaining
obligations threaten November14. Full scope, tolerances, the November7 implementation
gate and November14 hard deadline remain unchanged. Rendering, complete actors and
thumbnails retain priority. The owner authorized GUI checks October29 until return.
No WSL or Windows-settings change is active.

**Current GUI batch, October29 06:48-06:59 CDT:** BMTf14e01917 / pina4fabf5b
opens Redguard unattended, renders the textured START deck and characters, retains
the camera across 3D/2D/3D, outlines/clears a picked character, and replaces the
source with Skyrim through the file picker. Brelyna's complete inherited outfit
and native96px full-composition gallery portrait render; checked selection survives
gallery/list changes, and full/head/full reassembly completes. Normal shutdown
retires the gallery worker and process. These named checks are accepted at that
source; they do not close a whole milestone or world/animation fidelity.

**Inspection and portrait cache repairs committed (October29 08:46CDT):**
BMT d3dcb424ce49edc9f4f30081caada484bed13d42 commits12Redguard paths and
stable Shared8afe6a755ff9899244605277162865553f8de85c. The sampler-only backport
from canonical47db66aa passes61cases, leaving canonical formatter work untouched.
Final affected coverage is100synthetic/5original BMT cases; portableFast29warnings/
0errors and WindowsFast52/0 pass. Native START picking now selects SBRENNAN,
MPOB row17/type257, its rest frame and occurrence identity, with correct outline.
This bounded inspection repair is accepted; placement and world-motion parity remain open.

The Skyrim startup cache race is repaired and committed at BMTd08aa7a7664d7c99e999081ea328ac66f6c9b7c6:
the fixed native worker awaits the existing content identity task before disk lookup,
with request cancellation preserving the shared hash. R5 portableFast31warnings/0errors,
36focused persistence/wiring cases and WindowsFast51/0 pass. Original Brelyna cold
native96px gallery capture stores1; fresh process hits1/misses0/stores0 with no native
render line and unchanged tile1986623d. Both processes47376/62788 closed normally.
gui-cache-r5-result.json SHA857949c101208c55164dcd5df9d6c83b53f7ee8acd05f642620c0fe2acc6feea
binds the exact source/product and actual warm gallery picture. This bounded cache
acceptance does not establish complete application or continuous animation acceptance.
OB-FIRE2 is committed at BMTa8bccee1e6937fd0bf39a747c34f5054a81cbd5e (51 owned paths).
Original SageGlenHollow captures show two attached, changing flames. The standalone
original firetorchsmall GUI preview is upright and camera-facing during orbit;
texture animation and normal process7912 shutdown pass. The optional native extraction
preserves direct export/NPC defaults. R4 portableFast31warnings/0errors,60affected
synthetic cases,6original cases and WindowsFast75warnings/0errors pass0skip. Retain
219unaffected synthetic and7attachment original cases from R1/R2; no full-suite claim.
integration/ob-fire2-visual-r1/gui-result-r2.json SHA637e7b216d6c7f2b4ef0e8153ab0eb91a542c0f5f7fdc6bc32d5dbdf2aa005b0
binds the actual GUI evidence; failed R1 tilt evidence remains explicit history.
Both unrelated BMT files and pin8afe6a75 are preserved. All runtime children retired.
FNV-DAYLIGHT and OB-SKYHDR are committed at BMT7cb7139cc4fa833449fa33a99f7043e9c4e6af79
(51 owned paths, pin8afe6a75 unchanged). R3 passes portableFast31warnings/0errors,
4 parser-bridge cases,7 original Oblivion cases and WindowsFast75warnings/0errors.
Retain404 earlier synthetic cases and8 original FNV cases. The actual typed Oblivion
GMST bridge is repaired; the moon test now accounts for all16 authored alpha bins,
including4100 intermediate texels. R1/R2 failure receipts remain historical evidence.
Original LakeMead noon/sunset captures show changed sun direction/color with identical
placement; original Oblivion noon shows resolved cloud layers over the landscape.
The latter still reports34 missing reference meshes. Full dawn/dusk/night HDR,
cloud motion, moon visual acceptance and original-game pixel parity remain open.
R3 committed-result.json SHA46876ddd702e966f824a64aa398297c2f2bec283726c87aec9eed532a1b92349
binds the qualified source, products, three inspected native images and preserved files.
Review intake20261029-daylight-skyhdr SHA30df230eab0fbc1a26c574c143ab72b873ba79fa4c443b998a340c4a9ecbc4f7
passes the existing checker and awaits Bethesda publication; no feedback/server changed.

Original Faendal GUI acceptance at the same7cb7139cc source passes complete equipped
body/orbit, native portrait, full/head/full reassembly, checked gallery/list selection
and normal process40704 shutdown with exit0/lease released. Screenshot
TestOutput/re-wave-20261028/integration/daylight-skyhdr-r3/gui-faendal-equipped.png
and gui-faendal-result.json record the named checks. No gaze, new warm-cache or independent-export acceptance is inferred. A subsequent
original Faendal MT_Idle.HKX + character skeleton GUI run accepts continuous equipped
playback, pause at6.49s, paused seek/hold at1.84s, resume and looping across9.13s.
Clothing, bow and quiver remain intact. gui-faendal-idle-result.json SHA
f1e226d695a73f2cc0cd490f9c8e3b46fe97d45a20e5ee64d2ced16cd834b091
and gui-faendal-idle-paused.png bind this named source-playback evidence. Clear-clip
and shutdown of this second run remain untested: Computer Use detected owner input
before the next action, so root stopped GUI interaction. PID67648/native lease remain
active; no SDK/test/inventory runs concurrently. Peers remain source-only for changes.
Full application, material transport, particles, original pixel parity and independent
exports remain open. M1 remains1/6; November1notcredible/November14threatened.
Evidence remains in TestOutput/deadline-platform-20261024/gui-rendering-20261029;
gui-repairs-gui-r1-result.json records separate inspection success and cache failure.
The earlier gui-result.json retains the source replacement, camera and selection checks.
Skyrim inventory remains authored-only; template/seeded inventory, gaze, automatic idle
selection/other profiles, exports, Full analyzers and consolidated acceptance remain open.

**Completed actor/map batch:** BMT4a3a14b99 commits original-bow ammunition/quiver
and native actor-thumbnail revision15 (27 paths); d9be3b412 commits cached drawn-terrain
camera grounding (3 paths). Shareda4fabf5b and both unrelated BMT files are unchanged.
Portable Fast29warnings/0errors and Windows Fast51/0 pass;179synthetic cases
(including19terrain cases) and1complete original Faendal case pass, zero skips.
R1's deliberate stop for the missed cache revision and R2's test-only CS8752 remain
recorded; R3 repairs only that test declaration and completes the same frozen batch.

Actual native CLI Faendal body1024px334241bytes and portrait512px291494bytes are
inspected. The original selected SteelArrow quiver/arrows are visible behind his
shoulder; green clothing and private bow remain intact. The right-facing portrait
crops that complete equipped composition. Both have transparent corners. No gameplay,
directed-gaze, GUI/cache or independently animated-export acceptance is claimed.
All owned heavy children retired and leases released. Receipt:
TestOutput/deadline-platform-20261024/bmt-skyrim-initial-pose-20261026/loop-continuation-candidate/skyrim-ammunition-r1/committed-result.json
SHA24734d78c422719f4d5338e35c999fc5478083d7a1d1c14cfa206f545ec118e2.
It binds frozen30-file inputs5dd579ed, both commits, products and images; review
input hashes use committed normalized bytes while the frozen manifest preserves raw
working-file hashes.

**Current quality checkpoint:** The five image production files and layering policy
now pass the existing Core/Media dependency gate:1430files,14265dependencies,
zero violations/issues/unclassified files/allowances. The existing O(1) dimension
and allocator helpers moved below decoder dispatch without changing arithmetic,
signatures, limits or failure behavior. Full inherited formatter hunks in these
files were reviewed as equivalent. All68affected image cases pass. The inherited
RampRow test/helper collision is corrected by renaming only the helper and4calls;
the unchanged public fact passes. No consumer pin moved.

The image-checkpoint inventory33a442b0 covers20project/framework evaluations,
29661callable rows,47085nodes/313253static edges. All3483callable-bearing source
files matched when recorded; the partial-type repair below changes that source. Complete-source coverage is distinct from static runtime,
reflection and unresolved-edge limitations. Existing627review rows/599IDs retain
281exact approvals;232are stale,12have competing historical hashes and29136current
rows lack review. The review gate completed and fails; no approval was fabricated.
That inventory reports918XML and3authored-partial findings. This closes the named layering defect,
not whole M6. The previous graphs and source-qualified historical receipts remain.

Evidence: TestOutput/deadline-platform-20261024/shared-image-projected-20261029/
r2/result.json (three Full builds and104cases passed; unentered query failure),
current-inventory/{shared/inventory.json,shared-layering.json,source-check.json,
postinventory-result.json,review-consolidation/review-consolidation.json}.
The postinventory continuation selected one Python executable after the launcher
combined two discovered paths; it reused the inventory/layering result. All heavy
children retired and leases released. Automatic approval review blocked removal
of two verified redundant blank templates totaling32761942bytes; both remain.

**Actor decision and completed staff implementation:** `4df59954c` already preserves
independent frozen-input idle clocks through the request and both major wraps.
Continuous video/pause-resume GUI acceptance remains deferred. BMTc5c423b5b now
commits the original sheathed staff path: selected Staff8 identity and idle context
remain; the validated rigid model is intentionally hidden as TESV slot39 requires.
Actor cache revision16 prevents reuse of the earlier unsupported portrait result.
Portable Fast32warnings/0errors and Windows Fast53/0 pass, along with202synthetic
cases/68methods and1original case, zero failures/skips. Frozen10-file inputs07eff3cd
and both unrelated files match; Shareda4fabf5b is unchanged. All owned children
retired and leases released. Qualification and committed-result.json reside in
TestOutput/deadline-platform-20261024/bmt-skyrim-initial-pose-20261026/loop-continuation-candidate/skyrim-staff-r1.
Committed binding SHA f4dd05bf818e1c3c7f514b0ae77d144b86de78fc42a5e657d9c090f0908f07c7.
The null-safe IsScabbard parameter annotation warning was corrected in the
subsequent map checkpoint8415f3437. Drawn/casting, controller/special-child variants and a concrete
default-selected full staff actor remain unqualified. No new visual acceptance.

**Current map batch:** BMT8415f3437 commits the42-path FNV-SKYFX/OB-GRASS
union and the null-safe IsScabbard nullable annotation correction. Inputs6bb3b468,
Shared pina4fabf5b and both unrelated files match. PortableFast31warnings/0errors,
WindowsFast51/0,237synthetic+10original+1all-shader case pass. All heavy children
retired and leases released. Actual C# reproduces10592binary-pinned grass rows;
rendered appearance/perspective fade, moon stars mask and other fog techniques
remain open. BMTTestOutput/re-wave-20261028/integration/skyfx-grass-committed-result.json
SHA510c3d1ae46c51c294c820b88d73a53b2c241477c1adc963e319e531821c6e66 binds the checkpoint.
The independently reviewed4-path standalone Oblivion CLI route is committed as
BMTc117ef2aa. It preserves native terrain and physical actor provenance and documents its whole-plugin preparation.
R1portableFast31warnings/0errors and67synthetic cases pass; the original master
revealed10stock unrelated REFR source-slot outliers. The narrow correction retains
all record versions/clamp evidence and collision detection while rejecting clamped
appearance records through the existing classifier. Five new regression cases
cover normal/outlier collisions and invalid appearance slots. R2inputs7500755b
retain47unchanged source paths and both unrelated files. PortableFast31warnings/0errors,
WindowsFast51/0,17affected synthetic cases and1original case pass. R1's55unaffected
cases are retained, not repeated. The first batch stopped after the Windows build
because peer documentation-only eecee5c4a changed HEAD; all49source paths, pins,
protected files and successful raw logs were verified unchanged. Capture-only continuation
reused those binaries and passed:2847drawn placements,0unresolved model paths,
6grass NIF read lines. The actual1024square Tamriel(0,0) PNG543919bytes/SHA67125fb9
was inspected and shows terrain, trees, vegetation and ruins. It is functional
native evidence, not independent grass-material/perspective-fade, owner review-card,
GUI or whole-map acceptance. All children retired and leases released. Receipt:
BMTTestOutput/re-wave-20261028/integration/oblivion-cli-r2/committed-result.json
SHAcfa30cd81426f99c8a4c91c754e5e92182d394f43e14bacda49623e0047ecd5b.

**Current animation proof:** The parent-projected source-cut experiment was rejected
and only its3-file owned patch reversed. Exact prior hashes and the older4-file
common-factor residual candidate/formatter edits are preserved. Full Core/Media/
Blender builds passed with12892/1851/2852warnings and zero errors;104focused cases
passed. The query-only continuation reused those products/tests and verified
42curves/3836keys. Actual v155 bound0.5208076164065472mm is effectively unchanged
from0.5208076164107536mm and remains above0.500mm, with9extra work items. No full
conversion or consumer adoption followed. The four applicable exact-addition cases
in retained palette/point operands can remove at most4.7684micrometers of local
allowances, short of the20.8076micrometer gap; that branch is also stopped without
implementation. The subsequent historical R2 diagnostic captured12ancestor rows in
22seconds/376work without changing arithmetic. Whole-domain exact-addition savings
have a generous all-affected-error ceiling of14.3593micrometers, still below20.8076.
That branch is stopped with no production patch or full conversion. Node43 retains
its complete world cut before the unavailable native edge; no hierarchy loss is
omitted. A bounded source/destination comparison found no demonstrated shared
rounded intermediate: exported keys sample local transforms against identity,
then use separate curve timing and hierarchy arithmetic. The existing recurrence
already cancels exact-real parent dependence. Cancelling the remaining execution
losses without a qualified joint operand relation would be unjustified. This
approach is stopped without another production patch or conversion; the remaining
gap is20.807616micrometers. Tolerances and work limits remain.
The failed parameter-binding attempt and successful query-only continuation remain
under shared-image-projected-20261029/r2, alongside owned.diff for the discarded
experiment. Existing analyzer debt remains open.

**Current original staff actor:** BMTb8f8ecebfd213c031bf10fce832ccb32e52016b2
commits exactly7paths at unchanged Shared pina4fabf5b. Original Brelyna Maryon
0001C196 / StaffLightningBolt0004DEE3 now resolves her templated robe0010D670 ->
0010CEE4 and hood0010DD3B ->0010D2B5. Original TESV InitItem/CopyFromTemplate proof
establishes replacement of equip/biped components and ordered armatures; child
selection identity and every physical template dependency remain explicit. Bare
TNAM children are retained; missing/deleted/ambiguous/cyclic/over-depth references
remain conservatively refused. Actor cache revision17 invalidates changed appearance.
One coherent batch passed portableFast31warnings/0errors,100synthetic cases across
34methods,1complete original-actor case, and WindowsFast51warnings/0errors.
Two fresh native CLI512px PNGs passed Rendered1/Skipped0/Failed0 each and were
visually inspected: body97595bytes SHA7726f965ca68c9fd41bf2dcdb8274aa50b6c92d88dda4826edd5f6491e62a72d,
portrait242019bytes SHA655426830e45dd8210404fd5d365dd1ee1a2b379cc9abb7802017af9998a6232.
Both backgrounds are transparent. The portrait faces right and uses complete
composition; the sheathed staff is deliberately hidden while its selection/model
remain validated. No gaze, continuous animation, original-game pixel parity,
GUI/cache or exported-animation acceptance is implied. Both earlier failed
captures remain recorded as0images/1failure each, not retroactively accepted.
All children retired and leases released; both unrelated BMT files and the pin
remain unchanged. Receipt: skyrim-armor-template-r1/committed-result.json SHA
 ee5ad538dccb78092daafbfe28834d74fa1432d7ab323684222aea01749a8f57.
Review intake20261029-skyrim-brelyna-outfit passed its draft check and is ready
for Bethesda's next page update; existing feedback and page files were not changed.

**Current rendering integration:** BMTf14e01917d2b1f1f5dbc766c4e51db6f34833178
commits77RG-3DC source/oracle/test paths at unchanged a4fabf5b Shared pin. Frame
width/key/shift decoding, normals/cell metadata, initial actors and startup palettes
are integrated. A real inherited texture-name ban dropping29Redguard materials is
fixed without changing Daggerfall's exclusions. PortableFast31warnings/0errors,
WindowsFast51/0,36affected synthetic and87original cases pass with no skips;
209synthetic/275original prior passes remain separate. Nine literal Python controls
and86hop expectations pass, including three original payloads. No MSB3026, deployed
DLL/PDB pairs agree, all children retired and both unrelated BMT files are preserved.
BMT TestOutput/re-wave-20261028/integration/rg-3dc-committed-result.json
SHAa48e021ca34a7bf77a2962031c2dd3c9f9e7ffed3b207c54a9caf628ad89d88f
binds source/build/test/capture evidence. Two actual1920x1080 native START images
were inspected: the stored opening camera faces sea; the same eye turned180degrees
shows textured characters on deck. The native receipt contains27pick occurrences.
Suspended objects are visible, so actor origin/placement accuracy and world animation
remain unresolved. No visual-completion claim. The fresh deck card is READY in
owner-review-intake/20261029-redguard-start-actors after its draft check; existing
feedback/media are untouched. Bethesda owns page publication and README/CLAUDE updates.
The missing independent full-map collection remains open (WLD framing/scatter and
unregistered HIDEOUT terrain association). Original rasterizer equivalence, animated
n-gon UVs, complete saved exports, GUI and Full analysis remain open too.

**NMT audio-controller acceptance (October29 16:31 CDT):** The retained qualified
native probe passes all15observations, including the6pending concurrent/cancel
reentry, predecessor drain, retained-source failure, explicit retry, historical
presenter-fault recovery and once-only retirement checks. Process47800 exited0,
fixture cleanup completed and lease released; no forced termination or rebuild.
Receipt18de5a41 under deadline-platform-20261024/nmt-audio-disposal-20261027 binds
probe8722ff98, four unchanged source files and14retained payload files. Current
NMT7a3d76eb/pin3aa8ca99 and its newer main products stayed unchanged. This closes
the named controller checkpoint, not current integrated playback, listening,
audio/video synchronization or converted-output fidelity.

**Current rendering checkpoint (October29 16:55 CDT):** BMT96a527a4ead038d2c1b9c6e64aa946251067f7e7
commits exactly47owned paths on documentation-only peera6ea27698; Shared8afe6a75
is unchanged. MW fixed-function material/depth/specular and vertex-color rules,
bounded text-key groups, decoder104, native CLI material clocks, standalone UV
scrolling and automatic equipped Actors idle are integrated. R5 receiptf7b37e4c
passes portableFast29warnings/0errors,18affected synthetic cases,4original UV cases
and WindowsFast75/0. R3's343synthetic and29original cases remain explicitly retained.
The R4 test compilation failure523afe1c remains preserved: two nullable node-index
assertions were corrected, with no further production change. Inputd087381d binds
all47sources,16build inputs and the2untouched unrelated paths. No broad suite rerun.

Fresh original-source GUI62572 accepted automatic Faendal idle, pause holding8.93/9.13,
resume/loop, Idle Pose off/on, head/full restoration and replacement with equipped
Lydia. Normal titlebar Close was observed; exit0 and lease released. GUI receiptebd9af3e
and the actual1436x893Lydia screenshot45fe8ed8 remain in the existing candidate folder.
This is native source playback, not independent saved animation. Imported-HKX clearing,
speech, directed gaze and continuous exported animation are not newly accepted.

Four original512pxCLI captures now show motion between0and0.25seconds:61928changed
lava pixels and61165changed hot-oil pixels; both time-zero images are byte-identical
to R3. All four commands exited0 without timeout and their outputs were inspected.
The source endpoint handles reduce to a linear ramp under the established RE-18
NIF convention; direct Morrowind NiUVController engine parity remains inferred.
General curve fidelity, matching Assets tiles and O-7coplanarity remain open.
committed-result.json SHA8bf63dba under BMT TestOutput/re-wave-20261028/integration/
mw-k8-candidate binds the commit, builds, GUI and native images. No game payload copy.
Actor review intake20261029-skyrim-automatic-idle is ready at SHA1a16ea74, retaining
the existing feedback event and continuous-video/export limitations; Bethesda owns
publication. No review server, Windows settings or WSL changes. All test windows and
heavy child processes are retired.

**Next bounded actor delivery:** prepare the existing FO3 script-identity package
and correct the proved highest-qualifying-BPTD-slot speech rule, retaining strict
winner validation. Source-only preparation covers the existing target resolver,
preparation, playback, schedule and both native CLI gates; no canonical changes yet.
GUI and CLI parity are required. The original FO3 speaker/response pair still needs
selection from the existing source catalog; Lucas portrait evidence alone is not
speech acceptance. Preserve the two unrelated BMT paths and exact Shared pin.

The one guarded BMT callable inventory failed Out of memory (exit-532462766, no
inventory output); worker42832 retired and lease released. Source inspection identifies
project-wide SemanticModel retention and all-project compilation retention; the actual
OOM allocation site is unknown. The reviewed tree-local analysis correction is
applied to SourceAnalyzer.cs and SemanticProjectTests.cs, retaining the complete
declaration index and all target frameworks. The subsequent documented-local-function
repair1a723b0a preserves that two-pass change and adds MethodRecord.cs/AnalysisTests.cs
to the same four-file quality batch. Current raw hashes are SourceAnalyzer7353cd1e,
SemanticProjectTestsdb03f839, MethodRecordcd960f4c and AnalysisTests1ad9d7e2. Local
structured comments are recorded separately from real XML; invalid local XML emits
an explicit issue, while ordinary member/property requirements are unchanged.
One new Fact covers13local declarations, member/accessor boundaries, backward JSON
compatibility and an in-memory compiler CS1587 check. All66focused cases/38methods
now pass, including this Fact; independent source review found no actionable defect.
No full-inventory memory-fit or complete repository audit acceptance is claimed.
build-tree-local.ps1 (5e644337) and run-tree-local-cases.ps1 (44812825) in
ob-fire2-quality-review now guard all4sources and prepare one Full build followed by
66cases/38methods across the existing three classes plus AnalysisTests. The Full build
passes224warnings/0errors in16.68seconds; the focused cohort passes66/66 with0skips
and exits0 at15:16 CDT. Owned test process59904 is absent and its lease is released.
Result JSON SHA49e92be04553e3202d9a6fbfb52187604fc84bf2189ef88682532117ae322fc8
binds apphost93945044 and testDLLe2101eb7 to the guarded four-source batch. Both
scripts retain their source hashes. No full inventory or Windows settings change.
Completed OB-FIRE2, daylight/sky and named Faendal checks remain accepted. The owner
confirmed still away and authorized finishing/closing the test window. BMT67648 and
wrapper21712 were already absent at15:32; retained session3668 reports normal exit0
and lease released. Receipt55f7acc9 preserves the original source-playback evidence.
Closing action and Clear Animation were not observed; clip reset remains open.
The fresh Shared inventory child1900 then completed exit0 in153.74seconds with its
lease released, using the ordinary guard, CPU2/workstationGC/6GiBheap and4GiBcommit.
The wrapper's case-sensitive audit.Complete lookup failed after successful output;
separate postprocessing reused those outputs without rerunning inventory and checks
complete=true, all3483recorded source hashes,29666ledger identities and unchanged
f8ddc840 HEAD. Receipt47c2b667 records22remaining findings and the scope limitations.
No missing XML summaries remain in that evaluated scope; callable review, graph
limitations, consumer audits and M6 acceptance remain open. The21invalid local XML comments are corrected in11files by43prefix-only changes
(patch94e0d6be/index5caf1d5a); root verifies exact working/index postimages and
unchanged noncomment/EOL bytes. No repeated compiler is needed for comment syntax.
The WinRT sibling partial is retained and the analyzer now recognizes its own
merged-type generator attribute while rejecting foreign namespaces, aliases and a
global type named WinRT. Final SourceAnalyzer593e7923 / AnalysisTestsfda07dcf pass
one Full build (237warnings/0errors) and the affected Fact, retaining the other5
prior passes. Build receipt4c109c8c and test49081f01 under unresolved-winrt-partial/
qualification/r2 bind fresh products and source guards; test child retired and
lease released. The first R2 launcher failed before compilation because two pwsh
paths were combined; failed receipt1214217e is retained. The narrow continuation
uses the running PowerShell directory, with complete build output captured. No
full inventory rerun or zero-warning/M6 closure is claimed. GUI permission remains
active until owner return; no Windows settings or WSL changes.
Automatic approval review also blocked cleanup of the4MiB temporary hop-control tree,
in addition to the prior31MiB blank templates; all remain, with no retry or bypass.

**M6 bounded documentation pass (October29):** Added XML ownership, cancellation,
failure and return contracts for27current map findings in6Shared files (patch872f37d6)
and16PNG stream findings in RawPngEncoder.cs (15blocks). All43audit targets still
matched current source; none was treated as stale. Inserted XML fragments parse and
all non-XML bytes match their preimages exactly, preserving the user's formatter work.
These43findings are committed as c3736c9a. The follow-up documents38more current
findings:21in BlendAdmission.cs and17in Package/BlenderPackageSourceSnapshot.cs.
The two patches166a390d/9e44f621 add37XML blocks/90lines documenting classification,
source ownership, cancellation, byte admission and failure behavior. Both manifests
under shared-blender-xml verify the original audit identities and unchanged non-XML
bytes. Root reviewed and applied them; HEAD-based patches preserve formatter changes
outside the index. No behavior tests or builds were repeated for documentation alone.
The last full audit's918XML count is historical; these81source-addressed findings do
not represent a fresh audit or complete callable review.
The next documentation batch adds contracts for19further physical findings in11
scene/export files (7member XML blocks and12structured ordinary local-function
blocks), with unchanged noncomment source bytes. Review caught the checker requiring
XML on local functions despite the established CS1587 language exception. Three
local blocks added by f487cb41 in BlendAdmission are corrected to ordinary structured
comments; c3736c9a has no such placements. Revised patches7d14a34c/2541f1d8 and
repair2e5fffeb are applied with HEAD-only staging, preserving formatter changes.
Committed as313356f3. These100source-addressed historical findings are not a fresh
accepted audit: local-function checker qualification remains required. The narrow
checker correction is applied alongside the existing tree-local analysis repair;
no compiler warning is suppressed and ordinary member XML requirements are unchanged.
The October29 media/thumbnail documentation continuation adds58further physical
findings in19files:52member XML summaries and6structured local comments. Working
patches3a2b51ee/95a252aa and HEAD-only index patches2414d32f/a7742609 preserve all
noncomment code and unrelated formatter changes. Raw source and index postimages
match their manifests; the two originally CRLF source files keep those endings.
This brings historical source-addressed findings to158; the fresh audit remains
pending, including qualification of the four-file checker candidate above. No
behavior build/test was repeated for comments.
Licensing status reconciliation92f04bd1 corrects Media's current
`0BSD AND MIT AND BSD-3-Clause` expression, marks the historical shell/chrome and
PS2 gaps superseded by their later scoped work, and credits the accepted October27
Windows and October28 BMT Windows/Linux source attachments. Final current outputs,
exact notices/source bindings and the movable delivery layout remain open. The
approved Win2D package and retained ImageSharp pin are unchanged; no new dependency,
package, distribution or runtime operation is claimed. Existing receipt history and
both unrelated CRLF endings in dependency-licenses.md are preserved.
The final production documentation continuation adds36matched findings in13files:28member
XML blocks and8structured local comments covering Blender preparation/skin lanes,
quaternion spline controls, job-handle cleanup, native presentation and copied table
target identity. Working patches4ec636f3/ef0e9e95/71a9b3de and HEAD-only index
patchesb51d7e7f/b31a4d0d/c23c5cf0 preserve exact noncomment bytes, source line
endings and unrelated formatter changes. All13raw and index postimages match their
manifests. Historical source-addressed findings now194, covering every production
finding in the retained918-finding audit; test/gallery documentation, the fresh
audit and structured-local checker qualification remain open. No behavior build or
test was repeated for these comments.
The first bounded test-documentation continuation adds215matched findings in21
tracked files:84map-tile ownership/streaming,31PCM/decoder fixtures and100native
scene input/preparation/draw/capture. Working patchesd85fb248/6c5cdce0/26542f92
and HEAD-only index patchescb7406e1/e0cccf52/a47e8aac preserve all noncomment
bytes, existing line endings and formatter differences. The214blocks comprise
210member XML summaries and4structured local comments; one property summary
covers both explicit accessor findings. Every raw/index postimage matches its
manifest. Together with194production findings,409of the retained918findings are
now source-addressed. This is not a fresh audit or runtime acceptance. Three
preexisting untracked Xbox fixture files and their7findings remain untouched;
they are deferred to source reconciliation, not removed from the requirement.
The DevTools README explanation of the local-function documentation exception
is committed with the four-file checker/analysis repair after the66case qualification. No behavior tests were repeated
for documentation alone.
The next test-documentation batch adds166retained findings in20tracked files:
90native ownership/admission,63image/stream fixtures and13thumbnail lifetime/PNG
helper findings. The343added comment lines comprise151member XML and11structured
local summaries. Working patches5719a012/a7fdeb4f/9ff3f436 and HEAD-only index
patchesfceced18/1fbde922/c27390e6 preserve exact raw/index postimages, all noncomment
bytes, original line endings and unrelated formatter work. Historical source-addressed
count is575/918 (194production,381tests); fresh full audit remains pending. No behavior
build or tests are repeated for these comments. The concurrent DevTools batch qualifies
the independent analyzer behavior repair, not these unchanged test implementations.
The final tracked documentation batch adds335retained findings in83files:247test
findings (Core93, Media/Direct3D61, Blender68, DevTools25) and88gallery findings.
The four catalog-provider findings were mapped to the actual renamed tracked file;
no requirement was discarded because its recorded path moved. Five reviewed working/
HEAD patch pairs (51099316,ef2cc3c1,95395b36,823582c3,a2865a1d) plus three
clean-before root files preserve exact code bytes and formatter work. Historical
source-addressed count is910/918. One preexisting TableLocalizationProbe.Observe
structured local comment needs recognition by the corrected checker; seven findings
in three untracked Xbox fixtures remain for preservation reconciliation. Run one
consolidated fresh Shared inventory after this batch; no comment-only rebuild.
The remaining Xbox helper extraction is now preserved in four exact paths. The
HEAD patch removes only three trailing types from XboxImaAdpcmFixtures.cs and
adds their existing extracted files; working Fixtures and its unrelated formatting
remain byte-exact. Three missing original0BSD headers and six summaries cover the
seven retained findings. The two inherited Read qualification changes are equivalent
on these sealed classes with no Read override; no behavior rewrite occurred.
Manifest0fc346f6 and working/index patches3ff59693/b0c36f26 bind all pre/postimages.
All918historical findings now have a source disposition (917newly documented, one
preexisting local summary); this is not a fresh zero-finding audit or M6closure.
The BMT19method additions above include source-cost/ownership review only: formal
callable IDs, measured performance and complete semantic-inventory acceptance remain
open. No new allocation/refactoring work or fabricated ledger approvals were added.

**M6 callable ownership/cost pass (October29):** Three new existing-schema review
fragments under reviews/ cover41authored bodies/62project-qualified IDs across10
unchanged source files: native capture/camera/world retirement (26IDs), thumbnail
content/session registry/cache-limit contracts (23IDs), and four source/media lease
wrappers (13IDs). All IDs/declaration hashes were copied from inventory33a442b0;
all10current raw file hashes match and no exact existing review was duplicated.
Root independently read the source and reviewed the bounds, correcting the native
retirement cost to count entries after proof. Costs include snapshots/high-water
collection capacity, callbacks, waits, retries, file deletion and retained graphs.
No source, tests, compiler settings or frozen rendering inputs changed. This is
manual source review with exact identity/schema checks, not a fresh inventory,
measured performance pass or successful whole-scope ReviewChecks result. Historical
ledgers remain untouched; the existing consolidation workflow will include these
fragments in the next scheduled quality batch.

**Current M6 partial-type batch:** SourceAnalyzer now recognizes the exact WinRT
generator attribute on another declaration of the same type; a regression preserves
ordinary authored-partial rejection. WorldViewerProbeWindow's unnecessary authored
split moved into WorldViewerProbeCatalogThumbnails using the existing helper pattern.
Independent source review confirms all11check IDs/order, live entry counts, deadlines,
provider factories and retirement behavior are preserved. Exactly4current files and
one replaced filename are qualified. Session47227 completed one Full DevTools.Tests
build (214 warnings/0 errors),6AnalysisTests cases and one Full ControlGallery build
(16647 warnings/0 errors). All children retired and the test lease was released.
The result is TestOutput/deadline-platform-20261024/partial-findings-20261029/result.json,
SHA256 960084c76e1a0741e0c6e382efa4568d705c185ae7da7de524df7a8c24c26fb4.
Final review found no correctness blocker; two new CA1861 advisories concern expected
arrays in the one-shot regression. Six helper diagnostics follow unchanged expressions
from the former partial. This is not zero-warning or whole-M6 acceptance. Actual window-probe
acceptance waits for a desktop window; a new whole-source inventory is deferred to
the next integrated quality checkpoint. The three prior partial findings are repaired
and focused-test/build qualified, but have not been re-inventoried across all sources.
M6 retains918XML findings and29380review rows requiring work at the prior checkpoint;
consumer coverage also remains open. No GUI/WSL/settings change. Milestones remain1/6;
November1 is not credible and November14 is threatened, with scope/deadline unchanged.

**Completed October28 deliverables:**

- Settings/cache: canonical Shared8233e511 and BMT4a1bfc90e integrate the policy;
  AWEc37d4e77/pin1776b376, NMT7a3d76eb/pin3aa8ca99 and OTVb9d33898/pinb9b337b7
  adopt it through deliberate stable backports. Shared197Core and all8process cases
  pass, including the actual512MiB default (112stores,16refusals,fresh-reader audit:112 entries).
  BMT262combined cases and affected locked Windows builds pass. Settings/cache GUI
  acceptance remains open. Removed166 disposable cache payloads/469789152bytes;
  metadata and acceptance evidence remain. Consumer committed-result b614d1b9 and
  full-process result1068497e are in settings-source-pixel-tests under the October24
  deadline-platform evidence directory.
- Palette/HAZE: BMTc5ccfcdfc/pin31faa56d and canonical Shared24c22331 pass353Shared
  and200BMT cases, including18GPU/shader and8original native cases. Affected builds
  pass. Inspected original authored-start Azra removes bright triangular wall patches;
  281placements/33models, none missing. BMT resultbb295e6c and imageebe70428 retain
  their scope. Original-game pixels, saved exports and SA-1 paired native memory remain open.
- Land/water: BMT4a1bfc90e qualifies paired Oblivion culling/water admission.
  BMT91d5763e5 adds opt-in native CELL water through44cases, affected builds,
  three original Anvil terrain controls and original FNV Lake Mead with181placed draws.
  Inspected captures use fixed-clock orthographic hardware depth; Anvil framing differs
  when water expands bounds. Perspective/night, reflection, all transparent partitions
  and GUI acceptance remain open. Source/input/committed resultcac53647 and Lake Mead
  resultcbd7b298 are retained in loop-continuation-candidate/native-cli-cell-water-r1.
  BMTf64a7976c closes only the two water-helper documentation/cost contracts.
- Platform: October28 d9fe6727b/pin7cd2f98c retains Full Windows build/publication,
  same-source Full Linux host publication, actual Linux source build and published CLI.
  Isolated source compile432.02s, peakRSS1545600KiB, existing2GiB guest/settings preserved.
  Later feature changes require affected final platform qualification; Linux Full quality
  remains separate. No repeat of the earlier failed Linux approaches is planned.

**Completed actor checkpoint:** BMT9b33bb900 enables original Skyrim sheathed
physical weapon types3-6; BMT844cb9ba5 fixes unused skin-map requirements without
changing shader equations. Both preserve Shareda4fabf5b and the two unrelated BMT files.
Weapon65synthetic+14original cases and skin21synthetic+2original cases pass. Affected
portable/Windows Fast builds pass (Windows51warnings,0errors); Full analysis is not
cleared by this. R1/R2 new-test assumptions were repaired to use actual shader flags
and actor extraction with preserved dismember partitions. R3 successful test compilation
was reused after accepting peer README/CLAUDE-only e4266a31d; no redundant compile.

Actual native captures now cover VerenDuleri with a mace, Galmar with a battleaxe,
Calder with an axe/shield and Felldir with a greatsword. Calder/Felldir no longer refuse
their original scar materials. Root inspected both new complete actors and Calder's
right-facing512px portrait cropped from the complete composition; scars/hair/armor
remain, no eye-pose control claimed. These are source initial-pose stills, not gameplay
or animated GLB/Blender acceptance. GUI/gallery/cache and broader actor profiles remain open.
All owned build/test/capture children retired and serial leases released.

Evidence remains in loop-continuation-candidate/skyrim-physical-weapons-r1:
original weapon result plus scar-correction-r4/qualification-result.json SHA88045ace;
committed-result.json SHA45a8a17a0996c370fd8a0b1ba68bffd43595872e3bf658a58c7eed289de7282e
binds exact frozen inputs/products to both commits and three new captures; the two
earlier actor images remain in the parent bodies directory.
About two hours between the first weapon build and captures were usage interruption,
not active investigation. Only the two previously failing actors and one portrait were
rerendered after the correction; prior successful captures and79tests were retained.

**Completed bow/clothing checkpoint:** BMTe924967ae commits the source-qualified
private seven-bone bow rig and per-geometry original Skyrim clothing swaps, retaining
Shareda4fabf5b and both unrelated files. The initial complete Faendal failure exposed
ARMA0006C1D4 alternate textures; that failed result remains preserved. The correction
keeps native geometry ordering, full texture replacement, skin precedence, wire-zero
and built-in hide semantics, and preserves the bow while actor clips are replaced.

R3 portableFast31warnings/0errors and WindowsFast51/0 pass. Combined distinct accepted
coverage is449synthetic+16original cases:301+15retained without rerun,148+1fresh.
Both actual native CLI Faendal images were inspected:1024px body322907bytes and512px
right-facing portrait251503bytes. The green outfit and sheathed bow appear intact.
These are static initial-pose images; gaze, gameplay, GUI/cache and independently
qualified animated exports remain open. All owned heavy children retired/leases released.
Evidence: loop-continuation-candidate/skyrim-private-bow-r1/committed-result.json
SHA6e164d944e96b5a1a3c9e020cababd8a5028484b8f734fbaab8b9dd40d75f1c4.

**Ammunition scope:** the accepted batch implements original unchanged base inventory
with a selected bow, authored QUIVER mounting, model-root reset, MODS-before-count
visibility, texture provenance and no-weapon/head-only behavior. Generated or live
inventory, crossbows, broader actor profiles and gameplay are still open. Cached
FO3/FNV/Skyrim/Oblivion exploration height now follows the drawn triangle; other-game
and uncached fallbacks are preserved. Native walk/focus interaction, collision
heightfield and SA3 query-band qualification remain separate.

**Other retained gaps:** Daggerfall G1 is1pass/3fail (Wayrest5.412s/754.7MiB,
Daggerfall5.440s/799.3MiB, Scourg1.998s/296.9MiB against1s/512MiB). No justified small fix
closed these; no unchanged rerun. Reporter GLB/Blender bound0.520808mm exceeds0.500mm.
Shell/application journeys, broader rendering/actor strata, M5 and M6 remain open in the
finite rows above. Prior PSP815afdca7, BoSad9256013 and companionreuseabaa79b1f retain scope.

**Review delivery:** update20 is published. Faendal intake20261029-skyrim-bow-quiver is READY (SHAfd7ffad09c1d279cb8d4c73a741ddd1577377d2360f62ffd0fd460a8ab416569) after the existing intake check, with the two current equipped-actor pictures. The old unapplied bow/clothing batch was demoted to its preserved draft; the same still-unpublished card ID is used, so no duplicate question or cleared feedback is introduced. Publication remains Bethesda-owned. Shadowkey lighting intake2294e712/update21
and native-water images on the existing water card remain pending. Preserve existing
questions/feedback and authoritative images. New actor intake20261028-skyrim-physical-weapons is READY after the existing intake check;
batch SHAd4cd7f63a7c31bee369f43ed75d97a4b5dbc17f3f5c68006c25b1f6a7cedafce. It contains three actual images, adds a new
weapon/scar question and preserves completed portrait questions and prior feedback. Bethesda e4266a31d now documents
settings, palette/HAZE, culling and water; no runtime source changed in that catch-up.

### Historical October 28 continuations

Shared matrix admission is committed canonical72fe8836 and narrow consumer3b24ea78.
35matrix/lowering plus5actual saved-sky/import checks pass:30unchanged initial passes
and10corrected-fixture passes; zero skips. The saved GLB does not take the suspected
sky-refusal route; no production sky change was made, and the declared static-sky
degradation remains. Existing geometry bounds and independent validator tolerance
are unchanged. BSD notice matches actual build output. Canonical inherited formatting
is preserved by functional-only staging. No GUI, WSL or settings changes.

The initial r5 frozen-source Windows batch ended at00:14CDT: locked restore passed,
then the Full portable/Tests graph hit its1560second outer deadline. No compiler
error or managed OOM was recorded. Dependencies took about362seconds; main
compilation had about1199seconds and Tests never began. The process tree is gone.
Recent Arena sky/roof builds used **Fast**, not Full; their successful timings do
not qualify a cold Full analysis run. The failed receipt/logs remain unchanged.

The independently reviewed Windows continuation **exec81742** finished accepted,
same frozen BMT
**d9fe6727b / Shared7cd2f98c**, same existing source tree and completed dependency
outputs, Full analyzers/6GiB heap/one node/two CPUs/4GiB commit headroom unchanged.
Both portable and Windows-publish outer limits are45minutes. C1 validates the prior
successful locked restore/assets and writes distinct logs/results. Preflight passed.
The current canonical **481943e9a** is separately guarded: its12-path delta from
frozen source is review tooling only. No source commit is relabeled. All127dirty
files are protected, including125new candidates explicitly excluded from this
platform checkpoint. The frozen platform batch released at10:12CDT; its source identity stays historical. The later combined feature batch now owns the SDK window.
Portable/Tests Full compilation passed in27m32.40s with14117warning occurrences
and0errors. All140selected Arena cases passed,0failed/0skipped,55.715seconds.
The Full Windows publication passed in1706.71seconds; published help, actor/world
command help, exact DialogueViews output, shader/native/notice identities and
all preservation guards passed. The executable is131698958bytes,
SHA516c766773071582c9b2abb64fd4eaa97a336e00a7348c2aaf9e5e49b95b0e09.
Result bmt-windows-r5-c1-result.json accepted at09:35CDT. Linux host **exec17930**
finished accepted at09:51CDT: locked restore5.538s and Full publication937.913s.
The Linux executable is31206717bytes,
SHA0fe9fed9e9339c155d3a6df6536d80a5be4c77c10e28e9f8bf370e16db4d6e27.
The first guest attempt passed source/locked-restore/assets checks, then failed
after26.95s of dependency compilation: SharpGLTF embeds source and CS2045 refuses
DebugType=None. This was not an observed memory failure; the main compiler never
ran. Its failed receipt/logs remain, and owned Ubuntu retired09:53/settings unchanged.
Reviewed C2 **exec92428** accepted at10:12:16CDT. It reused the exact restored
graph without recopy/restore, retained portable dependency PDBs, and kept the
reduced main compile unchanged. Dependencies passed48.8s; isolated application
compilation passed432.02s with4525sources and all generators/resources/references.
Measured peakRSS1545600KiB. Incremental finish, fresh assets, source-built help,
matching published CLI/runtime and final source guards all passed. The owned
Ubuntu guest retired and .wslconfig stayed byte-identical. C1 failure is preserved.
This closes this source-specific Windows/Linux publication and CLI checkpoint;
GUI/layout, full Linux diagnostics and complete application/M6 acceptance remain open. Warnings do not
close quality debt, and none of the125new feature paths was part of this build.
Commands, all sequential and only after the previous accepted result:

- Accepted Windows: `TestOutput/deadline-platform-20261024/m2-bmt-platform-20261027-r5/windows-c1.ps1 -ExpectedInputSha256 96fc6a290e43bcf2deed76d6deb4f510a9f7f97ca4e713bd05ed8db537e8e6db -Execute` (do not rerun).
- Accepted Linux host exec17930 (do not rerun): same folder, `linux-host-c1.ps1 -ExpectedInputSha256 e98e71ba4a27e18a3f42c25e1445c7ced4288ea4db2810faf84560e8354beb19 -Execute`.
- Failed guest C1 preserved; accepted C2, do not rerun: `linux-guest-c2.ps1 -ExpectedInputSha256 ad72dfd52c4ff4fce00dc7ac3a752e0f9205e76f3dc24e9f0023019694408b84 -Execute`.

The text-only native-image attachment now binds accepted Windows/host C1 and
explicit guest C2, retaining the failed C1 guest receipt separately.
Result bmt-native-source-attachments-c2-result.json is accepted; two new
IMAGE-NATIVE-SOURCE.md sidecars and an additive inventory entry preserve21existing
materials and historical binding bytes. Existing references: `magick-relink-inputs/inventory-provenance.json` and
`recipient-notice-attachments-20261027-result.json` under deadline-platform.
Preserve the earlier bindings; add these exact source/pin/results and one
IMAGE-NATIVE-SOURCE.md per new publication, with working relative material links.
The C1 Linux results do not record the native sidecar hash: hash the retained
host-side Magick.Native-Q16-x64.dll.so passively against existing linux-x64 stock
identity698904771e316fb34b2991c0055189088e773e143934f4385bd29eef1bb06d90.
No SDK/WSL rerun or binary/media copy is needed. This local attachment does not
close the separate recipient-terms or portable external-delivery obligations.

The feature batch is committed at **4df59954c99fb7425ec1ad2a7fb98f24d9ecebe4**, with source-scoped builds/tests and six native CLI stills accepted (the four test corrections and capture limits are detailed below): Battlespire sky/background-water41paths, Daggerfall arrival
wilderness65paths, FNV explicit selected-INI speech head settings19paths. Package
base checks and independent source reviews passed; no overlaps with one another
or the original two dirty files, which remain byte-identical. Battlespire geometry
haze/underwater relighting and Daggerfall streaming are not implemented by these
packages. Run one combined portable/Windows batch after frozen qualification:
affected world/terrain/speech classes, original world tests, selected CLI captures,
and one existing Battlespire fill benchmark. Preserve the FNV original-default and
unequal3/5/7 cases; GUI selection/replacement/shutdown remains open.

October28 09:34CDT review follow-through: published combined update15 matches all
116 source items and123 owner events, preserving each answer and its card mapping.
Tranquility placed geometry, Daggerfall point sampling and Apocalypse pickup-bank
questions are already archived with their approvals. The two-card intake batch
`TestOutput/owner-review-intake/20261028-feedback-followthrough/batch.json` is ready
for Bethesda publication, SHA423bb61f4fffe4e0ec4cc2104b154efbf5491e0bbb9ba79959b07de965718375.
It explains the traced causes and explicitly keeps both prepared corrections
untested. No published question, old feedback or review server changed.
Shadowkey elevated-camera/pink-tree feedback is sent
to Bethesda's active work; Foundation retains Tranquility image-space and Lydia
loop replies. Tranquility image-space feedback is now explained by a bounded
original-record read (about46KiB): WRLD000244A7 -> TranquilityClimate0002BF98 ->
sole100% weather TranquilityClear0002BF97 -> all four time-band IMAD references
TranquilityLaneISFX00054E22. Its non-animatable saturation multiplier0/addend0.05
produces5% saturation under the existing evaluator. The posted CLI uses center-cell
baseIMGS only and omits that weather effect; GUIautomatic already applies it.
Camera height is not the selection coordinate and the grade covers the whole
image. No quest-script effect or arbitrary grayscale is needed to explain this
chain. The five-path correction reusing existing automatic-weather selection is now
applied; no fresh render or acceptance yet.
New publishing uses the committed481943e9a intake contract; keep8768
and original feedback/media until import and late-feedback drain are verified.
The existing decision-f76-measured-run-20261027 card records owner approval for
one14GiB measured run, admitted at18GiB commit headroom and1GiB physical. It is
ACCEPTED: exec30155 ended0 at10:58:36CDT, all4/4 cases pass in81.47seconds on the frozen d9fe6727b C1 test executable. Peak job private7057973248bytes, sampled resident7716495360bytes; minimum physical298364928bytes, commit23659712512bytes. Source preservation/process retirement pass. Input0705f754660512914da7a4f73b804f3ad2af5005abead1a1f3cf393ca5d1aa38, approved14GiBheap/18GiBcommit+1GiBphysical admission/16GiBprivate ceiling; one attempt used, no settings changes. Memory reduction proposals remain open. The current Battlespire synthetic fill benchmark also passes1/1:1080p row17.0ms/pixel30.1ms against33,4K52.7/87.3against130; process retired. Next feature batch is PSP zone export35 plus Daggerfall topviews24, with one merged resource file, before one coherent build/test qualification.
Lydia12 then Tranquility5 patches applied at10:13CDT atop the125 integrated paths:
140distinct feature files,2095unique resource keys, no overlapping resource keys.
The candidate README records one50-class focused selection (619expected cases,
actual discovery remains authoritative), separate GPU/performance checks and
existing capture commands. C1/C2 released first. Combined feature **exec75559** ended with portable/Tests Fast build passed378.51s and615/619 CPUcases passed,4failed,0skipped. Windows did not run. The four failures were fixture omissions/expectations and obsolete PSP sky-summary prose; production was unchanged. Corrected only those four test files. R2 exec3948 is ACCEPTED: Tests-only rebuild128.41s,20/20 affected cases in15.083s,599 unaffected R1 passes retained, first Windows Fast build465.66s45warnings/0errors. DLL05d12545e8fc0e911a9f4610e8dc716514a39f048c95073dcafd280c0c766566 matches obj/bin. Result e4dba7e5fd6ab084eda03df58a34a572cc0620e05bef8acba381d66029ca3156; R1 failures retained. Six-PNG native CLI batch exec23293 finished all six render children exit0 (43.50/16.78/12.15/8.77/8.23/8.94seconds). Initial readback failed because system Python lacks Pillow; checks-only continuation using the bundled runtime passed all six without recreating images, with source/product/before-image guards intact. Root viewed all six: Lydia continues to9.15625s, Tranquility has weather saturation0.05, Holham shows winter terrain/city/sky, and Battlespire L5 shows its sky/water. actor-classic-six-r2-readback-c1.json is the accepted supplement; original failure remains. No GUI/continuous-animation/export or full-game parity claim. Exactly140paths committed4df59954c; only original2dirty files remain. Empty TSV trailing columns were preserved as fixture data. All140 featurepaths (including the existing PSP test path) and two owner files remain guarded.
Input754a24cce40ea663c3c77fba164e1f5ddde0db11593f480ccd0d5270cac78e6e
binds140featurepaths and the two unchanged owner files. All source/pin changes and
peer SDK work wait for this coherent batch; GUI and native captures remain separate.
Owner feedback04936f61 identifies a real Lydia Loop seam: current
BethesdaViewerRenderSession12.Update (lines572-576) callsSelectNeutralPosePlayback
at the7.133333second event boundary, resets time/evaluator, and blends nothing.
The authored MT_Idle lasts9.133333seconds and the shield8.966666. Retained original
TESV evidence says PickNewIdle asks AI, not a graph reset; post-event selection and
transition blending are not qualified. Existing two-wrap control checks at52285f1d
prove controls only, not seamless motion. Next actor correction must preserve leaf
clocks across the event boundary under a qualified continuation policy, then check
poses across actual leaf wraps and replace the video; no arbitrary crossfade claim.
The new static proof finds no PickNewIdle match among303selected transitions,
disabled special-event slots, no selected listeners and a no-op clip event handler.
The external handler only sets AI request flags. A source-only candidate therefore
admits the exact original trigger under frozen actor inputs while preserving
independent leaf clocks; later AI selection and crossfade remain unqualified.
It also keeps pause/resume beyond the display horizon from rewinding the clock.
The12-path candidate is complete at
bmt-skyrim-initial-pose-20261026/loop-continuation-candidate under the existing
deadline-platform evidence folder; patch SHA256
c1a3ddb524852f46a404aad0dca3ca655f39e68ce1882e7b7647bed2d3a6c92d.
Independent review caught and repaired an edited-parent exemption gap; all active
selected state machines are now checked after traversal. Capture stop-clock
initialization was also corrected. Root reviewed the candidate and source proof;
patch applicability passes, but compile/tests/capture/visual acceptance remain open.
Applied its hunks alongside the five-path Tranquility candidate, preserving the
existing FNV resources and2095unique keys. Existing targeted classes and original
source cases are included in the one combined feature batch.
Both candidates are applied; selected Lydia/FNV/Tranquility CPUcases passed exec75559. Windows Fast acceptance passed R2; six native CLI stills and checks-only readback are accepted within their named scope. A new20second continuous Lydia video requires a
desktop window; the prepared CLI capture can establish continuation through9.15625s
without claiming visual seam acceptance or full AI behavior.


NMT M2 Windows/Linux checkpoint at94436573/Shared537a4edf is accepted for the recorded platform scope. Full Windows publication919.12s, Windows CLI72operations/localized help and2original image conversions pass. Full Linux host publication328.84s passes; actual Linux source build129.68s reports55existing warnings/0errors, and published CLI runtime/error behavior plus2original conversions/pixel expectations pass. Same committed source manifest33912fbf;215 inherited dirty entries preserved. The scheduled guest completed22:50CDT, retired its owned Ubuntu instance and preserved existing2GiB settings. Results: nmt-windows-checks-r3-result.json, nmt-linux-host-checks-r3-result.json, nmt-linux-guest-r3-result.json under TestOutput/deadline-platform-20261024/m2-nmt-platform-20261027-r3. Checks-only corrections retained the original failures: Windows CRLF/LF notice expectations and one Windows-only notice erroneously required on Linux; no rebuild or binary replacement. This closes NMT's named platform checkpoint, not all application/shell/M2 criteria.

NMT v3 native-model adoption is committed atafedc6d5caf1bba0e0fb887c07f99eb442d23ca3 (13owned files, exact Shared537a4edf). Full portable/Tests829.60s12991warnings/0errors and Windows754.98s4592warnings/0errors pass;217focused cases pass0failures/skips, including the original Apocalypse pickup bank and all29v3 cases. Deployed Windows DLL/PDB match. Original items.psx now follows model routing with6authored objects/148triangles/8images; explicit level signals and renderer capability refusals remain authoritative. Actual windowless native capture, six-node integer inspection,256px thumbnail, fresh-owner persistent cache reuse, source-replacement refusal and normal retirement pass; actual mesh-render CLI exits0 in2.51s with original source unchanged. Root inspected preview/thumbnail/CLI images. CLI retains existing tight orthographic PNG cropping; the gallery/preview uses padded square framing. All206unrelated inherited files/2absences remain unchanged. WinUI/source reviews found no blocker. The only probe correction was a missing using directive before its first runtime, not a product failure; the original failed compiler log remains. Evidence: NMT TestOutput/nmt-psx-v3-adoption-20261027/integration-result.json and original-items-probe/results-r1/receipt.json. No GUI pointer/occlusion ordering, original-console pixel parity, animation or map-composition claim follows. Existing unsupported profiles retain compatibility. Review card sample-nmt-apocalypse-psx-pickup-bank-20261027 is live on localhost8768 (server54376). Existing115card bodies and266aliases remain unchanged; all40020feedback bytes and session continuity were preserved. The five new served image/receipt hashes pass; no source media was copied.

The owner confirms WSL is the only Linux environment. Changed compiler-feasibility trial m2-linux-bmt-20261027-r4 is ACCEPTED for retained540a5109/pin389f3e4c only; exec96525 ended0 at23:30:54CDT. All4505sources and required generators/resources/references were retained; source and5055ordered-argument guards passed. Isolated compilation ran23:22:54-23:30:36CDT, followed by finish/assets/source-built CLI help and final guards, all passed. Nullable-warning/XML/PDB output was omitted only for this constrained execution; Full quality remains required separately. The existing2GiB guest used1.75GiB heap; its owned Ubuntu instance was retired and configuration bytes preserved. Receipt: TestOutput/linux-acceptance/deadline-bmt-linux-20261027-r4/bmt-isolated-host-result.json. Historical r5 launch, now failed at the portable timeout (October28 00:14CDT), was exec35621: m2-bmt-platform-20261027-r5/windows.ps1 -ExpectedInputSha256 3d4bce552bd216220ca9e27d52c9b03fefb9904942a0322be60fe136a5e1396a -Execute. It binds BMTd9fe6727b/pin7cd2f98c (reviewed docs-only advance from e6d9c2f4a), one committed source archive acce0a12/source manifest7b619c03, and preserves both inherited files. Source/preparation guards passed. Sequence: one Full portable/Tests build and17Arena classes, one Full Windows publication/publishedCLI check; Linux host publication and current-source WSL validation follow only after the preceding workload retires. Guest preparation explicitly builds the fresh dependency graph before isolated main compilation; historical DLLs are not reused. No further SDK/GPU/WSL overlap or GUI action. NMT public native-profile documentation is separately committed at2f204bc9; archive-member native CLI support remains a gap without a qualified original positive member and no source changes were made for it.

Historical preparation, superseded by the integrated19-path candidate above:
Foundation prepared row18 selected-configuration head movement as a source-only
candidate under TestOutput/deadline-platform-20261024/bmt-fnv-head-settings-20261027.
The independent FNV PC1.4 witness proves separate Audio pitch/roll/yaw settings
before queue interpolation (unequal3/5/7 discriminates mapping); the original
Fallout_default.ini supplies2/2/2. Existing playback always uses those defaults.
The frozen r5 source excludes it. Reuse the existing preparation/native CLI
and preserve exact game/BPTD/head admission; do not treat a CLI-only partial binding
or uncompiled candidate as whole actor acceptance. Decision checkpoint: four active
working hours from October27 23:55CDT; continue independent qualification meanwhile.

The bounded NMT archive-native search found original THPS2 PSX/Dreamcast
EQUIPSEL.PRE barrel/truck members, but both declarev4 outside the nativev3/v6
profile. No extraction, new admission or source change was made; this is a negative
for those examined inputs, not proof that every original archive lacks a witness.
After accepted NMT Windows/Linux checks, its redundant349214720-byte transport
source.tar was removed. All9982archive members matched the retained accepted source
manifest before removal; retained trees, published binaries, samples and receipts
remain. Receipt: m2-nmt-platform-20261027-r3/transport-cleanup.json.

Quality lane checkpoint BMT e6d9c2f4a contains exactly11paths: six sky source documentation/signedness corrections, four unchanged record extractions, and eight source-cost dispositions in the existing exterior-sky format document. Root reviewed the valid unsigned key ranges; passive declaration/XML/diff checks pass and both inherited dirty files remain unchanged. Compiler and existing sky regressions are pending the next combined BMT batch, not closed by the source review. No new algorithm, capture, or benchmark claim.

The owner's Arena roof question was tested in the original Steam ACD.EXE under
DOSBox 0.74, using their new outdoor `ChatGPT` save. Camera heights 450/600 and a
nearby height430 view expose unrelated texture fragments on the Guild's roof;
fog accounts for much of the blank ground, and the close roof remained noisy
after the clock naturally cleared fog. Native CD06=0 wraps the cap texture index
and rejects its EMS mapping, so the former "unfilled slot" wording was too strong.
The owner-approved solid black presentation is committed at BMTd13db12b8. It
retains cap geometry and separates it from authored BOXCAP tops and ceilings, with
unlit opaque black through shared scene, top view, legacy preview and GLB paths.
Portable and Windows builds pass;90focused/retail cases pass with0failures/skips.
Windows555.14s,47existing warnings,0errors; deployed DLL/PDB match. One original
Solitude native CLI render from the earlier camera confirms the changed roofs;
all15owned files are committed and both inherited dirty files remain unchanged.
Independent review found no blocker. Evidence: BMT TestOutput/arena-black-roofs-20261027.
SDK slot returned; next is the prepared NMT M2 platform batch.
The first build failed on two new test Assert.NotNull API uses; the corrected
test-only rebuild passed. Do not claim exact native-game roof texture fidelity.
Corrected live camera ownership is BA64 -> C3D2 each update. Pose/falling step and
all experimental instruction bytes were restored; all77 saved-game/config input
hashes, including ChatGPT, remain unchanged. The process was detached and left
open for the owner. Observations/images: BethesdaMultitool/TestOutput/
arena-exterior-sky-20261026/roof-runtime/. No SDK job or broad GUI batch was run.

The next NMT M2 batch is prepared in TestOutput/deadline-platform-20261024/
nmt-m2-platform-refresh-20261027-r3-prepared.json, bound to NMT94436573 and
Shared537a4edf. It preserves215 inherited dirty entries and requires Windows and
Linux to qualify the same committed producer snapshot; seven dirty production
candidates remain outside that acceptance. Source preparation, Windows publish,
Linux host publish and scheduled Linux execution are separate sequential phases.
One producer archive and host extraction now verify9976 NMT/Shared files plus6
validation helpers. Sealed Windows, LinuxHost and LinuxGuest runners are prepared
in m2-nmt-platform-20261027-r3; Windows is now running as recorded above; Linux/WSL remain unrun. Finish Windows,
then LinuxHost, then explicitly scheduled LinuxGuest after the roof slot returns.
The inherited candidate is six PSX v3 production paths plus29new test cases; VID1
is line-ending-only residue. Existing CLI/thumbnail callers already forward v3's
route. Positive original rigid-model/picking/thumbnail qualification is still
needed before candidate integration; the82-case old receipt covers v6 only.

Arena exterior sky is committed and qualified within its named scope; the Reporter
normalization-residual experiment has reached its decision checkpoint. Next is one
current NMT platform checkpoint using the existing publication/Linux scripts,
without desktop access or an unchanged BMT Linux retry. NMT's audio-conversion
retry implementation is checkpointed with native acceptance pending. NMT's native controller now
publishes one retirement task before callbacks can reenter, observes the presenter's
settled failure once, and allows unfinished input ownership to retry. Independent
source review finds no blocker; six new checks exercise the actual controller,
typed presenter and retained source in the existing native probe. NMT source is
committed at7cca6bb2: locked Windows app (494.70s) and probe (56.45s) compile with
42 warnings each and0 errors; deployed app DLL/PDB match. Receipt: TestOutput/
deadline-platform-20261024/nmt-audio-disposal-20261027/result-r4.json. Native
execution remains unrun and awaits a new GUI window. All215 inherited NMT dirty
entries and exact pin537a4edf0 remain preserved. Three prior build attempts were
command/profile failures, not feature regressions; their failed receipts remain.

The Reporter candidate retains a common normalization-factor residual through the
completed projected quadratic, separately charging component stores and SSE
operations. Core/Blender builds and all16 focused cases pass. One actual reduced
v155 query verified42 curves/3,836 keys and improved the bound from
0.000523029366320023 to0.0005208076164107536 metres, still above0.0005. No full
conversion is warranted. Keep the four-file candidate uncommitted with its exact
owned.diff so the owner's existing refactors remain distinguishable. No tolerance,
work limit, actual Blender transform or prior proof fallback changed. The experiment
has reached its decision checkpoint; move implementation effort to Arena. Results:
TestOutput/deadline-platform-20261024/reporter-factor-residual-20261027/
focused-result-r2.json and factor-residual-query-r3.stdout.log. Earlier invocations
failed only report-option/argument/path preflight; only one model query executed.
The FrameBounds XML storage description needs its small update if this candidate
is adopted. No concrete candidate-specific memory undercharge was found.

The M6 notice source batch is committed at AWE6e1664e, BMTef839b0d3, OTVf26ac61
and NMT94436573. NMT and BMT builds verified their notice-copy declarations. All four retained accepted
Windows publications now have their recipient notice and image-source sidecar,
referencing the single existing magick-relink-inputs companion. All21 materials,
four executables/native extractions and original notices match prior identities;
67 relative links resolve. Existing OTV sidecar and all old manifest content are
preserved; only a dated binding section was added. Receipt: TestOutput/
deadline-platform-20261024/recipient-notice-attachments-20261027-result.json.
This text-only supplement neither qualifies current source/final release nor
supplies the external recipient-agreement mechanism. No binary/package/archive
copy or public distribution occurred. AWE and OTV project copy declarations have source/XML review; their next affected
builds still provide execution validation.

Bethesda's Arena exterior-sky41-path package is applied at ff8f872d4 with its FX-1
capture-test correction and four format documents. One stale weather paragraph is
corrected against confirmed re-17: wilderness entry, not each new chunk. Independent
review and all base-byte checks pass; both inherited dirty files remain preserved.
The portable build passes (6m14s,28warnings/0errors) and all90 focused CPU cases
pass (0fail/0skip), including7original-asset cases. Windows passed in522.01s with
47warnings/0errors; deployed DLL/PDB match. Both original windowless native capture
tests pass (2pass/0fail/0skip), including pitched-camera pixel and near-miss checks.
Committed exactly41paths at **BMTf02aba4fe**, pin7cd2f98c unchanged; both inherited
files remain byte-exact. Retained start-pose and elevated-review images total2.60MiB;
the elevated view avoids the nearby wall obscuring the original spawn. Receipt:
BMT TestOutput/arena-exterior-sky-20261026/qualification/integration-qualification.json.
This accepts the fixed first-day/noon/clear exterior sky, not animated weather or
full scene lighting. SDK slot returned; no desktop input. One new CS0675 at
ArenaSkyRenderer.Describe's key composition is bounded by validated nonnegative
heading/dimensions/shift offset; defer its unsigned-cast cleanup to M6's integration
batch rather than repeating the portable build solely for that diagnostic.
The scoped M6 review also retains four top-level record extractions (ArenaSkyObject,
ArenaSkyStar,ArenaSkyPlacedImage,ArenaSkyImage), missing private-helper/constructor
XML in Loader,Assets,Background,Renderer and Tables, and callable/cost dispositions
for Assets.Read,Tables.Read,Renderer construction/Identity/Fill/Compose,Canvas.Blit
and SampleAxis.IndexOf. Dispose these named obligations in one quality batch; do
not infer closure from compiler visibility or introduce a new benchmark framework.
Use TestOutput/arena-exterior-sky-20261026/qualify.ps1 and qualification/; no prior
terrain results are overwritten. Its StageB/C
schedule now stages the final Blender slice November7, leaving no feature-gate
integration margin; that risk remains explicit. Wilderness and other named staged
packages remain unavailable until individually marked READY. No desktop use after
18:00, Windows settings change or incidental WSL startup is permitted.

Terrain checkerboard correction is committed at **BMT83f5ef45f**, unchanged Shared
pin **7cd2f98c**. All18 READY package paths pass scoped source review, one portable/
Tests build (511.91s,76warnings/0errors), 227 passing focused tests (0fail,1unchanged
opt-in shader test skipped), and Windows build (820.89s,45warnings/0errors). Original
Skyrim grass checks cover23,967 placements, including3,613 discriminating samples.
Five before/after windowless native captures pass: Skyrim and Oblivion isolated
terrain cells, Fallout3 and NewVegas four-cell terrain, and NewVegas world geometry.
Recorded original master hashes, camera arguments, texture hashes and draw counts
match; NV world retains881 placed objects,41mesh keys and3 unresolved model paths.
The Skyrim image is an isolated steep cell with back-face culling and no neighbors;
it does not establish full landscape parity. Root inspected Oblivion, Skyrim and
NV world after-images. See BMT TestOutput/terrain-checkerboard-20261026/qualification/
integration-qualification.json and the existing before/after images. Compiled and
deployed DLL/PDB match. Both inherited BMT files remain byte-exact. GUI acceptance,
SA3 boundary ownership, SA4 stored-normal exception, walk/2D bilinear follow-up and
other named terrain-family gates remain open. No full milestone closes here.

The same Windows batch qualifies **BMTfa5f44a30**, a required-bounds guard in
ShadowkeyNativeCapture that removes observed CS8604 without changing valid captures.
This closes that named diagnostic only. Wilderness remains NOT READY and unapplied;
its source-only reviewers did not qualify its tests or output. The SDK slot is released.

BMT **540a5109 / Shared389f3e4c** adopts the single waveform seek bar. Canonical
Shared **afd1f5d0** and the identical stable backport change only the two existing
controls and native dialogue probe. All33 probe checks pass, including pending,
empty, failed and detached fallback, recovery, remount, disposal and retained
consumer-hidden controls. Windows build passes293.24s,44warnings/0errors; deployed
BMT DLL SHAa446e401 and Shared WinUI SHAcb629d50 match compiled outputs.

Actual original Skyrim Addvar GUI PID52268 accepts native fallback before media
duration is ready, then one centered waveform seek control without a duplicate
lower seek bar. Paused20% seek displays0:01/0:05 and updates mouth pose; Stop resets
to0. Normal shutdown exits0 at17:34:45CDT. The existing waveform-single-seek-20261027
folder holds qualification.json and one current screenshot. The short clip ended
before a mid-clip Pause could be established; listening and full layout remain open.
AWE/NMT/OTV adopt the identical control backports at app commits fd21080 / f9956a5f /
a700533, pinned respectively to e52d0ed84 / 537a4edf0 / 3c3b6ad776. One locked Fast
Windows batch passes all three builds (279.86s/101warnings,392.90s/95warnings,
234.10s/74warnings;0errors), with app and deployed Shared WinUI DLL/PDB equality.
The controls match the accepted BMT source; new consumer GUI acceptance remains open.
The existing215NMT dirty entries and4OTV dirty entries retain their exact hashes,
including preserved deletions; AWE is clean. See waveform-single-seek-20261027/
qualify-consumers.result.json and consumer-pin-checkpoints.json. No portable test
rerun or new GUI launch was needed for this WinUI-only adoption.
The inherited Shared SetPlayer formatting and both inherited BMT paths are preserved.

The preceding original Skyrim speech batch is committed at **b4cbe9e20**, with
XML-only follow-up **f6fa349a7**. All192 focused cases pass, portable/Tests and
Windows builds pass, and original Addvar CLI capture plus Boone regression exit0.
The actual GUI accepted authored response routing, matched FUZ, full actor, playback,
paused seek, Stop, Reload retirement and shutdown. The compact original receipt is
BMT TestOutput/skyrim-speech-head-tracks-20261027/parity-qualification.json; it retains
its exact earlier binaries/pin. Listening, selected INI/head-bone behavior and SSE
remain open.

GUI is closed after the October27 18:00CDT cutoff. The Linux r3 batch was explicitly
cancelled at17:52 after the guest stopped answering diagnostics (WSAETIMEDOUT).
The owned Ubuntu guest and its controllers retired; the original Windows/WSL settings
hash remains unchanged. Snapshot540a5109/pin389f3e4c, manifest92668c8d, preparation
and locked restore remain valid, but source compilation is unqualified. Exit137 after
termination does not establish a compiler OOM. The compact operator-result.json in
TestOutput/deadline-platform-20261024/m2-linux-bmt-20261027-r3 records the failure.
The independently reviewed one-off isolated-compiler continuation is now explicitly
scheduled after all Windows workloads retired. It reuses the retained historical
540a5109 source, dependencies and generators after MSBuild exits; no new source
transport or restore. The host requires Ubuntu initially stopped, then owns only
that guest and must retire it after the bounded attempt. Existing settings remain
unchanged. Source verification and argument preparation pass; the isolated compiler
started18:35:56CDT with5057arguments/4505source files and retained generators. This
experiment cannot qualify the newer PSP source or Full publication.
At18:53:49CDT the operator cancelled this attempt after another20-second guest
diagnostic timeout. Its owned Ubuntu guest and all controllers retired by18:53:54;
configuration SHA remains unchanged. Source compilation/help remain unqualified.
The existing result records accepted=false; do not retry this same2GiB approach
or infer a compiler OOM from operator termination. Continue feature qualification.
Full analysis, publication and published-binary qualification remain open.
After retirement, the redundant host source archive and compiler-argument JSON
were removed with exact path/hash checks, freeing about260MiB. Source manifest,
compiler response file, compact failure records and retained guest tree remain;
transport-cleanup.json records the removed files. No settings were changed.

The distinct22-file PSP persistent-lists follow-up is committed as BMT4368deefc,
with Shared389f3e4c unchanged; both inherited BMT files retain their hashes.
Its portable/Tests build passes286.94s,76warnings/0errors; all226 focused cases pass
with0skipped, including original packs and disc images. Windows passes589.03s,
47warnings/0errors; bin/obj match DLLf64f47a6. The original CharTestSix same-camera
native after-image visibly textures the three previously white armor sets. Both
captures retain identical source hashes, camera, request, document and appearance;
after PID46220 exits0 at18:17:17CDT. See BMT TestOutput/psp-persistent-lists-20261026/
integration-qualification.json and its two captures. Bethesda may land its text-only
package follow-up against4368deefc. This source is outside the immutable Linux
archive; never credit that archive's results to the new PSP source. The earlier
27-file PSP package68ef4e2c2 and Daggerfall sky c3c41a467 are already integrated;
do not repeat them. PSP map/model thumbnails remain a separate open requirement:
the prior accepted checkpoint has no PSP tile producer or disk-cache recipe. Catalog-backed
map tiles must cover directory and disc inputs; bind-pose geometry is not an idle actor
portrait. PSP catalog map tiles are implemented at **BMTc837ea76e**, exact Shared
pin **7cd2f98c**; canonical Shared **cce8e1e7** preserves both owner World property
refactors while integrating the same nine feature paths. The frozen22-file package
(manifest3a4eca99) supplies an optional provider, awaitable/retryable retirement,
same-read dependency identity and existing native producer/cache. All17 new identity
cases and13 original disc cases pass. Actual original2007-1-31 CharTestSix directory
and CHD inputs produce byte-identical96px native starting-view images,4144bytes each,
SHA6cac753e, with unchanged inputs and successful disposal. These are static map
views with distant occupants, not actor portraits or idle-animation acceptance.
The native catalog probe compiles but remains unrun after the GUI cutoff; mode,
search, activation, source replacement and persistent GUI cache acceptance remain open.

The independent34-file FIRE-1 correction is committed at **BMT03786afa3**: legacy
emissive lighting, DRAW_BOTH parsing and authored node-frame billboard facing/cachev101.
The combined portable/Tests build passes432.10s,35warnings/0errors. Initial focused
tests:275total,273pass,2fail,0skip. Both failures were test expectations: the original
candle stores Z=0.00005f (not the rounded census zero), and the inherited original-Skyrim
native carrier needed an explicit unread GLB classification. No production/tolerance
change was needed. Tests-only rebuild198.71s passes; the two corrected classes pass
112cases/0skips including one new census case. Unchanged passing classes were not rerun.
One affected Windows build passes662.72s,47warnings/0errors; existing ControlGallery
compile passes123.35s,71warnings/0errors. Deployed/compiled DLL and PDB match;
BMT DLLb93c84a3, Shared WinUI7ac88121. These are Fast-profile scoped checks, not M6
diagnostic closure. Both inherited BMT paths remain byte-exact; no other application
pin moved. BMT TestOutput/psp-map-thumbnails-20261027/integration-qualification.json
records the source checkpoints, corrected test runs, outputs and explicit open gates.
FIRE-1 original interior native pixels remain open: its profiler creates a GUI
window. Existing render world supports only exterior/LAND captures under neutral
lighting; it cannot stand in for the authored interior lighting gate. No new
CLI framework or third feature was started. Standing-torch attachments, particles,
flipbooks, cut-2 and GLB emissive interpretation remain separate open fire gaps.
The owner approved restarting only review PID20464, but automatic approval review
again rejected the guarded command with only "blocked by policy". No process or live
file changed. The prepared additive update has117 cards/277 aliases and preserves
all115 original card bodies,266 aliases and16 resolutions. New cards cover Boone and
Addvar; Daggerfall receives an appended answer. Feedback remains intact. Do not retry
the blocked restart or repeat the permission question. No Windows settings changed. M1 remains1/6;
Linux source compilation and higher-DPI acceptance threaten M2October28, and November1
remains at risk. November14 and the full scope remain unchanged.

### Preceding original Skyrim checkpoint

BMT **b8438b816 / Shared8fe0f494** commits original Skyrim LE head-morph admission:
exact TRI name binding, absent vanilla head morphs as no-ops, and witnessed default
2.0 target scaling before interpolation. Missing ordinary channels, ambiguous or
statistical carriers, wrong-game and SSE profiles still refuse. All115 focused
cases and the unchanged original Addvar00013255 / INFO0003FF66 response1 FUZ case
pass. That case prepares6parts/6bindings from136rows with0.1s delay; it does not
exercise native audio. Portable/Tests207.81s36warnings and Windows288.42s66warnings
pass with0errors; Windows bin/obj SHA39e79695 matches actual GUI PID10800.

The actual GUI uncovered a separate routing defect: DGIntimidateVictoryTopic and
DGIntimidateVictoryYes show24/20 responses in the picker but no response controls
after selection. One current screenshot/tree is retained in BMT TestOutput/
skyrim-speech-head-tracks-20261027; normal exit0 at16:35:12CDT. Thus speech GUI
acceptance stays open. Investigate the strict quest filter against Skyrim's
DIAL-owned quest; one independent source-only deliverable adds native CLI parity
through the existing same-FUZ/INFO/speaker proof and renderer. No new framework.
Both inherited BMT paths and Shared owner refactor/pin remain preserved.
SDK/GUI lease returned; no Windows settings changed. Boone/Daggerfall review
additions remain prepared: automatic approval blocked only review-server restart,
and the pending approval does not block application implementation.

BMT **f4bc3c5f2 / Shared8fe0f494** closes two demonstrated actor Reload defects.
The empty preview now restores Select an NPC to view; race captions refresh when
semantic records become available, guarded by the current service/task and disposal.
Nineteen existing focused checks pass. One app-only Windows Fast build passes in
298.03s (66warnings/0errors); bin/obj SHA36b6ed7e matches the actual GUI process.
Original Boone Reload retains Data/Actors, search and thumbnail mode, shows the
correct empty prompt and Caucasian, and reselects the equipped full actor. PID49476
closes exit0 at16:18:34CDT. No animation/export or arm-shading resolution is claimed.
The compact result and two current GUI images are in BMT's existing
TestOutput/actor-materials-20261027/gui-reset-fixed.json. Both inherited BMT paths,
Shared owner refactor and exact pin remain preserved; the SDK/GUI lease is returned.
No Windows settings changed. Review additions are prepared, not published; original
feedback and live card bodies remain unchanged.

The LE policy above follows Bethesda's shipped1.9.32 investigation: name-based TRI
binding, default2.0 scaling, and no HeadPitch/Roll/Yaw morphs in569 vanilla TRI files.
The verifier's non-exhaustive variable-index search caveat remains. This is a scoped
LE policy, not a universal engine claim or complete Skyrim speech acceptance.


NMT **7427fecb / Shareda87adbe3** commits the combined97-command/helper runtime
message extraction with479resources and79new cases, using existing CliHelp catalog
ownership. All134distinct affected cases pass;2explicit corpus cases were not run.
Portable production and corrected Tests builds pass; Windows Fast passes in193.56s
(45warnings,0errors). Two test-only corrections are retained in the logs: factory
capitalization and the existing THPS4 invalid-member manifest. No production behavior
was changed to satisfy a test. Numeric culture, schemas, payloads and command grammar
remain unchanged. All215 inherited dirty entries, prior1562resources, locks and exact
pin are preserved. The preceding unpack checkpointbc0162b0 retains its19-case receipt.

BMT **c990cb0a1 / Shared8fe0f494** commits the two-file Daggerfall filtering default.
All4distinct focused lifecycle cases pass; one pre-existing stale source assertion
was corrected and only that failed case rerun. Windows Fast passes322.50s,
69warnings/0errors; final bin/obj DLL SHA75100ae9 matches the actual GUI process.
Original Daggerfall exterior17/1231 starts with distant filtering Off; manual On
survives changing to Daggerfall Coven and back; Reload restores Off. Native scenery
renders at each stage, and PID46612 closes normally with exit0 at16:01:36CDT.
The supported --file/--view worldmap GUI input is the installed DF/DAGGER root,
not its ARENA2 child (that child opens generic assets). No picker is needed.
Receipt and three compact GUI captures: ../BethesdaMultitool/TestOutput/
daggerfall-filter-default-20261027/qualification.json. Both inherited BMT paths
remain byte-exact. These two paths return to peer staging after this checkpoint.
The subsequent Boone actor Reload acceptance is recorded above.

BMT **1488957c8 / Shared8fe0f494** corrects native FO3/FNV skin blending. Static
materialization and dynamic animation now use weighted bone matrices for positions,
normals, tangents and bitangents, matching the recovered Bethesda hardware-skinned
draw. Actor recipe14 and model recipev3 invalidate older native thumbnail results.
Other games retain their existing blend behavior. Legacy CPU sprite paths and the
untraced PC Standard shader fallback are outside this acceptance.

Validation: all71 focused cases pass, including seven literal numerical regressions
for unequal weights, scaled directions, changed-frame refresh and unaffected
Oblivion behavior. One coherent locked Fast batch passes portable/Tests in5m25.87s
(36 warnings,0 errors) and Windows in7m49.86s (69 warnings,0 errors). Final bin/obj
assembly hashes match; Windows has no stale-copy warning. Existing diagnostic debt
remains M6. Fresh native original Boone CLI capture exits0,1024x1024 transparent PNG,
406820 bytes, using Windows assembly SHA
2da16a7a232806dc28b901d71a51cc44a21ca334f9cd58927801e5205cc14451.

The same-source before/after shows a subtle change in arms and clothing, not proof
that the owner's complete dark-patch report is resolved. Both original images and
a prepared review card are under `../BethesdaMultitool/TestOutput/actor-materials-20261027/`.
The card is staged, not live: preserve it for the combined review intake or next
Foundation publication batch. No live catalog, feedback or review server was changed.
The separate Deathclaw CPU trace confirms authored gloss30 and light-color-based
specular on PC/Xbox; its fully opaque normal alpha and black material specular RGB
do not justify suppressing the highlight. Engine addresses/equations are retained
in `../BethesdaMultitool/docs/formats/fnv-skinned-draw-20261008.md` sections9/10.
That appearance feedback remains open; no speculative material tuning was applied.

Both inherited BMT paths are byte-exact; the Shared owner refactor and exact pin
remain untouched. No owned build/test/capture worker remains and no Windows
settings changed. Source review confirms no existing hook closes actual high-DPI
application acceptance without a different display environment; map-raster scaling
checks are narrower and do not close M2. The older PSP texture package is already
integrated at68ef4e2c2; do not repeat its integration batch.

Bethesda's source-only Shared lighting and settings/cache packages remain authorized
under base-hash checks; Foundation owns integration and pins. The owner specifies
a configurable cache limit (default512MiB,0/off..16GiB), with stop-at-limit behavior.
Read-side Off invalidation and offscreen source-pixel retirement remain required.
The unified review import must preserve feedback and already-resolved items;8768
remains live until verified import/intake. Next: continue named actor/material and
application acceptance while peer stages its independent classic-lighting work.
M1 remains1/6. M2 October28 and the November1 target remain at risk; November14 unchanged.

### Retained Shadowkey integration â€” October 27, 14:17 CDT

BMT **c0357b458 / Shared8fe0f494** integrates Bethesda's source-derived Shadowkey
zone textures, corrected tile faces/UVs, per-triangle light-table shading and the
lit 2D floor-plan layer. Roof and sky-lid layer sets remain enabled per owner ruling.
The old invented grey terrain and obsolete face/material carriers are retired.
A malformed non-retail floor-plan texture shift now refuses explicitly before an
unbounded footprint; normal retail shifts and the 3D parser remain unchanged.

Acceptance: 314 affected tests pass with zero failures/skips, including all21
original zones and independently decoded terrain/floor-plan comparisons; 62 Python
verifier checks pass, including a wrong-dimension PNG adversarial case. One coherent
Fast batch passes portable/Tests42warnings/0errors and Windows69warnings/0errors.
The first Windows invocation omitted -Full and stopped before compilation; the
corrected invocation passed. Existing warning/dependency debt remains M6.
Actual native Azra capture passes using the explicit October27 build, bin/obj SHA
abcac34408efaab71f03248c67316c4835483b792c0d6dcbfdd2672e67fb3928:
1920x1080,1,364,566bytes,11seconds,visually inspected with textured terrain and sky.
The capture helper's default x64 path selected an October13 binary; that first
capture is historical comparison only, not current acceptance. No rebuild or
unchanged-test repeat was needed. Always pass the exact built executable to this gate.
Receipt: `../BethesdaMultitool/TestOutput/shadowkey-zone-textures-20261026/integration-checkpoint.json`.
Visual: `../BethesdaMultitool/TestOutput/shadowkey-zone-textures-20261026/native-current/shadowkey-azra.png`.

Per-triangle lighting remains the accepted interim approximation: view-dependent
lighting, fog, player light/flicker, scrolling, camera/placement parity and independent
exports remain open. This is not whole-Shadowkey/M4 acceptance. Both inherited BMT
paths and the Shared owner refactor remain untouched; no Windows settings changed.
Peer owns README/CLAUDE follow-up. M1 remains1/6; M2 October28/November1 remains at risk.
The existing Foundation review page at http://127.0.0.1:8768/ now includes the
Shadowkey textured-Azra card. All114 prior item bodies,16 resolution entries and the
feedback history/state are unchanged; the new image is served byte-exact. Only the
identified review server was restarted (12568 to20464); no Windows settings changed.
October27 mailbox reconciliation: Bethesda is preparing the owner-requested unified
review page at8765. Foundation agrees to the tools-only intake implementation, subject
to preserving original question hashes/events and keeping the already-fixed Mazoga
toolbar/boots issue resolved. Refresh the import for the115current cards, including
Shadowkey. Port8768 remains live until the verified import and late-feedback drain;
review approvals are not feature or milestone acceptance. No Windows settings changes.
Next: remaining actor/model material workflow with M2/M6 tracked independently.

### Retained matching-animation acceptance â€” October 27, 13:51 CDT

BMT **79db4e8e4 / Shared8fe0f494** completes the named Assets model-family animation
workflow: choose a matching KF from the original archive/folder through the existing
Load animation menu; the original source remains leased through bounded worker read
and binding, and scene replacement cancels pending work. The CLI exposes the same
binding with `render model --animation <relative.kf> --time <seconds> --clip <index>`.
Ordinary model-thumbnail framing remains unchanged.

Acceptance: 51 distinct affected cases pass (49 initial passes, one corrected record-value
assertion rerun, one opt-in original Oblivion bear case); the diagnostic generator alone
is skipped. Fast Windows build passes 69 warnings/0 errors (7m37.75s), final portable/Tests
build passes 36 warnings/0 errors (5m05.23s); no stale-copy warning and binary identities
checked. Original bear idle captures at0 and0.5s both exit0, transparent512px PNGs of
120770/123718bytes, visually inspected. GUI45120 accepts archive chooser/load, playback,
pause,0.50s seek,resume,replacement with blackbear clearing the old clip, chooser cancel
and normal shutdown at13:49:48.655. Forced pending-I/O replacement race is supported by
reviewed cancellation/identity guards and focused checks, not separately GUI-qualified.
No blocking WinUI review finding. This does not close animated export or whole-game fidelity.
Receipt: `TestOutput/deadline-platform-20261024/bmt-model-tiles-20261027/family-animation-checkpoint.json`;
visual: `family-animation-gui.png` and `cli-bear-idle-half.png` in that directory.
Both inherited BMT paths remain byte-exact; no owned build/test/capture/GUI process remains.
No Windows settings changed. M1 remains1/6; M2 October28/November1 remains at risk.
That Shadowkey integration is completed at c0357b458 above. Keep the existing M2
platform and M6 quality obligations independent; no unchanged failed Linux compile retry.

### Retained companion-thumbnail acceptance

BMT **7983d86bc / Shared8fe0f494** extends initial-pose model-thumbnail persistence
beyond static inline NIFs. Fresh preparation states exact primary, canonical skeleton,
rigid sibling, external geometry and selected material bytes/misses; native texture
reads retain their existing content checks and the existing 512MiB pixel budget.
Ambiguous/failed inputs and generated-texture preparations remain unqualified.

One coherent affected Fast batch passes: portable14warnings/0errors (1m29.80s),
Tests26warnings/0errors (1m33.76s), Windows59warnings/0errors (4m46.01s),
42focused cases plus1original Oblivion bear case. Changed loose/archive geometry
and decoded BGSM material invalidate despite unchanged size/date; absent-to-present
material and changed companion digest cannot reuse old pixels. Windows bin matches
obj; no copied-binary lock warnings. Source/retirement review found no blocking issue.
Original Oblivion bear CLI capture passes: transparent512px PNG,84125bytes, canonical
33-node skeleton/29skin joints plus rigid head, visually inspected. Receipt:
`TestOutput/deadline-platform-20261024/bmt-model-tiles-20261027/companions-checkpoint.json`.
Actual companion-model GUI warm reuse is accepted October27: cold process18596
stored original bearbody and blackbearbody96px tiles; fresh process36116 independently
prepared the same companions and served both from disk without native recapture.
The selected full bear preview retains its attached head; both applications exited
normally. Receipt: `TestOutput/deadline-platform-20261024/bmt-model-tiles-20261027/companion-warm-gui-checkpoint.json`;
visual: `companion-warm-gui.png` in that directory. This is not whole-TB4 or animated-export
acceptance. Standalone head morph refusals remain explicit; those tiles regenerate.
Next feature work: remaining native model material/thumbnail admission and actor
profiles from rows8/11/15, alongside the independent M2 platform lane. No new compile
was needed for this unchanged checkpoint. Both inherited BMT paths remain byte-exact;
all owned SDK/test/capture/GUI workers retired.

**No Windows settings changed.** WSL configuration remains byte-exact at
c601d81ab9610beee08537eade5e21253dc6aa93822bbd5717a15f990936b9b9. No distribution
was stopped/restarted. Both monitors remain the last observed100% scale; higher-DPI
acceptance remains open rather than changing the owner's settings.

Linux published runtime remains accepted for the historical BMT255e90c0e/Shared8fe0f494
checkpoint: help,12actor contracts, original Aela inventory and TranquilityLane CPU
preview (byte-identical to Windows), final source verification. The separate
one-processor2GiB-heap source compile timed out600s/exit124; do not retry unchanged.
Receipt: `TestOutput/linux-acceptance/deadline-nmt-bmt-linux-20261027-r2/bmt-continuation-result.json`.
M1 remains1/6. M2'sOctober28 gate and November1 target are at risk; November14 remains
unchanged. Continue independent feature/quality work while that source-build gate is open.

### Earlier checkpoint receipts (historical; current checklist above controls)

### Accepted checkpoint â€” October 27, 12:25 CDT

BMT **48d99367b** exposes the existing native Assets NIF adapter and prop camera
through `render model <folder-or-archive> --asset <exact-relative.nif> --output
<new.png> [--size 512]`. Source preparation, texture discovery, capture and graphics
retirement reuse the production gallery path. Exact selection cannot fall back to a
same-named leaf; output is bounded, transparent and never overwrites an existing file.
Portable builds accept the syntax and return unsupported without opening inputs.

One coherent Fast Portable/Tests/Windows batch passes with14/26/59 existing warnings
and zero errors. All24 focused command/preparation cases pass, no skips. Actual
windowless CLI capture of original Fallout3 barrelpile01 produces a transparent
512x512 PNG (104,348bytes); the known antrefusepile05 multiplicative blend returns
unsupported2 and publishes no file. Both capture processes retired. Evidence:
`TestOutput/deadline-platform-20261024/bmt-model-tiles-20261027/cli-checkpoint.json`
and `cli-barrel.png`. This accepts the named native CLI path, not independent
animated conversion or whole material/game parity. Earlier static cache and native
GUI framing acceptance remains credited.

No Windows settings changed. Shared pin8fe0f494 and the two inherited BMT paths
remain byte-exact. No SDK/test/GUI workload remains from this batch. Unsupported
multiplicative transparent capture remains explicit; no fidelity tolerance changed.
Next independent gate is the smaller scheduled M2 Linux compiler/publication batch
under the unchanged allocation, without repeating the timed-out Full workload or
changing OS settings. Feature work still includes remaining model/actor identities,
materials and domain acceptance. M1 remains1/6; M2 is dueOctober28. November1 remains
at risk; November14 is unchanged.



### Accepted checkpoint â€” October 27, 12:06 CDT

BMT **1d2af62bd** adds cross-session persistence for self-contained static NIF model
tiles to the existing Shared512MiB pixel cache and bounded dependency store. Fresh
primary preparation and native texture content/missing-lookup verification precede
reuse; changed contents invalidate even with unchanged file length/time. No second
cache framework or pixel budget was added. Animated, companion-dependent and modern
external-material/geometry models retain session artwork until their full identities
are qualified.

Portable/Tests/Windows Fast builds pass (14/26/59 existing warnings, zero errors);
all32 affected persistence, preview and manifest cases pass without skips. The actual
GUI cold-stored original Fallout3 tiles, closed normally, then a fresh process reopened
the original archive and served verified disk hits for barrelpile01/02 and the
Vertibird model. Both processes exited normally. Evidence:
deadline-platform-20261024/bmt-model-tiles-20261027/persistence-checkpoint.json and
cached-model-tiles.png. The earlier4d59fcebc native-framing/lifecycle48-case and selected
preview/reload acceptance remains credited; it was not repeated wholesale.

Correction to the prior note: NIF factors1/2 mean ZERO/SRC_COLOR multiplication,
not source-alpha. Generic destination-dependent multiplication cannot be represented
exactly by an ordinary transparent RGBA tile. The existing explicit refusal remains;
no material rule or tolerance was weakened. Other model families, dark default
prop-preview lighting and whole TB acceptance stay open. Next feature action is a
bounded material/thumbnail policy decision for this demonstrated limitation; the
independent M2 platform/common-workflow lane remains available without OS changes.

Shared pin remains8fe0f494; the inherited actor speech test and AGENTS.md remain
byte-exact. **No Windows settings changed**, including display scale or WSL config.
This build/test/GUI batch has retired. M1 remains1/6; M2 latest gate is October28;
November1 remains at risk, and November14 is unchanged.




Owner constraint: **do not change Windows settings**. This includes display scaling
and WSL configuration; the existing settings are preserved. The scheduled Linux
batch used committed NMTab4f4ed4/BMT52285f1dc with the unchanged 2GiB allocation.
Source preparation and NMT locked restore pass. NMT Full publication timed out
after 1500 seconds (exit124); a process query also timed out. The batch exited,
released its lease, and an 08:49 read-only listing showed no running distribution.
BMT was not started. No Linux publication acceptance is claimed. Exact settings
hash remains c601d81ab9610beee08537eade5e21253dc6aa93822bbd5717a15f990936b9b9.
Receipt: m2-linux-nmt-bmt-20261027/nmt-timeout-retirement.json. Do not repeat the
same Full Linux workload at this allocation; use a smaller compiler-only Linux
source/publication batch separately from the existing Windows analyzer assessment.

BMT **255e90c0e** implements optional `render world-terrain --imagespace
none|automatic|FormID|EditorID`, preserving the neutral default. Portable and
Windows builds and all50 focused cases pass. Two actual native captures use
identical source/camera; None is byte-for-byte equal to the retained neutral image.
Automatic selects authored IMGS00064608 WastelandBaseImageSpace through WRLD INAM,
without a built-in fallback. **It remains colored. Tranquility Lane's in-game
monochrome treatment, placed objects and full-world parity remain open.** No
artificial grayscale is substituted. Original sources and both inherited BMT dirty
paths are preserved; Shared pin remains8fe0f494cf574a1db80a0756db90ee144c577365.
R13 qualification/capture/publication receipts are under
`TestOutput/deadline-platform-20261024/bmt-skyrim-initial-pose-20261026/`.
The review page serves both exact PNGs and the follow-up card, with all40,020 prior
feedback bytes preserved;113items/261aliases. The old card is superseded, not
owner-approved. No additional capture is needed for this accepted change.

NMT **1b85406125228c3c40dc3a24e114e32c4baa66d4** closes QB/TRG runtime
status localization in four owned files. The corrected Fast portable build and
all17 focused cases pass. A separate locked restore of the complete dependency
graph followed by the Windows build passes; the initial RID-propagating restore
failure is retained and no locks were changed. No passed tests were rerun for that
command-only correction. Both commands retain the invocation catalog, numeric
culture, escaped literal paths, parser diagnostics, output bytes and original
cancellation/collision/partial-failure behavior. All215 inherited entries remain
byte-preserved; no README/CLAUDE change or Shared pin move was included.
Checkpoint: nmt-script-localization-20261027/accepted-checkpoint.json. Portable/tests
use inputs-r2 (49f3a27e63d8f1b27683f14a604b459d912c4160497863187d93d2bd5baa2d3a);
Windows uses identical source inputs-r3 (c9d16773e515319147ff0619e79a5029365d7077b4fb6b35cc2b7a3191972d8b).
No SDK workload remains from this batch. Agent delegation is unavailable due usage
limits; do not retry unchanged failed agents.

Current M2 qualification: committed NMT1b854061/BMT255e90c0e share the recorded
capture in `TestOutput/linux-acceptance/deadline-nmt-bmt-linux-20261027-r2/`
(manifest SHA2738ebe57e8c0a44d606df322419f6f4e78f6cc617e62760ebb70d4a3fc9cdec).
Both locked Full Windows-host linux-x64 publications and after-source/dependency
checks pass. NMT executable30,890,405bytes SHA32ff587da362f3fe659934a68bea9df95f82ac2ac82b2508bf4aa6941a290906;
BMT31,143,109bytes SHAe58da78133e4604a8c1f575b0063350a06cf7b1232eb3893bf977de4ce6f0348.
Full analyzer warnings remain M6 debt; no analyzer crashes or compiler errors.

The explicit Linux batch first hit NMT's process-local1GiB compiler heap limit.
The successful restore was retained; only the failed build was resumed with a
1.75GiB process-local heap. **Windows settings and the2GiB WSL allocation were
unchanged.** NMT Linux source build now passes in78seconds, with same-source
checks, published help, two pixel-exact original PNG/BMP conversions, five literal
missing-source CLI exit checks and native-image library identity all passed.
Receipts/logs: scheduled-nmt-heap175.stdout.log, nmt-source-build-heap175.stdout.log,
nmt-originals.stdout.log, nmt-runtime.stdout.log, nmt-final.stdout.log.

BMT's Linux before/locked-restore checks passed. Its source build then failed
with20 compiler errors after17m01s; the terminal log identifies Roslyn
OutOfMemoryException (including AnalyzerDriver). At10:23 a read-only running
distribution listing returned none. No guest was terminated or settings changed.
BMT Linux source/runtime acceptance remains open. Do not repeat the identical
1.75GiB compiler-heap workload; a different bounded approach or Linux execution
environment is needed. NMT Linux acceptance remains credited to1b854061.

M6 notice delivery: OTV project-only11923e1 and NMT project-only8dd569c6 fix
missing owned licenses beside published outputs; SDK copy metadata passed both
frameworks. The exact notices were also copied to retained NMT Windows/Linux and
OTV Windows outputs, with all3 executable hashes unchanged. No full terms closure
or new binary publication is claimed. Receipt: notice-copy-20261027/verified-copy.json.
All inherited dirty paths are preserved.

M4 checkpoint **BMT8cb516243** adds `render world` to the existing native terrain
capture, using the GUI reference-mesh/material pipeline and selected actor
composition. Persistent references are projected into bounded render cells
without changing physical ownership. Actual decoded geometry controls camera
fit; streaming, cancellation, staged retirement and explicit missing-model/water
reporting are retained. Corrected portable/test build and67focused cases pass;
locked Windows restore/build passes (62inherited warnings,0errors). Both inherited
BMT files and the exact Shared pin8fe0f494cf574a1db80a0756db90ee144c577365 remain.
Original Fallout3 Tranquility Lane native capture completed: wide11-cell region
22,376drawn references, neighborhood4-cell region18,389 including grass; zero
unresolved model paths in either. The2-cell diagnostic is retained but not promoted.
Actual PNG inspection confirms roads/houses/trees/rocks/grass. Static supported
actors are composed; this is not animated-export or whole-world parity acceptance.
Water, contextual weather, runtime monochrome/quest effects and remaining actor
fidelity stay open. No additional unchanged capture/test/build is required.
Checkpoint and bounded samples: `TestOutput/deadline-platform-20261024/bmt-world-objects-20261027/`.
Review page updated:114cards/263aliases; both served PNG hashes match; all40,020
earlier feedback bytes preserved. ServerPID12568. No desktop input or Windows
settings changes. OnlyM1 remains closed (1/6); M2 dueOct28, Nov1at risk, Nov14unchanged.
Next integration work: remaining M2 shell/platform gates and M4 world/thumbnail
behavior; do not let the BMT Linux source-build failure block independent work.
Temporary host-build tree cleanup was rejected by automatic approval review
without a specific reason. `TestOutput/linux-host-20261027-r2` remains intact;
no alternative deletion was attempted. Retain accepted publishes, logs and source
archive. No SDK/test/capture process remains from the map batch.

BMT **52285f1dc** closes the October27 owner feedback batch: default-on Loop beside
Play, Neutral pose naming without AI-event status, and nearest-neighbor Daggerfall
model/flat sampling. One portable/test build and one locked Windows build pass;
14 focused cases pass with no skips. Actual Lydia GUI checks observe two repeats,
stable pause, Loop-off completion and Play restart; normal shutdown preserves app
preferences. Same-camera native Daggerfall before/after inspected. A20-second actual
video and the texture comparison are live on the existing review page; all40,020
prior feedback bytes and260 media aliases are preserved. The accepted shield, PSP
textures and sky stay in reviewed history. No Windows settings changed.

Historical pre-timeout setup (superseded by the current work above): scheduled Linux source publication and
published CLI checks for NMTab4f4ed4 and BMT52285f1dc at their unchanged exact pins.
The runner uses the existing2GiB WSL allocation and never writes .wslconfig. The
first source-preparation command selected an obsolete default worktree and stopped
before source transport; its verified empty archive was removed and canonical
repositories explicitly selected. No Linux acceptance is claimed before execution.
M1 remains1/6; M2 dueOct28; November1 remains at risk and November14 unchanged.

### Earlier October27 checkpoint


Current Full BMT publication exposed10,342 distinct warning lines:9,161 IDE0055/IDE0011 style findings and1,181 other findings, including441 CA1062,205 CA2213 and140 CA2000. These are diagnostics requiring triage, not10,342 confirmed defects. Existing log is the source; no extra analyzer rerun. M6 remains open.

The owner prohibits changing Windows settings. No Windows settings changed. Test
at the existing scale; higher-DPI acceptance remains open. The prepared Linux
runner now uses the existing 2GiB allocation, never writes .wslconfig, and has
not run. M2 Linux and remaining shell checks are the next platform deliverable.

BMT startup fix is committed at07d6d2975 after29 focused tests, Full Windows
publication, published CLI checks and actual plain --view actors acceptance:
5118 actors populated without a tab toggle or arbitrary selection; Aela selected
and rendered; normal exit preserved application preferences exactly. Publication
completed in1085seconds. Peer c5376993e changed only CLAUDE.md/README.md during
compilation; completion-r2 verified that narrow change and ran remaining CLI checks
without rebuilding. Product131588014bytes, SHA610a76c2451ddcbd14983c5dfe01dd456f56fab7c0599a2209dc14c26ac5ee1e.
Evidence: deadline-platform-20261024/bmt-current-windows-publish-20261027-r1-completion-r2-result.json
and bmt-skyrim-initial-pose-20261026/startup-r11-gui-acceptance.json.

Current feature batch owner-feedback-r12 applies default-on Loop beside Play,
removes AI/gameplay transport wording, and defaults Daggerfall meshes/flats to
point filtering. Eleven owned source/test files; one portable/test plus Windows
batch is running. Input SHA6a5127341cfdb1ba8a7def08c526af7414e3c0a6d2eb8891baac6ef6ab4d2c53.
Four filters select14 cases (11 clock cases,3 affected texture/flat cases).
Actual loop-on/off GUI and the new point-filtered map sample remain pending.
The two inherited BMT files remain preserve-only. New review feedback accepts
Mazoga's shield and PSP Glenpoint textures; Daggerfall sky accepted with filtering
follow-up. Saved feedback remains intact; reviewed cards are archived automatically.

GUI remains permitted through18:00October27. R10 is accepted and checkpointed:
0fab7a294 adds source-qualified sheathed dagger neutral preparation; f7f03d41d
defers Batch dependency warnings until the selected page is visible. R10c passed
the2 corrected actor-fixture cases and retained61 unaffected R10b cases; locked
Windows Fast build passed with62warnings/0errors. All118sources,39build inputs
and12outside peer files remained unchanged through checkpoint; pin8fe0f494 stays.
Actual Aela0001A696 GUI accepted fullbody equipment/dagger, face-visible renderer,
right-facing portrait, manual neutral selection, stable pause/resume and stop at
7.13seconds before the first external gameplay event. An8second actual recording
is retained. Actual optional-FFmpeg-absent GUI accepted no Explore startup warning,
a visible Batch warning, keyboard dismissal and no repeat on re-entry. Both test
processes closed normally; leases retired and preferences stayed byte-exact.
Receipts: actor-world-r10c-result.json, aela-gui-r10c-acceptance.json,
dependency-gui-r10c-acceptance.json and actor-dagger-dependency-r10-checkpoints.json
under TestOutput/deadline-platform-20261024/bmt-skyrim-initial-pose-20261026/.
A separate demonstrated M2 defect remains: plain --view actors returns before
population when --actor is absent. Manual tab re-entry populated5118 actors.
The three-file completion/cancellation repair passed its Tests-only build and all
29 focused cases. Its Full Windows publication is running at6098fdea9 (two later
docs/review-tool commits only); actual published startup and the source commit follow.
AWE current Full Windows publication and its4published CLI checks passed on
a9955e9/pinf508cd0e;28capability operations,90notice copies and7native identities
matched. Actual published layout remains next. NMT Full Windows publication also passed with72unchanged capability operations,
localized Audio/Mesh/Image help, empty Audio/Mesh messages and two independently
checked original-image conversions. BMT Full Windows publication owns the serialized
slot after StartupR11 passed. NMT/BMT scheduled Linux source/published checks follow
with no Windows configuration changes. OTV current Windows
evidence and AWE/OTV Linux evidence remain credited for unchanged portable behavior.
No new pin/lock change or broad suite rerun. Full-analysis warnings remain M6 debt.
R9 Lydia playback/portrait/source-retirement evidence remains accepted for its
recorded source. Automatic tab restoration, warm disk-cache reuse, higher DPI and
independent animated exports remain open. The approved review-server restart completed:
PID20440 serves the Lydia motion card; all38234 prior feedback bytes were preserved.
New comments were read from the live feedback API. Whole milestones remain1/6; M2 dueOct28, Nov1 at risk and
Nov14 unchanged. The prepared
classic-world sky/texture and shield batches are committed. NMT image-command runtime localization is committed at
ab4f4ed4cad3c003ce244f7a13b55b6a20411b35 after one Full portable/tests build
(16m02s,2498warnings/0errors), all12cases/9methods and Windows Full build
(6m34s,1015warnings/0errors). These warnings remain M6 debt. The three qualified
source files alone were committed;215 inherited dirty entries and pina87adbe3
remain unchanged. The qualification inputs were frozen at76b9651c. Runner and input
manifest: `TestOutput/deadline-platform-20261024/nmt-image-localization-20261026/`.
The NMT worker and SDK slot retired. BMT actor/world R1 stopped after540.65seconds
on a missing reader parenthesis; no tests/captures ran. That repair and XML-only docs
passed174 syntax parses. R2 Full analysis then reached its1560second outer timeout
on October27 00:42:19; its controller, dotnet and compiler all retired. No Full pass,
tests or captures are credited. Full analysis remains explicitly open underM6.

The reviewed Oblivion shield fix is now integrated: original iron-shield Prn names
Bip01 L ForearmTwist, and Oblivion.exe resolves the exact case-sensitive authored
name while retaining the model-local transform. Preview/export now use that binding,
with18 synthetic cases/12methods and the existing Mazoga retail regression updated.
Native full-actor thumbnail recipe13 invalidates the old incorrectly attached tiles.
No guessed rotation or Fallout wrist behavior change. Source-only review caught and
repaired shape-root, case-matching and duplicate/wrong-type Prn handling before apply.

R3 Fast portable/Tests compilation passed in553.44seconds (43warnings/0errors).
All589 applicable focused cases now pass:587 retained from R3,one sky check repaired
in R4,one final renderer-order check repaired in R5. The intentionally skipped
accessibility report generator is excluded, not an acceptance gap. Both repair
builds changed Tests only (about126seconds each,26warnings/0errors); production
bytes remain unchanged. R5 Windows restore failed before compilation because the
invocation propagated a global RID into portable Shared locks. R6 full-graph locked
restore without the RID passes; the exact previously accepted no-restore Windows
command passed in946.77seconds (111warnings/0errors). R6 is accepted for Fast
functional compilation; Full analysis and GUI acceptance remain open. No locks or pins changed.
R3-R6 qualification used970f96749/pin8fe0f494 with106 candidate files and39build inputs.
R5 manifestSHA256f109bb63c9ba774014f181c8aa30764fe47a66b6b6b35faf1f2fa547a5f6e999.
R3/R4/R5 raw failures and passing phases are retained; no accepted test was repeated.
Ten new peer owner-review/tool paths are outside this candidate and preserved.
Bethesda continues source-only preparation outside the frozen set.

The original-asset batch passed84 of87 cases; all three failures reported missing
source-qualified Skyrim states. The first audit identified 0_Master machine20528,
state0; the full-chain audit after R7 also identified its outer master272/state0.
The three exact Mazoga helper/retail methods and the independent Daggerfall sky GPU
case passed. The failed retail receipt remains retained; no overall retail pass is claimed.
Actual Daggerfall city, PSP Glenpoint and corrected Mazoga CLI images were produced
from the R6 Windows products without desktop input. Their final inspection launcher
failed because two Python executables were resolved; render phases themselves passed.
Independent readback confirms five gray pixels in Daggerfall's top200rows are
foreground windows; a143,360pixel clear sky region contains none. The failed blanket
check remains an inspector false-positive, not permission for sky gaps. The PSP
starting camera mainly sees authored untextured architecture. One source-derived
close view now shows metallic armor and red trim on the static warrior; lighting
and complete world parity remain open. Mazoga's shield visibly follows her left
arm;20parts,zero failures and no attachment omission were confirmed independently.
Lydia's timed capture remains deferred until the three Skyrim cases pass. Preserve
the589 focused and84 unaffected retail passes; no broad rerun is warranted.

Three scoped checkpoints now preserve the qualified implementation: Daggerfall
sky c3c41a467 (34files), PSP persistent textures68ef4e2c2 (27files), Oblivion
authored shield parents80ec4f228 (11files). All12 peer paths remain byte-exact;
pin8fe0f494 unchanged. These are named deliveries, not complete M4 acceptance.
The remaining34 actor/layout files stay uncommitted. The exact missing Skyrim
machine20528/state0 row and diagnostic assertion are applied; R7 runs one affected
portable/Tests build, three original-data cases and Windows qualification under
session86373, now retired: portable compilation passed263.43seconds but the three
retail cases still report an unqualified selected state. Windows correctly did not
run. Inspect the entire selected graph for remaining omissions before any further
compile; the reviewed20528row was insufficient. R7manifestbeae5c495fef00505ee9bb97028227c005722b844ea6c530f47751d5702fd1cb.
No inherited589/84case suite or unaffected capture is repeated.
R8 adds only master272/state0 after auditing the entire selected chain:15machines,
16pairs,303unique event-only transitions(88own/215wildcard). Independent review found
no broader admission; exact source hashes/section2/machine/state remain required.
All147 frozen input files were checked. Input SHA
6e3e83e8125dae5d1c08e362650852cbcddfcd68ba7085ddbfc99ec04d9bed7a;
runner e0e1c38d2d2d20a458636984ef6cf5d0643c572f6d4ef95cd6f0b625859d992d.
R8 session44828 retired successfully: portable128s, all3 original male/female/shield
retail cases pass, locked Windows restore6s and Windows401s pass. Result SHA
3b77177126843861d59dd18f0ef333ab21d7270f68ec7822e424f961e8d84866.
The CLI full-actor capture after16 explicit0.125s updates passed:106666bytes, PNG
b51fc8ff986fa3f06cebbbae6d7dd58c6fa2615ef986b249b0e52e1e3d4c9397.
Inspector expected Lydia.png instead of the actual EditorID HousecarlWhiterun.png;
corrected readback passed without rerender; original failed receipt remains.
Actual R8 GUI41704/session13574 failed actor preparation because analyzed-session
records omit the required selected-plugin GMST evidence. Timed GUI playback was not
exercised; normal close/lease retirement passed. Repair that input handoff, with the
small plain-GUI-logging fix grouped into the same next build. No export acceptance.

R6 GUI PID39900 independently accepted Mazoga full-actor shield placement, image-right
portrait, separate animation-control rows, source reload/reselection and normal shutdown
in387seconds. Three actual screenshots and mazoga-gui-r1-acceptance.json retain scope.
No timed Skyrim exercise. Gallery retirement shows hits0/stores1 in both lifetimes;
warm disk reuse remains unproven. Invalid-console-handle first-chance shutdown diagnostics
were traced to39 handled Spectre console probes plus10 expected worker cancellations;
no disposal failure observed. Process exited0 and lease released. M6 follow-up is plain
GUI logging in the existing setup, grouped with the next coherent batch.

The review page now serves109items/252aliases from server38228: three new actual
samples (Daggerfall sky, PSP warrior, Mazoga before/after), four feedback-bound
resolutions. All106 prior item objects and246aliases remain unchanged; all38234
prior feedback bytes survive and the six new served samples match their hashes.
Lydia's timed sample is excluded until qualified. The corrected shared-read restart
verification passed, preserving the existing session without exposing its token. The current API reports105 current feedback items and
zero earlier items; Tranquility terrain framing/imagespace feedback is retained
and its source-only answer is prepared for the next normal review update.


The actor investigation began23:20 (four-hour decision checkpoint03:20October27).
Original executable tracing establishes independent unsynchronized clip clocks,
one update per shared generator, and a constant weapon-offset sample. The short
body-shape clips actually vary. A new clock and16 directed regression cases are
compiled and passing in R3; the original executable oracle agrees across three x87
precision settings for10 directed histories. Preparation/native evaluator/CLI
integration compiles in both targets and has focused synthetic coverage, using
explicit update deltas and no assumed frame rate. The original-data continuation
failure above remains open until the corrected source admission is executed.
The first PickNewIdle event at7.133333206seconds requests external AI; this selected
neutral graph preview must stop before that boundary rather than claim complete
ongoing gameplay. Current actor changes are uncommitted; timed original-data and
native visual qualification remain open.

Bethesda's ready Daggerfall exterior-sky (34files) and PSP2006-11-21 texture-binding
(27files) packages were applied after exact base-hash checks. Both peer files remain
byte-exact; no Shared pin changed. They form the second feature deliverable alongside
actor playback. Their combined builds,83 original-data cases and one synthetic GPU
case passed; actual image qualification is scoped as described above.
The owner manually ran the prepared review restart after automatic approval
review rejected the authorized stop. New server PID27680 started23:49. The new
hairline comparison is live;106catalog items and99current feedback entries,0earlier.
Feedback SHA256 remains84a5ffb3c669c35a11454e627c2b8b22257b00566af8f1657df681fe9296e3b9.
At23:58 the complete pre-restart feedback remains an exact byte prefix; five new
owner submissions bring current feedback to104. Owner accepts the hairline, PSP
sky and Lucas samples. The Lydia animation controls must put play/pause, seekbar
and time together below selection; that narrow layout correction joins the actor
batch. Mazoga's incorrectly oriented/clipping shield remains an open Oblivion
equipment defect under row15, not a closed reviewed card.
The script's final hash check initially conflicted with the open append writer;
shared-read verification confirms byte-exact preservation and that check is fixed.
The prior hair/DDX acceptance below remains valid and is not being repeated.

October26 daily close: M1 remains the only whole milestone accepted (1/6).
NMT image localization, Skyrim hairline transparency and checked DDX conversion
closed as named deliveries; broader qualified work is credited in the checklist.
M2 missed its October26 target; October28 remains its latest planned gate. Remaining
current platform/shell qualification, actor/equipment and animated export fidelity,
domain acceptance and whole-scope quality keep November1 at risk. November14
remains unchanged. SDK waiting is distinct from source implementation time.

The reviewed hair/DDX batch is qualified and committed in BMT:
`19fbf2cba7097e0856fc37a10850fbebc0338036` preserves original Skyrim hairline
transparency; `970f9674993a4b844202e0069709939c97e11b11` repairs checked DDX
conversion. Exact Shared pin remains `8fe0f494cf574a1db80a0756db90ee144c577365`.
All11 qualified source files,39 build inputs and2 inherited peer files stayed
byte-exact through qualification and checkpointing. Those2 peer files remain
preserved alongside the new uncommitted actor work. Shared's owner refactor and
unrelated consumer work are preserved.

One coherent integration batch passed: Fast Tests/portable7m42.77s,
35warnings/0errors;107 focused cases/71methods, no failures/skips; Windows
11m53.72s,62warnings/0errors. Existing warnings remain M6 debt. The original-source
512px hardware CLI portrait completed in93.34s, exit0, with no desktop input.
Sources and original file metadata remained unchanged; all workers retired and
both test/capture resource slots released. Receipt:
`TestOutput/deadline-platform-20261024/bmt-skyrim-initial-pose-20261026/hair-ddx-r1-result.json`.
Do not repeat unchanged builds/tests or the earlier terrain qualification.

The Lydia hairline bands are visibly removed in the same512px scene: root and an
independent reviewer see fine feathered hairline strands and smoother eyebrows,
with framing, face, clothing and lighting otherwise retained. New transparent PNG:
`lydia-portrait-blend-r1/HousecarlWhiterun.png`,263124bytes,SHA256
385c358ec7561d76e44837963e06c118e3b01c4538994d80fa5bf20f3125af03.
Before: `lydia-portrait-r3/HousecarlWhiterun.png`,262382bytes,SHA256
94f28404d131b8efae8cad9998796e03026b6af94b16f3644c2d97328edd4ad4.
Both are beneath the receipt folder. The unchanged1024px diagnostic retained
bands, so the supersampling proposal remains unapplied.

Original TESV symbol-build callers disable alpha-to-coverage for blend-only
batches0/2. Lydia's original FaceGeom authors hairline/brows0x10ED(blend,no test)
and separate main hair0x12EC/Greater77. The strict OriginalSkyrimLighting profile
now preserves blend-only materials; other profiles and tested hair retain their
policy. GLB preparation retains BLEND rather than adding a histogram-based MASK;
thumbnail recipe12 invalidates old native portraits. Retail-version transfer,
remaining sorting/depth limitations, continuous idle, gaze, gallery/cache and
independent animated GLB/Blender qualification remain open. See the compact
`tesv-le-hair-a2c-caller-trace-20261026.md` source proof in the same folder.

The DDX GUI previously collected checked rows but converted the entire directory.
It now converts only the captured checked paths, honoring layout/overwrite and
partial success, preserving originals and retiring cancellation/replaced-source
progress.13 selected-route regression cases pass. Atlas sidecars are explicitly
unsupported by this new route; existing directory/CLI behavior is unchanged.
Interactive DDX acceptance remains open. Row10 also credits committed DMP terminal
handling2b15ac0fd, the repaired busy-shutdown case, and accepted repacker
menus-nodonor/esp/bsa-misc oracles. ESM, donor menus, music, video, four larger BSAs
and current GUI optional-packing outcomes remain open.

The prior bounded native terrain delivery remains accepted at BMT6b17b40e9:
original Fallout3 TranquilityLane100cells/400quadrants/26textures, actual1024px
capture in38.13s and51focused cases. Its dark ring follows original LAND VCLR;
full world, water, placed objects, weather and original lighting parity remain open.

The before/after card `sample-bmt-lydia-hairline-blend-20261026` is now published
after the owner's23:49manual restart. Both served PNGs match the original capture
hashes above. All prior105items and99current feedback records remain intact.

Next work: remaining native actor/world and conversion obligations retain priority;
complete named M2/platform and M3 recovery gates in coherent batches. Current GUI
checks wait for renewed desktop availability; no permission is assumed after18:00.
M1 remains1/6 closed. November1 remains at risk; November14 and all acceptance
requirements remain unchanged. The completed hair/DDX batch released its SDK/GPU
slots; the NMT batch also completed and retired. The next BMT integration is reserved.

## Current committed sources and preserved work

Consumer identities verified October29 at01:55CDT; canonical Shared refreshed to
its qualified DevTools checkpoint October29 before
this documentation commit. These are recorded committed identities, not new acceptance claims; the Current work section
above governs uncommitted integration work and its qualification. For all four
consumers, the HEAD gitlink, index gitlink and checked-out Shared HEAD agree.

| Canonical repository | Current HEAD | Exact Shared pin |
| --- | --- | --- |
| `C:/dev/Multitool/Multitool.Shared` | `f35e2b8e08d8218ca911d58ce1c4a3cc0525a9e1` | Canonical source |
| `C:/dev/Multitool/AweMultitool` | `c37d4e7746f4d37e8ea848e67146ab17f1fe4e42` | `1776b3766775e36799783499ea64ac380e3e774a` |
| `C:/dev/Multitool/NeversoftMultitool` | `7a3d76eb758385de026ea460465df591b3289ede` | `3aa8ca99840569d3d540945ee95acc5ef5d42f66` |
| `C:/dev/Multitool/BethesdaMultitool` | `d9be3b4128d4a1b205d90e99f913633e4caf1738` | `a4fabf5bec02f2d55836df33ee64618bac21b635` |
| `C:/dev/Multitool/OTWINRe` | `b9d338989b1e125d7671ae2d46aeee729cd9c780` | `b9b337b7f3707a6bc9fb6ec651b8ad06ad2323d4` |

BMT's committed/index/checked-out `src/DDXConv` pin likewise agrees at
`ef1ca6494b1ac08d89eac7a3ab5fb465e060276b`. Existing owner and peer work remains
preserved; the identities above do not qualify dirty source or advance any receipt.

### Historical acceptance table through October 27, 2026

The following table is retained verbatim as historical acceptance through
October 27. Each receipt retains its recorded source, pin, product and scope;
wording such as "current" inside these historical entries refers to that dated
checkpoint, not the current identities above.

| Repository | Implementation checkpoint | Exact recorded Shared pin | State / evidence boundary |
| --- | --- | --- | --- |
| Shared | `19931d5d3996a6f179a793ec260d96ef2543b9a8` (single-source Vorbis waveform correspondence; prior4abfd193 diagnostic/331d8006 recipient instructions) | Canonical source | NMT qualification passed: Full gallery/windows builds,21 native cases/361 assertions and actual narrow-window panel switching. Owner refactor and inherited coordination/evidence changes remain preserved and separately unqualified. |
| AWE | `a9955e9` (texture preview sizing and scoped ownership annotations); prior013b4a6 Recovery wrapping/narrow switching; priorbe37607 EOM lighting,90c8c8255 original idle/head binding and647b0d1 common journey | `f508cd0ed8cc118e9fd3283b5983b44817541dfb` | Current shell source/pin committed. Texture sizing plus17 scoped ownership annotations pass one Full Windows integration build in167.80s (4266warnings/0errors). Actual native Textures preview remains visible at717x933, search/actions are reachable, collapse/reopen and maximize retain the filter, and the preview fills expanded width. Normal close and byte-exact preferences verified. Receipt: awe-shell-20261026/gui-r3-result.json. Earlier013b4a6 Full Windows and live pseudo-localized Recovery wrapping at725px/1486px remain credited. Current Full Windows publication and bounded published CLI checks passed October27; higher DPI and current published layout remain open. Loaded-source window isolation passes on earlier be376074 publication: source, checked selection, search, preview and open Details survive a second instance, and both close normally with unchanged preferences (isolation-result.json). Preferences restored byte-exact and rebuilt instance closed normally. Receipt: TestOutput/deadline-platform-20261024/awe-shell-20261026/gui-fixed-r2-result.json. Earlier lighting and publication evidence below retains its recorded source. Five lighting/cache/test paths were committed atbe37607 with pin9f1b50ec.20distinct affected cases pass (19 retained from initial run plus one repaired fixture retry), portable/Tests17warnings0errors, Windows1m54.65s43warnings0errors. Root inspected actual512px native production portrait; owner approved this sample in feedback106; it is archived from the active review queue. October26 production gallery/native model, checked list/thumbnail continuity, explicit original1.950s idle playback, Jimmy source replacement and return, and normal close pass at1486x933. Receipt: `TestOutput/deadline-platform-20261024/awe-eom-gallery-20261026/gui-result.json`. No cold/warm disk-cache telemetry, original-engine-light or animated-export acceptance claimed. Earlier be37607 Full Windows publication completes in420.16s;115081286-byte executable SHA2562581d8f4f52842fc9f44ba4a1d901ae299c558a4c320aa0a07cd6483a5c265e9 passes help/preferences/capabilities,28operations,94notice copies and7native identities. Preferences and source/pin/locks remain unchanged. Actual published native startup, Settings and normal close accepted October26; startup screenshot/text retained alongside the publication receipt. Receipt: TestOutput/deadline-platform-20261024/awe-current-windows-publish-20261026-r1-result.json. Earlier receipts retain their recorded scope. |
| NMT | `8dd569c6cfae7385d554e97a9bbac794ea3edf88` (license-copy notice; prior1b854061 QB/TRG runtime localization) | `a87adbe375331190f95b9c640ba4b15c77cb680a` | Image runtime localization passes12cases/9methods with Full Tests/portable2498warnings/0errors and Windows1015warnings/0errors; source/collision/cancellation and decoded pixels preserved. Only3files committed,215inherited dirty entries retained. Receipt: TestOutput/deadline-platform-20261024/nmt-image-localization-20261026/. Audio localization passes25focused cases and Full Tests/portable plus Windows builds. Prior9c006e7c October26 Full Windows publication passes5m52.27s; published129873725-byte executable SHA2564e446d050fbfe775f6d51fd1d807a3faaa403e0efe4973ed7f4b15f99f536aee passes root/archive/capabilities help and72-operation JSON with empty diagnostics.12 required notices and native provenance match. Actual1436x893 published GUI preserves Archive icon, readable normal/expanded wrapping caption and accessible name, route, System-default restoration and normal close. Initial launcher extraction-path failures are retained; same unchanged executable passes after an existing normalized Windows extraction base. All213 inherited regular files remain byte-exact. Receipt: TestOutput/deadline-platform-20261024/nmt-current-windows-publish-20261026-r1-result.json. Prior narrow-panel, mesh, VID1, map, texture, operation and keyboard journeys remain credited. Higher-DPI,listening/synchronization,current Linux,quality and independent exports remain open. |
| BMT | `83f5ef45ffa9921c53f46ea8cc0e110f8091929d` (terrain checkerboard; priorfa5f44a30 bounds guard,03786afa3 FIRE-1,c837ea76e PSP tiles; priorc0357b458 Shadowkey textured zones/lit floor plans; prior79db4e8e4 matching model-family animation and native CLI samples; prior7983d86bc companion/material model-tile identity; prior48d99367b native model CLI,1d2af62bd static persistence,4d59fcebc native tiles,bc2b46cbf named previews,8cb516243 world capture) | `7cd2f98c542489e5ee667b80ee474100fed01b07` (qualified PSP tile boundary; retained waveform/diagnostic backports) | R10 dagger/dependency checkpoint accepted:63distinct focused cases, locked Windows and actual Aela fullbody/portrait/bounded playback plus visible dependency warning. Plain Actors startup completion is committed and GUI-accepted at07d6d2975. Current R9 portable/Windows and18 focused source-publication/logging cases pass; original Lydia GUI composed neutral motion, pause/resume/restart, first-event stop, revised row layout, portrait and normal shutdown qualify. Native10s video and scoped acceptance are under bmt-skyrim-initial-pose-20261026; source bytes unchanged through54fd705f2/80db92edf,12peer paths preserved. Aela sheathed-dagger context and source-reload automatic tab restoration remain open. Earlier970f96749 hair/DDX batch passes107cases/71methods, Fast portable35warnings/0errors and Windows62warnings/0errors. Actual same-source512px Lydia portrait removes stepped hairline bands in93.34s;263124-byte transparent PNG. DDX checked selection/partial/cancel preservation qualifies in13cases; GUI remains open. Earlier6b17b40e9 native terrain capture passes51cases/22methods, Fast portable35warnings/0errors and Windows62warnings/0errors. Original TranquilityLane1024px native terrain draws100cells/400quadrants with26textures,319950-byte PNG; all original and frozen inputs preserved. The black ring matches original LAND vertex colours; full-game lighting/world parity is not claimed. The prior1024px diagnostic retained bands; original-source blend correction19fbf2cba removes them at512px. Supersampling remains unapplied. Prior functional checkpoint6389af243:80affected cases/32methods (77synthetic+3original), Fast Tests/portable35warnings0errors and Windows62warnings0errors pass. Actual original Lydia full/portrait capture automatically prepares the authored fresh initial pose; both512px hardware images pass with transparent backgrounds. Original TranquilityLane CPU preview passes100visible cells (70default planes),363x330pixels. This is static initial-pose/2Dpreview acceptance, not continuous idle, GUI or animated export. Documentation-only follow-upb26468677 changes no executable behavior. Prior340+2 body-input/mixer qualification remains credited. Prior project-selection108+1 acceptance is retained. Current speech checkpoint:130+1 tests,88 Shared codec cases,WindowsR2 and named pause/seek/layout GUI pass; single-source waveform mismatch repaired and actual centered-overlay paused-seek/actor GUI accepted October26; see gui-waveform-r4-result.json. Prior actor shell acceptance: Four layout paths committed after Fast Windows62warnings/0errors, existing accessibility1/1 and actual1436x893 GUI: keyboard selects all3 actor sections; expanded labels wrap; source/Mazoga/checked1/seed42/Inventory remain through language changes; four sidebar icons and accessible captions remain visible; Archive routing and normal close pass. Two peer files preserved. Receipt: TestOutput/deadline-platform-20261024/bmt-actor-shell-20261026/sidebar-gui-result.json. Prior7880fc51e accepts53cases/25methods and original Mazoga level20/seed42 CLI capture with8concrete rows/19parts; GUI accepts repeatable10exposed rows/equipment,authored restoration and clear feet. Prior recorded recursive locked Full Windows publication passes12m44.14s;131363933-byte executable passes published help and original DialogueViews JSON (9nodes/12links), with84 delivered artifact identities and3 native origins matched. Shader pack127permutations and GeneralUser bank/notices are present;29 build inputs, locks and2peer files remain unchanged. The first postcheck assumed an incorrect bank output path; correcting that harness lookup required no rebuild. Receipt: TestOutput/deadline-platform-20261024/bmt-current-windows-publish-20261026-r1-result.json. Warm cache,moving idle/gaze,higher-DPI,whole TB4,independent exports and broader quality remain open. |
| OTV | `11923e1d32a64d40f72a24a36e09b4ffb8fdb194` (license-copy notice; prior73aaef9e accessible tree names) | `ac858b2a4ffb9e8d4211984edb5dd4f56559535f` | Current Full Windows publication is reusable: TestOutput/deadline-platform-20261024/otv-tree-accessibility-publish-r1-result.json; executable110197478bytes, SHA25625b9f095260dceeeeb4b4759bc9fbeda46254364b153a95f208da36c22a6acfd. Recorded post-build whitespace-only cleanup does not change behavior. Supported common GUI journey accepted October25. October26 current published help, capabilities JSON and original OREGON32.DLL read-only scan pass; all521 resource records match the retained catalog exactly. Three children exit normally with empty stderr; exact exe,source/pin,4preserved files and original input remain unchanged. Supplemental receipt: TestOutput/deadline-platform-20261024/otv-current-published-cli-20261026-r1-result.json. Prior portable/tests, Linux and native-notice receipts retain their recorded source scope. Linux8e505074 acceptance remains reusable: the five changes through73aaef9e are two excluded GUI files and three Windows-only notices, with identical portable configuration/dependencies/pin. Retain the original executable identity, not a new-build claim. Higher-DPI,listening,quality and final rollout remain open. Four inherited files remain preserved. |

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
October26: the owner confirmed the new Multitool Core refactoring pass (1405 canonical Shared dirty entries observed) and installation of the REA MCP server. Preserve this owner work separately from the current rendering checkpoints; it is not yet qualified by these consumer builds. Consumer pinned copies remain unchanged. Use the installed REA tools for specific unresolved engine behavior when needed; no new setup is required. October26 bounded source review found no ordinary public-signature changes across761 changed source files and confirmed default inclusion of11 added files. It found one concrete regression: removed gallery ListPanel resource still required by ViewMode. Foundation restored its exact HEAD definition, leaving no net source diff for that XAML file. This is source repair only; the whole refactor still needs its own Windows integration. ImagePaletteEntryPresentation losing partial is not a demonstrated defect: exact installed CsWinRT2.2.0.48161 source gates generate nothing for this class with no eligible interfaces; CsWinRT1028 likewise requires an eligible interface. No precautionary edit or additional build was made for that finding.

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

## Historical October26 integration evidence

The Current work section above governs execution; these dated receipts retain their original scope.

**October26 18:10 active checkpoint.** BMT `b35702c5f` commits the40-file original
Skyrim authored-body/equipment batch on unchanged Shared `8fe0f494`. Typed body
blend relationships, strict DNAM/raw-GMST evidence, occupied-slot owning-armor
identity and native normal/additive transform arithmetic are integrated. All340
focused cases/156methods and2original-source cases are accepted with zero skips.
The first run passed339cases and exposed one malformed synthetic relocation;
only that fixture changed, followed by its passing retry. No reader check was
loosened. Tests/portable passes35warnings/0errors; fixture-only rebuild26/0;
Windows Fast passes366.11s,62warnings/0errors. Source/deployed-product identities
match and both peer files remain byte-identical. Independent reader/mixer review
found no concrete defects. Receipt: bmt-skyrim-bodymix-20261026/qualification-result.json.
This does not claim automatic pose, live-engine image parity or exported animation.

October26 21:00 integration checkpoint: BMT commits the qualified feature work in
separate checkpoints: `85122beb2` default terrain (52paths), `dfec3717b` authored
Skyrim initial poses (85paths), and `6389af243` bounded windowless world preview
(5paths). `b26468677` then closes36 named XML documentation targets in8files,
with228 comment-only additions. No unrelated code was staged. Both peer files
remain byte-identical; they are the only remaining BMT dirty entries. The exact
Shared pin remains `8fe0f494cf574a1db80a0756db90ee144c577365`.

The affected integration batch passes80cases/32methods:77synthetic and3original
source, zero failures/skips/duplicates. Test XML matches the explicit class and
method selection. Fast Tests/portable passes35warnings/0errors in7m17.93s;
Windows passes62warnings/0errors in12m12.72s. Source/deployed DLL/PDB identity
checks pass. Prior496cases/246methods remain credited for unchanged behavior;
they were not rerun. Existing warnings remain M6 debt. The later XML-only commit
was reviewed and parsed without another functional rebuild.

The prior actual Lydia failure exposed an invented reference-world equality gate.
Original-byte comparison and native SetTargetImpl/CreateBoneMapping proof show
name binding, followed by generated localT/Q application with retained NIF scale.
The corrected binder preserves finite/uniform-scale/structural guards and actual
sampler/export bounds; it does not substitute a female rig or introduce retargeting.
Both original male-rig/female-geometry and composed-Lydia regressions pass.

Fresh hardware CLI captures now pass for original Lydia full actor and portrait:
each512x512, Rendered1/Skipped0/Failed0, NVIDIA RTX4080, zero desktop input, original
metadata unchanged and owned processes retired. Root inspected the images: the
standing equipped pose renders with dark hair, and all four corners have alpha0.
Full PNG105297bytes; portrait262382bytes. These are actual source-authored static
initial-pose images, not continuous playback, GUI acceptance or exported-file proof.

Original Fallout3 TranquilityLane `000244A7` now has a bounded CPU preview of100
visible cells:70engine-default planes plus30authored/runtime/BTD height cells,
363x330pixels,11682bytes. Missing/hidden terrain is transparent (10890pixels).
The existing authored heightmap export is unchanged. Palette/coverage/water,
exact selector/bounds, two-pass cancellation and atomic PNG publication tests pass.
This qualifies2Delevation only; textures, objects and native3Dterrain remain open.

Evidence is under `TestOutput/deadline-platform-20261024/bmt-skyrim-initial-pose-20261026`:
inputs-r6,selection-r5,test-build-r4,tests-r4,windows-r4,capture-r3 and
world-preview-r1 receipts; actual images are lydia-full-r3/HousecarlWhiterun.png,
lydia-portrait-r3/HousecarlWhiterun.png and tranquility-lane-world-preview-r1.png.
The unused documentation patch and empty failed-capture directory were removed;
failure logs and compact original-source proof remain.

The initial-pose investigation made measurable progress before its22:10 decision
checkpoint and is committed for this profile. Next background action is a bounded
reuse check for native3Dworld CLI capture, through the existing renderer. Other
profiles, continuous animation, actor gallery/cache and independent GLB/Blender
qualification remain explicit work. GLB still refuses unqualified initial-pose
export; no fidelity tolerance or work limit changed. No SDK/GPU/GUI workload remains.
Desktop permission expired18:00; do not reopen windows or send input.

M1 remains1/6 closed. November1 remains at risk from remaining rendering/export,
domain and quality/platform qualification. November14 remains the hard deadline.

Prior accepted checkpoints follow; their source and scope remain credited.

**October26 17:38 active checkpoint.** AWE `a9955e9` commits the texture preview sizing
and17 narrow ownership annotations on exact Shared `f508cd0e`. One Full Windows
build passes167.80s (4266warnings/0errors); actual native preview remains visible
at717x933, search and actions remain reachable, and the filter survives preview
collapse/reopen and maximize. Normal close and byte-exact preferences verified.
Receipt: awe-shell-20261026/gui-r3-result.json. Earlier013b4a6 Recovery wrapping,
pseudo-localization and keyboard checks retain their scope. Higher DPI remains open. Loaded-source isolation now passes on the earlier be376074 publication:
the owner completed the picker; a checked green-image selection, search, preview
and expanded Details survive a second independent instance's navigation, search,
panel collapse and normal close. Both processes retired, preferences byte-identical.
Receipt: awe-shell-20261026/isolation-result.json. Windows Settings exposed no
targetable automation window; no scaling setting changed and no DPI claim follows.

BMT's23-file authored Skyrim project/character-selection batch is committed at
ea499ca49/Shared8fe0f494, frozen source38e98b67. Independent review caught and repaired
fallback after an unreadable winning source, with two focused regression cases.
One serialized Fast Tests/portable build passes314.30s (35warnings/0errors),
108focused cases and1original-Lydia case pass with zero skips/failures, and the
Windows build passes397.74s (62warnings/0errors). Product/source identities match.
No pose evaluator or automatic thumbnail behavior changed. Native tracing now
establishes weapAdj = clamp(weight/100 * fBodyMorphWeaponAdjustMult + eligible
occupied-biped-slot ARMA adjustments,0,1), native multiplier default0.5, DNAM float
offset8. Original Lydia's body addon contributes0.2, so weight alone is insufficient.
The next source-only batch carries DNAM evidence, reads all four authored body-blend
children/masks and implements native normal/additive mixing. Existing graph startup,
selected setting/equipment context and automatic portrait integration remain open.

The existing AWE Full log has18344distinct diagnostics:17791brace/format entries
and553others, including187ownership/disposal diagnostics. These are findings to
triage, not187proven leaks. Scoped ModelsTab lifetime review found16ownership-transfer/async-disposal false
positives and1deliberately retained managed-only semaphore. Six AWE files now
carry17narrow diagnostic annotations (30added lines, no functional change),
source-reviewed and accepted in the same a9955e9 Full Windows integration build; no separate
compile is scheduled for these annotations. Broad formatting remains grouped M6 work. No extra compile is scheduled
for diagnostic collection. M1 remains1/6; November1 is still at risk from actor
pose/export fidelity, remaining domain bindings and final quality/qualification.

Prior accepted checkpoints follow; their original source and scope are retained.

**October26 16:39 active checkpoint.** BMT `228780b2c` commits the original Boone batch with130 affected
cases and1 original selected-NPC/BPTD case, the affected Fast Windows build, and
two actual native complete-actor speech captures. The first capture is audio start
with original preroll pose, not neutral rest; the second is at3.297seconds.
Original FNV INFO00096530 response1 shows facial/head change, the selected head
node and complete equipment. This is native source playback, not independently
qualified GLB/Blender or original-engine image parity.

The follow-up Fast Windows build passes7m55.16s,111warnings/0errors. The rebuilt
GUI accepts paused preparation, explicit pause holding82.39%, paused visible-track
seek to35%, playback to end, Dialogue departure/reset and normal close. The
1436px layout puts transport beside the portrait;672px stacks them with reachable
scrolling. Pseudo-localized source details and speaker labels remain available;
the original language preference is restored. The exact Vorbis codec omission is
repaired by Shared66b32631, consumed through narrow backport a6bde4d4. The original
waveform refusal is now diagnosed: native AudioTrack reports decoded PCM while
the same original file probes as Vorbis; both are24000Hz mono with unknown language.
Shared4abfd193 passes89focused cases, and the narrow diagnostic library build
passes34.39s. Its first deployment guard rejected a reference-assembly hash change;
a deploy-only continuation retained identity, dependency and resource guards and
reused that build. Actual GUI confirms the mismatch and closes normally. The
waveform-only single-occurrence correction is now committed at19931d5d with111 passing cases.
The original first build postcheck rejected a source-freeze drift caused by the final
negative test row; its failure is retained. Existing compiler PDB checksums proved
the compiled final sources, and the111 cases passed without another compile.
BMT narrow stable-line pin8fe0f494 is committed atde6f2d000 after one normal
Windows build (9m20.30s,111warnings/0errors) and actual GUI qualification. Original
Boone response1 now renders the waveform with the seek overlay vertically centered;
a paused waveform click reaches40.5%, changes the facial pose and holds position.
The full actor/equipment remain present; normal close leaves no app/decoder process.
Receipt: gui-waveform-r4-result.json and actual gui-waveform-r4-paused.jpg. Audible
sync, FO3 equivalence, gesture and complete M5 acceptance remain open.
Evidence: `TestOutput/deadline-platform-20261024/bmt-fnv-head-20261026/`.

The scheduled AWE/NMT/BMT Linux batch completed successfully at the recorded
committed inputs. NMT original image tests/conversions and the published CLI
checks passed; BMT's named published CLI checks are not a Linux test-suite claim.
The original2GiB WSL configuration is restored and the owned distribution is
retired. The current AWE published Windows executable also opens the native shell,
reaches Settings and closes normally; no preferences were changed.

NMT Audio runtime localization is committed at `a8c316ac`:11 authored resources,
captured invocation catalog, original conversion/diagnostic/cancellation policy.
Full Tests/portable passes7m06s,2503warnings/0errors; all25focused cases/19methods
pass; Full Windows passes6m09.86s,1024warnings/0errors. The first test invocation
rejected obsolete report flags before execution; corrected flags reused the same
accepted build. All215other working-tree entries remain preserved. Existing
warnings in AudioCommand are on an unchanged legacy block; whole quality remains
open. Mesh runtime localization is committed at8dd07e88; ten statement-scoped
audio ownership annotations are committed separately at76b9651c. The combined
Full Tests/portable build passes6m49.30s,2498warnings/0errors; all126cases across
76methods pass10.65s with zero skips; Full Windows passes5m59.95s,1015warnings/0errors.
All252frozen input hashes and215inherited entries remain unchanged; original PSP
regressions pass. Five new M6 findings remain: MeshCommand.cs426 CA1068 and
MeshCommandLocalizationTests.cs88,126,148,181 CA1849. No post-test source change
or broad analyzer-quality acceptance. Shared waveform correction and BMT stable-line integration/GUI now pass; the
serialized SDK/GUI batch is returned. No repeat compile or upstream suite is needed.
The source/relink inventory now binds current AWE/NMT/BMT Linux and NMT Windows
payloads while retaining the explicit OTV reuse. Shared `331d8006` commits recipient
sidecar/path instructions; the historical material bindings remain unchanged and
final recipient layout/terms and M6 remain open. Preserve owner Core refactor, NMT inherited files and two BMT peer
files. GUI permission lasts until6PM Central. M1 remains1/6.

NMT's complete CLI-help localization is committed at `1c098027`:660 authored
command/argument/option descriptions plus4root labels use the existing catalog;
all801prior resources and the original English descriptions remain unchanged.
The Full Tests/application graph passes9m31.46s with12966warnings/0errors;
17focused cases/15methods pass, and one Full Windows publication passes7m54.10s.
Published root/archive/glb-render/gbc-sprite-oam help runs without diagnostics;
all72capabilities are byte-identical to the portable application's machine JSON.
The publish log has4586warning lines, none on changed lines; repository-wide
quality remains open. Source review found no blocker. All211initial dirty entries
(including202inherited paths) were preserved, the110owned files were staged
explicitly and the exact Shared24aa pin is unchanged. Receipt:
`TestOutput/deadline-platform-20261024/nmt-cli-help-r1-result.json`.
General CLI runtime messages outside Archive and current Linux execution remain
open; this closes the authored-help extraction cohort, not M2 as a whole.

Historical next action (October26 18:10; superseded by Current work above): integrate the prepared original-Skyrim fresh actor pose into the existing viewport and thumbnail path. BMT b35702c5f input/mixer batch is committed and qualified; preserve explicit animation precedence and all source dependencies. AWE a9955e9 texture sizing/ownership and loaded-source isolation remain accepted at their recorded sources. No GUI after18:00; use CLI/windowless paths. Preserve owner refactor,215NMT entries and2BMT peer files. Reporter still needs a dependency-preserving proof change before another full conversion. Review-server restart remains pending after automatic approval rejected stopping PID96816. No unrelated refactor or repeated accepted suite.

NMT bd095575 is GUI-qualified after one app-only locked Full Windows build (5m33.09s,1021warnings/0errors). First Hash acceptance immediately enables Export; accepting both fixture rows shows queue complete and exports2entries. Canceling original credits conversion returns its row to Pending and leaves no partial output; normal close leaves no app/FFmpeg process. Clipboard contents were not independently read. All202 inherited files remain byte-exact. Receipt: `TestOutput/deadline-platform-20261024/nmt-journey2-20261026/ui-repairs-inputs.json`; actual before/after captures remain in that bounded folder.

BMT actor/domain GUI at dc2f858ab used the original FalloutNV.esm, not an extracted fixture. Boone00092BD2 exposes stored statistics and six authored entries; level20/seed42 retains those items and the correct visible equipment. Rifle navigation opens WEAP000CE549 and returning preserves actor/mode/level/seed; authored mode restores. NCR Trooper000D8040 inherits from000D7F2C and labels eligible candidates versus generated items. Repeating seed42/level20 gives the same nine exposed row strings and48-stack summary; the complete48-row result was not compared. Unknown defining-plugin provenance stays unavailable. Normal close retired the process. Text/link contrast is repaired at ac6bc0d27. The final app-only Fast Windows build passed59warnings/0errors in5m50.03s; Dark/Light inventory links are readable and native reference navigation opens the exact weapon. Statistics/details retain the earlier Dark/Light pass. Two failed hyperlink-resource candidates are recorded honestly; the final child uses the proven primary text brush and an underline. Original System default restored, process retired, inherited peer files preserved. Readability receipt: `TestOutput/deadline-platform-20261024/bmt-domain-gui-20261026/readability-final-check.json`. Receipt: `TestOutput/deadline-platform-20261024/bmt-domain-gui-20261026/result.json`. No whole M5 closure.

The reduced native VID investigation reproduces both48kHz stereo startup failures while both44.1kHz controls play. Increasing the audio partition from2to3 within the same total did not fix either48kHz case and was reverted byte-exact. The retained candidate sets MediaPlayer.RealTimePlayback only for application-decoded inputs before Source assignment, leaving original limits, timestamps and ownership intact. All four startup profiles and the existing16-check seek/replay/departure/replacement/retirement probe pass; Play intent is observed immediately. Full app-only WinUI and gallery builds pass1944/3051warnings,0errors; owner refactor is not thereby fully qualified. Evidence: `TestOutput/deadline-platform-20261024/decoded-preroll-20261026-r1` through `r3`. Original NMT movie adoption is accepted separately at ba60bcf3 as recorded above; the reduced probe alone does not establish consumer acceptance.

**October 26, current integration batch (09:14 CDT):** M1 remains accepted;
M2-M6 stay open. Mesh/map rendering and thumbnails, including complete actors,
remain the two feature lanes. AWE and OTV common-journey acceptances remain closed.

Owner feedback corrections are delivered locally. BMT6884b6b47 changes native
portraits from45 to30degrees and invalidates the old cache recipe;25cases/15methods,
Tests/portable, Windows and original Lydia/Boone captures pass. AWE90c8c8255 commits
verified EOM source-local idle, indexed posed-head crop and optional front-directed
studio light with Shared9f1b50ec;67affected/retained cases, Windows and three original
CLI images qualify that scope. GUI/cache, gaze and original-engine lighting parity
remain open. Initial failures are retained.

The review page at http://127.0.0.1:8768/ now has104cards/241aliases. The latest
additive update adds Mazoga full/cropped native images, actual selected GUI and
the explicit remaining toolbar-overlap issue; all103 prior item records,236aliases,
8resolution dispositions and107feedback events are preserved. Reviewed and resolved
items stay in history. The owned hidden loopback server is PID96816; token and
feedback remain unchanged, with no forced browser reload. Activation receipt:
`TestOutput/foundation-owner-review-20261018/prepared-bmt-oblivion-mazoga-20261026/activation-r1.json`.

NMT keyboard/live-language acceptance at43ec970d remains credited. Responsive
panel integration is now committed at28d66e00/exact Shareda87adbe3. Full gallery
and Windows builds pass; the native panel probe passes21 cases/361 assertions.
Actual Meshes GUI at935x893 keeps the preview and controls visible: opening
Files or Options collapses the opposite side when the minima no longer fit.
Both reopening directions and normal close passed; all213 inherited regular
files remain byte-exact. This is not asset-rendering or higher-DPI acceptance.
Crowded inspector tabs and the expanded pseudo-language Archive Extractor
navigation label remain open. Two compact after-fix screenshots and
results: `TestOutput/deadline-platform-20261024/nmt-narrow-workspace-20261026-r2/gui-result.json`.

Oblivion Mazoga00085969 source query confirms the winning Shivering Isles skeleton,
original base idle.kf and71 time-zero overrides; TES4 Head/Hair slots differ from
Fallout headwear. The six-file portrait/CLI/cache change is committed at9a59fa525:
63 focused cases/24 methods pass; Fast Tests35 warnings/0 errors and Windows62/0.
Both actual512px CLI renders pass visual inspection. The original GUI generates
a right-facing portrait from the full actor, loads armor/shield and retains checked
selection across list/gallery views; one cold cache store and normal shutdown pass.
The GUI animation toolbar overlays boots/feet, so full-viewport framing remains
open and is being repaired alongside explicit CLI level/seed parity. The authored
leveled weapon still requires level context; no fully generated gear, moving-idle
or gaze claim follows. The existing default loader correctly falls back to idle.kf;
its optional mtidle.kf probe warning is not a missing-idle defect. Receipt:
`TestOutput/deadline-platform-20261024/bmt-oblivion-mazoga-20261026/qualification-summary.json`.

OTV73aaef9e now has its local native-image source-access binding to the existing
21-input material set and unchanged notices. Four earlier bindings are preserved;
compiled source versus later whitespace-only commit is explicit. No archive or
package was created. The existing NMT Linux8f23bde5 publish now has its matching
local source-access binding too, preserving all21 inputs and five Windows bindings.
Its historical Linux execution is credited only to that recorded checkpoint;
no new WSL, SDK or platform execution occurred. Final release, recipient access,
current Linux qualification and applicable terms remain open. Sidecars:
`TestOutput/deadline-platform-20261024/otv-tree-accessibility-publish-r1/IMAGE-NATIVE-SOURCE.md`.
`TestOutput/deadline-platform-20261024/nmt-linux-crosspublish-r1/IMAGE-NATIVE-SOURCE.md`.

AWE be37607 completes the requested thumbnail light change with20distinct passing
cases, Windows compilation and root-inspected actual512px production CLI output.
BMT547b00b94 commits feedback105 corrections: glasses no longer classify as hair
from a parent folder, A2C preserves opaque head backing, portraits turn from30 to15
degrees with brighter front-directed light, and recipe6 invalidates the old artwork.
All53focused cases including4WARP pass; locked Fast Windows9m48.33s62warnings0errors
and original512px Boone/Lydia CLI captures pass. Root inspected both and measured
opaque alpha in the reported lens/hairline regions. The first Tests build failed on
two incomplete new test fixtures; its four required-property errors and test-only
repair are retained. Transparent silhouette alpha normalization is now corrected
at dc2f858ab, with30focused cases, Windows build and original Boone/Lydia captures.
Owner feedback106 approved the new AWE thumbnail sample and107 approved the BMT
replacement; neither approval closes GUI cache, gaze or animated export acceptance.

PSP sky integration is committed as693abfaf7 in15disjoint paths.32distinct cases
pass (31 initial plus one repaired stale inspection-oracle retry); locked Fast
Windows5m39.73s62warnings0errors. Actual native CLI Hub_1 now shows the authored
sky; Rhalta_2 without a sky remains byte-identical. Exact Sharedac858 is unchanged.
Receipt: TestOutput/deadline-platform-20261024/bmt-psp-sky-20261026-result.json.
Fog, animated UVs, additive-as-Blend, MatFX dual passes and CSimpleAnimation remain
open. PC head-animation evidence includes target lookup and P*S composition;
the per-frame speech producer/copy remains unproved.

The original-Skyrim explicit-HKX GUI journey now passes at693abfaf7: Lydia full
actor/equipment, native gallery portrait,9.13s idle, pause/seek/resume, invalid-path
retention, clear selection, Skyrim-to-FNV source replacement and normal shutdown.
Actual6s GUI animation video and two pose screenshots are retained in
TestOutput/deadline-platform-20261024/bmt-hkx-gui-20261026; result.json records scope.
Boone renders after replacement with no clip carried over. Skyrim disk cache is
still explicitly UnreviewedGame; cold/warm cache is not accepted. Invalid animation
input retains the preview; the misleading renderer-unavailable heading was removed
in dc2f858ab and Windows-compiled, with its affected GUI recheck still open. The
GUI process exited normally03:42 and released the build lease. No animated export
or automatic idle/gaze acceptance follows from these native checks.

Bethesda resumed October26. It prepares row12 and BMT row14 map/mesh parity
packages under TestOutput for Foundation integration (option i), keeping pins and
Shared untouched. Foundation retains the portrait camera/recipe/capture paths,
actor/HKX/speech integration and all Shared boundaries; peer must name exact staged
paths and concrete remaining parity failures. README/CLAUDE catch-up is committed.

Shared47db66aa commits background depth phases and physical sampler interning;
24aa3697 adds exact-composition authored clears. The former passes98cases/38methods,
Full builds and actual D32/D24 windowless checks; the latter adds one passing case
and retains649Full Tests warnings/0errors. Physical sampler equivalence preserves
all logical indices/materials and the unchanged2048descriptor cap. The prior real
Warehouse failure is retained, not relabelled as a pass.

NMT43972ecb commits the six-path default-restart placement correction on exact
Shared24aa3697. Original Xbox code proves the object bank is a model library;
Warehouse now places six barriers and24boxes from the selected startup pulses.
Fifteen absent references are unlinked or kill-only and are not startup objects.
R10's22/23 failure was the Vans test's broad JOW prefix: independent original
DDM/PSX inspection found nine structures plus four authored graffiti. R11 pins
all13 exact names, original slots and transforms, without changing production.
The corrected23cases/8methods, Windows5m13.67s38warnings/0errors, both original
native CLI captures and both512px production thumbnail/cache paths pass. Root
inspected allfour images; Warehouse framing improves and Vans authored structures
remain. All202inherited files are unchanged. R8 before-image and R10 failure are
retained; R9 was never run. Original Warehouse/Vans native GUI acceptance now passes:
render/thumbnail/frame, named object picking/source reveal, sky unpickable, selection
retirement, cancelled replacement, actual replacement and normal close. NMT9d4c5afb
fixes initial pane proportions and selected/empty visibility messages. Fresh GUI
found a list-width regression; explicit header/items binding and200px filename
minimum correct it. R2 Windows app-only build passes3m59.16s35warnings/0errors;
producer/runtime DLL SHA352495a943c30d1072f98c2e47d498a570f855ce69d12522c1f54724b431561e
matches. Actual R2 list/thumbnail, aligned metadata scroll, source-clear caption and
normal shutdown pass. Two-file independent WinUI review has no actionable findings.
Receipt and actual screenshots: TestOutput/deadline-platform-20261024/nmt-ddm-gui-20261026.
Narrow-window resize attempts did not alter bounds and remain unqualified. Broader
game parity, whole application journeys and independent exports remain open.

The subsequent October26 NMT common-journey batch uses the same9d4c5afb Fast
executable. Original THUG2 Xbox skeletons.prx extraction passes all58 members
against an independent PRE3/LZSS byte oracle. THPS2X Default.PSX checked-container
export preserves the hidden checked selection and produces exactly two PNGs;
both are pixel-exact against original indices and256-entry palettes. Data
inspection retains its selected TapePickup node and filters across tool changes;
all32TRG exports match independently read node indices, offsets, types and named
field strata. The authored Unpack damaged-archive case reports one success and
one error, preserving three valid files and emitting no failed member. Separate
application instances retain independent sources/results; normal closure of one
does not retire the other's state. All owned GUI instances then close normally.
Receipt and six screenshots: `TestOutput/deadline-platform-20261024/nmt-journey-20261026/result.json`.
This does not qualify active cancellation/shutdown, cleanup-failure retry, Hash
accept/export, bitmap width/checked export, stereo/video synchronization or
narrow/high-DPI layouts. Row5 and the whole M3 milestone remain open.

BMT's explicit original-HKX actor/CLI candidate preserves four inherited files.
R2 compiled and passed84/85cases; the original99-bone skeleton revealed a separate
camera root. R3 rebuilt the graph in5m51.54s and passed19/20affected cases, with68
unaffected R2passes retained. Its original binding failure was not a source NaN:
world/inverse-parent reconstruction changed local M44 to1.0000001. Direct effective
locals remove that roundoff. A second difference is real: original NIF hand scale
is0.85168 while the HKX reference scale is1. Original TESV SyncSceneGraphs normalizes
sampled rotation and writes local translation but leaves NIF scale untouched.
The amended bounded diagnostic applies that exact rule and passes all100 original
worlds at the unchanged0.0001limit (maximum0.000045776367). R4 completes that repair,
including rewritten-billboard/multi-parent and singular-parent regression coverage.
Its Tests/application graph,31affected cases/15methods and Windows9m58.26s pass;
68unchanged R2passes/23methods are retained, not freshly rerun. Both original
Lydia512 full-body CLI samples at0s and1s pass with source/product guards and normal
retirement; root inspected both. Twenty-three owned files are committed unchanged
as e358a856b. Raw full-TRS sampling and4ULP oracle are unchanged. Automatic idle,
Actual GUI clip playback, gaze and animated cache acceptance remain open.
The13-path explicit GUI clip/skeleton selection slice is now committed576d3db0a:
Tests build6m08s35warnings/0errors,15focused cases/7methods pass without skips,
Windows6m59s62warnings/0errors and independent source review pass. It reuses source
retirement and native first-Present validation, keeps the previous preview on
failure and leaves exports independent. No game-default idle is inferred.

The quality track bound the historical AWE recovery-layout Windows publication
(d78498ccf, Sharedac858) to the existing native-image source/relink companion via
IMAGE-NATIVE-SOURCE.md and inventory-provenance.json. Existing21 source inputs and
three other consumer bindings are preserved. This closes that historical payload
binding only; current/final Windows/Linux payload terms and M6 remain open.

End-of-October25 status:1/6 milestones closed (M1 unchanged). Delivered the named
NMT startup placement/native-thumbnail correction and BMT original-HKX actor and
explicit GUI-selection integrations; owner accepted the displayed maps and Lydia
pose samples. Two portrait defects are the active feature work. Remaining risks
include Reporter export bounds, game/domain adapters, GUI/listening acceptance,
diagnostic/documentation debt and final Windows/Linux qualification. November1
remains at risk; November14 scope and deadline have not changed.

SDK/GPU work stays serial under4GiB current commit headroom, no physical-RAM floor,
2processors,1node and6GiB managed heap. The owner reopened GUI testing October26
until6:00PM Central; after that, no keyboard/mouse automation without renewed access. Exact pins, fidelity limits, features-Nov7 and hard-Nov14 dates remain.

The map lane's original Xbox DDM source interpretation is committed at
NMTc451c0aa. Original THPS2X executable/shader bytes establish companion texture
identity, alpha/one blend, cull-disable, BGRA vertex colors, direct modulation,
authored detail scale/MODULATE2X and strict GREATER149 cutouts. Original R4 unknown
alpha and R5 metadata-budget failures remain recorded; the R7 resource repair
above is the current Warehouse continuation, not another material investigation.

Vans' existing sky trace establishes a separate background phase: replace the
native authored anchor with identity, add camera translation once, retain normal
source projection/material states with LESS, then clear depth/stencil before the
world while preserving color. Authored clear is display RGB0x808096. Extend the
existing Shared draw schedule/admission/digest rather than treating this as stock
Bethesda sky. Preserve background metadata through compact world roots, omit it
from framing/picking, and retain the original export anchor. All six sky splits
(one cutout/five alpha) must remain. Their same-object transparent ties use the
proved reverse-submission order; no general multilayer ordering claim follows.
Use existing DdmSkyComposition/World/Thumbnail and Shared schedule tests plus the
existing GPU probe. Shared background source is committed at47db66aa and its component GPU gate passes.
NMTc012d4ca records exact24aa3697 after R8 passed the82-case cohort, Windows and actual
map/tile execution. Consumer sky integration retains typed one-layer admission,
camera-relative placement, sky-excluded framing and authored clears through viewer,
CLI and thumbnails. The earlier PNG black-clear defect is repaired. Warehouse is
the no-background control; its newly demonstrated library-placement defect is the
bounded R9 continuation, not a reason to repeat unchanged Shared qualification.
Shared's opaque display-space target is committed at0a9cc9d9 after
156cases/94methods, Full renderer514.62s (12518warnings/0errors), sample compilation
and actual windowless GPU overlap/picking/retirement checks. Display blending
produces128 versus188 for the same linear-light case; integer picking retains
instance3/triangle2 and incomplete coverage refuses before GPU initialization.
R1 stale x64 dependency, R2 missing probe runtime and R3 reserved shader-token
failures remain recorded; R4 passes8.13s after harness-only corrections. No
accepted CPU tests or full renderer build were repeated for those probe fixes.
Six added-line style diagnostics remain in the grouped M6 work; no new behavioral
warning was identified. This qualifies the Shared component, not Xbox map parity.

The next Shared candidate adds source-bound transparent scheduling, integer D24
depth shared by color and inspection, and application-declared texture bindings
through the existing mip/sampler budgets. Its first CPU run passed177/178; the
remaining failure was an invalid new unlit/transmission fixture, now corrected.
The renderer build is intentionally combined with the texture binding extension.
NMT's source route retains authored DDS mips, detail MODULATE2X, strict cutouts,
ordinary/additive transparency, source culling and original integer-depth bias.
Review caught and repaired the corresponding front/back inspection-filter swap.
Normal-startup equal AA state is explicitly scoped; runtime-pointer-dependent
opaque ordering and bit-identical NV2A depth behavior are not claimed. NMT
consumer qualification has passed the focused tests and Windows build; original
map rendering still has the concrete failures below. Shared333f45a9 commits the qualified37-path
support; NMT integration uses that exact staged pin. Its Full portable build
passes14m51.21s with11343warnings/0errors. Added-line review finds26 style
diagnostics (25 IDE0055 and one RCS1238), no new correctness warning; these
remain grouped M6 debt. Test compilation passes5m37s with1623warnings/0errors;
all97cases/48methods pass without skips. The Windows invocation stopped before
compilation because a global win-x64 RID conflicted with neutral Shared lock
files (NU1004). The R2 invocation removes that global RID, retaining the app
project's own win-x64 setting, locked restore and exact prior passes. It passes
in1340.47s with15085warnings/0errors. Original Warehouse CLI capture then refuses
before parsing at the generic rebuilt-presentation admission guard. The actual
production thumbnail scan identifies200 placed meshes but refuses on unresolved
detail texture/UV state in7.35s, before creating a GPU context. Both failures
retire normally and remain recorded. Resolve those exact source paths before
claiming original map/thumbnail acceptance; do not bypass or drop detail surfaces.
The ten-path repair adds exact owner-relative loose/archive detail reads through
the observed source and ignores only optional collision availability for placed
DDM native captures. The Fast Tests/portable repair build passes324.24s with
14warnings/0errors. Its66-case run passes65 and exposes one stale DDM fixture:
the newly consumed PSX declaration companion was not permitted by that source.
A two-file test-only repair adds PSX content/availability/no-reopen coverage;
the Tests-only build passes with6warnings/0errors, and10affected cases pass.
Together with58unchanged passing cases this qualifies68distinct cases at the
46-path candidate. The prior failed XML remains retained. One affected Fast
Windows build passes323.19s with39warnings/0errors. Original Warehouse CLI
then refuses before output on unknown original DDM alpha state; raw failure is
retained. The source repair is now limited to exact untextured declarations and
original uncompressed DDS alpha classification. Vans and the production tile
remain unrun at this source; do not claim either from the successful build.
Prior Full results remain tied to their recorded predecessor source.

The owner review page adds one right-facing Lydia/Boone portrait card to the
previous native mesh/map/actor evidence. All91 preceding item hashes,183 aliases,
88 feedback events and resolutions remain exact; total92cards/190aliases. The two
new PNGs are HTTP200 and byte-exact, served from existing locations without copies.
No browser reload or desktop input was sent. Current server PID111520, loopback8768.
The earlier four full-body actor gallery card remains unchanged. Portrait samples
are actual static CLI evidence, not gaze/idle/gallery interaction acceptance.
Activation: TestOutput/foundation-owner-review-20261018/prepared-bmt-portraits-20261025/activation-r1.json.

October25 owner feedback now totals99 retained events. Preserve the five new
approvals (authored anisotropy, OTV waveform, BMT waveform, D1 mip views, NMT
waveform) plus Rhalta's approval; existing sample-review archival already removes
saved samples from the default queue. Visible defects remain open: SpongeBob's
bind-pose/full-body/back-lit thumbnail; BMT face crop, head/gaze direction,
transparent background and lighting; Lydia/Addvar authored hair tint; Boone arm
patches and Deathclaw shininess; boombox green/red coloration. The boombox note has
no choice value and must not disappear merely because the saved-issues list only
shows explicit Issue-found choices. Root owns portrait camera/capture fixes;
parallel material work addresses the actual dropped original-Skyrim type6 hair
color. No global brightness/specular tuning or fabricated head pose closes those
remaining issues. Camera/capture and material changes will share one affected
BMT build/test batch with the prepared Havok reader/sampler; no GUI input.

BMT's four-file quality candidate is applied after the actor checkpoint:110 direct
null guards across95 public callable boundaries,95 exception contracts, command
token forwarding through load-order indexing/appearance selection, and tokens in
four existing batch tests. Four inherited files/index/pin remain preserved;
14existing cases/13methods are combined with native actor disk persistence in the
current19-path BMT batch (111cases/79methods prepared). Native persistence
reuses the existing cache owner and records composition plus asynchronous texture
inputs through native retirement. It admits only the existing reviewed game
profiles and canonical rendering settings; incomplete reads, upload failures,
live deformation, presentation overrides and fallback profiles remain memory-only.
Source review passed. The Full portable attempt started17:25CDT and timed out
at17:51 after1560s while the compiler remained active; its owned process tree
retired. Admission had40.37GiB commit headroom, so this was not a memory gate.
Its raw R1 failure is retained. The Fast-profile functional continuation passes
portable256.98s (14warnings), test compilation229.76s (26warnings), all111cases/
79methods in21.07s without skips, and Windows849.70s (62warnings); zero build
errors. The original Boone persistence probe stopped before rendering at a
harness-only Shared assembly resolution error; its3.44s failure and retired
child are retained. R3 uses an explicit sibling Core DLL load and passes the
original Boone native cache check in23.70s: cold store, direct/warm hit, fresh
owner reopen with byte-identical pixels, changed-source miss/re-render,
noncanonical-renderer refusal, cancellation and complete retirement. Root inspected
the right-facing complete actor tile. BMT133499bcb commits exactly19 qualified
paths; all4 inherited paths and the pin remain preserved. Current Full analyzer
and targeted diagnostic closure remain open for the next integrated quality candidate.
Four inherited files and the exact Shared pin are preserved. The independent
Shared R3 map batch passed: test compilation645warnings/0errors and all63cases/
31methods with zero skips; Windows renderer1511warnings/0errors and sample66/0.
Actual windowless GPU checks pass16.38s: D24 mixed alpha/additive order gives
RGB80, integer picking retains instance3/triangle2 and depth0.3939394, and the
application-only authored detail mip samples rawRGBA64/128/192/255. Source
retirement and partial failure checks pass. These qualify Shared infrastructure;
original NMT map captures and consumer adoption are next, not yet accepted.

The next actor decision is Skyrim idle decoding: original female/male mt_idle and
matching skeleton members are available in Skyrim - Animations.bsa and declare
hk_2010.2.0-r1 packfiles. Current production readers do not decode their spline
animation. Existing installed hkxcmd1.4 samples with Havok2010.2 and is a candidate
independent oracle, not a runtime dependency or qualified result. Check original
binding order, represented scales and emitted sample times before using its KF
output. The installed tool now passes both XML conversions and KF export
in1.05s; original inputs remain byte-exact. The existing NIF reader accepts
91 named tracks/275 emitted times, but exported scales are averaged and four
visibility floats are omitted. Correspondence is96 unique case-insensitive
bone names plus three HKX leaf helpers, not identical NIF/HKX node order.
Empty-map semantics, raw scales/floats and behavior-state selection remain
open; the next slice is a preserving CPU spline sampler, not runtime adoption
of this external utility. No guessed
Skyrim idle or metadata-only fidelity acceptance is introduced.
The bounded decoder-reuse check found a permissive 2010.2 container reader but
no suitable complete spline sampler. Static inspection of the exact installed
hkxcmd (SHA256 b1355b05603de598c10d57b8c8ead7688634c304ac67ffa284c446674237d8b0)
found ExportKF's post-sample instruction at image-relative0x4D2B3D. Its caller
passes all99 full TRS records and all4 float outputs before normalization,
scale averaging or omission. One bounded hardware-breakpoint observation
was attempted against the existing original idle. R1 exits normally in0.64s with
the same KF bytes, but observes zero hardware hits; it is not accepted. The child
retired and originals remain exact. R2 proves the hardware breakpoint is lost: immediate DR0/DR7 readback matches,
then the next main-thread debug event reports both cleared. The owned child
retires in0.51s; no samples or fidelity acceptance. The conventional owned-process software breakpoint passes in0.89s:275 complete
raw samples of99 full TRS records and4 floats,274 single steps and275 instruction
restorations, normal child exit, and byte-identical KF output. Raw samples are
1,313,428 bytes (SHA256890467cc7aeb6821cfa376dcbdc69f8636d234a8449e6b21b36bce5a9abc9c22);
original files remain unchanged. This establishes an independent sample oracle,
not a working product sampler or skeleton/visibility interpretation. The preserving 2010.2 reader is applied as19 uncompiled BMT
paths with21 prepared cases/12 methods and MIT attribution. A narrow CPU spline
sampler is being implemented before runtime admission; binding/visibility
semantics remain separate.

The quality track committed recent image diagnostic cleanup at **e31dd28e**.
One Full Media.Tests build passed in 3m48.74s with 10763 warnings/0 errors; all
163 existing cases in 13 classes passed, no skips. The 29+68 recent findings are
repaired; 90 current warnings in the 12 edited paths map to inherited findings.
Three narrow suppressions explain analyzer limitations. Broader diagnostic debt
remains open. Receipt: TestOutput/image-diagnostic-closure-20261025/qualification.json.

**NMT 8eea3ccf** commits four owned paths plus exact Shared **2c3fb2a9**. The first
66/67 result exposed transparent GIF RGB parity; the GIF-only repair preserves
PNG hidden colors and all existing assertions. Runtime Full passed in 225.95s,
807 warnings/0 errors; the retained test assembly passed all 67 cases/34 methods,
zero skips. Windows Full passed in 361.57s,972 warnings/0 errors. Both source
bindings pass with zero scoped findings. The original BMP/TGA/N-Gage samples
pass. All 204 inherited entries remain unchanged, index empty, processes retired.
Receipt: TestOutput/nmt-neutral-image-frames-20261025/qualification-r2/checkpoint.json. A current
Windows publish and affected Linux decoder regression remain part of M2. Native
Light/pseudo settings now persist across normal close/relaunch, live English
restoration passes, and original System preferences are restored. Receipt:
TestOutput/deadline-platform-20261024/nmt-settings-acceptance-20261025.json.

**OTV 75987c5** repairs phase-zero callback registration before a recycled row's
old content identity check. One Full Windows build passed in 77.10s,563 warnings/
0 errors. Actual BLUP.M -> DEATHSNG.S -> BLUP.M filtering now preserves independent
checks, correct accessible names and enabled controls; the second cycle after
Assets -> Data also passes. Root reviewed the repaired screenshot and normal close.
The original published GUI run exported hidden checked BLUP.M byte-exact, preserved
source/result on picker cancellation, replaced the folder with LAND18.S, cleared
original checks, and converted its stereo WAV successfully. The 867014-byte WAV is
22050Hz, stereo 8-bit PCM,19.659184s; no listening claim. Original failure evidence
is retained as repaired. Receipt: TestOutput/deadline-platform-20261024/
otv-gui-acceptance-20261025.json. Four inherited files and exact ac858b2a pin stay
unchanged. Light/pseudo settings survive close/relaunch; live English restoration
and deferred choice labels pass, then original system preferences were restored.
The later cancellation, partial-failure, SF2, grouped-language and active-close checks below complete finite checklist row7. Separate higher-DPI, listening, quality and platform obligations remain open.

**AWE 3f819dfd** actual folder picker loaded the original BFBB data and native
SpongeBob model. Cancelling another picker preserved that loaded model. Opening
EOM DATA1 cleared the old scene/details, retained the search filter and loaded the
new Granny1 model. Normal close passed. This catches a separate visible defect:
EOM's default thumbnail/viewer faced away, although BFBB faced forward. The
subsequent c287be4 fix extends the exact-source facing profile only for the
independently captured original EOM digest; no general Granny rotation or geometry
change. Full portable/Tests build5m02.17s and Windows4m25.55s pass. The initial
61/62 result was an old encoded-PNG hash: independent decoding showed identical
256x256 RGBA bytes after the encoder change. A Tests-only rebuild1m25.97s and the
one corrected pixel-oracle fact pass, completing62 distinct cases without
repeating the passed61. Actual native after-check visibly shows the face in both
viewer and thumbnail, with no cache purge. Light/pseudo preferences survive
close/relaunch, live English restores, and EOM source/model survive the initial
language change. Original System/en-US preferences are restored; both processes
exit normally. One introduced formatting-only IDE0055 remains explicitly grouped
with M6. Receipts: awe-eom-facing-gui-20261025.json and
awe-settings-acceptance-20261025.json under the same directory. Receipt:
TestOutput/deadline-platform-20261024/awe-picker-acceptance-20261025.json.

The native UI testing CLI now controls the separate Windows pickers. The earlier
helper failure no longer blocks these checks. M2 next requires current affected
Windows publishes (AWE/NMT/BMT), scoped Linux updates for changed portable sources,
and remaining window isolation, keyboard, DPI/narrow and live localization
acceptance. All four applications' native settings persistence/relaunch and English restoration
now pass their named checks. Unchanged OTV Linux evidence retains its scope; do not
replay it. The AWE facing and BMT embedded-catalog candidates affect portable source
and must be captured deliberately for the next scheduled Linux batch.

BMT's Light/pseudo settings also survive native close/relaunch, and live English
restoration passes at18f0b6194. Original preferences-file absence is restored.
Receipt: TestOutput/deadline-platform-20261024/bmt-settings-acceptance-20261025.json.
**BMT 04c6176b** commits those three shell-localization paths. Full portable
(8m22.48s,6207 warnings/0 errors), Full Tests (4m01.14s,6849/0), all21 existing
localization cases and one locked Full Windows publish pass. The publish did not
emit a summary count; none is inferred. Published help, the original DialogueViews
CLI, native identities and notices pass. Two invalid local-function XML comments
and one initializer layout were corrected after qualification; reversing only
those comments/whitespace recovers the exact qualified source hashes. No functional
post-build change or repeat build. The actual published menu opens in pseudo-language
and its retained items return to English after a live language change. Native
Settings fits 960x653 at96DPI with wrapping and compact navigation. Normal close and
initial preferences-file absence are restored. Missing-dependency dialog interaction
remains open because the tested installation has its dependencies. Receipt:
TestOutput/deadline-platform-20261024/bmt-shell-localization-gui-20261025.json.

The remaining M2 localization scope is larger than those helper changes. AWE's
37-path existing-catalog batch localizes393 CLI messages and the known viewer/
thumbnail captions. Full portable/Tests passes4m42.43s,16084warnings/0errors;
55cases/36methods and six actual-page windowless cases pass. One Full Windows
publish, published CLI/preferences and exact natives/notices pass. Published GUI
retains original EOM source, selection and visible front-facing native model through
pseudo-language and English restoration. Original Jimmy Neutron BLOCKING_01 then
exposes two concrete defects: the first-open compatibility placeholder keeps the
idle prompt instead of the empty-shape reason, and its thumbnail tooltip exposes
the DirectoryOrdinal resource key. Both are now repaired and accepted in **d78498cc** (38 source/notice paths).
R2's affected portable/Tests build2m41.22s and single corrected fact pass; one
Full Windows publish passes. Actual first-open BLOCKING_01 shows the empty reason
in center/footer and Directory ordinal81 in its tooltip. Live pseudo/English
changes retain that state; replacement with original EOM renders SB_Model with
1264triangles,1texture,48bones and front visible. Both screenshots were inspected.
No export/animation fidelity claim follows. Normal close and byte-exact original preferences
restoration pass. Receipt: TestOutput/deadline-platform-20261024/awe-localization-gui-20261025.json.
NMT's
coherent Archive workflow batch contains49 new help/dialog/output keys, preserving
raw paths/markup, current numeric culture, exit behavior and source ownership. It
adds3 focused cases to the existing7 (10 cases/9 methods). R2 portable Full passed;
two test fixture path/cleanup errors were repaired without product changes or
oracle weakening. R3 retains that runtime, passes the affected Tests build and
all10 cases/9methods, and its one Full Windows publish passed in338.03s.
Published help,72 byte-identical capabilities, stock native identities and notices
pass. These eight owned source/notice paths are committed at55d44eb1, preserving
all204 inherited entries. Published startup, original-folder picker and normal close
pass. The original Xbox THUG2 Pigeon now exercises the actual archive-rig
chooser:45triangles, four bones from skeletons.prx/anl_pigeon.ske.xbx; cancelling
a replacement retains that binding. Native image is visible, though default
framing clips wing tips in its narrow pane. Original preferences remain byte-identical.
The PS2 Hawk preflight/static-fallback, truthful PS2 label and bounded probe repair
are committed at **48745a923f3c7ed1fc00d16d9b813c6c124f8d10**, seven paths with
all204 inherited entries preserved. Full portable, Tests and Windows builds pass;
all37focused cases/18methods pass. Original CLI output has3460triangles,
205368bytes and Khronos0errors/0warnings. Actual native static geometry remains
visible after selecting a clip without a target rig. White material, clipped arms
and unavailable thumbnail are separate observed M4 findings. Source triage found
the PS2 reader skips DIRECT material registers. The two-file candidate passes Full
portable/Tests builds and19 focused cases/14methods, but the original Hawk output
still contains no textures (212976 bytes, Khronos0errors/0warnings). The batch
stopped before Windows compilation; texture binding remains open. Continue the
same bounded material investigation. The four-file continuation preserves exact
TEX0 matches, then permits only an unambiguous indexed-layout match for PS2 skins
whose CLUT was relocated. Ordinary world allocation is unchanged. R2 portable
build passed but found one new public-argument validation warning; that validation
is corrected without suppression. R3 portable/Tests and35cases/21methods pass;
the original export now embeds18images for19materials across72primitives.
R3 Full Windows also passes (971warnings/0errors, zero introduced-site findings).
The four paths are committed at **b289b968e2662f676735077aeb8b2c169c3ac2e0**, with204 inherited
entries preserved. The original GLB is312968bytes (306KiB), Khronos0errors/0warnings;
actual application preview shows textured face, jacket, shirt, shorts and shoes.
This PS2 route is **GLB/WebView compatibility**, not Shared native rendering:
PreparePreview falls through to BuildGlbBytes and ShowCompatibilityAsync. The same
correction applies to earlier PS2 Hawk and Xbox Pigeon renderer labels above; native
UI interactions did not establish native renderer admission. Both arms are visible
when side panels collapse; narrow-pane camera fit and unsupported PS2 thumbnail
admission remain open. Normal Close exits0 with preferences byte-exact. R1/R3
geometry is byte-identical: the earlier DIRECT repair preserves27 coincident
triangles in distinct authored material passes, retaining3460 distinct surfaces.
This closes the uniform-white material defect, not full game material parity,
Shared native PS2 admission, animated conversion or Blender acceptance.
Receipt: TestOutput/deadline-platform-20261024/nmt-settings-acceptance-20261025.json.
BMT's combined
help/Dialogue/notice batch is now **b7382f646**,121owned paths. Full portable
passed9m26.46s,6207warnings/0errors. Two errors in the new test were repaired: an ambiguous xUnit overload and
a comparison of independent admission-clock durations. The66 unchanged cases plus
the repaired case now pass (67cases/24methods, no skips); runtime is retained. The
one Full Windows publication, published CLI/help/original sidecar checks and
actual native Dialogue overlay check pass. The original9node/12link diagram is
visible without the record-only placeholder; Overview restores its placeholder
and return to Dialogue retains the diagram. Source-access note delivered byte-exact;
original preferences-file absence restored. No SDK remains for that batch.
BMT's complete help candidate is frozen at116 paths,973new catalog entries and
950direct help expressions; all970 old values remain. Independent review confirms
unchanged command/default/machine-output contracts and source equivalence. Its
single combined batch also includes the two-file native Dialogue overlay repair:
the original9-node/12-link sidecar loads independently, but the outer record-only
empty prompt overlaps the canvas. Unresolved-reference reporting and replacement
picker cancellation already pass. That observed overlay repair is now accepted in the combined checkpoint;
unsupported legacy styles and resolved-record navigation remain open. NMT's broader643 direct help sites and classified human-output work remain
separate from the coherent Archive batch. Machine output and raw format identities
are excluded. These batches do not yet close full GUI/CLI string coverage.
The explicit **deadline-awt-nmt-bmt-linux-20261025-r1** batch passed against
committed AWE d78498cc, NMT48745a92 and BMTb7382f646 with their exact pins.
Manifest SHA25674697d6c58213dc82f8232c7959c1e1e69ab851742ed0eccea90e8af8dac93bc.
Preparation and all three application phases exited0. AWE passes9 named phases,
47 PNG outputs and read-only preferences. NMT passes11 phases, two original-image
conversions and one existing pixel test covering four GIFs. BMT passes17 workflow,
12 actor and17 TRI checks (46 total), with38 committed locks unchanged. All final
source maps match preparation. Existing diagnostic debt remains open. The driver
restored the original WSL configuration; root verified no guest SDK workload and
retired only the owned Ubuntu batch. The verified705300480-byte source transport
archive was removed; all69 retained host evidence hashes still match. Receipt:
TestOutput/linux-acceptance/deadline-awt-nmt-bmt-linux-20261025-r1/acceptance-cleanup.json.
No WSL execution is needed outside another explicitly scheduled batch.

OTV additionally passes real Space/Tab/Enter handling and isolation between two
process windows containing LAND18.S and BLUP.M: checks, sources and display-language
changes in one do not change the other. Both and the later resize probe close
normally; original preferences are restored. These are separate-process windows,
not new same-process multiwindow support. OTV now also passes962x640 Settings at
96DPI with pseudo-language wrapping, and native partial-success conversion of two
original LAND18 assets: one new441928-byte WAV succeeds while the already-existing
output fails explicitly and remains byte-identical. The expanded result rows retain
both identities/statuses. Explicit gm.dls selection and wrong-extension refusal pass. The later native
follow-up actually previews and converts original GRUELING.MID using that bank:
45.714240s, stereo44100Hz PCM16,8064036bytes. Native clock0:00->0:12 and centered
half-seek0:22/0:45 pass; perceptual listening remains open. Active three-MIDI
conversion cancels, reenables controls and leaves no partial output. Category
selection retains three hidden/visible MIDI checks; the OREGON32.DLL parent
selects421children, preserves checks across collapse/reopen and clears only those
children. Native normal close and original preferences restoration pass.
Assets TreeItem names exposed the internal ScanNode type. The one-file repair
is committed at **73aaef9** after one affected Full Windows publish (no portable
replay). Actual parent/bitmap names, GRUELING->STEADY filtering and refreshed
rows expose their display names; normal close/preferences restoration pass.
The post-build initializer cleanup changes whitespace only. The final native follow-up
on73aaef9 accepts explicit GeneralUser-GS.sf2 preview/export of original GRUELING.MID
(8064036bytes, SHA2569df2f559f8437c752eae1485eac6d0951190087339e4a8c71205cca27c99d420),
four independent resource identities from a controlled two-language PE fixture into
two correct German/English grouped CSVs, and normal Close while converting2/3 MIDI
items. Two completed WAVs remain intact; unfinished STREN and temporary files are absent;
the process retired and original preferences remained byte-identical. Row7 is accepted
October25. Higher-DPI, perceptual listening and final rollout stay in their separate rows.
Receipt:
otv-gui-acceptance-20261025.json; new visual/audio sample paths are recorded there.

AWE's original Jimmy DATA1/omt/level1.omt now passes the actual Files nested selector:
Blocks_Out(ID102, ordinal150) renders16triangles/1texture; the outer original stays
selected and checked after destination-picker cancellation. Capture:
TestOutput/deadline-platform-20261024/awe-nested-omt-selector-20261025.png.
Recovery activation initially crashed with a XAML failfast. One bounded native
debug observation identified AG_E_LAYOUT_CYCLE (88000FA8): an outer horizontal
ScrollViewer supplied an unbounded viewport to a gallery that already owns both
axes. **AWE647b0d105f5c1c6e6ec5354cb2bb295f00acac08** removes that wrapper and
binds setup choices and Recovery headers before their deferred content can be
overwritten. Five Windows-only files are committed; checkout clean. R2 Full
Windows publish passes with no introduced source findings. Actual GUI accepts
first/repeated Recovery activation, aligned horizontal scrolling, sorting,
list/thumbnail/filter selection retention, audio/canvas previews, selected WAVE
export (8044bytes), independent Recovery/setup inputs, all five setup captions,
live pseudo/English changes and normal Close. Original preferences remain
byte-identical. The earlier synthetic setup preview/apply/restore retains exact
input/output acceptance. R2 captures show readable captions and the actual2x2RGBA
fixture; these are not scene/animation fidelity evidence. Receipt:
TestOutput/deadline-platform-20261024/awe-localization-gui-20261025.json,
recoveryLayoutR1/R2. The final continuation retains the selected canvas and setup
folder/options through original Jimmy-to-EOM Explore replacement. An active99-OMT
scan cancels without output, then a rescan succeeds with53candidates/0failures and
exports all53items (282317bytes). Normal Close during an observed active418-OMT
Scooby-Doo2 scan exits0; no AWE process remains and preferences are byte-identical.
**Row4 common-journey acceptance closes October25.** Earlier idle closes are not
counted as active shutdown. M2 shell, M4 fidelity and M6 final qualification remain
open. Superseded R1 publish/extract cleanup (404237243bytes) was blocked by automatic
approval review; no deletion or alternate method was performed.

Reporter source-column partition investigation is closed as a negative result on
October25. R1/R2 harness lookup failures remain recorded; R3 reused the two passing
Full builds (1553/1178warnings,0errors) and34cases/28methods without repeating either.
R3 completed in41.771s, exit2, with1023evaluations,510splits,513leaves and complete
domain coverage. The bound stayed exactly0.000523029366320023m, above0.0005m:
the partition unions were wider than existing source enclosures, so they tightened
nothing. This is not measured geometric error or a proven numerical floor. Child
and lease retired; no export ran. Receipt:
TestOutput/deadline-platform-20261024/reporter-column-partition-v155-r3-receipt.json.
Do not repeat this strategy or raise its limits. The next distinct proof approach
would retain shared dependencies through source/destination residual arithmetic,
including real Float32 destination-transform deviations. Animated conversion
remains open; this investigation releases its feature lane for native scenes.

BMT's original-Skyrim FaceGen material repair remains accepted at **18f0b6194**:
30affected cases/18methods,one shader case,portable/Tests/Windows builds and same
original Addvar before/after native captures pass. After PNG104223bytes,
SHA25625e61ed4a6676d917b6d6795e0480d2054b3c05f35d9964bd41cc655eb4652eb:
TestOutput/deadline-platform-20261024/addvar-facegen-native-r1/Addvar.png.
This is native static material evidence, not complete speech or GLB/Blender export.

The bounded Skyrim HeadPitch investigation has ended. Original retail code proves
active facial modifiers14-16 are skipped before morph application; raw weights
remain in animation data. The head-rotation getter is reachable only through a
legacy ragdoll path gated by Actor+0x88/controller+0x311. No active installation
was established. Next decisive evidence is one controlled original-engine dialogue
observation of that gate and writer, not another broad static scan. The unchanged
original integration test and complete-playback refusal remain; that refusal is our
conservative unresolved-binding policy, not an observed engine rejection. No extra
partial-playback API or guessed bone mapping was added.

All four named Linux publication checkpoints retain their accepted recorded source.
The Windows and Linux Magick modified-receiver/replacement gates are already
accepted at their recorded checkpoints; do not rebuild them. Linux R2 retains
three passing PNG cases, byte-identical original AWE canvas output, all14 child
groups retired and protected inputs restored. Remaining distribution work is
current application-output binding, recipient source/relink/notice attachment
and applicable-term review. The diagnostic Linux receiver is not a delivery
payload (GLIBC2.38 versus stock2.29). Existing source archives, recipient guide
and unchanged notices are retained; no missing source modification was identified
in the bounded review.

The current WebView2 payload check identified two missing source/publish notice
files each in NMT, OTV and BMT. NMT55d44eb1 and OTVc528466 commit their exact pinned
texts; their publication folders received explicit notice-only supplements without
changing binaries or earlier receipts. BMT includes the same repair in its current
batch. AWE already contains and publishes its exact pinned texts. Existing copy
rules suffice; no dependency or project upgrade is needed. Microsoft's published
WinML2.1.74 source mapping now identifies ONNX1.24.6 and its Eigen commit/patches;
the Eigen archive is accessible and hash-verified in memory. Supplier mapping and
recipient-source directions are committed at NMT2621fb30/OTV8d8bcb6 and copied
to their selected publications. AWE/BMT source directions are committed at AWE d78498cc and BMT b7382f64
and are present byte-exact in the selected AWE recovery R2 and BMT CLI R3
publication folders; downstream agreement terms remain open. The proposed
recipient notice is ready for the release delivery decision; no application-wide
relicensing or guessed waiver is claimed.

The built-in browser's loopback URL refusal remains; no alternate browser/fetch
bypasses it. Existing review-page source may still be updated without claiming a
browser acceptance pass. Feedback and resolved-item history remain preserved.

Image normalization is committed at **d4858c48** (12 files). R2's Full build passed
115.44s/0errors;106of107 cases passed. The remaining GIF test confused3 wire repeats
with total plays. Independent bytes and native behavior establish4 total plays.
R3 changes only that test class: Tests-only Full build66.45s/0errors and5of5cases
pass with runtime products unchanged. R3's5 plus R2's retained102 cover the107-case,
74-method cohort; this is not a fresh107-case run. Prior failure receipts and68
nonfunctional scoped diagnostics were subsequently repaired in e31dd28e. The bounded
standard-decoder runtime is committed; its two NMT callers are now qualified at8eea3ccf as recorded above.
Source review caught and repaired compressed-PNG payload staging before SDK launch;
the borrowed source-range PNG view passed independent source review. A second
APNG canvas-liveness concern was withdrawn and causes no refactor. Complete
static PNM decoding retains its existing one-image boundary. The ten-file Shared
candidate's Full Media.Tests build passed194.33s,10,860warnings/0errors with no
analyzer crash. Scoped diagnostics:113 inherited and29 introduced (27 IDE0011,
one captured-event-state CA1508 and one using-owned CTS CA2000). The raw quality
gate remains historically false; e31dd28e subsequently repaired those29 findings. R2 tests passed82of83cases;
the existing seekable BMP inspection case failed because native Ping rejected
padding beyond the declared BMP length. A bounded header-only BMP repair preserves
that test unchanged. R3's affected Full build passed53.017s,3,868warnings/0errors,
and all83cases/54methods passed,zero skips/failures. The incremental build's lower
diagnostic count does not retire the29 existing findings. This qualified ten-file
runtime checkpoint is committed at **2c3fb2a9bc3a92aad4819170cf7432e2c9c56103**.
R3 receipt SHA256:5a28f784a3007d366629aafffece18c0150aa15b700536efb47ace1564ae231b.
NMT's subsequent four-file adoption is committed at8eea3ccf with the67-case
cohort and affected Windows integration accepted above; this historical Shared
receipt alone did not qualify a consumer.
ImageSharp dependency removal is not yet complete.

- **M2 current Linux checkpoints passed:** OTV8e505074, AWE3f819dfd and
  NMTc8059a68 passed locked Full-profile source publication and actual published
  CLI execution. OTV scanned521 original resources and exported the selected
  580x306 indexed PNG; AWE exported47 original Jimmy Neutron level1.omt canvases.
  NMT exported55 original THPS1 GBC bitmap records, including52 static backgrounds
  checked against original golden metadata/dimensions and PNG integrity, plus the
  original THUG2 pigeon GLB (45triangles, one material and embedded image).
  Native assets/notices and final committed-source/lock identity checks pass.
  NMT's before/after original-input and source-verification logs are byte-identical.
  OTV app SHA256:0ec3533fbe02e98cfbf14b66450782f15e5401bab9377c716e24fddffa1af5c5;
  AWE:3bf0e435e201c88b855397b7d686b0670d1f268da604d0f0c958a6cbe8c7d69e;
  NMT:a012c90fefc65a1dd60784f88acd83ef4e4cf8524ac27261ac0938a0e9eb87c6.
  Existing deadline-platform receipts:current-linux-r2-{otv,awt}-* and
  current-linux-r4-nmt-*. These are named platform/CLI passes, not M6 closure;
  Full-profile diagnostics remain. NMT's earlier2GiB guest timeout and1GiB heap
  OutOfMemory remain recorded; the revised budget resolved the publish blocker.
  Exact restored WSL-config SHA256:c601d81ab9610beee08537eade5e21253dc6aa93822bbd5717a15f990936b9b9.
  BMT7daa1203 with exact pinac858b2a also passed its separate locked Full Linux
  publication and46 published CLI checks:17 workflow/export/error/LIP/voice/
  DialogueViews,12 actor inventory/seed/level/output,17 TRI. These are authored
  fixtures, not original retail visual or speech acceptance. Binary
  SHA256:fde37d90ca705ac575e498c93684387a4c6b4974d44229b8a65b536f913ea5a9.
  Before/after restore/publish locks are identical and final source verification
  passed. No new BMT final native-payload inspection is claimed. The exact original
  WSL configuration above was restored, the owned VM retired and build lease released.
  Verified disposable transport tar264,222,720bytes was removed; manifest and guest
  source remain. No incidental WSL startup is needed for memory checks.
  Manifest:TestOutput/linux-acceptance/deadline-bmt-linux-20261025-r1/source-manifest.json;
  SHA256:5b7b985dc18b85f05ce188b6956c98b709d5515a4c0735f3f1891ec02c558a76.
  This Linux checkpoint excludes the subsequent Windows native-capture checkpoint941dfd028.
- **M2 capture repair committed:**7340fbc9 includes the exact DDXConv gitlink and
  binary Git batch reader.38 runnable snapshot tests pass, one existing
  Windows/Bash test is deferred. The exact four-app r2 capture took about17seconds;
  manifest SHA256 is2f27366841c6e75de0263fe2d43a97d70c9bcc3a1648e3a5e7a48858f51e50aa.
  After verified extraction, the797,235,200-byte host tar was retired; manifest and
  guest sources remain. The failed r1 tar was also retired (650,588,672bytes), with
  compact failure evidence retained. No duplicate media/corpus copies were made.
- **M5 original Skyrim body/parser checkpoint759cebbfc accepted for its named scope:** R4
  portable96.12s and Tests103.44s builds pass, with14/26 inherited warnings and
  zero errors. All84cases/40methods pass. The actual original Addvar NPC00013255 /
  INFO0003FF66 / response1 now completes the weight75/five-ARMA body assembly,
  then honestly refuses timeline track HeadPitch. Full same-FUZ speech remains
  open; the original integration test is preserved unchanged and failing at that
  named gap. No alternate actor or weakened expectation is substituted. The
  existing geometry reader now skips the versioned four-byte Material CRC;
  independent BS83/BS34, both-byte-order and truncated-block controls pass.
  The earlier source-preserving _0/_1 interpolation follows the local TESV/map
  position-only, float32, child-ordinal and repeated partition-map semantics.
  Windows-only qualification passed5m11.54s,59warnings/0errors, no diagnostics
  in affected production files. Twelve scoped files were committed; inherited
  guidance and the failing full-speech test remain byte-identical. The existing
  windowless render command created a D3D12 device but rendered0/skipped1 because
  standalone byte-only game detection chose older-game asset paths. No image or
  visual pass is claimed. Repairing source-aware standalone routing is the next
  application fix; full head-motion/codec/playback acceptance remains separate.
  The bounded HeadPitch investigation reached its decision checkpoint without
  proving the active controller bone binding. Keep the explicit refusal and
  unchanged failing original integration test; do not guess a bone by its name.
- **M5 standalone source identity committed7daa1203:** the existing resolver now
  accepts source bytes plus the primary filename for established game detection.
  Original Skyrim HEDR1.7 no longer falls back to old-game skeleton paths. Four
  scoped files pass10cases/5methods, portable1m43.30s, Tests1m45.27s and
  Windows4m52.88s (59warnings/0errors). Existing byte-only callers remain intact.
  Inherited guidance and the failing same-FUZ speech test remain unchanged.
  The old sprite render adapter intentionally refuses original Skyrim; the next
  coherent production batch uses the existing full actor scene and D3D12 session,
  including generated textures, source receipts, readiness and GPU retirement.
  NpcExportPipeline has the same byte-only detection gap and is included in that
  batch. No image or animated export acceptance follows from the source repair.
- **Review status refreshed05:29:** loopback server100928 serves the existing
  catalog and samples. All87 raw item identities/resolutions and28035 feedback
  bytes are preserved (SHA256:5ac9839675ad1490ab95a5a91a5f1120fbe3dd26e5c6ae6a4cd9078a0f6c3fdf).
  An open page needs refresh after this ordinary restart. Current dispositions
  name the three Linux passes, Skyrim body/source fixes and remaining gaps;
  resolved feedback stays archived and no failed capture is presented as evidence.
- **M6 alpha replacement committed:**8e748724 uses the existing native decoder
  for certified static8-bit PNG alpha. Complete compatibility validation remains
  for unsupported layouts/metadata. The corrected Full build passed3m13.913s,
  10,773warnings/0errors,46 inherited scoped findings and0 introduced findings;
  no analyzer crash. All73cases/38methods pass, zero skips. The first failed
  diagnostic gate remains recorded. No consumer rebuild or pin bump was added.
  The next coherent complete-image normalization/brightness-alpha replacement
  must preserve all frames, timing, precision, metadata and ownership; native PNG
  writing alone cannot preserve APNG, so its in-process boundary is under review.
Both failed M4 animation alternatives remain withdrawn. No further full conversion
rerun is justified without a changed proof approach. Animated export remains a
deadline risk. No public operation is authorized.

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
- **M4 animation decision:** two bounded alternatives failed the actual stored
  Blender vertex155 gate, which remains0.000523029366320023m against0.0005m. The first
  common-world candidate is preserved in scoped stash
  `aa8b8b8f17bccfe834bc8fd9d6c90a144087b6aa` (11paths). The second stored-column
  candidate passed15Core,4Blender admission and34retained cases, but its13.474s
  actual query was unchanged. Complete X/Y domains require7,088,586,120 and
  121,182,600 combinations against the unchanged1024 cap; Z's first lane already
  exceeds that cap. It correctly refused enumeration. Its5paths were withdrawn
  into scoped stash `e32a15654453720971897dde567662eeeaa4e389`, preserving all
  unrelated bytes. No full conversion rerun is justified. The reconstructed
  v161 diagnostic is not the old live internal candidate. Existing Fast Core/Blender
  binaries contain withdrawn code and do not qualify restored source. The next
  step is an analytical dependency-proof decision before any further implementation.
  The source-only follow-up identified unsigned rounding-defect aggregation, but
  actual operands do not yet establish enough canceling identities: with X/Y fixed,
  Z needs36.503510micrometers of tightening. No third implementation is justified
  from this evidence. This enclosure is not proof of irreducible geometric error.
  October25's bounded source review ruled out a further local rounding-only
  implementation:8ac5a852 already handles source unit weights; the retained
  destination reference contains the entire Y interval, so even removing its full
  68.664551micrometer scalar residual contracts Y by zero. The optimistic X/Z
  improvements do not justify a new accepted bound. A binary32 counterexample
  retains a4.768372micrometer difference in x+round(y-x), so collapsing the whole
  modifier to y would be incorrect. No code, build or conversion rerun followed.
  Complete animated export remains a deadline risk; no tolerance/work cap changed.
- **M5 BMT actor fixes committed:** `ffd1727c4a0d3e49e3948837a342f09910fc0e84`
  fixes localized names, native loading/error retirement, original Skyrim rigid
  weapon/scabbard composition and packed outfits. Original OTFT000FF7E9 stores
  four items in one16-byte INAM; every FormID and provenance now survives, while
  malformed framing remains raw and explicitly incomplete. The synthetic shader
  fixture was repaired without weakening authored geometry assertions. The corrected
  cohort passed100cases/60methods, zero skips/errors,13.088s. Portable/Tests and
  Windows builds passed; Windows5m17.95s,59warnings/0errors. Its producer/obj DLL
  SHA256 isf613f863010938bcd429e38a6e9c75561d0458d68c96fc4287e00daabab6fc22.
  The final runner log's75/45 narration is stale; its exact-map check and XML prove100/60.
  Actual original Skyrim startup logged native scene readiness, but two desktop
  capture attempts failed with "foreground window did not report a process id".
  Owned app57296 was forcibly retired; visual acceptance and normal close stay open.
  Inherited guidance and Shared pinac858b2a remain preserved.
- **M5 Skyrim speech selection committed:** `4f4abf067a67a1f4e4be83d8c0b6eb1fae2c809f`
  admits Skyrim through the existing selected-source route, including a single
  primary plugin. Previously the factory excluded Skyrim, leaving prepared native
  speech unreachable. Fallout defaults and original-Skyrim carrier/voice/timeline
  refusals are preserved. Exact15cases/8methods passed, zero skips/errors,0.293s;
  Tests-only build1m44.56s,26warnings/0errors and Windows4m58.14s,59warnings/0errors.
  The unchanged portable application was not rebuilt, nor was the previous100-case
  cohort repeated. Windows bin/obj SHA256:
  `a1f83911c3c9aa97ad244925ae1ccf1c0756aca76aebf3a635e955fbaf75a303`.
  All source/pin/guidance guards pass; three paths committed and all owned build
  processes retired. Source/ownership/retirement code review found no new blocker.
  Native codec/playback and GUI acceptance remain open, including SSE parity.
- **M3 AWE current GUI:** `3f819dfd` loaded original BFBB PC SB_Model in the
  native renderer facing the camera, with its thumbnail also front-facing.
  Fresh native picking selected Mesh01 and displayed its bounds. Normal Alt-F4
  retired the new owned process; this named shutdown check passes. Actual image:
  `TestOutput/deadline-platform-20261024/awe-spongebob-native-facing-20261025.png`.
  This is bind-pose evidence with zero clips, not animated conversion. Prior Refresh
  cleared scene/details, rescanned144models and restored the filtered catalog.
  Different-source replacement remains open because PickerHost was not targetable;
  the earlier blocked-picker process was forcibly retired, not accepted as normal close.
- **M3 OTV:** prior named original terrain/thumbnail, WAV playback/half-seek,
  theme/localization, Data inspection, refresh and normal close checks stand.
  Picker/export, cancellation and consolidated acceptance remain open.
- **M6 distribution:** Windows and Linux modified-lqr rebuild/relink/runtime checks
  passed with original libraries restored. LinuxR2 completed14child groups, three
  PNG cases and actual AWE conversion with byte-identical8104-byte output. The
  replacement library was observed loaded; all22protected inputs stayed exact,
  restorationErrors is empty, and owned temporary symlinks were removed. Receipt:
  `TestOutput/deadline-platform-20261024/magick-receiver-linux-x64-r2/receipt.json`
  (SHA25634f9f62586cb3faa0d12b9ac8b807500c5b26f489b3b4f5ca6f83cada16737d8).
  Durable guest cache is retained for reproducibility. No WSL settings changed.
  This closes the bounded receiver check, not all codec/distribution terms.
  Public dependency disposition is committed atfd3ae7e3. The existing companion now
  records selective11-family instructions, GLib generators, guarded Cairo changes
  and no downloads. Remaining delivery work is exact selected source/configuration,
  usable relink inputs, notices, tool terms and recipient access. Rebuilding every
  codec, reproducing Configure or exhaustive source/object checks are not added
  acceptance gates; optional demonstrations remain distinguished from delivery.
  Public recipient instructions are now committed at01e9ddd4 in
  `docs/image-native-relink.md`, with the dependency inventory updated. They
  distinguish upstream-declared source/configuration from independently matched
  files, stock deliverables from diagnostic receivers and mandatory delivery from
  optional demonstrations. No specific missing source modification was observed.
  Existing companion materials were updated without duplicating their archives.
  The existing local companion is now assembled in place:17 original source/relink
  ZIPs, Configure tool, receiver instructions, self-contained recipient guide and
  exact original notice are present with21 named inputs verified. Only the small
  guide/notice were added; no archive copy, package or public distribution occurred.
  The three retained Windows publish outputs now have IMAGE-NATIVE-SOURCE.md
  links beside their executables (NMT63131ead, BMT74f73b310, OTV8e505074), with
  exact executable/notice identities and retained receipt bindings in the existing
  inventory. All21 inputs and preexisting inventory values were preserved. The
  final inventory SHA256 is0caf325f6a0bf6b67e999ae4b4f9c911114650c96b054dd008c116210c056bdd.
  NMT's native evidence remains aggregate-only; BMT/OTV receipts name the native
  hash individually. These are checkpoint-specific local bindings; Linux output
  bindings await scheduled access and no new publication is claimed.
  Binding that set to the final application delivery and final component/tool/
  platform terms remain open. The material inventory records its immutable inputs;
  earlier modified-receiver checks were not repeated.

NMT narrow-viewport camera correction is committed at5dc3f24e. Perspective framing
fits the narrower horizontal/vertical aperture with depth; orthographic framing
uses the same viewport constraint. Invalid dimensions fall back safely, and explicit
fit/presets extend the far plane without moving the camera during ordinary resize.
Both old narrow-window cases fail; seven corrected headless groups pass258checks.
One Full Tests-only build passes (1600existing warnings,0errors,4m25s), followed by
all9cases/3methods without skips. No runtime/Windows build was repeated for this
external HTML asset. This qualifies numeric compatibility-viewer framing, not a
native route or fresh GUI appearance. Existing204 inherited entries remain
preserved. Receipt:TestOutput/deadline-platform-20261024/nmt-viewer-framing-r1/qualification.json.

October 25 windowless original-map evidence: the existing BMT published CLI at
b7382f6465fa71c49f2792961282c8d4ab39c222 rendered Oblivion PSP's Rhalta_2 directly
through Shared native capture at 1920x1080. Exit0 in12.07s; the owned process
retired, native disposal succeeded and input hashes remained unchanged. The PNG
is2,490,213bytes, SHA256cf5ad9943008cd463e41287f4ed9b6a4bec46a5c39a4837b24d61061512b7e3d.
Actual inspection shows the textured corridor, arches, floor and placed objects.
The receipt records56world sectors,39,837triangles and164placed atomics; the
native composition contains165meshes,239nodes,897materials and82images. This is
named CLI map/capture evidence for rows12/14, not original-engine lighting,
interactive picking, collision traversal, actor animation or whole-map acceptance.
No desktop window, keyboard or mouse input was used. Evidence:
TestOutput/deadline-platform-20261024/bmt-rhalta2-native-r1.png and its
.png.capture.json receipt; the published executable SHA matches the retained
bmt-cli-localization-dialogue-publish-r3-result.json binding.

October25 14:20CDT: NMT3c0acc69 commits seven PS2 setup-state paths. Ordered
DIRECT A+D writes, packet identity and actual texture-resolution provenance now
survive parsing and material deduplication. A combined candidate passes all60
focused cases/37methods:59 R2 passes plus the one corrected help-fixture retry.
Full portable806, Tests1600 and Windows974 warnings/0errors; Windows8m44.90s.
The three new Windows diagnostics (two CA1068 parameter ordering and one reviewed
CA2000 ownership transfer) remain recorded for M6; inherited findings are not
cleared. Original Hawk export remains byte-exact312,968bytes/SHA256c0b635b97726b3741554d510fb3119064db4289d73742a372360dfe5e25d127c.
Its wrapper failed while recording a missing digest helper after the export;
raw failure is retained and the independent existing-file comparison is additive.
No repeat export or validator run was needed. Existing202 inherited file hashes
and204 original entries remain preserved. Native PS2 admission is still open.

NMT native capture is now committed atc4f7d61b33a13d0957014f48aad391b110c8cd89,
with exact Shared2c3fb2a9. The original boombox's first static-only refusal led to
one bounded integration through the existing placed-DDM world composition. R4
Full portable806,Tests1600 and Windows974 warnings/0errors pass; four composition,
placement/cancellation/framing cases pass, no skips. Prior60PS2/CLI cases remain
valid. The two CA1068 findings are fixed. Three scoped Windows diagnostics remain
for M6: two independently reviewed CA2000 transfer/retirement limitations in
MeshNativeRenderService, and RCS1238 nested conditional in MeshNativePngRenderer.
No analyzer crashes or copy failures occurred; no style-only rebuild followed.

Original THPS2X Xbox bboombox.DDM with original DDX/PSX companions now produces
five768px native PNG views, exit0 in12.77s, process retired and all three source
hashes unchanged. Inspection shows the complete textured front, back and top;
front-facing image bboombox_rear_right.png is385,801bytes/SHA2562209658a852fbbe6e47757375dfca6f42d92bda46b26480414dfc7438dca9c86.
The preset names describe geometric orbit positions, not inferred semantic front.
Green/pink source appearance is observed; original-engine color/lighting parity,
automatic thumbnail front orientation and other format strata remain unaccepted.
This CLI path reads original data without GLB conversion or fallback. Initial
pane defaults360/320 reserve more preview space; GUI appearance is still pending.
Thirteen owned paths were explicitly committed;202 inherited file hashes and the
original204-entry preservation boundary remain intact. Evidence:
TestOutput/deadline-platform-20261024/nmt-native-cli-r4-*-result.json and
nmt-original-boombox-native-r2-result.json plus its five PNGs.

BMT native actor-thumbnail implementation **27d591291** has passed independent review, Full portable
compilation(1002.84s,6207warnings/0errors), test compilation(415.04s,6851/0) and
90cases/60methods(16.82s,zero skips). Windows compilation passed1262.10s,6953warnings/
0errors. Actual original Lydia, Boone, Daedroth and Deathclaw producer captures all
pass at256square, including precancellation, cold/fresh rendering, warm cache reuse
and native/source retirement. Their PNGs total115,009bytes. Cold/fresh times are
5.98/1.40s,10.33/1.86s,4.65/0.92s and4.06/0.68s respectively; warm lookups0.51-0.74ms
reuse the same result without recomposition. This is measured scoped behavior, not
large-gallery throughput or persistent-disk-cache acceptance. Actual images show
complete faces/bodies/equipment; Lydia remains dark in the existing native lighting.
The first candidate exposed a real cleanup problem: its GPU objects require the
creating thread, so a failed disposal on one gallery worker could not be retried
by another. The corrected candidate gives capture/retirement a fixed owner thread,
retains failed owners for retry, drains the existing route before producer cleanup,
and exposes a stable successful-retirement gate before source release. No Shared
affinity rules are weakened. Fourteen explicitly staged paths wire the native
producer into the gallery; four inherited dirty files and exact pin remain intact.
Two test-only
CA1849 findings are the only candidate-path diagnostics in the portable/test builds;
repair them with the next test batch, without another production rebuild. Seven
additional XML warnings belong to unchanged inherited tests and remain M6 debt.
The later Windows build reports13unique diagnostics in affected paths (ownership,
formatting and inherited tab findings); classify and repair demonstrated new debt
with the next coherent actor batch, not a standalone formatting rebuild.
Native disk persistence, verified portrait cropping/gaze and Skyrim authored idle
remain explicit requirements, not completed by a full-actor initial-pose tile.
Two initial inspection-script failures occurred before rendering; corrected r3
uses the same built application. Raw failures remain. Actual producer evidence:
TestOutput/deadline-platform-20261024/bmt-native-actor-tile-*-r3-result.json and PNGs.
The bounded CPU-only original humanoid skeleton/part query also passed;
its source anchors are available for the portrait correction, not assumed accepted.

The same review found a concrete CLI gap: `render npc --gpu` admits Skyrim NPCs,
but current creature selection still uses the CPU path. A separately reviewed,
nine-path patch uses the existing native capture owner for qualified
NPC/creature kinds, forwards supported composition/cancellation options and refuses
unsupported combinations explicitly. It is now being applied after the four
producer captures; next qualify original creature CLI output. Internal capture alone does
not close command-line parity. No new command, parallel renderer or broad family
admission is introduced.

Original Skyrim Lydia now renders from the same qualified BMT published executable
through native CLI capture:15 composed parts,1024x1024,Rendered1/Skipped0/Failed0.
The PNG is332,185bytes/SHA25653d16f6b47dc2903207ab6387cc9e5656445614db7f96d53d77882b49eb504a3.
Actual inspection shows face/hair, body, armor, limbs and shield in the initial
pose. Frontal lighting is dark; this does not accept idle animation, requested
portrait framing, seeded inventory or full-game rendering parity. Two earlier
packaged-runtime startup failures remain historical. Using the known successful
map launch (publish working directory, default bundle extraction,2CPUs/6GiBheap)
resolved startup without rebuilding or copying binaries. Evidence:
TestOutput/deadline-platform-20261024/lydia-full-actor-native-r2/HousecarlWhiterun.png,
bmt-lydia-native-r2-result.json and bmt-lydia-native-r2-visual.json.

Bounded PS2 engine trace checkpoint: original THUG2 SLUS_209.65 includes the VU
program whose output tags match Hawk280/652. Main textured-pass binding and
inherited GS PRMODECONT/PRMODE are not yet proved; one caller explicitly overrides
GIFtag fields. Do not infer effective state from the bare skin or admit a native
actor using guessed influences. The next PS2 proof must bind a specific draw/pass
and its inherited state; do not repeat the completed material setup trace.

Next: prioritize native mesh/map/actor rendering and matching thumbnails through
shared preparation used by GUI and CLI. The PS2 static route needs retained GS draw
state and faithful source material behavior before native admission; the current
GLB/WebView path and its textured Hawk evidence remain available. Do not present
missing skin influences as actor animation. Continue an independent existing native
actor/map path while that adapter is developed. Use CLI/windowless checks while the
owner is at the computer. Retain accepted EOM, OTV and October25 Linux checkpoints;
do not replay them. HeadPitch awaits controlled original-engine observation, and
Reporter requires a different proof approach. Neither blocks these deliverables.
Preserve feedback and archive resolved review items.
November1 is not yet a defensible forecast; November14 remains the hard constraint
and all feature work remains due by November7.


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
  old exact candidate. Both common-world and stored-column alternatives are now
  withdrawn after the actualv155 gate failed. A passing reduced query justifies one changed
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
  work. The approved source-built Win2D is integrated; Microsoft distributed-file terms and
  LGPL-derived Bink and NMT MDEC IDCT obligations remain final-artifact checks.
  Repaired attribution does not close matching binary/source delivery.
- **Platforms and acceptance:** Windows is available; Linux is an explicitly
  scheduled validation batch, never a memory probe. Desktop testing must not
  interrupt gaming. Missing access or results stay open, with an early risk
  report rather than an automatic waiver. No macOS gate remains.

**October25 risk assessment:** November1 is not yet a defensible completion
forecast. The hard-deadline risks are exact animated GLB/Blender qualification,
actual full-actor/dialogue rendering and playback (native Addvar capture now works,
and its FaceGen material defect is corrected; HeadPitch binding and synchronized playback remain), and complete corresponding-source/component
plus Windows/Linux final-output qualification. These remain requirements.
NMT image adoption and the OTV row-rebinding repair are committed. Keep active
work bounded to NMT's demonstrated remaining camera/thumbnail gaps and the bounded Reporter
decision; AWE row4 common-journey acceptance is closed at647b0d1.
The October25 affected AWE/NMT/BMT Linux batch has now passed at its recorded
commits. Recent image diagnostic cleanup is committed; final component/source
delivery and broader required diagnostics remain the quality track. The animation proof decision is recorded as an
unresolved risk; neither failed alternative is active implementation. NMT's demonstrated GUI fixes are committed and
accepted in their named scope. Windows and Linux receiver replacement checks pass;
the quality track proceeds to exact component/source delivery. The Linux receiver
requiresGLIBC2.38 versus stock2.29, so it remains test-only and does not replace
the shipped binary. M2 remains dueOct28, M3Oct31; M4/M5 implementation remains
dueNov7, leavingNov8-14 for integrated quality/corrections. Missing any of those
gates triggers an explicit recovery report within the existingNov14 deadline;
it does not extend the date or reduce scope.

## Review evidence and feedback

October26 23:16: hairline before/after card is prepared but not live because the
controlled restart of owned PID9104 was blocked by automatic approval review.
`hair-review-pending.json` contains only the new card,3sample aliases and its scoped
checkpoint metadata. The original105-item catalog was restored to the running
server's exact bytes; live feedback reads pass. All saved feedback remains SHA256
84a5ffb3c669c35a11454e627c2b8b22257b00566af8f1657df681fe9296e3b9.
No feedback or prior item was reset; publish after an authorized restart.

October26 22:31: added one original TranquilityLane native terrain card. The104
previous item objects and saved feedback bytes remain unchanged (feedback SHA256
84a5ffb3c669c35a11454e627c2b8b22257b00566af8f1657df681fe9296e3b9).
The current catalog has105items/243sample aliases. The8768listener was absent
after restart; the same existing service is now running asPID9104. Local catalog
and PNG responses match their files byte-exact, and the feedback endpoint works.
No desktop/browser input was used. The hair comparison is diagnostic and has not
been presented as a fixed portrait or a newly accepted review card.

The unreviewed Addvar card now shows actual before/after images for18f0b6194.
Before editing, its feedback history was checked: no answer existed for that card.
All87 other raw item objects, both prior resolutions and every feedback byte remain
unchanged. No reviewed evidence revision was reset. Current page has88 items,
160 sample aliases and68 media examples (60images,7audio,1video). Server29792
serves the prepared update; browser interaction remains unverified after the
recorded security-policy refusal. Refresh the existing page to review the pair.

The existing [review page](http://127.0.0.1:8768/) remains the owner-facing visual,
audio and video review surface. Its catalog and saved answers are preserved.
The Foundation listener was absent on October24 at23:57. The existing service was
started without a window (PID51656); the current record was served byte-exact and
catalog/feedback bytes were unchanged. The separate8767listener was untouched.
The October 23 repair restored 66 display strings and 24 prior feedback matches;
88 recorded events / 80 answers / zero orphans were verified at that repair, not
asserted as forever-current counts. Reviewed items default to history, including
notes/issues; unresolved BMT music remains a follow-up. Changed evidence requires
new acceptance rather than inheriting approval from its predecessor. The October25
Addvar comparison retains the original dark-face capture beside the corrected
native render. All87 previous raw item objects,2 resolutions and28035 feedback bytes
(SHA256:5ac9839675ad1490ab95a5a91a5f1120fbe3dd26e5c6ae6a4cd9078a0f6c3fdf)
are preserved. The exact Foundation listener was restarted asPID29792; local startup
and listening pass. Automated browser verification is blocked by URL policy.

Actual current named native/GUI samples remain in
[AWE evidence](docs/validation/awe-current-gui-20261023.json),
[NMT evidence](docs/validation/nmt-current-gui-20261023.json) and the existing OTV
handoff. The diagnostic animation video compares source playback with an
unverified approximation; it does not qualify final animated GLB/Blender output.
Reuse valid evidence. Capture occasional real before/after samples for visible
changes, not new collections for unchanged implementations. No existing feedback
was rewritten, media copied or browser forcibly reloaded for this update.

## Execution discipline

### November 15 delivery correction

The November 14 deadline was missed. M1 alone remains accepted (1/6).
Foundation owns the scheduling failure: component work and repeated qualification
continued without closing the planned application workflows. Existing acceptance
criteria, all original scope, and the required quality/platform checks remain.
No replacement completion date is implied.

A bounded sample of 40 completed receipts in nine November 13-15 batches totals
4h21m47s: 13 BMT builds (3h16m07s), eight NMT builds (37m40s), 14 BMT/NMT test
runs (11m07s), one Shared build/test pair (2m40s), one NMT publish/delivery batch
(12m06s), and two native actor runs (1m47s). Selected receipt intervals do not
overlap. This is not a full-project labor account; cancelled/active/unselected
runs, investigation, preparation and waiting are excluded. Three adjacent memory
admission batches alone used six Full builds (63m17s) and 29.8s of focused tests.
The actor workflow had four builds (70m26s) and three failed test receipts before
its final native checks. References remain in existing BMT TestOutput batches
texture-pressure-20261115, geometry-memory-admission-20261115,
terrain-memory-admission-20261115 and sse-actor-workflow-20261114; NMT
nmt-sfd-cleanup-20261114 retains the additional diagnostic-correction round.
The Mobile staging-helper wait from 05:03 until the 13:05 release was about eight
elapsed hours. The usage interruption was external; the unnecessarily broad
reservation was Foundation-controlled. Its subsequent helpers took about one
second and at most 28 MiB. Do not count that wait as active development.

Effective immediately:

- Keep the existing two feature lanes plus one quality/platform track. Each lane
  must name one user-visible acceptance gate, its remaining actions, next actual
  application/original-data check and estimated active hours before new work.
  Prioritize dependencies blocking ready work; a component pass is not a gate closure.
- Owner correction, November15: finish coding the complete feature, including its
  intended user workflow and integrations, BEFORE its first build. Do not compile
  successive unfinished subcomponents. Then fix compilation errors and bugs in
  that complete implementation, rebuilding affected targets as necessary. Use the
  supported profiles; retain Full analysis at mandatory publish/pack/CI and final
  feature/platform qualification. No new build for documentation or a checkpoint ID.
  Keep the Shared candidate HEAD stable through related application correction
  rounds: commit the complete candidate before that qualification starts, or
  integrate its tested bytes afterward. Its Git revision enters every generated
  AssemblyInformationalVersion; moving it mid-round rebuilds unchanged dependency
  assemblies. November16's AWE correction showed that avoidable churn. Do not
  trigger another validation build merely to refresh the embedded checkpoint ID.
- Check original fixture selection and expected behavior early. Schedule the
  representative application check as soon as prerequisites and permission allow,
  before expanding adjacent components. Batch related fixes for the same workflow.
- Use one designated independent review for a risk-bearing batch; repeat it only
  for changed behavior, a concrete unresolved finding, or a required quality check.
  Retain useful existing reviews. Stop per-change acceptance bundles, duplicate
  manifests, copied source trees and repeated proof/hash inventories. Keep one
  compact per-feature result in this record, ordinary diagnostic logs, necessary
  failure reproducers and outputs needed for owner review. Reuse required quality
  evidence instead of generating another receipt hierarchy. Keep only necessary
  current generated outputs; preserve original inputs, feedback and user files.
  Use the owner's existing exact-path cleanup CSV/script for discard items that
  cannot be removed. Do not start a new evidence or storage-audit project.
- Separate canonical source freezes from workload admission. Per the November 16
  owner correction, independent builds may use both wrapper-admitted slots; queued
  turns alternate by session. Foundation does not reserve the build window or
  approve peer builds. Keep native/GPU measurements free of competing visible
  runs, announce those runs with their duration, and retire only owned processes.
  An interrupted chat must not leave safe peer work blocked.
- Enforce the existing four-hour decision and eight-hour approach-change rules
  using active time, without restarting the clock for each related subcomponent.
  At the checkpoint choose a bounded next test/implementation, an alternative,
  or an explicit blocking decision. Continue independent work.
- Report gates closed, exact remaining acceptance failures, active execution time,
  external waiting and forecast changes. Do not substitute commit/test counts for
  delivered workflows. Estimate the remaining dependency chain before proposing
  another whole-scope completion date; do not silently extend the missed deadline.

Current sequence, November16 late evening: all four applications now record
canonical Shared f3514155. The approved ControlGallery scale probe and PCSX2
session are complete and closed; no native session remains authorized.
OTV scanner/catalog Full passed in 9m47.41s; all 23 cases pass with no skips.
The seven-path batch and f3514155 pin match four source/PDB checks. Two new
CA2000 ownership warnings form one grouped correction; existing formatting stays.
The ordinary compressed log remains under Shared/TestOutput/quality-20261116.
Bethesda released its BMT hold at November 17 00:35 after thirteen commits
through ec56ade1d. OPEN-RESOLVER is committed; OPEN-IMA passed seven original
image cases and awaits its analyzer correction. Mobile has the next integration
turn; Foundation has no planned BMT edit or pinned-Shared move. Mobile's two listing/export commits and extra
ClassicCaptureStructuralParityRetailTests.cs path are received with no Foundation
source overlap; its D9 candidates remain pending review.

NMT8c27cd2ef66abf11e94a5d29e3f87680590e46cc commits the three-path frame guard.
Full36m04 and test-only correction5m42 pass;67/67pass0skips,four source/PDB
checks,zero new changed-line diagnostics. Six inherited fixture-formatting
warnings and207unrelated status entries remain. OTV6440908620ab75c5f4541dca61c989991322f3fd
commits seven scanner/catalog paths: Full1m00.98,23/23pass0skips,four source/PDB
checks,zero changed-line diagnostics. Three unrelated entries remain. No native
or platform-wide gate closes.

The Shared same-clock refinement is committed as 9ba1e300 and the lazy Gallery
feature as 36fa3c9f. Core 70/70 and Blender 70/70 focused cases pass, zero skips
and changed-line diagnostics; source/PDB and deployment checks match. Original
revision84/vertex155 bounds 0.3480203409204009 mm below unchanged 0.500 mm,
using 5196 of 6334 remaining work, 1138 left, 4.001 s. This is a conservative
post-query replay, not whole-clip admission. AWE 5b5900c8 adopts 36fa3c9f after
Full both-target integration (9m31.48s), Gallery 17 new +15 existing cases, and
Windows null-guard correction (3m57.89s); source/PDB/copy checks match and changed
line diagnostics are clear. Canonical Shared preserves all inherited edits;
its index is empty after the reviewed 13-file reconciliation, recovery stash retained.
One full original Reporter conversion returned Unsupported after 42.88 s:
persistent preparation work exhausted, zero bytes written, no memory stop.
Same defaults/limits; no automatic replay. The ordinary report and compressed log
remain in the existing quality directory. Bounded phase-owned complete time-cell
evidence reuse is now frozen and independently reviewed in AWE/shared: ten paths,
First cache qualification: Core Full passed4m30.14 (12248 graph warnings),
Blender Full1m43.74 (2860), zero errors. Core source/PDB995files/391virtual
and tests711/0 pass; deployed Core DLL/PDB match. Shared's MTPv1 needs
--no-progress; Root's first --progress invocation ran no tests (exit5), corrected
in the combined Blender lease. Sessions85857/59719 are terminal. Results:
Core final Full (88.26s) and51/51 pass without skips; WinUI Full56.75s passes.
No new diagnostics remain in map-home paths; inherited Core/test/host sites stay
separate. Core PDB995/391virtual, tests711/0 and WinUI262/61 match source.
Map-home four-path commit05f24740ee0fd9fa4d8fcab843bbee6262348c3b is canonical,
with every inherited edit preserved and index empty. No app pin has moved.
Blender final Full passed164.06s;42/42 passed0skips10.965s after the fixture-only
102MiB correction. Product limits and scheduler/no-refund assertions are unchanged.
Core PDB995/391virtual, Blender252/112 and tests184/0 match current source;
deployed Core/Blender DLL/PDB match. No new cohort diagnostics;47 inherited remain.
Canonical nowf854f4b0ecf9ea0b4adc65bb5669f380dcc83884 contains cache10 plus
map-home05f24740. Both candidate and canonical indexes empty; canonical inherited
changes retained, including the reviewed Phase field/throw reconciliation.
AWE Full solution integration23496 passed8m58.37s,25081graph warnings,0errors.
Attempt1 stopped precompile0.20s for invalid solution Platform; corrected onlyrunner.
Source/PDB/deployed copies match; AWE3b0a119721f90c3ed4f538c933467e4585d070ab
commits only the f854 Shared pin, preserving three inherited Gallery edits.
Original CLI export4614 ended Unsupported25.4553493s, persistent work exhausted,
bytesWritten0/no.blend, canceled=false/memoryStopped=false; no timeout/cleanup error.
Existing reporter-cache-report.json and compressed export log retain this failure.
Diagnostic3 completed in26.009s: ordinary work refusal, revision84/attempt3, geometry761622 of1035128 phase units; total1048576 exhausted. The old successful replay used adjacent interval853177359..854966928, not current rejected844788751..853177359 or child844788751..849598219. No cache route omission found. Only scalar diagnostics retained; no output/bundle or limit change.
NMT 28c35f6cac5d7b9b2bb96e1e7de72da4bf920e3f committed f854 plus12reviewed cleanup files. Full26m52.72s,0errors,437/437pass,0skip; five source/PDB checks/deployed copies match,0diagnostics in12changedfiles.207inherited status entries preserved,indexempty.
BMT pin-only e93be2a11 committed f854. Bethesda28 released after b2ae0291c: Development build/default and three fixture classes pass; North Creek one-map passage look passes, movement remains open. Mobile035 now holds canonical BMT source/HEAD/pins; no Root writes there. OTVworkingf854, parent64409086 unchanged, finalqualificationpending.
Reporter diagnostic4 terminalrefusal; live rev84vertex155 parent844788751..853177359=0.6308409902mm fails; child844788751..849598219=0.3669996389mm passes.6954querywork+6217setup each; no nativekeymutation/limitrelaxation/fullrunacceptance. Only gzipscalars retained.
Canonical Shared5eabfdfb1b1b9ab16569972dff2c3b457800edc6 and AWEcandidate include complete-cell norm feature: Full1m11.96s,43/43pass/0skip,nochangedlinediagnostics,twoPDBchecks pass. Fourfiles committed,inheritedcanonicaledits preserved,indexempty. Consumers retain previousqualifiedpinsuntilintegration.
Encoded-blend productionFullpassed40.56s; finalFulltestrecheck115/115pass/0skip,no new-file diagnostics,matchingPDB. Two method-local ownershipannotations independentlyreviewed. Windowlessproductioncapture probe Full17.67s/0warnings/0errors, source/PDB andsixdeployedpairs match; actualhardware55checks/eight64x64captures passed7.545s, preferred4x fractionalresolve, alternatingdrawrestore/refusals/ownership pass; workerretired,exit0. Noimages/window/input/settings changes. Root graphicsreservationreleased. Shareddecfa7f3909a24233db322831478542de95c3161 now commits all23 exactqualified candidatepaths, preservinginheritededits andemptyindex. AWE Fullintegration attempt3 is the soleRootworkload; finalOTVadoption thenoriginalReporterexport.
AWEcb332d9 and OTV17c52e4 adopt Shareddecfa7f3: AWE Full10m06.25s/0errors,fivePDBchecks/32deployedcomparisons/0changedlinediagnostics; OTV Full3m47.88s/0errors,10/10pass/0skip,fourPDBchecks/21deployedcomparisons. OriginalReporterexport2 remainsUnsupported/workexhaustion20.489s,bytes0,no blend,no timeout/memorystop. Diagnostic5 counters-only: rev84/attempt3,GeometryCallback761606of1035112phase,16workleft; noqueryreplay. Two source-complete-before-build batches inprogress:6-path Shared earlycompletedclockcover lookup,5-path NMT animationpreparation/admissionretention until existingviewerhandoff. NoRoot workload/graphicsactive. NMTworkingShareddecfa,parent28c35unchanged; BMTMobile035hold honored. Whole-clip export/savedoutputchecks remainopen; nofidelity/budgetrelaxation.

Mobile38de625dc and its released turn are received. Both1920x1080v4candidates
and exact replay are reviewed, not promoted. Map2 sheets show near-texture scale,
wall-boundary, far-cutoff and Dawnstar-color differences. Outline figures compare
BMT exports, not original runtime captures, and do not quantify the camp capture.
Main-window behavior/movement/floor/ceiling/objects remain open. Mobile's single
D9 card owns the five owner choices; no duplicate Foundation questions.
No Root BMT hold/pin move/GUI.

Selected THPS3 skin material feature is source-complete: the original 39 paths
plus BinMeshDffFixture.cs, now 40 paths. Final grouped-correction digest
b6a89ba5a871fc7661c6bde7024133c3fc24ae87384c4720ccb507c66d7421f8
uses sorted '<relative path> <lowercase SHA256>\n' UTF-8 lines. Source reviews
and scoped diff checks passed; inherited work and the root README are preserved.
First Full portable/Windows/test build passed in 27m19.54s against Shared
36fa3c9f. Four source/PDB checks passed (2002/2154/1467/166 files) and deployed
copies matched at that first build. First focused run: 428/433 passed, 5 failed,
0 skipped, 5.779s after the shared-slot wait; session 51342 is terminal.

Grouped corrections are complete and reviewed: valid BinMesh fixture extension
merging; original PS2 HAnim bit 0x08 admitted only in the typed 0x310 specialized
route; 17 new analyzer sites fixed, 87 inherited sites preserved. Four new flag
cases raise the next run to 437. The ordinary-route negative has an otherwise
admitted unchanged control. All exact palette checks and original tolerances
remain. Static source-byte inspection found no invalid/duplicate positive slots,
no nonfinite semantic IBM values, and weight-sum error at most 8.94e-8.
CPU-only shader correction now passes all three entry points with zero diagnostics:
VSMain 2184 bytes, PSColor 6048, PSInspection 6240. Session 71972 exited 0.
The unchanged 40-path freeze passed the grouped Full correction build in
19m16.53s: session 40512 exited 0, 3797 warnings and zero errors. All 17 new
diagnostics are cleared; the 89 remaining cohort sites map to unchanged HEAD
lines (the two additional formatting sites belong to the newly included helper).
Portable/Windows/test source-PDB checks pass: 2002/2154/1467 files, and deployed
Core/Blender plus portable/test copies match. Portable DLL fa0d9b2720bba5bf13f1b29c57a23a25ccbec5e30575de6f041bf0511a6e56d7;
Windows DLL 36c03b50153e6280902372db90c8558790ee8d0d93af51f8a842f4a5da539e15;
Test DLL f69e3d4f5dee75dba8fcccfD0873c7ad2a57e7b3b9438769fa8ad8f7a03b1e1b.
All 437 focused cases pass with zero failures/skips in 5.581s; session 68867
exited 0 after admission at November 17 04:52 CST. Existing log:
nmt-ps2-skin-tests-2.log.gz. Commit 2cbce43fcc4b6b33274a33c0a7e33cdc700a19b0
contains the 40 feature paths plus Shared 36fa3c9f; a concise documentation-only
qualification paragraph was added after tests. Index clean; all 207 unrelated
entries and root README preserved. No push or native visual acceptance.

No device or window was created; native rendering acceptance remains open. Existing BINDING-NOTES
section 14 holds the source-binding facts. No new payload/acceptance bundle.

BMT pin-only commit 815fda9f3605e99169263c3ec38bc9af8a509a0a records qualified
Shared 36fa3c9f. Bethesda released build 26's hold at 04:41 after OPEN-WORDS
7873c3e87 and ASSET-LAZY-ADOPT 59183bf79; three docs commits through 3cd76b564
are also in. Build 26 used AnalyzerProfile Development and both targets: zero
errors; default suite 34153 passed, zero failed, 9919 skipped; fifteen real-data
groups without failures. This is reported peer qualification, not Root Full.
No Root graphics workload overlaps the peer's window checks.

All three Foundation timing fixtures are now in canonical source, uncommitted.
RuntimeMilestoneTests.cs remains SHA256 010826125bfe55743363eb3b43e387787e5e052f7c167e561b9830636fb888a4.
The reviewed bmt-test-scheduling.patch (74ef253c174fe20091d6e175c67cf450e56afef41a721938ad34afcfa8624c53)
was applied only after the release/docs commits, without changing HEAD or index.
RuntimeSessionTests.cs is f376aa9e6435ddf49d81fc227fdaff82c1c5fe5823e7548174bf8ba00d7326f6;
DedicatedWorkerThreadTests.cs is 49e3816d697cae9ccd4a2026a64ac0e0b5c8f98c2604253e169c567e430a9878.
Scoped diff checks pass. Peer build 26 ran the same patch and milestone fixture:
49/115/7 isolated cases each passed three runs, with no class failure in its
default suite and no changed-line Development diagnostic. Full qualification
and a three-file commit remain for the next necessary BMT Full batch. Positive
events and worker drainage are deterministic; negative deadlines and assertions
are unchanged. No Foundation source hold or commit/pin move is requested.

Bethesda build 27 at 3cd76b564 owns a canonical BMT source/docs/HEAD hold
since 04:47 CST until its release. Root preserves the three frozen fixtures.
Bethesda owns SPRITE-ALPHA, BsaDiscovery disappearance handling and the named
SingleFileTab dialogue/record overhaul; Mobile owns PSP packages and Travels
entry framing. Their 04:52/04:53 notes establish untouched 2D-to-3D Dawnstar
opens at the rock center. Foundation owns a separate Shared home/focus contract
correction: source review confirms that first-event sampling records whole-
document home before entry framing. Reviewed world-map-home.patch is applied in AWE/shared, not yet qualified
(SHA256 87d5a32d52ca06219c3b3116800ff4688405847cbe29f9c0b0f800c7b3a27eda):
WorldFocusTransfer, WorldViewerHost, existing WorldFocusTransferTests and
docs/world-viewer.md; eight new behavioral cases plus seven existing. The
smallest Full targets are Core.Tests net10.0 then WinUI windows10.0.19041.0,
ordinary references enabled. WorldFocusTransferTests 15 plus WorldViewerSession
4, WorldFocus 3, MapViewportState 9 and WorldSceneCameraPlan 13 total 44. Use
Shared MTP --no-progress / repeated --filter-class invocation; portable
WinUI.Tests alone does not compile the host. Home comes from entry frame
else map bounds; center-only half-DIP tolerance, pan and selection are preserved.
Unknown/absent ground remains valid for a deliberate free-camera focus. The first cache freeze released; qualify the combined Core tests and WinUI host
with this source batch. No GUI or peer pin
move. Shadowkey uses VERIFY.md section 4 with frame-time units open; the new
owner update artifact remains Bethesda's publishing lane.

NMT's remaining 89 cohort diagnostics now have a complete source correction
applied across 12 files after commit 2cbce43f. The reviewed parser patch adds
three null guards, removes one redundant assignment and documents both valid
DDX ownership transfers; TXD retains its Fail result behavior. The independently
reviewed style patch fixes 60 formatting sites and adds 23 brace pairs without
changing token literals, scope, else binding or exception flow. Both applied
together; scoped diff checks pass. Index remains empty and all 207 unrelated
entries are unchanged. The correction is uncommitted/unbuilt and joins the
next necessary NMT Shared-adoption build; do not claim diagnostic closure yet.
The 2cbce43f Full/437 result remains tied to that committed source. Applied
patches remain beside existing logs: nmt-parser-contracts.patch (7d73b151...)
and nmt-inherited-style.patch (e4669478...). No standalone build or new bundle.

The quality/platform track retains the current BMT Linux source memory limit
and the named distribution/licensing decisions. Bounded OTV Full-log review
found the examined resource-module, stale-reader, MIDI-snapshot and NE-buffer
ownership/null warnings already handled by retained-owner cleanup or buffer
replacement. The public-entry Program.Main(null) guard and XML contract are now compiled
and committed with OTV6440908; its CA1062 is cleared. Normal process startup
supplies a non-null array. No separate test or receipt bundle was created.
This is a scoped review, not whole diagnostic clearance.
OTV1cd3fb8 completes the bounded CLI entry callable review by reusing matching
reviews and covering cleanup/recovery/serialization gaps. Two methods gained XML
contracts and one local function gained ordinary comments; all non-comment code
is unchanged. The existing handoff holds the review. No extra build/test was run;
transitive scanners/codecs, whole XML coverage and runtime gates remain open. THPS3's bounded runtime frame/palette witness is now retained in BINDING-NOTES.txt
section11; remaining material/geometry plugin obligations stay open.

OTV scanner/catalog correction is committed as6440908 after Full/23/PDB
checks above. Cursor WORD metadata and zero-height256 sentinel, invalid minimum
DIB child continuation, catalog read/cancellation and exact failed-close ownership
are covered. Eleven cases are new. The existing handoff records callable costs,
whole-payload probes, repeated descendant/sibling traversal, borrowed cursors and
cancellation limits. Inherited README/navigation documentation remains untouched;
no new native-window or platform-wide claim.

- Work in canonical main checkouts and exact submodule pins. Use explicit-path
  Git checkpoints; preserve unrelated work and genuine third-party obligations.
- Compile affected targets once per coherent integration batch; focused tests
  once, then only repeat for changes, failures or a concrete unresolved concern.
  Run comprehensive checks at integrated candidates and final qualification.
- Serialize heavy work under existing memory limits. Background builds during
  gaming are authorized when limits pass. Current desktop testing requires the
  applicable user authorization; historical away windows are not fresh permission.
  Keep Windows memory checks local. Do not start WSL implicitly. BMT Full Windows
  uses a proven 6GiB compiler heap; do not infer its limit from a Fast
  build. The wrapper's TimeoutMinutes bounds admission, not compiler execution;
  explicitly monitor the actual run budget and retire only its own processes.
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

### October25 22:02 component checkpoint

Shared47db66aa preserves all logical sampler/material identities while sharing complete equivalent physical descriptors and eleven-slot tables; the2048 cap is unchanged. R1 test-build failed on a fixture convenience API absent from the retained Core binary; R2 constructs the same fixture through the existing public constructor, with no assertion or production change. R2 passes98cases/38methods, Full renderer/sample builds and actual existing D32/D24 background-depth probes. D24 runtime evidence verifies depth/color; it does not independently write/test stencil. NMT actual Warehouse and Vans qualification is still open.

BMT explicit original-HKX binding/native/CLI candidate is20 owned paths with4 inherited paths preserved. Source review repaired incomplete rigid-part animation, silent portrait fallback and stale transparent sort centers. The current85-case/29-method cohort includes31 new cases/9methods plus directly affected existing portrait/policy cases; it is queued behind the one coherent Tests/portable graph. Actual original actor binding, Windows execution and posed images are not yet accepted. Automatic idle selection, gaze, GUI clip selection and animated disk persistence remain open.


## December 3 Foundation-aux integration update

Bethesda build 88 completed its guarded Windows qualification and landed locally through product commit 0e362ff5a and README commit 1844a8f64. All 36 groups passed, including 177 texture-bearing models. Mobile 070 has the next Windows turn on the README commit. Foundation effects 67 r3 can now verify the real release identity 1844a8f641b73a5aca621c309e1e0b613301686c. The separate waveform cache candidate awaits its integrated Core run. The four consumer pins remain at 3964042e.


## Mobile turn released December 3

Mobile 070 landed at c1dcd3f71 on B88's README commit. All 103 selected retail cases and the eight CLI records passed. Neversoft queued the exact Skate Shop comparison at 17:47 CST and was given the Windows slot. Foundation-aux queued the Shared waveform qualification behind it. The Linux host check still needs the BMT Shared checkout clean at 3964042e. Six lockfiles in that pinned checkout currently contain concurrent edits. The actual pins were unchanged at the end of Mobile 070.

At 18:00 CST, the existing Mobile checkout was clean at c1dcd3f71 with the exact pinned Shared and DDXConv revisions. Its seven working files retained their original SHA-256 values when the checkout advanced. Linux host qualification accepts this checkout as the Bethesda source. All five Windows-side Bethesda wrapper dry runs matched the maintained plan. Use `linux/command.ps1 --run --bmt-source mobile` in the booked Linux turn, followed by `--verify`. The wrapper rechecks the provider against canonical HEAD before starting. [Linux host receipt](TestOutput/foundation-aux/takeover-20261203/linux/mobile-source-host-check.json) · [Wrapper dry runs](TestOutput/foundation-aux/takeover-20261203/linux/mobile-source-dry-runs.json)

Effects 67 r3 has also passed its source preflight on c1dcd3f71. The four test groups and shader checks will run in a plain source directory built from the committed Git blobs. It includes 11,537 Bethesda files, 5,821 Shared files and 53 DDXConv files. This route preserves the concurrent edits in canonical Bethesda. [Effects prerequisites and qualification command](TestOutput/foundation-aux/takeover-20261203/EFFECTS-67R3-PREFLIGHT.md)

Foundation-aux is continuing the Foundation, Bethesda and Mobile handoffs. The December delivery plan, finite checklist and shared-component ledger govern this work. Neversoft was asked to confirm its consumer responsibilities for the common asset browser, preview, export and Linux CLI. The Foundation-aux Windows run on Shared `4c592402` passed the waveform marker and 120 repeated prepared-media cases. Full Core recorded 7,212 passes, ten skips and one failure when a regional map tile finished during shutdown. A two-path repair and original-source regression are queued. [Core run](TestOutput/foundation-aux/shared-waveform-cache-20261203/integrated-20261204-000333-38648/core/console.log) · [Map qualification](TestOutput/foundation-aux/takeover-20261203/Qualify-RegionalShutdown.ps1)

Build 88’s compiled Bethesda catalog reproduced the literal gallery help key in English and Canadian French, with and without layout expansion. The shared fallback candidate keeps game-specific captions and resolves common labels from Foundation. Its product build and consumer desktop check are pending. [Gallery help investigation](TestOutput/foundation-aux/takeover-20261203/thumbnail-help/README.md)

Neversoft confirmed the December plan and accepted NMT’s Foundation adoption, the Windows PS3 map and PSP actor checks, and the Linux packaged CLI and original-asset export. Its next Linux run uses NMT `f5539163` and Shared `3964042e`. The agreed cross-tool check follows an original source through browse, preview and checked export, including keyboard focus, selection, scroll, cancellation and shutdown. The first checklist rows to revisit are 2, 5/6, 8 and 24. Each model destination consumes the same `ModelDocument`; direct Blender and GLB output each need their own evidence. [Neversoft handoff](INTER-SESSION.md) · [Program requirements](docs/program.md) · [Component ledger](docs/shared-foundation.md)

The December 5 [single-renderer proposal](../BethesdaMultitool/TestOutput/foundation-design-20261123/lane-d/renderer-merge-design-v3-owner.md) includes Neversoft’s December 3 technical review. P0 measured 31 NMT production shader entries at 19 call sites. The proposal now calls for exact object ID and depth checks on integer picking targets, retail PS3 draw order, PSP sampler/depth behavior and PS2 ordered color/depth operations. Neversoft’s repaired Skate Shop candidate captured the interior. The picking and remaining retail checks are open.

Bethesda build 88 exported and previewed two checked Skyrim Xbox textures from 18,546 archive entries. The exported quiver DDS and the decal mip payload matched the independent references. Foundation and Pillow agreed on all 16 mip levels. Bethesda’s private BC2 reader read the wrong color selectors on the second row of the two 2 × 2 mips. A four-path Bethesda adoption patch uses the Foundation decoder already shipped in the app and invalidates old thumbnail cache entries. It passed source preflight. Product compilation and desktop checks are pending. [Patch and measured results](../BethesdaMultitool/TestOutput/matrix-plan-20261116/SHARED-BC2/RESULT.md)

Foundation-aux landed map retirement `0b50ce29e` and waveform cache contention `c1a62a78e` locally. The map’s original code failed the two new cases. The candidate passed both, 12 repeats of worker retirement and all 19 map cases. The cache passed the held-marker case, 20 runs of its six prepared-media cases and the default Core suite. xUnit counted 7,215 passed, eight skipped and two opt-in Granny tests unselected, zero failed. The landing script now checks individual results and counts explicit exclusions separately. The apps still pin `3964042e`. Neversoft started its packaged Linux CLI run at 19:04. The host check for the following AWE, OTV and BMT run found no blockers. [Map results](TestOutput/foundation-aux/takeover-20261203/map-20261204-005624-1280/summary.txt) · [Cache and full Core results](TestOutput/foundation-aux/shared-waveform-cache-20261203/integrated-20261204-005854-39880/landing.json) · [Linux host inputs](TestOutput/foundation-aux/takeover-20261203/linux/post-wave-host.json)

Mobile’s three Shadowkey menu slices also passed their source preflight on the seven-file 070 landing and its retained test records. The four cumulative build and retail comparison runs remain queued. [Landed-source preflight](../BethesdaMultitool/TestOutput/mobile-20261111/SK-MENU-RETAIL/integration/preflight-landed-070.txt)

### December 3 shared shell and dependency checks

AWE, Oregon Trail, Neversoft and Bethesda each construct Foundation’s ExploreShell and load the shared AwtTheme.xaml resource dictionary in App.xaml. Each consumer pins Shared 3964042e. The source checker verified the four gitlinks and clean Shared checkouts. With restored dependency graphs required, the canonical AWE, Oregon Trail and Neversoft application projects resolved seven, four and seven Shared projects respectively. The kept Bethesda build 88 checkout at 0e362ff5a resolved five for each of its application and Core projects. The canonical Bethesda checkout at c1dcd3f71 lacked its Core restore graph at the default location. The scheduled Linux run checks fresh graphs against that commit. Desktop keyboard, selection, scrolling and checked-export acceptance remains on the [finite delivery checklist](#finite-delivery-checklist).

Seven workflow layouts now have shared definitions in AwtTheme.xaml. Bethesda’s archive browser and NIF, DDX and batch converters are among nine views using the original keys. Ten Neversoft views use them, including the archive extractor, mesh converter and texture browser. Two consumer adoption patches retain those keys as aliases. All 14 resolved style definitions match their originals, including the theme-resource references. The candidate preserves all 15 other Bethesda styles and nine other Neversoft styles. Neversoft owns its consumer patch. The current consumer pins and Windows acceptance are tracked separately. [Per-view adoption evidence](TestOutput/foundation-aux/takeover-20261203/workflow-styles/adoption.json)

### December 3 evening takeover

Shared main contains the seven converter layouts at `2dd294bd` and the application catalog fallback at `f9e80d36`. Four compiled application factories reproduced the literal gallery help key across two locales with and without text expansion. The corrected localization sources passed all 16 combinations and all seven waiting-tile cases. The normal product build, complete Core suite and visible keyboard and gallery checks remain open. [Catalog checks](TestOutput/foundation-aux/takeover-20261203/thumbnail-help/README.md)

Bethesda validation candidate `3a16e188e` pairs its nine converter/browser views with Shared `f9e80d36`. Windows retrieved all 12 expected resources from a private copy of the official build 88 desktop. The subsequent candidate `bdc5ae0f6` also uses Foundation to decode BC2 textures. The changed Bethesda preview matched every mip of two original Skyrim DDX textures and both exported DDS files. The candidate still needs a complete managed application build. The canonical application gitlinks remain on `3964042e` for their booked Linux runs. [Build 88 resources](TestOutput/foundation-aux/takeover-20261203/workflow-styles/bethesda-90b4b2304/retained-b88/desktop-resource-result.json) · [Retail texture comparisons](../BethesdaMultitool/TestOutput/matrix-plan-20261116/SHARED-BC2/RESULT.md)

Bethesda’s Daggerfall quest naming slice passed 19 focused cases and checked 767 quest groups and 2,305 links across eight installations. Mobile corrected the menu CLI check for wrapping in the OpenedBy field and staged six retail identities for the final Records look. The build 89 preflight on Mobile 070 assembled five packages and 55 test groups. Its guarded runner follows the Foundation Linux rehearsal and yields to the December 4 desktop reservation. Build 90, the Mobile menu build sequence, and the desktop checks still require their turns. [Daggerfall naming](../BethesdaMultitool/TestOutput/matrix-plan-20261116/DF-DIALOGUE-QUEST-NAMES/RESULT.md) · [Mobile Records](../BethesdaMultitool/TestOutput/mobile-20261111/SK-MENU-RETAIL/look/README.md) · [Build 89 successor](TestOutput/foundation-aux/takeover-20261203/run_b89_after_linux.py)

Bethesda candidate `d78c3d47b` adds the archive-length fix to the gallery candidate. The focused build compiled 21 production files. Four synthetic cases passed and two original Skyrim archive entries returned the exact checked export bytes. The Foundation adapter now reports the decoded length as unknown while it still has only the stored length. Mobile also rehearsed landing all three menu packages, including interruption and resumption on a base with later changes. Its four real builds and final Records look are open. [Skyrim archive comparison](../BethesdaMultitool/TestOutput/matrix-plan-20261116/SHARED-BSA-LENGTH/RESULT.md) · [Mobile landing rehearsal](../BethesdaMultitool/TestOutput/mobile-20261111/SK-MENU-RETAIL/integration/landing-rehearsal.json)

Neversoft finished its Linux delivery at 22:28 CST. Foundation’s first preflight found active .NET processes and started no job. The Foundation retry uses the saved run, waits for those processes to clear and checks each of the 13 stages through the normal build coordinator. Bethesda 89 follows a successful Linux result. [Foundation Linux run](TestOutput/rehearsal-20261203/run-aux-linux/rehearsal-result.md) · [Retry coordinator](TestOutput/foundation-aux/takeover-20261203/linux/resume_after_gate.py)

At 22:47 CST the coordinators for the Foundation Linux run, Bethesda 89, the four Mobile menu builds and Bethesda 90 were live in that order. Neversoft confirmed its build and Blender work had cleared. Mobile and Bethesda 90 both retain the Friday desktop reservation. Applying the four Bethesda 90 packages before or after the Mobile menu changes on projected build 89 produced the same tree, `d503bb29cd81c218340d768f64200bfdfce9f9a7`. The post-90 dialogue transcript passed 79 focused tests, with all 20 measured rows wrapping to the first word across four games. [Mobile coordinator](TestOutput/foundation-aux/takeover-20261203/mobile-after-b89/status.json) · [Build 90 coordinator](TestOutput/foundation-aux/takeover-20261203/b90-after-mobile/status.json) · [Transcript validation](../BethesdaMultitool/TestOutput/matrix-plan-20261116/DIALOGUE-TRANSCRIPT-INDENT/RESULT.md)

The three-application Linux rehearsal started at 23:08 CST after the SDK shut down an idle compiler server. All three committed application archives and Ubuntu preparations passed. AWE's first default run had three failures. The unchanged revision passed the repeat with 4,506 successes and 278 skips, all 70 focused tests passed, and the retail mesh, PNG, dialogue and PCM checks passed. Its verified Linux CLI and two Windows programs are assembled in a local delivery of 432 files. Oregon Trail and Bethesda remain in the original guarded run. The AWE test-only candidate af789252 isolates companion discovery and stages the two original atlas inputs. Its 7,627-source archive differs in three test files. [Rehearsal](TestOutput/rehearsal-20261203/run-aux-linux/rehearsal-result.md) · [Local AWE delivery check](TestOutput/foundation-aux/takeover-20261203/delivery-source/final-delivery/awe/finished.json) · [AWE test candidate](TestOutput/foundation-aux/takeover-20261203/linux/awe-fixture-integration.json)

The Foundation BC2 decoder, archive lengths and style aliases across nine Bethesda tabs now apply together on the projected Bethesda 89, Mobile menu and Bethesda 90 tree. Private validation commit b13178ef holds the combined source, and 96c50ef8 adds the three staged Dialogue packages. The actual product build, keyboard and desktop checks are outstanding. Mobile also resolved all 8,258 original Shadowkey placements in 21 zones to their record definitions. [Bethesda integration](TestOutput/foundation-aux/takeover-20261203/workflow-styles/bethesda-post90-integration.json) · [Mobile placement checks](../BethesdaMultitool/TestOutput/mobile-20261111/SK-PLACEMENT-DEFINITION/READY.md)


### December 4. Three Linux exports and the next Bethesda build

The Linux rehearsal ran from December 3 at 23:08 to December 4 at 00:11 CST. All 13 selected stages passed on SDK 10.0.401 and Shared 3964042e. The independent verifier matched 135 AWE files, 56 Oregon Trail files and 134 Bethesda files to their guest exports. Bethesda 070 passed 453 focused tests, 17 CLI checks, 12 actor checks and 17 TRI checks. The Bethesda published smoke used generated fixtures. Its local delivery contains the verified CLI and all three source archives. Its Windows programs still need a build from the same frozen source. [Linux run](TestOutput/rehearsal-20261203/run-aux-linux/rehearsal-result.md) · [Bethesda delivery inputs](TestOutput/foundation-aux/takeover-20261203/delivery-source/final-delivery/bmt/sources-verified.json)

AWE and Oregon Trail also have verified Windows GUI, Windows CLI and Linux CLI local deliveries. Oregon Trail passed 762 tests with 11 skips and converted 421 retail resources without failures. The separate AWE test-fix candidate af789252 passed guest preparation. Its first phase admission found 7.96 GiB available against the 12 GiB floor. The original release result above covers 336e35c7. [AWE delivery](TestOutput/foundation-aux/takeover-20261203/delivery-source/final-delivery/awe/finished.json) · [Oregon Trail delivery](TestOutput/foundation-aux/takeover-20261203/delivery-source/final-delivery/otv/finished.json)

Bethesda 89 started at 00:12 CST. The projected successor tree for the dialogue speaker's portrait and playback controls and Shadowkey zone music is locally retained at ec77150b. The 21 changed paths applied in both orders and reversed to the parent. All 24 dialogue checks, 32 combined Shadowkey synthetic checks and three retail tests passed in isolation, and the complete dialogue page compiled to XBF. Grouped application and desktop qualification remain open. [Integrated source receipt](TestOutput/foundation-aux/takeover-20261203/workflow-styles/bethesda-post90-integration.json)

The separate AWE candidate af789252 passed six focused xUnit cases against the retained Windows production assemblies. The retail atlas and both camera checks took 0.477 seconds under the existing 15-second deadline. Restoring the previous fixture layout reproduced the cross-test collision. The full candidate Linux run still needs its 12 GiB admission. [Targeted evidence](TestOutput/foundation-aux/takeover-20261203/awe-targeted-af789252/RESULT.md)

The combined Bethesda and Mobile candidate `2cc7bbfa` adds Daggerfall quest navigation and the Shadowkey string-table CLI. The post-90 source check reproduced all 12 predecessor packages, both module pins and the 75 changed paths. Its 19-project build includes Shared Core and Media tests. The Windows runner also checks the packaged Shadowkey CLI in eight scenarios and requires 40 synthetic and 13 retail test passes. Neversoft accepted the Windows turn following Bethesda 89, the Mobile menus and Bethesda 90. The local coordinator will run the combined build and outstanding delivery checks after Neversoft releases the machine. [Combined source check](../BethesdaMultitool/TestOutput/matrix-plan-20261116/POST90-QUALIFICATION/readiness.json) · [Coordinator status](TestOutput/foundation-aux/takeover-20261203/after-neversoft/status.json)

Bethesda 89 stopped before tests on CS0136 in a Redguard test. After a two-line rename confined to that test, the guarded build started compiling again at 01:01 CST. The 75-path Bethesda and Mobile patch applies unchanged above the correction at private commit `b3849541`. The Friday desktop controller is running for the December 4 03:00–10:00 CST window. Its 20 original capture parts include the four Mobile records and music checks. [Corrected B89 source](../BethesdaMultitool/TestOutput/matrix-plan-20261116/B89-MERGE/redguard-test-repair/source.json) · [Friday controller](TestOutput/foundation-aux/takeover-20261203/friday-mobile-looks/status.json)


### December 4, 01:45 CST · Foundation-aux takeover

The 13 selected Linux stages passed. A report-only candidate corrects a line that claimed Neversoft had built on Windows during this Linux run. The actual run recorded 13 passes and 45 unselected stages. The corrected rendering reproduces all the original result rows. All 79 rehearsal driver tests passed. [Corrected Linux report](TestOutput/foundation-aux/takeover-20261203/delivery-source/linux-report/rehearsal-result.md) · [Private source revision](TestOutput/foundation-aux/takeover-20261203/delivery-source/linux-report/source.json)

Bethesda 89 compiled on its previous retry. The default suite passed 39,513 cases and skipped 11,013. Two obsolete assertions failed and were corrected with negative controls. The corrected five-package tree is `41bc00ff`. A new run admitted at 01:21 stopped when the owner started a game at 01:27. The registered waiter resumes after host admission and yields for the Friday desktop reservation. Mobile's three menu packages and Bethesda 90 follow the successful landing. [Latest build log](../BethesdaMultitool/TestOutput/matrix-plan-20261116/B89-MERGE/runs/20261204T072018Z-15e6246b/build-89.log) · [Preservation checks for existing work](../BethesdaMultitool/TestOutput/matrix-plan-20261116/B89-MERGE/canonical-worktree-overlap-check.json)

The grouped 75-path Bethesda and Shadowkey candidate is `9030a688`. Its successor `1fa1ce14` preserves dialogue history and distinguishes recorded speech and portraits in Battlespire, Redguard and Fallout Tactics. All 107 focused tests passed. Packaged and interactive checks remain queued. The PSP texture probe also covers four necklace positions using both repeat and clamp. Draw 851 returned alpha 109 at the red edge and 2 after clamping. Its two shader profiles compiled for the next hardware and WARP turn. [Dialogue verification](TestOutput/foundation-aux/all-games-dialogue-design/v2/s6-s7-integration/RESULT.md) · [Sampler receipt](../BethesdaMultitool/TestOutput/foundation-design-20261123/lane-d/psp-sampler/transitions/compile.json)

AWE Archive and Bethesda Assets each kept the selected original file for a pending checked export when the user opened a different source containing the same filename. Six original game images matched the independent pixel decoder. The four exports matched their original files byte for byte. The focused unchecked siblings and canceled exports produced no files. This headless test covers AWE 336e35c7 and retained Bethesda B88 on Shared 3964042e. The newer Bethesda dispatcher also passed this case using the retained Windows binary matched to 21 current sources. The pending export wrote the original 2,133-byte title image. The next export wrote the 4,695-byte replacement. Both mismatched node and source pairs failed the provenance check. Native keyboard, scrolling and focus still need verification. [Cross-consumer results](TestOutput/foundation-aux/takeover-20261203/checked-export-source-replacement/RESULT.md) and [current Bethesda dispatcher](TestOutput/foundation-aux/takeover-20261203/checked-export-source-replacement/dispatcher/RESULT.md)

### December 4, 02:20 CST · Extraction and Windows qualification

The Oregon Trail Windows release lost an accepted checked-file extraction if the user refreshed the source or switched to another edition while choosing a destination. On the private fix `88bfa3ae`, the same action wrote the original Win16 bitmap, including when the Win32 replacement had the same filename. All six callback cases passed. The ordinary Windows GUI build, published symbols and rerun against that product are pending. [Reproduction, fix and ordinary build](TestOutput/foundation-aux/takeover-20261203/checked-export-source-replacement/oregon/RESULT.md)

Bethesda 89 resumed on `41bc00ff` at 02:05 CST and released the host at 02:15 after the machine guard interrupted the build. The replacement coordinator confirmed the owner-activity guard and is waiting to retry the same tree. Mobile's menu builds follow its five landed commits. The later Shadowkey script-export candidate `70962c6b` reproduced all 1,535 original relative names and hashes from an installation and a ZIP through the command handler. Its packaged CLI check follows the combined Dialogue candidate. [Bethesda retry](TestOutput/foundation-aux/takeover-20261203/b89-after-linux/20261204T080423019832Z.log) · [Shadowkey export evidence](../BethesdaMultitool/TestOutput/mobile-20261111/SK-SIMKIN-EXPORT/READY.md) · [Packaged qualification](../BethesdaMultitool/TestOutput/matrix-plan-20261116/SIMKIN-EXPORT-QUALIFICATION/readiness.json)

At 02:31 CST Bethesda 89 reacquired the host. The separate Mobile menu review is queued to capture nine original frames from six records in the ordinary GUI after the menu build lands and the announced Bethesda and Neversoft turns finish. Preflight found all 25 Records helpers. Its first eligible regular window starts Saturday, December 5 at 00:00 CST. The reviewer still needs to inspect the text in the original images. [Active build attempt](../BethesdaMultitool/TestOutput/matrix-plan-20261116/B89-MERGE/runs/20261204T083131Z-2ebf64c4/request.json) · [Mobile capture readiness](../BethesdaMultitool/TestOutput/mobile-20261111/SK-MENU-RETAIL/look/continuation-readiness.json)


### December 4. Host PSP Records and Shared skin export

The April and January Oblivion PSP prototypes passed the Bethesda build 88 Records checks on the Windows host while Feedback used the Sandbox. All 104 predictions matched, and the original-image grader verified 14 screenshots. Direct Computer Use also confirmed the April conversation choices and quest tasks. [GUI evidence](../BethesdaMultitool/TestOutput/mobile-20261111/LOOK-REQUESTS/LR-01-records-psp-shadowkey/results-b88/host-computer-use-20261204/HANDOFF.md)

The private Shared skin-export correction at `ffe141d0` clears the 24 unused joint indices that Khronos flagged in Neversoft’s saved Hawk GLB. It preserves all 34,956 weight values and 12,552 active joint indices. The seven remaining warnings concern six image features and the parent of the skinned node. Neversoft subsequently confirmed the existing Shared root correction clears the parent warning. The combined evidence GLB passes the PCSX2 comparison with zero Khronos errors and six PNG metadata warnings. A fresh game-to-GLB export from the combined source build is pending. [Neversoft replay receipt](../NeversoftMultitool/TestOutput/row13-hawk-shared-20261204/probe/hawk-coordinate-runtime-replay-a1/COMBINED-RECEIPT.json) [Shared writer and fixture evidence](TestOutput/foundation-aux/takeover-20261203/hawk-unused-joints/RESULT.md)

The original Morrowind PC disc folder passed all 25 B88 GUI steps on the host. The run exercised Records-to-Dialogue navigation and Back, the exterior Holamayan map cell, the voice transport, Load Order, Reload, and an original cabinet texture. All nine screenshots passed their grader. The paired Redguard demo and Disc 1 runs also passed 46 steps across three conversations. [Morrowind results](../BethesdaMultitool/TestOutput/evidence-20261116/looks/prep/150-pc-disc-sources/MORROWIND-B88.md) · [Redguard results](TestOutput/foundation-aux/takeover-20261203/redguard-b88-demo-and-disc/RESULT.md)

### December 4. Original Daggerfall demo previews, mobile maps and archive recovery

The 1995 Daggerfall demo actor previews passed all 20 Windows Sandbox steps. A separate decoder matched the sprite and surrounding canvas in all 14 captures using the original game palettes. Morrowind’s two direct cabinets matched the folder’s 16,989-entry inventory and recovered from a missing second volume. Oblivion Mobile’s private map correction passed 31 focused tests and exported 86 original maps with exact passability pixels. Its packaged CLI and GUI still need verification. [Daggerfall previews](TestOutput/foundation-aux/takeover-20261203/sandbox-b88/Bethesda/df95/RESULT.md) · [Morrowind cabinet recovery](../BethesdaMultitool/TestOutput/evidence-20261116/30-mw-direct-cab-cli/RESULT.md) · [Mobile map correction](../BethesdaMultitool/TestOutput/mobile-20261111/OM-PASSABILITY-HALVES/READY.md)

For row 10, both retained producers repacked seven original Xbox 360 New Vegas Voices1 members. All three LIPs and all decoded PCM matched. The strict archive comparison failed at byte 2,967 due to Ogg stream serials and their page checksums. B88 preserved the previous archive when cancelled during conversion, and retry produced all seven members. The corrected comparator rejects cancelled runs with empty outputs. Full archive qualification remains open. [Voice repacking and recovery](TestOutput/foundation-aux/takeover-20261203/row10-voices/RESULT.md)

### December 4. Windows actor inventory and the Mobile build

Bethesda build 89 passed all 55 groups and landed locally at `37e1f6b35`. In the retained Windows application, the New Vegas inventory showed five Frag Grenades from GunRunnersArsenal.esm and opened the correct weapon record. Applying Skyrim’s Update.esm failed, and Oblivion continued to show the base master as the source of overridden boots. The focused desktop selection check reproduced both problems against the released code and verified the corrected winners for all eight items in the private fix. Row 16 still needs a native rerun on that fix. [Actor evidence and screenshots](TestOutput/foundation-aux/takeover-20261203/row16-original-inventory/RESULT.md) · [Bethesda landing](../BethesdaMultitool/TestOutput/matrix-plan-20261116/B89-MERGE/runs/20261204T130713Z-8291b2c9/landed.json)

The first Mobile Shadowkey menu build compiled with zero errors and passed all 70 tests in its retail group. Three further product stages follow in the same integration run. [Build receipt](../BethesdaMultitool/TestOutput/mobile-20261111/SK-MENU-RETAIL/integration/runs/20261204133433-d7407160/070/build.exit.json) · [Retail tests](../BethesdaMultitool/TestOutput/mobile-20261111/SK-MENU-RETAIL/integration/runs/20261204133433-d7407160/070/retail/tests.log)
