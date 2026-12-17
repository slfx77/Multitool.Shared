# Streaming VID1 playback audio

October 8, 2026. NMT runtime `7cbd1fa13f64b17839f96eb845f6dbd1bc018f16`
adopts exact Shared `1129b70e4d9da79c0a468e4a4625141642508093`.
Production playback no longer prepares complete Ogg and PCM scratch files. The
existing packet remux feeds Shared's bounded process stdin; exact signed PCM16
streams through Shared's PCM reader. One complete frame establishes readiness and
is delivered exactly once. The superseded scratch-preparation helper is removed;
the compatibility decoder remains for independent sample comparisons.

Audio extent remains unknown until aligned EOF and successful process completion.
Video duration still comes from the existing frame-count/rate timeline. Seeking
reports Replay, drains the old process, reopens retained input and discards bounded
PCM blocks to the requested frame. Existing video-first/byte-floor alignment remains;
unknown audio ends clamp only when verified. Late errors remain visible. Input leases
survive failed retirement and are retried before another decoder may reuse the cursor.
The outer Windows-first/optional fallback chain, first-track policy, output conversions
and CLI behavior are retained. This custom Vorbis path still requires FFmpeg.

Full portable/test build: **931 warnings/0 errors**. Windows: **988/0**.
Introduced findings are repaired; existing diagnostic debt remains. Shared checks
pass **22 streaming cases and 24 existing fixed-length/seek cases**. NMT passes
**46 focused cases plus the unchanged real-file parity case**, without skips.
The actual atvi fixture matches every first-track sample, byte-derived timestamps
and the tested backward seek from EOF. Exclusive original-file access after disposal
and unchanged source hashing pass. Synthetic cases cover early readiness before
producer EOF, late errors, bounded reads, interrupted replay and retryable ownership.

The original prepared-audio tests' scratch-file and indexed-seek assumptions were
replaced to test the new streaming contract; exact samples, errors, cancellation and
retirement remain covered. The real-file parity assertion was unchanged. An initial
runner filter was invalid and exited5 without executing tests; its log is retained.
The corrected runs and final rebuilds passed. No full corpus sweep was substituted
for this focused work, and no GUI was launched.

This removes the full-track preparation barrier; it is not a measured wall-clock
startup improvement or acceptance of live first-frame/A/V behavior. Those GUI checks,
other variants/tracks, native Levels adoption, fidelity, quality and release work
remain open. No WSL, backups, input/payload copies or publication were performed.

[Structured receipt](nmt-vid1-streaming-playback-20261008.json) identifies twelve
source hashes, three consumer payloads, the original fixture, scoped complexity and
[local logs](../../TestOutput/world-viewer-20261008/). The previous
[indexed conversion receipt and actual exported frame](nmt-vid1-indexed-conversion-20261008.md)
remain separate evidence.
