# Native scene animation gallery

Run the development gallery with `--scene-animation-gallery <fresh-trace.jsonl>`.
This opt-in window composes the actual `NativeSceneView` and
`NativeSceneAnimationControls`, with the native transport BELOW the viewport.
It uses the existing AWT-derived `ApplicationShell`, `WindowChrome` and
`MultitoolCardBorderStyle`; their retained donor notices still apply. Existing
gallery and accepted probe modes remain separate and unchanged.

This source is pending independent review, a normal composed build and actual
native interaction. It does not establish application adoption or new rendering
fidelity. The fixture contains no browser, fake scene backend or additional clock.

The generated document reuses the small atomic fixture's geometry, placements,
material and camera profile. It authors this independent clip catalog:

| Original index | Authored label | Explicit interval | Channels |
| --- | --- | --- | --- |
| 0 | Duplicate name | 1 second | Node 0 scale from +X to reflected -X and translation to X=0.25 |
| 1 | Duplicate name | 0.5 seconds | Node 0 translation to Y=0.25 |
| 2 | Unknown interval | null | Initial X=0.125 translation only |
| 3 | Zero interval | zero | Initial Y=0.125 translation only |
| 4 | Diagnostic overflow | 1 second | Node 0 X scale approaches Float32 maximum; endpoint position evaluation fails |

Selecting rows uses original indices, never duplicate display names. Initial
adoption remains at rest; Bind is checked to leave the completed sample and play
state unchanged. Each replacement creates an exact new document and input owner,
uses actual `ReplaceAsync`, and binds only its still-current successful request.
The overflow row is an intentional CPU sampling failure fixture, not a GPU fault.
Its prior successful frame must remain available until a valid sample recovers.

Use the native selector, Rest, Loop, play/pause and timeline for ordinary
interaction. Source controls replace the source, hide/show the retained body, or
switch pseudo-language in place. Shared shell navigation leaves and returns to the
pane, explicitly publishing view activity; return does not Play. Diagnostic
captions are invariant development text; shared captions use actual localization.
The closed diagnostics expander contains two actual public-control reentry cases
and a held acquisition/release pair for reproducible pending-replacement shutdown.
Holding the source waits on the real factory's cancellation token, not a mock
preparation result or a delayed fixture clock.

`SceneAnimationGallery.Read` publishes JSON in `SceneAnimationGallery.State` and
the trace. It includes public source/clip/interval/sample and presented revisions,
actual borrowed playback state/ticks, ownership counts, source releases, DPI,
shell-relative bounds, native row indices and diagnostic object IDs. Object hash
IDs are labels, not a replacement for the fixture's exact reference comparisons.
`session-changed` records immediate actual command completion; a looping endpoint
may wrap before a subsequent presented frame. `position-observed` includes both
user and backend value updates and does not classify every update as a gesture.
No elapsed time, playback frame or presentation acknowledgement is manufactured.
`language-observed` compares actual retained source/document, controls, row/tag/label
and session references before and after the language callback. It requires the
same clip/interval/loop/play policy and, while paused, the same completed sample.
Playing sample progress and presented camera/aspect observations are recorded
separately; changing layout may invalidate an old frame acknowledgement.

Commands use the `SceneAnimationGallery.` automation prefix: `Replace`, `Hide`,
`Language`, `Read`, `Close`, `Animation`, `Away`, `ReentryEnumeration`,
`ReentrySession`, `HoldReplace`, and `ReleaseSource`. The shared native controls
keep their own `SceneAnimation.*` and `SceneAnimation.Playback.*` identifiers.
Readiness requires actual Presented state with matching nonzero completed and
presented revisions, not merely factory completion.

The window registers existing `WindowLifetime` before source/native work. Normal
close rejects further commands, cancels and drains registered source operations,
disposes borrowed control/session observations, and awaits native view retirement
while mounted. Only successful view retirement permits shared graphics disposal.
Failed cleanup remains reported and retains its native prerequisites. `Closed`
only records closure and retires evidence output. There is no cleanup first
started after destruction of the final native handle.

The separate acceptance helper must cover actual pointer/keyboard operation,
hover/live drag and cancellation, source replacement, duplicate and absent/zero
intervals, endpoints, sampling failure/recovery, navigation/visibility/language
identity and both mounted-source and pending-source normal shutdown. Pixel claims
for new clip poses require new independent expectations; the earlier atomic
oracle applies only to exact unchanged poses and render settings. The modified
stock native media presenter still requires its existing-gallery regression gate.
