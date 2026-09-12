# Native waveform presentation candidate

This TB5 implementation is part of the existing completion program. Portable
processing/lifetime tests pass on the recorded `a2b5c8d` Windows/Linux payload,
and the normal `29fe397` WinUI build succeeds. **The first native waveform run
failed before interaction acceptance.** Each played/unplayed path now owns its
WinUI geometry; the correction still requires a coordinated rebuild and native
rerun. AWT has an unvalidated source adapter. Persistent envelope caching and
source-bound consumer acceptance remain outstanding.

## Existing native ownership

`PreparedMediaInput.WithWaveformSource` attaches an optional independently owned
`IAudioSource` factory to an already prepared input. It returns the same input;
existing `FromWaveAsync` calls and file ownership do not change. Configure the
factory before transferring input ownership to `NativeMediaSession`. Factories
must use the same retained decoding inputs, including companions, sound bank and
synthesis settings, and release partial ownership if opening fails. They must
never borrow the player's sequential stream.

After native activation and input adoption finish, `NativeMediaSession` starts a
background `NativeWaveformPreparation`. Playback can begin before that scan. Its
token links directly to the selected-source token; source cancellation does not
wait for a queued UI callback. Source replacement also advances the existing
session version and detaches the old player synchronously.

Each progressive publication awaits one dispatcher callback. The callback checks
the scan token, exact player reference, session version and session disposal state
before applying an immutable snapshot. At most one snapshot is queued by an active
scan; no waveform history queue is retained. Cancellation releases a pending
publication wait even if the dispatcher is shutting down. A queued stale callback
can still exist until dispatch, but cannot mutate the replacement view or read its
retired native player.

Retirement cancels and drains the independent scan before releasing the prepared
input's retained owners. A noncooperative factory or read therefore delays resource
release. Ordinary optional waveform errors appear beside usable native playback.
Decoder disposal failures are recorded separately and propagate through input
retirement even if the source has already retired. Cancellation callback failure
does not skip decoder cleanup. Repeated scan disposal observes the same completion
or failure task.

The session's retirement collection removes only successfully completed cleanup.
Failed tasks retain their exact player/input/decoder owners and are reported again during
later shutdown; a failed Clear or Replace cannot make subsequent disposal appear
successful. Cleanup that already failed is not blindly retried, because arbitrary
decoder disposal is not assumed retry-safe. This retention is per failed request
and is additional to the active waveform's bounded storage.

The prepared input is not disposed after failed native-player or decoder
retirement: its file and source lease may still be prerequisites of that failed
dependent. Waveform retirement is still attempted after a native release failure,
and independent failures are aggregated. Four exact-helper tests cover this
dependency ordering; they do not constitute native execution evidence.

Partial native activation has the same prerequisite rule. When activation fails
and native cleanup succeeds, `OwnedPreparation` retains its existing input
disposal behavior. If native cleanup also fails, the session retains player/input
ownership and returns normally from adoption before reporting both failures. This
prevents `OwnedPreparation` from disposing an input still needed by that player.
Waveform startup is skipped on the failed route. A portable test uses the exact
preparation and retained-failure collection to verify the transfer; native failure
injection and platform cleanup remain separate acceptance gaps.

## Retained native presentation

Hosts opt into `NativeMediaPreview.ShowAudioWaveform` and allow its additional
measured height. Existing fixed-height audio strips retain their previous layout
by default. Enabled hosts show explicit unavailable-waveform text when no factory
is supplied. The waveform sits above the same `MediaPlayerElement`; existing
video layout and stock transport are retained.

`NativeAudioWaveform` borrows the same `MediaPlaybackSession` for native position,
duration and seek capability. Native position/range/state notifications are
coalesced into a single pending UI refresh; there is no polling timer or playback
clock. The native `Slider` retains its SDK template, keyboard and range automation
peer. `PlaybackTimelinePresentation` supplies the existing marker tooltip,
timestamp formatter and native drag tracking. Its measured thumb extent aligns
waveform coordinates and pointer-hover times with the native seek track.

Clicks, native drags and keyboard changes write only the current native session's
position. They issue neither Play nor Pause. Position text and the played-area
marker update during scrubbing. Hover time is also displayed beneath the plot;
the native thumb keeps its existing tooltip. Source identity and duration are
captured for a drag, and obsolete gestures are canceled. Unsupported seeking is
disabled. Existing preview activity handling stops playback and resets seekable
position on pane departure; waveform gesture feedback is dismissed first.
Language changes only update shared catalog text and accessibility labels,
retaining the same native player and envelope.

The native ownership and range APIs are documented in Microsoft's
[MediaPlaybackSession reference](https://learn.microsoft.com/en-us/uwp/api/windows.media.playback.mediaplaybacksession)
and [WinUI Slider reference](https://learn.microsoft.com/en-us/windows/windows-app-sdk/api/winrt/microsoft.ui.xaml.controls.slider).
The local pinned WinUI 2.3.6 template was inspected for the existing horizontal
thumb and track. Source inspection does not establish actual gesture or layout
acceptance.

## Geometry and bounds

`AudioWaveformColumns` groups adjacent envelope bins into no more than 2,048
horizontal columns, preserving signed minimum/maximum amplitudes independently
for each source channel. Exact column start/end frames retain partial final bins;
the final end uses observed frames directly to avoid overflow. Short and empty
sources do not allocate to the maximum display width.

`NativeWaveformDrawing` creates one bounded polygon per channel. The played and
unplayed layers share the same channel geometry; playback moves only a clip and
marker. Geometry is rebuilt on envelope, duration or actual layout changes, never
on every position update. Silence retains a visible baseline. Native duration
provides the timeline when known; otherwise the drawing uses the declared or
observed envelope interval while native seeking remains unavailable.

Let `B` be occupied source bins (at most 16,384), `C` channels (at most 32), and
`P` display columns (at most 2,048). These are source-derived bounds, not measured
benchmarks or complete callable-review coverage:

| Operation | Time | Additional retained storage |
| --- | --- | --- |
| Column reduction | O(B × C) | 8 × P × C peak bytes plus the retained envelope |
| Column/frame lookup | O(1) | O(1) |
| Native geometry rebuild | O(B × C + P × C) | At most 8 × P × C native points, 4 × P temporary coordinate values and O(C) shapes/figures |
| Position refresh | O(1), plus native property/event costs | One coalesced dispatcher callback |
| Progressive publication | Processing cost plus one UI application | One in-flight snapshot; previous and next may briefly coexist |
| Source retirement | Decoder and publication completion costs | The current scan/input owners until completion |
| Retirement collection drain | O(R) collection work for R retained requests, plus cleanup completion | O(R) task snapshot; failed owners remain retained |

The producer's PCM/envelope bounds remain those in
[`audio-waveform-v1.md`](audio-waveform-v1.md). Native object allocation, decoder
memory, GC overlap, dispatcher scheduling and source archives require measurement.
This candidate does not claim a native memory benchmark or complete documentation,
complexity, analyzer or licensing acceptance for the overall program.

## Development integration and pending checks

The actual control gallery has an **Audio waveform** destination. Its WAVE is
streamed through the shared `WaveExporter`; an independent generator supplies the
same mathematical stereo signal for waveform processing. PCM16 quantization in
native WAVE remains an explicit synthetic-fixture difference. The signal has
opposite channel phase, silent intervals and changing amplitude. Separate actions
exercise pure silence, an unknown waveform length declaration, unavailable
waveform support, source replacement and in-pane pseudo-localization.

**Inspect waveform state** emits actual native player identity, playback state,
position/duration ticks, seek capability, pane activity and envelope identity/
progress. It does not simulate a player. Use the real native range controls for
pointer, keyboard and automation checks.

Twenty-five authored portable cases cover signed display reduction, partial and
extreme frame intervals, empty envelopes, allocation admission, scan publication
backpressure, noncooperative opening, exact source cancellation, malformed frames,
optional publication failure, decoder cleanup failure, cancellation callback
failure, repeatable disposal and failure retention across session cleanup calls.
The Core tests compile the exact non-XAML scan owner, source wrapper and retirement
collection from WinUI. They execute in the `a2b5c8d` Core.Tests payload: 483 pass and five symlink-privilege skips on Windows, and all 488 pass on Linux. These are project totals, not 488 new waveform cases.

Before adoption, run the bounded portable suite, native gallery build/publish,
and source/PDB correspondence checks. Exercise actual waveform clicking/dragging,
hover feedback, paused/playing seeks, unavailable seeking, immediate source
replacement, pane departure/remount, long localized text, themes, keyboard and
automation, resizing and repeated resource cleanup. Verify that a completed
envelope and native player identity survive language changes. Verify that departed
media is paused at zero and that delayed old decoding never publishes on a new
source. Check actual native template geometry and track/hover alignment at both
narrow and wide widths. Gallery success still does not establish AWT, NMT, BMT or
OTV adoption or actual sound-bank/source identity correctness.


## Native geometry ownership gate

The source-bound `29fe397` native run exited with WinUI error `0x80070057` in
`Path.Data` assignment while opening the waveform pane. No interaction check
completed; the process used normal fail-fast behavior and all 598 payload hashes
were unchanged. Its receipt and exact harness are retained at
`TestOutput/native-waveform-lifetime-20260912-v1/waveform-29fe-run1` in the main
Shared workspace.

The two visual layers now build separate `PointCollection`, `PolyLineSegment`,
`PathFigure` and `PathGeometry` objects from the same bounded coordinate values.
No XAML geometry object is attached to both paths. Playback still changes only
clip/marker properties; it does not rebuild these geometries. The corrected
source has been reviewed, but this gate remains failed until the new payload
opens successfully and passes the unchanged interaction checks.
