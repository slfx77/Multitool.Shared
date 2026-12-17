# AWT shared archive browser and image thumbnails

AWT `6e56786d822344114372fbc28a87752dc0f46c17`, using Shared
`38179c81a1430c5d2593fde9df5ab44a1b123e72`, builds in Release and passes
585 ordinary portable tests, with 191 explicit skips and no failures. The
application now uses the shared gallery and filter toolbar for its cabinet
browser and generates cached image thumbnails from exact archive records.
This continues the existing M3 and TB1–TB6 work. It does not complete the broader
browser migration or release acceptance.

## Implementation

The retained shared List/Thumbnail control, search and contextual checkbox
filters replace the archive's separate list presentation. Preview focus remains
independent of export checks. Filtering preserves hidden checks, and duplicate
authored paths retain distinct record identities. Accessible thumbnail metadata
includes the original path, record identity, volume, offset, decoded/stored sizes
and planned export path. Audio currently uses a music-note fallback and explicitly
unknown duration; actual audio probing, artwork and video posters remain open.

Each source snapshot has its own shared thumbnail worker and retained source
lease. Replacement retires that worker; its lease is released after draining.
The producer reads and hashes the exact selected record, sniffs supported image
bytes, decodes the first frame and uses the window's existing 512 MiB cache budget.
Source, record, content and recipe identities invalidate stale pixels. Cache hits
still validate the source bytes. There is no whole-archive copy or thumbnail
temporary extraction.

Each stored and expanded input is limited to 16 MiB; dimensions are at most 8192
per edge and 16 Mi pixels, and output cells at most 2048 per edge. RGBA input may
reach 64 MiB. ImageSharp's 128 MiB allocation-group limit, payload limits and output
limits are separate; they are not a total-process memory guarantee. Format-specific
decoder and filesystem costs remain explicit. DDS thumbnails retain the existing
uncompressed top-mip support. A narrowly scoped correction uses wide arithmetic
for 25–32-bit channel masks; recipe v2 invalidates older cached results.

The existing original-byte export service remains common to GUI and CLI. This
increment preserves its relative paths, collision handling and per-item results.
It does not extract every remaining conversion or preview buffering path.

## Verification

| Check | Result |
| --- | --- |
| Windows Release GUI, locked restore | Passed; 60.27 seconds, 25 warnings, zero errors |
| Portable Release test build, locked restore | Passed; 25.86 seconds, 26 warnings, zero errors |
| Ordinary portable suite | 585 passed, 191 explicitly skipped, zero failed; 6.651 seconds |
| New image and DDS cases | All 32 passed in the ordinary suite |
| GUI payload correspondence | Six DLL/PDB checks; 638 payload files hashed, 248,791,475 bytes |
| Portable payload correspondence | 118 test and 259 application source documents verified; 26 virtual generated application documents identified separately |
| Actual desktop interaction | GUI-6 passed; restored preferences, normal exit 0, clean source before and after |

The final desktop run verifies List/Thumbnail switching, search, checkbox filters,
independent preview/check state and metadata. All three decoded image colors are
present in the gallery (6,049 pixels each inside its actual bounds). Closed filters
receive the exact pseudo-localized labels when reopened; Settings keyboard focus
remains visible. The silent WAVE reaches native playback, and returning from
Settings shows Play rather than Pause. Language changes retain selection.

Native folder pickers export the two colliding PNGs and compressed nested text
with the expected paths and exact hashes. A later mixed job preserves its valid
image, reports the over-limit record separately and leaves earlier outputs intact.
The native source picker replaces the cabinet with another whose record IDs
overlap; checks and old focus clear, and selecting the reused ID resolves the new
path and image. [Thumbnails](../TestOutput/archive-browser-acceptance-20260914/GUI-6/thumbnails-checks.png)
and [replacement](../TestOutput/archive-browser-acceptance-20260914/GUI-6/replacement.png)
captures show the actual application.

The new cases exercise source/reference rejection, payload and dimension limits,
first-frame-only decoding, cancellation, malformed data, duplicate records, cache
invalidation and wide DDS channels. An earlier test failed because ImageSharp
accepted a purportedly malformed later GIF frame. The corrected fixture uses a
zero-width later frame: full decoding rejects it, while first-frame decoding
succeeds. The final ordinary suite executes that unchanged production path. The
failed attempt remains recorded.

GUI-1 through GUI-5 preserve failed harness attempts: foreground activation,
duplicate popup projections, an incorrect pseudo-localization assumption, an
immediate navigation lookup during relayout, and a source-picker automation ID
confused with its localization key. The final harness waits for exact owned
targets, still rejects ambiguity, checks the shipped pseudo transform and uses
the exposed source-picker ID. No application change was made between GUI-3 and
the successful GUI-6 payload. Those attempts are not counted as complete passes.

Desktop interaction evidence and exact local receipt hashes are recorded in
[the validation record](validation/awt-archive-browser-20260914.json).
The seven-record synthetic cabinet contains duplicate image paths, three distinct
image colors, silent WAVE audio, compressed text and an over-limit descriptor.
A two-record replacement deliberately reuses record IDs. Neither fixture uses
private game data or allocates the over-limit declared payload.

The diagnostic native-viewer dependency label now reads the loaded assembly's
commit metadata instead of a stale constant. This normal archive launch does not
exercise the parity trace route; its runtime field remains unverified here.
The prior native geometry evidence remains bound to
[its original source and payload](awt-source-load-20260914.md).

Seven rows do not establish large-list virtualization, per-mode scroll restoration,
recursive or nested-archive selection, an in-flight decode/export cancellation
race, private-corpus fidelity or bounded whole-process memory. Audio waveforms,
video posters, portraits, richer rendering and platform publishes remain open.
The existing empty image-viewer controls still appear beneath audio transport;
contextual visibility remains a GUI follow-up despite the passing playback check.
The warning counts describe these incremental invocations, not a complete clean
analyzer census. Scoped source-hashed reviews do not replace the full callable
inventory.

Builds used the owner's explicit RAM override through the maintained coordinator,
with checkout exclusion, sequential isolated compilation and one MSBuild node.
The default 4 GiB admission policy is unchanged. Local evidence is about 4.9 MB;
tracked aggregate/source-review JSON is about 125 KB. No payload
copies, checkouts, backup generations, public pushes or releases were created.
