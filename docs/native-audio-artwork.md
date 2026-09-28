# Native audio artwork

Milestone 3 / TB2–TB3, September 28, 2026. Shared implementation and AWE
adoption are separate from complete application and release acceptance.

## Implementation

Canonical Shared `d2596c5` adds `NativeFileAudioArtwork` to the existing
Windows-first thumbnail path. Audio-only files can supply artwork without
starting playback. Generic shell icons are rejected; absent artwork keeps the
consumer's music-note fallback. Optional image failures preserve admitted audio
metadata and remain separate diagnostics. Unsupported video tracks do not enter
the audio-artwork branch.

Extraction runs on the existing bounded thumbnail worker, using the caller's
immutable prepared file. Windows `SingleItem` preserves artwork aspect; returned
bytes are limited to 8 MiB, decoded dimensions to 2048 per edge / 4,194,304 pixels,
and output to the requested tile size. Native handler internal allocation is
outside those managed bounds. The native request has a twenty-second cancellation
deadline. Callers retain the source through request completion and image copying.

The existing shared persistent cache keys original occurrence, complete content,
basename, size and Windows/recipe identity. The application budget stays 512 MiB;
there is no additional cache owner. Windows handler/driver revisions are not
fingerprinted. No audio samples, waveform, audible player or runtime FFmpeg
process is needed for artwork.

The first run found that `ReturnOnlyIfCached` missed embedded art in a new MP3.
The corrected recipe uses `ResizeThumbnail` and permits native extraction.
Microsoft documents the [thumbnail options](https://learn.microsoft.com/en-us/uwp/api/windows.storage.fileproperties.thumbnailoptions)
and [music thumbnail behavior](https://learn.microsoft.com/en-us/windows/apps/develop/files/thumbnails).
Actual fixture results, rather than the cached-only option description, establish
the tested behavior here.

## AWE integration

AWE `a23bf59` pins exact Shared `d2596c5d3ef0ec37dd6a689b326befe1ed9b3d73`.
Audio's existing grouped gallery uses `ThumbnailItem<AudioRef>` and the common
loader. Its producer prepares the unchanged original RIFF range through
`AudioPreviewOperation`; source identity includes path, origin, offset, length
and chunk identity. It retains a browser lease until requests drain. Source
replacement and shutdown retire that worker; ordinary navigation and language
changes retain its catalog. Preview focus and export checks stay independent.

Files adopts the same helper in its WAVE branch and receives other audio artwork
through `WindowsFirstMediaThumbnail`. Both retain durations and optional-image
diagnostics. The existing 64 MiB thumbnail input limit remains. Live/recovered
OmSound entries do not imply authored artwork, and installed Windows handlers
determine actual format coverage.

## Evidence and limits

Receipts are under `TestOutput/archive-waveform-20260914/`:

- `AudioArtworkGalleryBuild01` / `AudioArtworkNative01`: original `b6880c1`
  compiled; native check failed because cached-only extraction returned no art.
  The failed receipt is retained and the probe closed normally.
- `AudioArtworkGalleryBuild02` / `AudioArtworkNative02`: corrected `d2596c5`
  Release build passes (28 existing warnings, no changed-file diagnostics).
  All **44** native assertions pass. They cover independent green pixels/aspect,
  64/17-pixel ceilings, absent/malformed images, duration/tracks, persistent
  publication/readback, exact pre-canceled tokens, transferred-owner disposal
  and exclusive source reopening. Five assembly/executable hashes identify the
  payload. The window closed and owners retired; no forced termination.
- `AudioArtworkAweGui01`: initial `4e9cafc` consumer compilation found an
  int/long relational-pattern mismatch, corrected at `7ae7193`. `Gui02` passes
  with two new ValueTask consumption warnings; `a23bf59` resolves those.
- `AudioArtworkAweGui03`: final consumer Windows Release passes with **zero
  warnings/errors**. Seven payload hashes and PID 43120 identify actual startup.
  Files renders green embedded artwork from both MP3 and WAV; absent/malformed
  artwork retains music notes and all six audio files display 0:01. The dedicated
  Audio gallery renders the WAV artwork and two fallbacks, with complete native
  metadata help text. Checking an export leaves preview/playback unselected;
  List/Thumbnail switching retains the check and restores artwork. No audio
  session is opened by those actions. `interaction.json` records this scope.
  AWE remains open in Audio/Thumbnail mode; preceding PID 44148 closed normally.

Fixtures are tiny owned MP3s with valid, absent and malformed PNG ID3v2.3 APIC
data; generation and source hashes are retained in `AudioArtworkFixtures`.
FFmpeg generated the fixture audio only. The probe does not observe native
handler invocation counts on repeated reads or deterministic mid-extraction
cancellation. Actual consumer checks use loose fixtures; the prepared ZIP was
not opened, and no archived/live/recovered artwork claim follows. Source
replacement during artwork, live localization, private-game artwork, broad
codec support and other consumers remain open.
Current callable-review hashes and broader platform/release gates remain open.
