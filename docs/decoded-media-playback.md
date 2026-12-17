# Custom decoded media and native playback

Codec selection is Windows first, then available Shared FFmpeg decoding, then
registered application codecs, for audio and video. Native transport and controls
stay shared whichever provider decodes the input. Detect unsupported Windows
admission from actual errors, retain their HRESULT, and avoid retrying cancellation
or operational failures as if a codec were missing. `NativeMediaUnsupportedException`
provides that classification for native file probing. `WindowsFirstMediaInput`
uses the registered decoded-provider chain after a clean unsupported admission;
the optional FFmpeg provider discovers installed tools only when invoked.
Applications bring codecs through the existing interfaces below.

`XboxImaAdpcmAudioSource` also accepts an application-identified absolute stream
range (`Stream`, offset, available length, channels and sample rate). Applications
retain container recognition and compatibility policy; Shared verifies the range
against the seekable stream and reuses its bounded block decoding, exact frame
seeking and retryable retirement. Construction reads no payload and leaves the
cursor position unchanged. The stream stays borrowed on construction failure;
successful construction transfers disposal ownership unless `leaveOpen` is set.
Synthesized metadata records no RIFF-size or format-extension declarations.

`AsfAudioContainerReader.ReadAsync` exposes `FirstAudioStream` after complete
container admission. It retains the first audio declaration's raw flags, seven-bit
stream number and six unsigned base WAVE fields from bytes already inspected.
Header order is preserved, later declarations are still validated, and private
codec extensions remain opaque. This metadata does not establish decoder
availability or choose a playback track. Applications can reuse it instead of
walking the same header again. The [focused audio API qualification](validation/shared-audio-metadata-20261022.json)
records the portable range, ownership and ASF regressions; consumer and native
playback acceptance remain separate.

Waveform analysis opens its own native PCM cursor. If Windows can play the input
but explicitly cannot supply the requested PCM profile, analysis may use the same
ordered decoded providers after native cleanup completes. Complete audio catalogs
must identify the selected occurrence uniquely; the decoded cursor starts at its
source timeline origin. This never replaces or seeks the active player. I/O,
cancellation, malformed metadata, ambiguous tracks and failed native retirement
remain errors. Native analysis keeps its existing cache identity; decoded fallback
analysis remains uncached until its actual decoder identity can be established.

Adapters implement `IDecodedMediaDecoder` in Core. `Media.Playback.DecodedMediaSession`
serializes the adapter, bounds retained samples, and rejects results from obsolete
seek generations. `PreparedMediaInput.FromDecoded` connects that session to the
existing `NativeMediaSession` and `MediaPlayerElement` through one shared
`DecodedMediaStreamSource`. Ordinary file inputs remain supported by `FromFile`.

## Complete metadata-process output

`MediaProcessRunner.RunOwnedCaptureAsync` uses the same owning streaming process
for complete binary stdout and optional borrowed stdin. It accepts an explicit
inclusive limit up to 64 MiB and refuses overflow; it never substitutes retained
diagnostic prefixes/suffixes for complete JSON or other structured output. Stderr
still uses bounded diagnostic retention. Results require zero exit and successful
process/input retirement. Marked retirement failures must stay observable before
callers release their source prerequisites.

Callers pass literal argument tokens and provide any overall probe deadline
through cancellation. The runner adds no whole-run timer. An input producer may
explicitly accept early pipe closure when its format permits a successful probe
without reading every input byte. This is process ownership and metadata capture;
it does not select playback codecs or transcode media.

## Adapter responsibilities

- Describe each actual audio/video track with a stable occurrence identity, codec,
  revision and verified coverage where known. Keep present but unsupported tracks
  with a reason; absence of audio is a different state. Only supported tracks can
  be selected.
- Return RGBA pixels at the declared stored dimensions. Display dimensions and
  optional pixel aspect describe presentation without resampling. A declared pixel
  aspect must agree with the stored/display ratio. Palette application, repeated
  display frames and codec reconstruction remain in the adapter.
- Supply each video's actual positive duration and timestamp. The nominal frame
  rate is only a descriptor hint. Read audio into the caller's bounded interleaved
  float buffer, returning complete frame counts and integer track positions.
- All sample timestamps and coordinated seek positions use the source timeline.
  `TimelineOrigin` identifies elapsed zero; `Duration` is an optional elapsed
  length. The bridge subtracts the origin for Windows. Preserve preroll and align
  selected audio/video tracks before reporting the actual seek result.
- Declare `None`, `Replay`, or `Indexed` seeking accurately. The session serializes
  mutable calls and cancels obsolete generations, but the adapter must honor
  cancellation where possible. A canceled or failed seek requires a successful
  subsequent seek before reads resume.
- Own required source snapshots, streams, temporary files and leases inside the
  decoder. Retirement must drain codec work before releasing those prerequisites.

The existing `VideoFrame` may borrow a mutable decoder buffer. The session copies
it while holding serialized decoder access. Returned `DecodedVideoSample` and
`DecodedAudioSample` owners retain their memory until disposed; consumers must
release all samples before awaiting session disposal.

## Native bridge and ownership

Each successful constructor/factory transfers ownership; on construction failure
the caller retains its input. The chain is decoder → session → prepared input →
native playback session. Do not add dependent source leases after the decoded
bridge as separate `PreparedMediaInput` owners.

Before bridge creation, align the selected tracks to `TimelineOrigin` with no
samples consumed. The initial native start at zero preserves warmed codec state
instead of replaying a redundant seek.

The bridge provides fixed descriptors for the initial selection. Runtime track
changes currently require a newly prepared input; they are explicitly rejected
instead of silently substituting a track. Native Starting requests coordinate
seeks; continuation requests preserve position. The native player remains the
only playback clock.

Use `NativeMediaSession.Play()`, `Pause()` and `Seek(position, resumePlayback)`
for application commands. The decoded-input coordinator retains Play intent until
Windows completes the current seek and the target video sample (or audio sample
for audio-only input) is ready, or its real EOF is known. The coordinated decoder
seek aligns both selected track cursors; native playback schedules their samples.
The same coordinator handles stock Play/Pause commands.
Pause, Stop, pane departure, source replacement and shutdown cancel pending resume
intent. A borrowed `Player` remains available for observations; raw `Player.Play()`
calls cannot express that ownership and may be dropped during a paused native seek.

Native seek completion and source Starting/sample readiness can arrive in either
order. A standalone owner command retains an early completion until its matching
source target is ready. Overlapping seeks must still match the current source and
actual position; Windows does not supply a seek identifier in its completion event.
Calling native Play is not itself confirmation that playback has resumed. The
coordinator retains the request until native playback confirms Playing, or a later
command or presentation change cancels it.
The native probe checks replay, overlapping targets, immediate Pause and departure;
it does not establish every codec's seek behavior.

Native samples receive independent copied buffers. Reservations cover pending and
submitted samples in the active seek generation, with separate audio/video capacity
to prevent starvation. The byte limit covers those logical decoded payloads and
native copies; pooled-array rounding, allocator/framework overhead and native copies
temporarily retained after a seek or closure are additional costs. It is not a hard
process working-set guarantee.
`Processed` releases an attached sample's reservation. Explicit seeks and native
closure detach tracking for discarded samples without waiting for notifications
Windows may not deliver. Windows retains ownership of its private buffers; they
are never reused. Decoder requests and their
deferrals drain before decoder inputs retire. No timeout permits early lease
release. `Failure` retains the original error; decoder errors are not reported as
normal end of stream.

`PcmDecodedMediaDecoder` adapts existing normalized audio sources, including
`PcmStreamAudioSource`'s complete-frame indexed seeking. `MediaSampleTime` converts
integer positions using exact integer arithmetic. Waveform generation must use a
separate PCM cursor and must not delay native preparation.

## Integration status

These are shared implementations, not completed game-codec migrations. NMT
STR/VID and Bethesda classic-media adapters retain their existing paths until
source-specific timing, audio, seeking, replacement and shutdown parity pass.
Application pins are adopted deliberately. AWE's existing ordinary native audio
path does not require a custom decoder merely to use the shared transport.

The opt-in control-gallery decoded-media probe exercises actual native playback
with synthetic variable-duration video and PCM. Portable tests cover ownership,
capacity, stale work, seeking and malformed metadata. Neither establishes retail
codec fidelity, rendered-pixel equality or precise audio/video synchronization.

Windows API references: [MediaStreamSource](https://learn.microsoft.com/en-us/uwp/api/windows.media.core.mediastreamsource),
[sample Processed](https://learn.microsoft.com/en-us/uwp/api/windows.media.core.mediastreamsample.processed),
[source Closed](https://learn.microsoft.com/en-us/uwp/api/windows.media.core.mediastreamsource.closed),
and [native seek completion](https://learn.microsoft.com/en-us/uwp/api/windows.media.playback.mediaplaybacksession.seekcompleted).


## Owned conversion progress

`MediaProcessRunner.RunOwnedConversionAsync` reuses the existing process owner
for conversions that write progress to stderr and may consume binary stdin.
Stdout stays unredirected. Sequential chunk callbacks borrow their memory only
until their `ValueTask` completes; awaited callbacks apply pipe backpressure,
while retained diagnostics keep the existing bounded prefix/suffix budget. An
optional final callback runs after actual stderr EOF and all preceding chunks.
Callbacks must honor cancellation and avoid retaining chunks or unbounded queues.

Nonzero exits remain results. The default thirty-second completion grace begins
after stderr EOF/parser completion or parent exit; finishing stdin alone does not
time out quiet conversion work. There is no whole-run deadline. The complete call drains the
producer, progress callbacks and owned process before releasing its input.
Original callback failures remain primary, and failed cleanup keeps the existing
`StreamingMediaProcess.Retirement` owner for explicit retry before dependent
stages or original source leases are released. Existing playback and runner
profiles retain their prior behavior.

`RunOwnedConversionAfterInputAsync` uses that same owner for encoders whose
completion allowance begins after frame delivery: a required stdin producer
finishes and its pipe closes, or the parent exits. Stderr EOF alone does not
start this profile's grace; producer and diagnostic failures still abort
immediately. STR can retain its existing sixty-second post-frame allowance
without timing out an actively producing decoder. This profile retains the same
bounded diagnostics, sequential callbacks and retryable input retirement; it
does not change the completion clock of the other entries.
