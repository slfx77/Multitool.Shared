# NMT shared Audio browser — October 8, 2026

NMT runtime `a9a1acf5f9b305feb037799fc5507efbad5cb705` adopts exact Shared
`a09315f72354c95d6c9f3e9d39be98eada9c8fe7`. The canonical Shared change makes
thumbnail decoder/input cleanup retryable after workers drain; failed worker
retirement remains closed to new work. NMT consumes the committed project pin.

## Implementation and integration

Audio now uses Shared List/Thumbnail presentation, search, view preferences,
bounded artwork caching and accessible metadata. Original file/sample references
remain the playback identities. Search and bank collapse affect visibility only;
they do not replay a hidden selection or change the original all-parent conversion
scope. Unopened banks are not parsed to populate thumbnails. Missing artwork uses
the music-note fallback; unknown durations remain explicit.

Existing native playback, waveform and decoder adapters remain in use. Source
replacement drains accepted browser callbacks and artwork before releasing inputs.
Bank expansion now displays the discovered child count rather than the unrelated
conversion-output count. That defect was found and repaired through the actual GUI.

## Evidence

- Final Full Windows build: **348 warnings, 0 errors**, 2m31.75s; no diagnostics
  in changed component files. Existing repository/dependency diagnostics remain.
- Focused portable run: **69 passed, 1 explicit corpus test skipped**, no failures.
  This reused the unchanged portable payload; it was not a fresh portable build.
- Shared thumbnail ownership/cache tests: **26 passed**, with Full build evidence
  retained in `TestOutput/thumbnail-owner-retry-20261008/`.
- Synthetic CLI fixture validation: two inputs, three correct WAV outputs, exit 0.
- Final actual NMT GUI: lazy two-sample VAB expansion and count; decoded sample
  waveform and duration; mode/hidden-selection continuity; retained children on
  return; Settings departure/reset; source Refresh; normal exit 0 and empty stderr.
  Both original fixture files can be opened exclusively after shutdown and retain
  their hashes. Thumbnail context collapse also passed on the preceding payload;
  it was not repeated after the count-only repair.

[Source/payload manifest](../../TestOutput/nmt-audio-browser-20261008/source-payload.json)
records eight source and three final Windows payload hashes. The same directory
contains logs, the portable payload receipt, synthetic fixture manifest and
[GUI results](../../TestOutput/nmt-audio-browser-20261008/gui-results.json).

![Actual Audio thumbnail view](../../TestOutput/nmt-audio-browser-20261008/audio-thumbnails.png)

[Filtered view retaining the selected preview](../../TestOutput/nmt-audio-browser-20261008/filtered-preview.png).

## Acceptance boundary

The final departure check confirms reset from the completed short clip; it does
not establish a precisely timed mid-clip interruption. No listening, real-game
artwork, archived audio, locale/DPI/theme sweep, forced GUI cleanup failure or
large-catalog benchmark is claimed. Narrow table columns still need layout work.
Legacy metadata/decoder whole-array reads, common conversion dispatch and batch
orchestration remain separate work. Existing quality/platform/publish/fidelity
gates and all six milestones remain open.

The first run's count defect, two initial analyzer findings and the final run's
recovered window-geometry targeting error remain recorded. Original List mode was
restored; theme and language were unchanged. No WSL, backup, payload copy or
publication occurred. Original staging and peer source/pins were preserved.
