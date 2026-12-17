# Progressive audio waveform candidate

This is an isolated **TB5 processing candidate** within the existing completion
program. It does not complete the native waveform control, interaction, persistent
envelope caching, decoder adoption or consumer acceptance. No C# build or tests
have run for this candidate while available memory remains below the approved
4 GiB build-admission threshold.

## Existing contract and ownership

The processor consumes `Core.Media.IAudioSource`, the existing normalized sequential
interleaved float PCM contract. `AudioWaveformGenerator.GenerateAsync` accepts a
factory returning an independently owned source and its retained source lease.
Generation disposes that source on EOF, cancellation, failure or early enumeration
exit. Factories must release partial resources if they fail before returning.
Precanceling enumeration does not open a decoder.

Run enumeration on a background worker. An asynchronous iterator does not itself
create a worker, and a decoder can complete reads synchronously. Native playback
can begin independently: no waveform scan belongs in `PreparedMediaInput` creation
or in the awaited path before activating `NativeMediaSession`. Never pass a
player-owned sequential stream to a second reader.

`AudioWaveformBuilder.Append` is the alternative when conversion already produces
normalized PCM. It consumes borrowed complete frames synchronously without keeping
their memory. The converter can feed these same samples to its existing output
operation and publish occasional builder snapshots. The builder owns no decoder,
player, task queue or source lifetime. One producer accesses a builder at a time.

The existing `NativeMediaSession`, `MediaPlayerElement`, `NativeMediaTimeline` and
playback clock remain unchanged. Source replacement still cancels obsolete work;
the consumer must check its current source/realization before publishing a returned
snapshot. A yielded result is not permission to publish after its source retires.

## Envelope and progressive reduction

`AudioWaveformEnvelope` is a copied immutable snapshot of bin-major, channel-minor
signed minimum and maximum amplitudes. No stereo mixdown occurs. Positive-only and
negative-only bins retain their actual ranges; zero is not injected into either.
Silence has zero-valued bins with real time coverage, while empty audio has no bins.

Every occupied bin except the last covers `FramesPerBin` source frames. The last
bin's actual coverage is available from `GetBinFrameCount`. Frames are converted
to source time using `SampleRate`; they do not supply a second playback clock.

Declared length chooses the initial bin width with integer ceiling division and
never determines an allocation. Unknown or zero declarations start near 10 ms per
bin. When a fixed even-capacity array fills with complete bins, each adjacent pair
merges independently per channel. The width doubles, freeing half the array while
preserving every signed extremum. Unexpectedly long inputs use the same compaction.

`ProcessedFrames` always records observed complete frames. `DeclaredFrameCount`
preserves the initial metadata separately. `TotalFrames` is unknown until a usable
declaration or successful EOF exists; a declaration smaller than already observed
frames is discarded as a duration estimate. `HasFrameCountMismatch` reports that
contradiction, or a different final length after EOF. A successful final envelope
uses actual frame count. Cancellation and decoding failures never create a final
envelope or turn an incomplete scan into a complete waveform.

The generator publishes after its first nonempty read, then after adaptive groups
of bins, and once at EOF. Publication spacing grows with the bin width so long
sources do not require copying full envelopes on every small decoder read. Async
iteration applies backpressure: there is no producer queue of snapshots. Consumers
must replace their prior snapshot or otherwise bound their own retained history.

PCM count validation rejects negative, oversized and noninterleaved return counts.
The amplitude policy matches the current shared WAVE exporter: finite outliers
clip to [-1, 1], and NaN/infinity become silence. Independent `ClippedSamples` and
`NonFiniteSamples` counters preserve that limitation for diagnostics. A future
policy change requires a new waveform recipe identity.

## Explicit memory and work bounds

The defaults are 4,096 time bins and 4,096 frames per decoder read. The processor
supports 1–32 channels, matching the current PCM exporter. Options reject odd bin
capacities and values outside 2–16,384 bins or 1–65,536 read frames before opening
storage. Unsupported waveform channel counts do not imply unsupported playback.

Let `C` be channels, `B` maximum bins, `R` read frames, `N` processed source frames,
`K` occupied bins, and `S` published snapshots. External decoder memory, source
archive ownership, OS scheduling, GC retention and consumer snapshot history are
separate from the producer's managed bounds.

| Operation | Source-derived time | Auxiliary or retained memory |
| --- | --- | --- |
| Options and metadata admission | O(1) | O(1) |
| Builder construction | O(B × C) zero initialization | 8 × B × C peak bytes |
| PCM reading and normalization | O(N × C), plus decoder costs | 4 × R × C sample bytes |
| One pairwise compaction | O(B × C) | O(1) extra memory; merges in place |
| All compactions | O(B × C × log(1 + N / (B × initial bin width))) | No duration-dependent retained allocation |
| One snapshot | O(K × C) validation and copying | 8 × K × C independently owned peak bytes |
| All publication | O(sum of published K × C), bounded by O(S × B × C) | One current snapshot per retained consumer observation |
| Peak and bin-coverage access | O(1) | O(1) |

At default settings with 32 channels, the active builder is 1 MiB, the PCM buffer
is 512 KiB, and one full snapshot is 1 MiB: approximately 2.5 MiB of value arrays.
At maximum accepted settings those arrays total 16 MiB. Object overhead and a
consumer temporarily retaining both previous and next snapshots add separate
bounded costs; callers retaining every update can defeat that consumer bound.

Cancellation is checked before source opening, before and after decoder reads,
at least every 1,024 accumulated frames, and after copying before publication.
Compaction and a snapshot copy can execute up to their configured B × C bound
between checks. Cooperative decoder cancellation and disposal may have external
latency; no claim is made that a noncooperative decoder can be forcibly interrupted.

These are source-derived bounds, not measured benchmarks or complete callable
review coverage. The new processing and tests still need source-hashed review
inventory entries and the program's compiler/analyzer checks.

## Native integration and persistent identity

The later shared native control should receive an envelope plus the existing
session's position, duration and seek capability. Position markers, hover times
and drag gestures use that session. Seeking must preserve play/pause intent, and
source replacement must cancel pending gestures and reject stale envelopes.
Language changes update labels while retaining the same envelope and player.

Persistent envelopes need their own bounded representation; the RGBA thumbnail
container is not an envelope format. A complete adapter identity must include:

- Actual primary and companion content fingerprints and stable source occurrence.
- Decoder/variant and waveform recipe versions, including `AudioWaveformOptions.RecipeVersion`.
- Requested bin capacity and the initial sample rate, channel count and declared
  length inputs that determine the initial reduction width.
- For MIDI, the selected sound bank's actual content and identity, instrument and
  synthesis settings, loop/duration rules and all other audio rendering inputs.

Hash and decode the same owned source snapshot. A filename, timestamp, sound-bank
label or runtime browser generation alone is insufficient. Runtime generation and
localized captions stay outside persistent identity. Only successful final
envelopes qualify for persistent publication; canceled prefixes remain temporary
presentation data. Persistent storage, key construction and actual source adapters
remain outstanding in this processing increment.

## Authored acceptance checks

Tests exercise opposite-phase stereo, sine extrema, positive/negative ranges,
silence versus empty duration, an independent direct grouping oracle after repeated
compaction, snapshot ownership, chunk-size independence, huge and inaccurate
declarations, and a million-frame generated source without full PCM allocation.
Lifecycle checks cover first-block readiness, backpressure, early exit, precancel,
suspended reads, noncooperative reads returning after cancellation, malformed sample
counts, invalid format metadata, and bounded envelope reconstruction inputs.

The 30 waveform cases pass in Shared integration commit `7ddcb50d`, within its
441-pass portable run (five unrelated Windows symlink tests skipped). Assembly/PDB
checks bind that run to its 52 test, 120 Core and 25 Media source files; 17 virtual
generated Core documents are recorded separately. The receipt is
`TestOutput/foundation-integration-v1/core-tests-v2.json`. This run exposed
test-cancellation analyzer warnings; the following test-only change supplies
explicit runner tokens and links deliberate cancellation without changing assertions.
That follow-up requires its own rerun.

Synthetic source coverage does not establish actual decoder, native interaction
or consumer parity. Measured allocation/progress, the shared native control and
one source-bound application adapter remain separate gates.
