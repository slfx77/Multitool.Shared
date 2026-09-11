# Native scene animation controls

`NativeSceneAnimationControls` composes a native WinUI clip selector, rest action,
loop toggle and the existing `ExternalPlaybackTransport`. The transport borrows
`NativeScenePlaybackSession`, which observes the native scene's actual completed
samples. It does not create a media source, browser, timer or second animation
clock. The composed normal build passes without warnings or errors. Actual native
controls and pending-source shutdown pass 19 checks; physical gesture acceptance
remains incomplete.

The window creates and owns `NativeSceneView`. After successful source adoption,
call `Bind(view, clips, sourceCancellation)` with original clip indices and
explicit interval ends. Names are unchanged source labels; duplicate names remain
separate indices. Null or zero intervals permit an initial-pose sample but expose
no Play or ranged Seek. Positive intervals must fit a nonzero `TimeSpan`.
The controls do not infer a duration from key counts or the greatest key time.

Binding does not sample or start playback. Selecting a clip samples zero and
leaves it paused. Rest samples the scene's rest pose. Changing Loop deliberately
pauses at the last complete sample and applies the new explicit interval policy.
The session preserves play intent when scrubbing the same clip, including a seek
to the exact endpoint; explicit Play at a finished endpoint retains replay
behavior. Transport timestamps opt into fractional seconds, while the normalized
timeline's resolution remains dependent on interval length.

Call `ClearBinding()` before source replacement. Each command also checks the
actual request, document, scene and live source before invoking the view, without
waiting for queued state notifications. A terminal source or independent clip
selection invalidates the binding. Failed sampling displays the error and
realigns selection with the last complete source sample. Old transport sessions
are detached before disposal; they do not release the view or source lease.

Retain these controls through navigation and language changes. Workflow navigation
must also call `view.SetPresentationActive(false)` when leaving the pane, which
stops and resets the actual animation. Returning does not autoplay. A language
change updates generic captions and tooltips while retaining row objects, clip
identity, camera and playback state. Window shutdown disposes these controls
before awaiting the view's source/native retirement and releasing graphics.

The [gallery gate](native-scene-animation-gallery.md#validation) verifies clip
selection, duplicate labels, unknown and zero intervals, endpoint seeking,
play/pause/Stop/Rest/Loop, failed-sample recovery, source replacement,
departure/reset/return and retained references during language changes.
Separate physical attempts observed Right/Home/End, fractional hover and two
positions in one held drag while backend samples advanced. Those attempts stopped
before all gesture assertions completed. Outside-slider release, replacement
during a held drag and departure during a held drag remain unaccepted.

This establishes the stated shared control scope in a native development window.
Application adapters and their rendering/interaction parity remain separate gates.
