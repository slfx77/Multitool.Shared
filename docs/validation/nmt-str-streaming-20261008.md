# Neversoft STR conversion streaming

October 8, 2026. Runtime `fe196a9b6afc10f431923081ab0ee11865ec5aa8`, exact
Shared pin `52c3ca3765dbeb5a43dfae170124606eb5c7a185`. This closes one NMT
buffering gap within M3; wider migration and release requirements remain open.

`StrConverter` now borrows one retained sector reader for metadata, audio
extraction and successive video frames. It no longer reads the complete input
or materializes every compressed video frame. Encoder pipe writes supply
backpressure. Original dimensions, frame ordering, probe rate default, pixel
decoding, black-frame substitution, progress, XA channel choice and output
options remain. Source read failures stay failures. Encoder termination is
confirmed before output/scratch removal; unconfirmed exit retains those paths
and reports them.

The [source/payload manifest](nmt-str-streaming-20261008.json) identifies two
source files and three compiled payloads. Final Full portable/test build:
932 warnings, 0 errors; Windows: 345 warnings, 0 errors. No final diagnostics
name the changed files. Existing repository diagnostics remain unresolved.
All 43 focused STR reader/converter/CLI/video-operation cases pass, with no
skips. New cases cover header-only probing, short reads, RIFF/CDXA, borrowed
lifetime, independent expected pixels/progress, malformed-frame substitution,
blocked output, cancellation, source I/O failure and original XA/WAV results.

Logs are in `TestOutput/world-viewer-20261008`: `str-portable.msbuild.txt`,
`str-portable-final.msbuild.txt`, `str-windows.msbuild.txt`, and both
`str-tests-*.txt`. The first build's explicit-token and xUnit assertion findings
were corrected before final validation. The focused suite does not launch an
encoder; real-process timeout/kill races and unconfirmed-retirement retention
remain acceptance gaps. No new GUI acceptance is claimed.

Whole XA-sector/PCM buffers and synchronous single-frame decoding remain.
This change does not claim complete codec streaming or every game's A/V
fidelity. Four original staged deletions, unrelated application changes and
other consumer pins were preserved. No WSL, backup, payload copy or publication
was performed.
