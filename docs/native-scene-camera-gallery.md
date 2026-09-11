# Native scene camera gallery

The opt-in development route is `--scene-camera-gallery <fresh-trace.jsonl>`.
It composes two actual `NativeSceneView` controls, two real `NativeSceneCameraInput`
owners, two independently constructed source documents, and one window graphics
owner. It does not change the production camera, renderer, source, playback or
retirement implementation. Existing gallery/probe routes are unchanged.

This gallery is a source candidate: source review, its normal composed build,
helper review and native execution are pending. The separate production checkpoint
`f241bc9` has a recorded normal build; that result does not compile or execute these
new gallery files. No native camera input acceptance is claimed here.

## Explicit fixture

Both sources come from the unchanged `SceneAtomicProbeInputs.Create(false)` helper,
including its two placements and actual original clip with a nine-second interval.
Each factory creates and transfers a real `NativeSceneInput` and remains its source
owner until production retirement. Source labels are evidence labels, never identity.

A is perspective with vertical FOV `float(pi/2)`; B is orthographic with full height
`2`. Both start at eye `(0,0,2)`, pivot zero, world up `+Y`, near `.25`, far `8`,
distance limits `[1,8]` and height limits `[.5,4]`. The seven input options are
explicitly `+Y`, `pi/12`, `11*pi/12`, `2*pi`, `.5`, `4`, and modifier swap enabled.
Lighting is the accepted analytic profile: black background, light `+X`, intensity
`.5`, ambient `(.25,.25,.25)`. These are development test inputs, not product defaults.

Each ancestor starts at `384 x 256` DIPs. Actual physical allocation and composition
scale are recorded; the independent numerical checker uses the measured input and
allocation, without fitting gains or a tolerance to native output. The frozen
artifact plan is `native-camera-gallery-plan-v1`; the scalar checker remains an
independent artifact and imports no production camera operation.

## Commands and observation protocol

Global stable IDs are `SceneCameraGallery.Read`, `.EndCase`, `.Close` and `.State`.
The real Read and Close buttons remain outside either hide/unmount target. Read
publishes fresh complete JSON with protocol `native-camera-gallery-v1`, slots `A`
and `B`, failure counts, pending operations, graphics leases and shutdown state.
No UIA peer is assumed for a `ContentControl` or `SwapChainPanel`: actual panel bounds
in root-client DIPs and actual composition scale/allocation are supplied explicitly.

Per-view commands use `SceneCameraGallery.A.<suffix>` and `.B.<suffix>`:

| Suffix | Actual behavior |
| --- | --- |
| `Reset`, `Bind`, `External` | Base camera plus explicit bind; same-camera token rebind; independent appearance without implicit rebind |
| `Play`, `Pause`, `Stop`, `Rest` | Actual public playback operations; Play selects original clip zero with interval nine and looping |
| `CameraCase`, `PlaybackCase` | Start exact in-process camera-only or naturally playing reference/value invariants |
| `Replace`, `CancelSource` | New normally prepared source; actual source-token cancellation on a worker |
| `QueuedCancel` | Cancel the old binding token on a worker, rebind the same source, then observe a queued dispatcher barrier |
| `Hide`, `Active`, `Size`, `Mount` | Actual ancestor visibility, explicit pane activity, width resize, and same-view unmount/remount |
| `CaptureCancel`, `DisposeInput` | Actual native pointer release; explicit real input disposal |
| `ReenterAppearance`, `ReenterReplace`, `ThrowCapture` | Arm one real capture-loss callback for the named public command or exact deliberate exception |

Lifecycle and explicit policy commands end any previous camera-only invariant
interval first. An invariant interval retains actual source, native owner, lighting,
clip/play policy and, while paused, actual pair, revisions, published bank and vertex
owner references. The untouched sibling additionally retains its exact appearance
and acknowledged camera. Comparisons use reference identity for owners and exact
equality for value fields. Serialized reference tags are only labels for the results.

Raw handled-events-too observers record actual pointer event kind, pointer ID/device,
local coordinates, native timestamp, buttons, modifiers, raw wheel delta, dimensions,
allocation, source/binding identity and presentation state at the event. They never
forward events to input handlers or supply expected camera results. A registered
post-dispatch operation records `pointer-processed` with the same pointer sequence;
the helper waits for this observation before requesting the next measured move.
Extra/unaccounted movement must remain visible to the independent checker.

`desired` carries the input's actual eye, pivot, basis, distance and lens.
`presentedCamera` carries only the actual acknowledged eye, basis, lens and aspect;
it does not invent a presented pivot or distance. Both lens objects use projection,
verticalExtent, near and far. Accepted `click` records contain the actual public
packet, normalized point and the real `CameraFrame.CreateRay` result, which is an
observation to compare with independent scalar expectations.
Stored Float32 camera, lighting, scale and click components are promoted losslessly
to double before JSON serialization, preserving their exact observed values rather
than a shortest decimal intended only to round-trip back into Float32.

## Bounded lifecycle and failure evidence

Source factories and their completion markers are registered before invocation.
Worker source cancellation, pointer completion observations and binding-cancellation
barriers are tracked through normal shutdown. A queued binding-token case is not
source replacement: its record keeps the same request and explicitly records old/new
token and binding identities. The barrier documents actual queue ordering; it does
not invoke or reflectively run a production callback.

Capture-loss diagnostics execute only through the real native event. The deliberately
throwing observer records entry before throwing its exact exception and does not
swallow that projection. State records test actual exception reference containment
and the controller's exact failed-input retention set. A projection failure or
termination is an observed outcome, not permission to manufacture an equivalent
release failure. Run such diagnostics in separately owned processes when needed.

`WindowLifetime` starts cleanup while the real panels are still mounted. Each input
is revoked/disposed first; the actual source/native view drain still starts after an
input error. Both views and every tracked observation/source operation are awaited
independently. Graphics stays retained unless both native view retirements succeed.
The final ledger records actual input cleanup, source disposal calls, pending owners,
leases, trace failures and ordinary native close. Diagnostic snapshot failures cannot
skip source retirement. There is no forced-close success path.

The actual desktop helper must own exact PID/HWND and a retained process handle,
require real foreground for physical input, refuse pre-held user buttons/modifiers,
release only its own injected state, and prove normal exit zero/HWND gone. Native
execution needs the parent task's separate exclusive desktop grant. A real DPI
transition, unacknowledged-camera click, arithmetic rejection or projected release
failure counts only if the actual route occurs. Unavailable routes remain explicit
gaps; resize, stale-gesture rejection and synthetic callbacks cannot relabel them.
