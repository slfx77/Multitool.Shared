# Shared workflow composition and ownership

This design implements the accepted consolidated completion plan within the
existing six milestones. Original requirement IDs and TB1–TB6 remain in
[program.md](../program.md) and the [thumbnail scope](../browser-thumbnail-waveform-scope.md).
The route inventories describe existing capabilities at identified commits;
proposed contracts below do not claim implemented behavior or verified parity.

For the implementation available after the AWE work, use the
[September 30 adoption map](cross-application-adoption-map-20260930.md).
It refreshes the component-to-consumer mapping against actual working source and
pins while preserving the route inventories and full program below.

The [September 14 review receipt](review-20260914.json) closes static route and
component-boundary coverage at the four listed source checkpoints. All 612 listed
source hashes were independently verified before consumer edits. This allows the
AWE implementation pass to proceed; no runtime or release gate is inferred.

## Route coverage and application order

| Consumer | Complete route dispositions and ordered checklist | Implementation order |
| --- | --- | --- |
| AWE | [Readable map](routes-awt.md), [registrations and hashes](routes-awt.json) | Active reference application after architecture coverage review |
| Neversoft | [Readable map](routes-nmt.md), [registrations and hashes](routes-nmt.json) | Second; retain its current pin until then |
| Bethesda | [Readable map](routes-bmt.md), [registrations and hashes](routes-bmt.json) | Third; retain richer domain and independent recovery paths |
| Oregon Trail | [Readable map](routes-otv.md), [registrations and hashes](routes-otv.json) | Fourth; applicable implemented capabilities only |

Each route retains its CLI spelling, options, defaults, serialization and platform
requirements. Dormant factories are recorded separately. Auxiliary research and
fixture tools remain maintained quality scope without becoming application panes.
Registration coverage and source review are prerequisites for extraction; they
are not fresh build, codec, rendering or interaction evidence.

## Components, native slots and adapter boundaries

| Composition | Existing Shared implementation to extend | Application adapter and concrete parity boundary |
| --- | --- | --- |
| Window and workflow shell | `ApplicationShell`, `ExploreShell`, `SourceToolbar`, `WindowLifetime`, localization bindings | AWE's eight retained panes; NMT's seven Explore registrations and independent tools; BMT record selection and recovery jobs; OTV Data/Assets only. Preserve navigation IDs, settings, source, camera and jobs. |
| Optional panels | `PanelCollapseController`, panel sizing, rounded card/splitter resources | Consolidate BMT's optional splitter/width semantics and NMT's left/right panels. Native content slots hold application file trees or inspectors; there is no second navigation owner. |
| Browse and preview | `BrowserFilterController`, `AssetCheckSelection`, `FileTableBehavior`, `ThumbnailGallery`, `BrowserFilterToolbar`, thumbnail workers/cache | AWE cabinet records, NMT archive occurrences, BMT companions/load precedence, OTV named/numeric resource and language identities. Variable column/cell/tooltip templates and thumbnail producers remain adapters. |
| Image and media | Shared image preview, `NativeMediaPreview`, `NativeMediaSession`, `PreparedMediaInput`, waveform generation | AWE canvas variants, NMT STR/VID, BMT classic video and OTV explicit sound banks. One native transport/clock, no casting, controls below video, timestamps and live scrub feedback. |
| Scenes and maps | Native viewport/graphics ownership, `ModelDocument`, camera/inspection contracts | AWE ASE/Granny/OMT, NMT meshes/levels/animation, BMT NIF/world/actor renderer extensions. Admit actual material/deformation support before replacement. OTV has no empty 3D or Maps destination. |
| Structured inspection | Extend shared tables and native property/text/hex presentation | AWE scripts and dialogue rows, NMT QB/TRG, BMT records/references/saves, OTV resource metadata. Grammar, schemas and decompilation remain application-owned. |
| Characters and dialogue | Shared character/portrait panels and synchronized playback controller | BMT resolved inventory/equipment/seed and INFO/voice bindings; AWE's verified dialogue tables. No duplicate actor resolution or presentation-only identity. |
| Jobs and recovery | `IExecutableOperation<TRequest,TResult>`, registry, original export and sequential job implementations | AWE archive/carve/fix, NMT converters/archive/worldzone, BMT repack/DDX/DMP/carve, OTV grouped conversion. Preserve independent inputs, ordered donors, relative paths, partial success and provenance. |

Controls use native content slots/data templates for variable headers, columns,
properties, options and preview extensions. Shared owns reusable behavior and
resources; applications retain decoding and game interpretation. A thin facade
that already delegates to Shared, such as NMT's table helper, is valid reuse.
An interface wrapping separate common implementations remains unfinished work.

## Workflow registration and injected context

Extend the existing shell instead of adding a second router. Each registration
has a stable workflow ID, existing navigation destination, capability predicate,
persistent pane factory and activation/deactivation hooks. Instantiate at most one
pane per registration per window and retain it across navigation and language
changes. A capability predicate hides unsupported destinations and reports an
explicit reason when an existing source cannot be handled.

The WinUI workflow context composes the existing window's `BrowserSession`, lease
acquisition, operations registry, localization, status, picker/window services and
thumbnail cache. Portable operations receive portable inputs rather than this UI
context. Source opening policy stays in the application's existing workspace.
Do not expose a mutable replacement session, duplicate source generations or a
static application singleton through Shared.

First extract AWE's `BrowserSourceLoad` into Core browsing. Its exact-snapshot
task coalescing and lease-enclosed completion are already used by seven folder
panes; preserve retry, reentrancy, synchronization context and independent cleanup
failures. Then inject the existing workspace/services into its folder binding and
pane factories. Archive's explicit binding supplies a current consumer example.
NMT's six remaining path-only callbacks use this same boundary during its pass.

Preserve AWE Models' visible direct-file opening action: it cancels that pane's
folder scan and replaces its catalog with one chosen GLB/Granny entry. Its picker
accepts `.grn`, `.gr2` and `.glb`; ASE uses folder/parity routes. This action is
not a source-toolbar alias. Its adapter must retain the selected input explicitly;
do not silently reopen the whole Explore folder or claim that a lease on an
unrelated folder owns the selected file. Scenes and Grids currently produce
rasters for Shared's image control; shared map-document adoption is still work.

Activation starts or joins applicable source work. Deactivation identifies the
reason: navigation, preview hidden, source replacement or shutdown. Navigation and
preview hiding stop/reset playback and dismiss transients. Language-only updates
do not deactivate or reconstruct a pane. Source replacement cancels old work;
every late publication must still verify the exact snapshot is current. Drain
native requests, decoder work and preparation before releasing their source lease.

## Session-only panels and persistent browser preferences

The shared implementation and AWE Audio adoption now pass their scoped gate at
Shared `c66326b` / AWE `76ea00b`, including native focus/disposal cases, physical
resizing, keyboard disclosure and restart defaults. See [the acceptance record](../awt-collapsible-panels-20260914.md).
Other pane/consumer adoptions remain open; the requirements below continue to apply.

Extend `PanelCollapseController` with an optional splitter, configurable collapsed
strip, observable state, deterministic event unsubscription and focus restoration.
Retain expanded width/minimum and the original Pixel/Star/Auto meaning in memory.
An accessible expand button in the collapsed strip must remain keyboard reachable;
restore the last focused descendant when valid, otherwise the panel's first usable
control. Preserve the panel instance, checks, selection and scrolling.

**Widths and collapse state last only for this window session.** Navigation and
language changes retain them. Restarting restores declared defaults; do not write
them to workflow settings. The accepted List/Thumbnail preference remains
persistent, with independent in-session scrolling for each mode. Collapsing a
file list or inspector leaves the central preview active. Hiding the actual media
preview invokes its deactivation hook.

## Custom decoded-media input and native bridge

**September 23 owner clarification: Windows first, then FFmpeg, then an
application-provided codec, for both audio and video.** Minimize external
dependency use when the installed Windows media stack can handle the input.
Shared owns provider selection, prepared-input ownership, playback, transport,
presentation, waveform/poster scheduling and lifecycle. Applications bring their
format decoders, such as NMT VID1/STR and BMT FLC, through Shared's decoded-frame
and PCM interfaces; they do not implement another player or playback clock.

Native admission must observe actual open/decode results. File extensions and
container recognition do not establish codec availability on the user's Windows
installation. Preserve structured native error and HRESULT information so a
missing decoder or unsupported media type can select an available fallback.
Observe AudioTracksChanged/VideoTracksChanged and each track's
SupportInfo.DecoderStatus and OpenFailed event as well as MediaFailed. Windows
exposes these APIs before our 19041 minimum compilation target. UnsupportedSubtype
and UnsupportedEncoderProperties identify unavailable track decoding even when
another track opens successfully. Degraded remains playable with an explicit
limitation; unknown support is not proof that a soundtrack is absent. Preserve
unselected unsupported alternatives rather than silently omitting their identities.
Cancellation, retired inputs, missing files, permission failures and exhausted
resource budgets do not silently retry through another provider. A malformed
input remains a data error unless a provider identifies a supported interpretation.
Report attempted providers and unsupported tracks without confusing them with
absent audio. A missing FFmpeg installation proceeds to a registered application
codec where available; no automatic download or mandatory transcode is implied.

The existing `IDecodedMediaDecoder`, `IDecodedMediaSession`, shared
`DecodedMediaSession` and `DecodedMediaStreamSource` remain the BYOC boundary.
Shared `738062c` implements `IMediaDecoderProvider`, `DecodedMediaProviderChain`,
`FfmpegDecoderProvider` and `WindowsFirstMediaInput`; `5b9fa7e` exposes verified
metadata on the prepared input so a consumer does not reopen it for inspection.
Windows admission and selected-track support run before optional installed-tool
discovery. An explicit unavailable decoder may fall through; cancellation,
operational errors and recognized corrupt streams remain errors. A provider whose
partial retirement fails retains its input through the documented owning chain.

FFmpeg emits metadata-first framehash and raw RGBA/float PCM through separate
bounded selected-track pipes. It preserves actual packet timestamps and durations,
including the final video frame, without writing a transcoded media file. The
current increment verifies alternate candidates sequentially, retires unused
cursors, and retains at most the selected audio/video pair. Selection changes
replay both tracks on one immutable original timeline. Unsupported occurrences
retain their identities and reasons; a required default decoder unavailable to
FFmpeg permits the application provider. Offset container timing without complete
trustworthy track endpoints yields unknown duration instead of an invented span.

Windows-first inputs now retain a one-use fallback preparation request. It acquires
a lease before native source retirement and transfers that exact input to the same
provider chain. The actual native player observes selected-track support as well
as structured playback failures; ordinary decode/IO/cancellation errors do not
trigger fallback. Replacement uses the existing session lifecycle and restores
position/intent only in the uninterrupted active pane. Decoded results have no
recursive fallback. Native and decoder failures retain prerequisites until safe
drain, including cancellation or stale preparation.

The earlier fallback increment passed 94 focused portable and 71 native checks
at its recorded checkpoint; failure delivery was injected after real Windows
opening, while replacement used actual FFmpeg/native playback. Later increments
implemented alternate-track controls, independent waveform cursors/cache and
decoded posters. They are not absent features; their scoped consumer evidence
remains in WORKING-STATE.

Selected-track fallback retains the last complete native choice and requires
unique complete metadata correspondence per selected kind. Missing or ambiguous
matches refuse recovery; backend indices, IDs and labels cannot disambiguate.
Unsupported native video deselection is refused before mutating selection.
The adopted retirement repair closes decoded request admission and drains accepted
deferrals before detaching the source and closing the player; decoder and
prepared-input owners remain alive until native closure.

AWE runtime **c27a6ff** adopts exact Shared **c35bceb** (playback runtime
**98a23ec**); **79b58df** records the application documentation checkpoint.
Shared Gallery Release passes, and `TrackFallbackNative13` and `Native14` each
pass the same **56** checks, including selected-track fallback, small-frame
profile admission, rapid replacement, cancellation and normal retirement.
Windows opening and FFmpeg decoding are real; selected-track failure is injected.
AWE Release GUI and the **17** Audio / **8** Archive checks also pass, with normal
process exits. Archive evidence covers posters, metadata and retirement, not
interactive playback or rendered A/V synchronization.

The earlier **443fb32** retirement/Position stalls remain historical evidence;
they are superseded for this slice by the adopted repair. Broader synchronization,
codec/corpus fidelity and application/release acceptance remain open. Exact
receipts and source boundaries are in [WORKING-STATE](../../WORKING-STATE.md) and
AWE `docs/media-jobs-and-loose-thumbnails.md`.

The existing `IAudioSource` and `IVideoSource` remain portable decoder cursors.
Add an owning decoded-media session alongside them; avoid teaching the native
transport individual game formats. The session owns prepared input and selected
decoder state and describes:

- Stable track identity, media kind, language and label where known; codec and
  verified revision/platform coverage; supported/unsupported track status and
  reason. Distinguish absent audio from audio that exists but is unsupported.
- Stored and display geometry, pixel aspect, audio channel layout/sample rate,
  timeline origin, nullable duration and supported seek mode (none, replay, index).
- Timestamped reads for selected tracks and one cancellable coordinated seek,
  returning the actual presentation position after preroll and track alignment.
- Explicit sample ownership and session disposal after pending reads and seeks
  finish. An independent PCM cursor prepares waveforms without seeking playback.

Extend rather than silently change existing frame lifetime contracts. Existing
`VideoFrame` memory is borrowed until the next read; the native bridge must copy
into bounded owned buffers or obtain an explicit retained sample before another
decoder read. Native sample buffers remain valid until consumption completes or
shutdown releases them. Audio timestamps derive from integer frame positions and
sample rate; repeated video displays and variable durations retain their actual
timestamps rather than a constant-rate approximation.

Place the common bridge in WinUI: decoded session -> `MediaStreamSource` ->
`MediaSource` -> existing `PreparedMediaInput`/`NativeMediaSession`. Reuse NMT's
stream-request/seek behavior after separating its codec state machines. Native
`MediaPlayerElement` and stock transport remain playback owners. Ordinary native
sources continue through the same prepared-input path; custom decoding requires
neither whole-video transcoding nor an application frame timer.

Use bounded queues and backpressure. Serialize mutable decoder access. A newer
seek cancels obsolete work, increments its request generation and rejects stale
samples before native submission. Resume only after selected tracks agree on the
actual presentation origin. Cancellation must release request deferrals and
sample owners before decoder/source disposal. Waveform work has independent,
bounded cursors and cached per-channel envelopes; it never gates playable media.

NMT STR/VID is the initial custom bridge consumer during NMT's turn. BMT adapters
must also account for Arena, Daggerfall, Battlespire, Redguard, Fallout 1/2, Tactics
and Brotherhood of Steel. Existing FLC/CEL/VID/Bink/Smacker/MVE probes do not prove
every game/platform/revision is decoded. In particular, preserve palette updates,
display geometry, delay/preroll/repeated-frame behavior and the distinction between
header audio information and implemented audio decoding. Missing fixtures remain
explicit coverage gaps.

The September 20 BMT [classic-media source review](C:/dev/Multitool-worktrees/bmt-material-preparation-20260912/docs/classic-media-adoption.md)
records adapter prerequisites for this same design. Keep Shared/NMT ownership of
the owning session and native bridge. BMT's existing frame-only cursor drops
per-display timing and audio information; it is not the final adapter contract.
Verify Daggerfall delay/origin semantics and MVE timer/palette-only display changes,
and keep Bink metadata-only audio distinct from absent audio. The review supplies
requirements, not fixture or playback acceptance. BMT keeps its current timers
until the shared contract and its consumer checks pass.

Validate first-frame readiness, timestamps/A-V alignment, pause/replay/seek,
malformed inputs, unsupported tracks and replacement/shutdown with queued samples.
Remove each old timer/player only after its consumer parity passes.

## Portable documents, operations and fidelity

Map documents carry explicit coordinates, units, world/cell identity, raster/vector
layers, selection and navigation targets. Character documents carry the same
resolved appearance, inventory provenance and seed used by inspection/rendering.
Structured/script documents carry stable nodes, typed properties, diagnostics,
source locations and references without importing application record classes.
Use existing asset, scene and inspection identities instead of parallel IDs.

Picks identify source generation, document and placement/node, with optional
record/block/primitive references. Preserve hidden/occluded filtering, exact versus
bounds results, drag suppression, repeated-click cycling and history. Reject stale
results. Shared 2D/3D focus preserves world/cell identity and units. Scene admission
must cover actual skins, morph/matrix animation, materials, lighting maps, samplers
and extensions; unsupported fidelity cannot be flattened silently.

Extend executable operation requests with retained inputs, immutable options,
output plans, cancellation/progress and per-item results at their existing seams.
The registry selects actual handlers; GUI and CLI choose presentation/serialization
around the same execution. Preserve successful outputs when other items fail,
deduplicate checked identities and keep recovery independent of Explore. OTV's
many-resource grouped outputs and category-based check action remain explicit.

## Acceptance and source discipline

Every extraction first preserves behavior, then moves common implementation,
adapts the active consumer, validates it and removes the superseded common copy.
The ordered consumer checklists link back to original requirement IDs. Shared
implementation, consumer integration and release readiness are separate states.

Retain exact submodule pins, committed locks, existing .NET/SDK targets and notices.
Use the maintained build coordinator and source-bound receipts. Keep BMT isolated
by default. Do not create routine clones, worktrees, full payload copies or backup
generations. Audit ownership before extending 0BSD to moved owned code; imported
obligations remain. Pushes, hosting, publication and releases are separate actions.
