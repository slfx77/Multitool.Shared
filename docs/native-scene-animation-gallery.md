# Native scene animation gallery

Run the development gallery with `--scene-animation-gallery <fresh-trace.jsonl>`.
This opt-in window composes the actual `NativeSceneView` and
`NativeSceneAnimationControls`, with the native transport BELOW the viewport.
It uses the existing AWT-derived `ApplicationShell`, `WindowChrome` and
`MultitoolCardBorderStyle`; their retained donor notices still apply. Existing
gallery and accepted probe modes remain separate and unchanged.

The source has passed independent review and a normal composed build. Native
controls, physical gestures and pending-source shutdown pass 26 checks.
This does not establish application adoption or new rendering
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
presented revisions and an actual acknowledged camera. Presentation generation
zero is valid for an initial surface; a positive generation alone is not proof of
presentation.

The window registers existing `WindowLifetime` before source/native work. Normal
close rejects further commands, cancels and drains registered source operations,
disposes borrowed control/session observations, and awaits native view retirement
while mounted. Only successful view retirement permits shared graphics disposal.
Failed cleanup remains reported and retains its native prerequisites. `Closed`
only records closure and retires evidence output. There is no cleanup first
started after destruction of the final native handle.

## Validation

The tested candidate is `73c0c3def10021efe97865b98721381504368926`.
Locked public restore and the normal Release build succeed with zero warnings
and errors. Readiness binds 682 repository inputs, two public SDK compiler inputs,
25 runtime files including five assembly/PDB pairs, and 37 source/runtime notice
pairs. The source and payload remained unchanged through all three interaction
modes. This documentation update does not change the tested executable.

| Gate | Actual result | Boundary |
| --- | --- | --- |
| Native controls | 14 passed checks | Clip identity/intervals, natural progress, seek/replay/loop/Stop/Rest, recoverable sampling failure, language reference continuity, source reentry and normal mounted shutdown |
| Pending-source close | Five passed checks | A real acquired but untransferred cancellable factory drains during normal close, with all source/native/graphics owners released |
| Physical gestures | Seven passed checks | Focused Right/Home/End and fractional hover; one continuous held drag retains marker 372 while samples advance, reaches marker 576, and releases outside the slider; source replacement and pane departure cancel held drags and reject late seeks |
| Stock native media regression | 51 passed checks | 24 video/timestamp and 27 remount/lifecycle checks on the same compiled payload |
| Existing scene presentation regression | 37 scenario and eight harness checks passed | Twelve target and 24 complete vertex readbacks, with 75,328 existing frozen pixel comparisons |

All completed and interrupted processes closed normally with exit zero and their
owned windows gone. The four failed control attempts and four failed gesture
attempts remain preserved. The final gesture run passed after desktop availability
returned, using the unchanged reviewed helper and compiled payload.

The normal/compact layout, paused endpoints, retained failure display, stopped
return, pending preparation and held markers were visually inspected. Shared
language callbacks compare retained references in process. The playing-language
capture is English after the second toggle. Separate tooltip text comes from
actual owned UI Automation; top-level WGC frames do not display that popup.
New clip poses have no independent pixel oracle, and none is inferred from the
older analytic renderer checks. Ownership/callback/preparation modes were not
rerun by the presentation regression.

Receipts below are relative to `TestOutput/pending-native-viewer/`:

| Evidence | Receipt |
| --- | --- |
| Normal build | `scene-animation-combined-v1/build-readiness-v4.json` |
| Frozen runtime | `scene-animation-combined-v1/native-readiness-v4.json` |
| Controls, physical gestures and pending close | `scene-animation-gallery-native-v1/acceptance-final-v1.json` |
| Actual completed gesture run | `scene-animation-gallery-native-v1/gestures-native-v5/receipt.json` |
| Gesture visual review | `scene-animation-gallery-native-v1/root-gestures-native-v5-review.json` |
| Native stock regression | `scene-animation-combined-v1/stock-native-acceptance-v4.json` |
| Scene presentation regression | `scene-animation-combined-v1/scene-presentation-acceptance-v4.json` |

The actual gesture receipt has SHA-256
`d486d1382f58a08fdae93849050116f0026a4962dc5808bd30b18d2091cc3579`.
The earlier `controls-pending-acceptance-v2.json` and `handoff-partial-v2.md`
remain historical records of the partial result and failed attempts.
No application route, submodule pin, publication or release is
changed by this gallery gate.
