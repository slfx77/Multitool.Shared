# External playback timeline

`ExternalPlaybackTransport` continues to borrow one `IPlaybackSession` and route
commands through its existing `PlaybackController`. Its native WinUI Slider,
buttons, localization context and capability-based visibility remain retained.
There is no additional clock, player, source owner or seek controller.

`ShowFractionalSeconds` defaults to `false`. Enabling it appends three invariant
millisecond digits to elapsed time, duration and the native timestamp tooltip:
`0:01.234` or `1:02:03.456`. Submillisecond ticks are truncated for display;
negative time displays as zero. Unknown duration retains the existing unknown
marker. Language changes refresh retained captions without issuing commands.

Both display modes retain the same normalized Slider range, `0..1000`, and the
same native step settings. A one-unit step represents one thousandth of the
duration. Extra timestamp digits do not imply finer seek steps, frame accuracy,
frame stepping or a known source frame rate. The displayed hover value is the
actual native marker position mapped to the current positive source duration.
The inclusive endpoint uses bounded decimal-to-tick conversion, avoiding a
floating-point overflow when a source duration approaches `TimeSpan.MaxValue`.

The shared internal `PlaybackTimelinePresentation` borrows the native
`HorizontalThumb` and its existing SDK tooltip. The Slider's supported converter
property formats live drag text; stationary marker hover opens that same
tooltip. The helper observes native drag start/completion and never writes a
slider value or supplies a seek command. The pinned WinUI 2.3.6 API exposes
`Thumb.IsDragging`, `DragStarted`, `DragCompleted` and `CancelDrag`.

During an actual external thumb drag, backend snapshots continue to update
buttons, duration and errors, but do not overwrite the thumb. The gesture is
bound to the exact borrowed session and captured duration. Slider value changes
use the existing single seek route. Completion restores the latest observed
backend position without a second commit command. Canceling a gesture does not
roll back seeks that the backend already completed.

Source replacement, loss of seek capability, changed duration during dragging,
pane departure, unmounting and disposal dismiss transient UI. External gesture
retirement calls the real native `CancelDrag`; its synchronous callbacks cannot
dispatch obsolete seek commands. Pane departure also cancels queued external
seeks through the existing command cancellation token before the existing Stop
route. A local session generation guards the source setter, post-cancellation
display refresh and Stop continuations: a callback that binds another session
cannot publish an old binding, overwrite its timeline or stop the new source.
Command error display is guarded by that same generation. An inactive
presentation rejects new seek gestures. Source-token
cancellation itself remains the session adapter's responsibility: its new
snapshot or the containing owner's `Session = null` makes that retirement
visible to this control.

`NativeMediaTimeline` uses the same presentation helper for stock
`MediaPlayerElement` controls. It retains its existing native-owned slider
range, player/session, command bar caption, whole-second notation, seek behavior
and duration observation. Native media does not opt into the external owner's
`CancelDrag` policy. The old media-specific converter is removed after its only
caller migrates to the shared presenter; the SDK template is not reconstructed.

The composed normal build passes without warnings or errors. The existing native
media gallery passes 24 video/timestamp checks and 27 remount/lifecycle checks
against that same payload, including the actual native hover/drag presentation.
The [scene animation gallery](native-scene-animation-gallery.md#validation) passes
14 control checks, seven physical gesture checks and five pending-source shutdown
checks. A continuous held drag retains fractional requests while scene samples
advance; outside-slider release dismisses the drag tooltip. Source replacement and pane
departure cancel held drags without a late seek to the replacement source.
Separate popup text is verified through owned UI Automation;
top-level window captures do not show that popup.

Stock regression receipts are under
`TestOutput/pending-native-viewer/scene-animation-combined-v1/stock-native-acceptance-v4.json`.
Shared implementation checks do not advance an application's submodule pin.
