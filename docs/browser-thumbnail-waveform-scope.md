# Browser thumbnails and audio waveforms

The current plan targets December 31, 2026 for Windows GUI/CLI and Linux CLI and covers all original requirements and TB1-TB6. Dates and checkpoints below record the earlier schedule. [December delivery plan](../WORKING-STATE.md#december-31-delivery-plan)

This is an accepted addition to the unfinished Shared Multitool GUI and Processing
Foundation program. It extends that program's milestones 3–6 and the existing
[application workflows](application-migration-workflows.md). Existing milestones,
accepted checkpoints, native viewer work, application migrations, recovery tools,
dialogue work and quality obligations remain active. This document records scope
and acceptance criteria; it does not claim the additions are implemented.

The latest source checkpoints are Shared `e283a95` and NMT `fa0c3c72`, with
the exact Shared commit pinned by the consumer. The Video GUI and existing `sfd`
CLI execute one shared sequential operation through NMT adapters. GUI cancellation,
task draining and stale progress handling are repaired in source; ten Shared and
six NMT cases remain unrun. Archive ownership/streaming and native GUI acceptance
remain open. Three additional bounded external game-video poster checks passed
for SFD, Bink and PSMF; they are codec/dimension evidence, not visual or managed
acceptance. The reviewed owned image-buffer and native image/thumbnail controls use 0BSD;
other licensing scopes retain their review gates. The earlier portable NMT build
passed with zero errors; the current analyzer corrections require fresh validation. See [active checkouts and files](../WORKING-STATE.md)
and the [current implementation/integration/acceptance boundary](completion-program-2026-09-12.md#shared-video-jobs-and-owned-image-licensing).

## Placement in the existing program

| Scope ID | Addition | Existing Foundation milestone | Current boundary |
| --- | --- | --- | --- |
| TB1 | Shared List/Thumbnail modes, search and full metadata tooltips | 3: browsing, images, playback and operations | Shared native List/Thumbnail presentation has earlier compiled evidence. Shared `91d4512` adds the actual filter controller and native search/filter toolbar; AWT Textures `12b4e87` adopts both. All 45 new portable cases and native consumer checks remain unrun. AWT Audio also adopts the grouped shared gallery/filter/toolbar in the later TB2 candidate; its native checks are pending. Broader tree/table, checked-export presentation and other consumer adoption remain open; [current boundary](completion-program-2026-09-12.md#shared-browser-filtering-candidate). Shared `f280ba0` / NMT `2312cce8` add actual shared table behavior, optional export checks and video List/Thumbnail/search adoption. Its 34 new cases and native routing/layout gates are unrun ([boundary](completion-program-2026-09-12.md#shared-tables-and-nmt-video-browser-candidate)). |
| TB2 | Image, audio and video tiles | 3 | **September 28 audio artwork:** Shared `d2596c5` / AWE `a23bf59` implements native artwork and bounded cache/worker adoption. All 44 native checks and actual Files MP3/WAV, Audio WAV, fallback/duration and export-check retention pass; final AWE Windows Release has zero warnings/errors. Archive/private-game artwork, replacement and other consumers remain open ([evidence](native-audio-artwork.md)). Earlier checkpoints follow: AWT image tiles exist. Shared `0aee567` and AWT `54175f2` add native grouped Audio List/Thumbnail presentation, music-note fallbacks, filename/duration/unknown metadata and tooltips ([source boundary](completion-program-2026-09-12.md#shared-grouped-audio-browser-candidate)). All 41 new duration cases and native acceptance are unrun. Artwork extraction, video posters and other consumer adapters remain open. NMT `2312cce8` adds video-symbol tiles, existing filename/duration values and explicit unknown/tooltips; that checkpoint had no poster decoder or persistent poster cache. The later `a8d441c` / `43b933f8` candidate adds portable timestamp policy and bounded VID1 decoding, with 69 new cases unrun. NMT `0080e428` then adds immutable effective settings throughout decoding and 128 further unrun cases; the later `7ead1fac` / `75840e23` candidate wires loose VID1 into the actual shared gallery/cache with retained source leases. Its 22 portable cases and 14 native assertions remain unrun. Shared `dd2f851` / NMT `282f430a` then extract common poster caching and add streaming STR posters; 42 further cases are unrun and current locked restore fails NU1004. Other formats, archives and consumer acceptance remain open. TB2 remains incomplete ([boundary](completion-program-2026-09-12.md#shared-tables-and-nmt-video-browser-candidate)). |
| TB3 | Persistent bounded thumbnail cache | 3 | Persistent 512 MiB implementation and AWT candidate exist; portable tests and the full Linux process profile pass. Both traced and untraced full Windows profiles pass on the retained worker; 19 complete exception traces show no access denied, while two deliberately killed holders have incomplete traces. Shared `7ead1fac` adds cancellable initialization with nine unrun cases; NMT `75840e23` adopts persistence for loose VID1 with content/occurrence/options identity. Shared `dd2f851` moves format-neutral protected input, hashing and cache orchestration out of NMT; both managed adapters use it. The prior Windows access-denied failure and consumer acceptance remain unresolved; [source-bound runtime evidence](completion-program-2026-09-12.md#runtime-baseline-and-windows-cache-checks) |
| TB4 | Native offscreen idle-actor framing and cached portraits | 4: scenes, maps and inspection; 5: domain presentation | Shared implements native static capture, bounded caching, explicit facial anatomy and isometric framing. AWE adopts verified Jimmy/Cindy profiles and the measured GR2 Winthorp anatomy; `c4c8e21` / Shared `d3e1a1a` adds the LCP Biologist default idle from local executable/scene evidence. Portable/Windows builds and 195 focused/corpus cases pass. Actual new gallery interaction, other actors/equipment profiles and other consumers remain open; [current source boundaries](../WORKING-STATE.md). TB4 remains incomplete |
| TB5 | Interactive waveform in the audio player | 3 | Bounded envelopes/PCM pass. AWT `8e0aadc8` / Shared `6c05e3c` now passes actual Archive waveform rendering, native-clock seeks, source replacement and stopped playback after navigation; 28 new adapter and 56 new shared reader cases pass within full ordinary suites. The initial native failure remains historical evidence. AWT Audio and other consumer paths, persistent envelopes, physical scrubbing and long/in-flight stress retain their separate gates; see [current Archive evidence](archive-waveforms-20260914.md). |
| TB6 | Component and consumer acceptance | 6: quality and rollout | Each addition needs its own current source, tests and applicable native/consumer evidence |

The [completion record](completion-program-2026-09-12.md#combined-implementation-checkpoint) identifies exact implementation, consumer and test boundaries. These are scope identifiers, not replacement milestones. Historical `M*` identifiers
in the brainstorming ledger retain their existing meanings.

## Browser modes and metadata

Image, audio, actor and video browsers provide two compact, mutually exclusive
List and Thumbnail view buttons in their existing toolbar, with search available
in both modes. Keep AWT's cards, spacing and resize handles; avoid another stacked
toolbar. Implement the presentation in shared native controls and use application
adapters for source-specific metadata and decoding.

Both modes use the same item identities, filters, sort order, preview focus and
checked export selection. Switching mode retains the selected item and its active
preview without reopening the source. Retain scroll position separately for each
mode. Persist the last mode per application/browser; preserve current initial
defaults until the user changes them.

Search covers names, relative paths, available identifiers and the browser's
existing domain search fields. Search changes visibility only: hidden checked
items remain checked. Existing folder inclusion, exclusions and deduplication
continue to apply. In particular, Oregon Trail's current Categories control
changes export checks; it must not be reused as a visibility-only search filter.

Each thumbnail has a native tooltip containing all metadata available in the
corresponding list row, including full names and paths. Make this information
accessible by keyboard and assistive technology as well as pointer hover. Labels
and tooltips update with language changes without discarding artwork or selection.

| Content | Thumbnail and caption |
| --- | --- |
| Images | Decoded image with applicable pixel-art/transparency behavior, filename and concise metadata |
| Audio | Available embedded artwork, otherwise a shared music-note icon; filename and duration |
| Video | Cached poster image; filename and duration; no tile autoplay |
| Actors | Cached idle portrait or sprite with the resolved display label underneath |

Unknown duration is explicitly unknown. Audio bank containers retain their grouping
and do not invent an aggregate duration. For seekable videos, request a poster at
10% of the duration, capped at one second. For nonseekable or unknown-duration
sources, use the first decodable frame without decoding the whole file.

## Actor portraits

The accepted crop is **head and shoulders**, centered on the actor's face. For a
3D actor, compose the full resolved actor in its idle pose before cropping. Use a
shallow orthographic three-quarter view with the character facing **screen-right**.
The shared character preset uses 30 degrees in azimuth and 10 degrees in elevation
relative to the adapter's facing and up axes. Resolve head anchors and bounds
through the game adapter. Bethesda's existing `HeadOnly` rendering skips skeleton
composition and is not sufficient evidence of an idle portrait.

Where the adapter supplies verified eye controls, aim the eyes toward the portrait
camera using a capture-owned pose override. Preserve the live inspector pose and
resolved appearance. Otherwise retain the authored gaze; eye-region landmarks,
eyelids and eyebrows alone do not establish poseable eyes. Viewer-directed gaze
remains unfinished in the current AWE adapter.

Props use a separate **true isometric** preset, with their front facing the image's
**lower-left**: 45 degrees in azimuth and approximately 35.3 degrees in elevation.
Both presets use the adapter's facing and up axes, and their recipe identity must
invalidate older cached artwork. These distinct presets follow the owner's
Garry's Mod reference; [actual captures and implementation limits](awe-visual-refresh-20260930.md)
record their current AWE adoption.

The portrait uses the same resolved equipment as the inspector, including authored
or runtime state and any explicitly selected seeded preview. Carry the exact
level, seed, resolution inputs and provenance into portrait identity. Scrolling
or cache eviction never generates a new inventory or changes the actor's equipment.

For a 2D game, use the authored idle sprite and nearest available facing. Crop
around a trustworthy head anchor when available; otherwise show the fitted full
sprite. A 3D actor without a usable head anchor also falls back to a fitted idle
actor, with the limitation in its tooltip. Missing renderable content uses the
shared actor icon and an explanation.

Choose the first nonblank label in this order: display name, editor ID, valid
FormID or equivalent native identifier, crash-dump offset, then localized
"Unnamed actor." Keep source and occurrence identity separately from this label.
Dump adapters must preserve available offsets before any record coalescing.

Tiles display cached images, not individual live viewports. Serialize heavy
offscreen jobs per renderer and retain source leases until their work drains.

## Cache and source lifetime

Persist thumbnail artwork across application restarts in shared cache storage
code, using a per-user, per-application directory and a per-application limit the
user sets: 0 (off) to 16 GiB in 16 MiB steps, default 512 MiB. At the limit the
cache stops saving and new thumbnails are drawn when shown; 0 means always drawn,
nothing read or written. Retain visible-item scheduling. Since December 7, 2026
successful RGBA results are kept in the session cache, in memory only and within
each loader's entry and byte limits, so a tile scrolled away and back shows its
picture at once (this replaces the rule of October 28, 2026 that kept none). A
tile releases its native bitmap when it scrolls off; after recycling it is served
from memory, and only a thumbnail no longer held there reads a saved thumbnail
when available or is generated again when Off or Full prevented saving it. Keep
negative and declined results bounded by the same limits.
Use atomic writes and recovery from corrupt entries. Provide Clear
thumbnail cache beside its workflow and on the settings page, which also shows
the size in use, the limit, the folder and Open folder (owner decision of
October 27, 2026, which supersedes "global settings remain theme and language";
see [settings.md](settings.md)).

A persistent key includes source and companion content fingerprints, stable
source/occurrence identity, decoding/rendering recipe version and requested pixel
size. Actor keys additionally include the exact resolved appearance, equipment,
pose and generation inputs. Keep captions/localized strings separate from artwork.

Runtime source generations remain separate from persistent cache keys. A cache
hit still requires the current session/realization check before publication.
Source replacement cancels obsolete work, rejects stale results and retains
resources until dependent requests finish. A mode switch retains the session and
does not cancel a still-current preview solely because its tile is recycled.

## Audio waveform

Add a shared native waveform above the existing audio transport. Keep the existing
`MediaPlayerElement`, media session and audio clock as playback owners. Generate
progressive min/max PCM envelopes using bounded buffers; preserve peaks from each
channel so opposite-phase stereo does not disappear. Reuse samples from conversion
where possible, without whole-file buffering or delaying playback for the waveform.

The waveform shows the playback position and a live hover/scrubbing time. Clicking
or dragging seeks through the same session and preserves its play/pause intent.
Seeking is disabled when the source does not support it. Source replacement cancels
pending waveform work and gestures. Leaving the media pane stops playback and
dismisses transient controls, matching the existing accepted lifecycle behavior.

Cache envelopes using the actual decoding inputs, including the selected MIDI
sound bank. Missing waveform support leaves otherwise supported playback usable
and reports an unavailable waveform explicitly.

## Adoption and acceptance

Adopt shared components in AWT, then NMT, Bethesda and Oregon Trail where applicable.
An application supplies adapters rather than another implementation of the same
browser, cache, portrait presentation or waveform. Oregon Trail receives supported
image/audio views without empty actor/video destinations. Existing CLI interfaces
and independent recovery workflows remain unchanged by these presentation additions.

Acceptance includes:

- Mode/search/filter/sort continuity, duplicate names, hidden checked items,
  independent preview focus, export deduplication and mode-specific scrolling.
- Complete tooltip metadata, keyboard and automation access, themes, DPI, resizing,
  long strings and immediate localization without preview/selection loss.
- Persistent cache hits after restart, companion/recipe/actor invalidation, corrupt
  entries, eviction, bounded memory and disk use, cancellation and stale publication.
- Idle pose and face framing, matched inspector equipment, repeatable seeded
  variants, all label fallbacks, 2D sprites and explicit unavailable-content states.
- Waveform silence, channel cancellation, long/unknown-duration sources, progressive
  readiness, click/drag seeking, unsupported seeking and pane/source retirement.
- Appropriate synthetic/private fixtures, source-bound rendering evidence, normal
  consumer builds from recorded submodule commits and unchanged portable CLI checks.

Unavailable fixtures remain named validation gaps. Existing image-gallery and
native playback checks establish their recorded baseline only; they do not complete
these new acceptance cases.
