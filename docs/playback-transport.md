# Shared playback transport

`WinUI.Playback.NativeMediaPreview` composes an actual `MediaPlayerElement` with stock `MediaTransportControls`. WinUI implements play/pause, stop, seeking, the playback clock, volume/mute, keyboard behavior, accessibility and native error display. The shared host configures compact inline controls and supplies borrowed-player lifecycle and native volume notifications. It has no copied control template or separate native command controller.

`PreviewMediaTransportControls` omits casting from asset previews. The pinned SDK has no public cast visibility property, so the narrow subclass removes `CastButton` from `MediaControlsCommandBar` after the SDK initializes each template. Commands, seek gestures and native peers remain SDK-owned. The cast omission is an application choice, not an unsupported platform capability.

Audio-only hosts set `IsAudioOnly` and reserve 72 pixels: the SDK's 48-pixel compact panel plus its two 12-pixel margins. This allows the stock panel's `CornerRadius` to remain visible at the top as well as the bottom. No custom template or audio composition clip is needed. NMT retains its separate music-note and source details above the audio transport.

Video transports occupy a separate measured row below the image. `NativeVideoLayout` arranges the installed template's existing video, poster and timed-text presenters in the first row and its existing transport presenter in the second. It retains the exact native element, player and transport instances. Fit mode uses the available video space; actual-size callers set `VideoContentHeight` instead of fixing the outer height, preserving the entire source image above the measured controls. NMT's actual-size seam uses this property while retaining its existing width, scrolling and pan behavior. Presenter hierarchy is checked against the pinned SDK. Template application is observed temporarily when needed, without a permanent per-frame layout callback.

The time display adds an elapsed/total caption through the native command bar's supported `Content` slot. It leaves the compact control strip and native seek range intact. Long hour values wrap within the existing 40-pixel content slot so a 320-pixel host still exposes the complete seek track and marker. Values come from the current native slider and borrowed source duration, including the slider's pending position during scrubbing. The existing SDK thumb tooltip uses `ThumbToolTipValueConverter` for live dragging and is also opened for stationary marker hover. The same popup and native text instance are retained, with bottom placement keeping the timestamp below the image; its one-way binding is refreshed when a new duration arrives without a range-value change. Timestamps use `m:ss`, adding hours when needed; an unavailable duration displays `--:--`. There is no second clock, seek command path or whole-video buffer. Template replacement retires the prior slider subscriptions, source replacement retires duration observation, and preview disposal retires both.

`Core.Playback.IPlaybackSession` describes external backends that cannot attach to the Windows media player. `PlaybackController` provides their command routing, per-source serialization, seek bounds and cancellation. `ExternalPlaybackTransport` is the explicit UI fallback for those backends. NMT audio/video and OTV WAV candidate sources use `NativeMediaPreview`; OTV's MCI sequencer uses the external fallback. These application changes still require their native build and acceptance gates.

Both hosts resolve the retained window's `LocalizationController`. The native host propagates language metadata without replacing its player or stock template. SDK-owned captions use Windows resources; the application's JSON catalog does not replace those captions. In the native gallery's in-pane language check, requesting `qps-ploc` left the stock playing-state caption as `Pause`, while application captions refreshed and the same player, view and stock transport continued playback. Immediate pseudo-localization of SDK-owned captions is therefore an observed limitation. The external fallback uses shared application resource keys and refreshes its own captions in place. Visiting the Settings destination still stops playback because that action leaves the media pane.

## Ownership and native backends

The application owns native players, media sources and streams. Call `NativeMediaPreview.SetPlayer(null)` before disposing a player. Attaching a player does not intentionally start playback or replace its source. Changes from the attached player's `VolumeChanged` event can feed the application's existing debounced preference writer; attaching a freshly initialized player does not write preferences.

The stock transport remains disabled until a borrowed player is attached. Detaching disables the actual stock controls again, including after template replacement. This prevents an enabled-looking Play button from accepting a command on the media element's empty default player while an application is still preparing its selected source. Once a player is attached, its native opening and capability state continue to govern the stock commands.

`NativeMediaPreview.NativeStopRequested` observes an explicit activation of the current stock Stop button while a borrowed player is attached. It allows a source adapter to retire pending playback intent without inferring Stop from an initial position, ordinary pause, seek to zero or pane departure. The SDK still performs its normal command; the observer does not handle the routed event or issue a second stop. Replacing the template detaches the old button subscription, and disposal prevents observers from reattaching. A disposed transport ignores timeline-session reassignment so its still-mounted owner can finish cleanup safely.

Leaving a media pane stops its playback and resets a seekable native source to zero. Returning retains the selected source, host and volume but does not resume playback. `PresentationActivity` observes the owner's loaded state and ancestor visibility, coalescing synchronous hide/show operations that retain the same pane. An initially hidden mount does not stop a source. Clipping, window occlusion and opacity are outside this visibility contract.

The shell requests transient dismissal before changing destinations. The native host closes only its cached stock volume flyout; it also closes that flyout before source replacement and template replacement. Actual pane departure performs the separate stop/reset operation. Native playback-state observation rejects a late start while the pane is hidden. For nonseekable sources, the native host can pause playback but cannot promise a position reset.

For the external fallback, assign `ExternalPlaybackTransport.Session = null` before disposing the owned session. The controller owns subscriptions and cancellation, while the application owns the backend. Pane departure cancels pending Play commands and invokes the backend's Stop operation. Expected cancellation does not become a displayed playback error. Ordinary navigation retains the page and its control instances; disposal occurs only when that owner is permanently retired.

OTV's `MidiPlaybackSession` retains its existing MCI sequencer. It opens on Play, retains native pause/resume/seek behavior and closes on Stop. Seek appears after the native timeline is available. Per-player volume is not advertised because this backend has no verified implementation. The page owns this adapter and its MCI player.

NMT retains its existing WAV decoding/cache, direct STR/VID media sources, archive staging and conversion fallback. Autoplay is allowed only when the same presentation remains active from the initial request through preparation. Leaving the pane retires that autoplay request; preparation of the same selected source may finish paused so manual Play remains available on return. Source replacement, selection changes and disposal still cancel obsolete preparation. OTV retains manual WAV playback and its embedded-wave stream lifetime. NMT video retains fit/actual-size presentation and panning; native transport gestures are excluded from the pan handler. Platform-specific playback does not imply portable playback or bounded decoding.

## Validation boundary

Nine portable external-controller tests cover state-driven command routing, unsupported commands, seek bounds, volume validation, caller cancellation, per-source serialization, stale failure rejection, ownership and cleanup when a backend cancellation callback throws. They do not validate the stock native controls. The control gallery uses a generated silent PCM WAVE and an actual Windows MediaPlayer for the standard transport checks, with the synthetic external-backend clock in a separate optional demonstration.

The stop/reset gallery checkpoint completed with no warnings or errors and passed 44 native checks. These cover actual WAV play/pause/seek/stop, volume interaction, source replacement, stop/reset without automatic replay on pane departure, language-only playback continuity, a late native Play while hidden, external-backend stop/manual replay, image selection retention and title-action invocation. Casting remained absent after source replacement, responsive layout and replacement of the actual SDK template; reapplying the template while the pane remained visible preserved its player's clock. At a measured 320-by-72-pixel host, native seek and volume controls remained inside its bounds and the slider performed an actual seek. Visual review confirmed rounded top corners at ordinary and minimum width. The receipt is `TestOutput/pending-playback-shared/gallery-stock-native-10c/receipt.json`.

A separate 20-check regression deliberately opens the stock volume popup, then navigates to both Toolbar and Settings through UI Automation and guarded physical pointer input. All four cases close the popup, reset the nonzero playback position, remain stopped on return and retain the native host and 23% volume. Its receipt is `TestOutput/pending-playback-shared/gallery-volume-stop-1/receipt.json`. Sixteen native visibility-probe checks verify initial hidden mounting, owner/ancestor visibility, coalesced hide/show, descendant changes, unloading/remounting and disposal in `TestOutput/pending-stock-controls/presentation-activity-native-1/receipt.json`.

The later readiness correction passed 11 native checks in `TestOutput/pending-stock-controls/media-readiness-native-1/receipt.json`. Actual stock commands became disabled on detachment and stayed disabled through SDK template replacement. Reattaching the same paused source retained its 35% position, 31% volume and host identity; the first enabled Play advanced its real WAV clock. The fixture explicitly pauses its owned player before detachment, consistent with borrowed-player ownership.

The additive Stop-observation gate passed 23 native checks in `TestOutput/pending-stock-controls/native-stop-gallery-1/receipt.json`. Actual UI Automation invocation, a guarded pointer click and the Space key each produced one notification while the SDK reset playback and retained volume. A native Home seek from a nonzero paused position and pane departure produced none. Three transport-template replacements retained exactly one observer; idempotent public transport disposal and a subsequent template replacement left native Stop functional without notifications. The owned process closed normally with exit code zero. The normal gallery build had no warnings or errors; exact PDB checks cover 44 shared and 19 gallery source documents, plus 17 and 7 generated documents. Shared DLL `EBFB2F80ACD70266B1DC6BBA31D550724E14D3829875C42F6C25AF89C5188DE6` and gallery DLL `AD094CC360EEB46050843922C407A250227A0F493D919F85F855753B42079E41` are recorded with source, configuration, XAML and payload hashes in `native-stop-gallery-source-boundary.json`. This event gate does not establish NMT's source-specific seek or pending-intent behavior.

The generated-video gate uses a real seekable Windows media source that produces one 320-by-180 BGRA frame per request. Its four bright image edges make clipping visible. The final gallery build completed with zero warnings and errors. Its 18 layout/lifecycle checks cover fit, exact source pixels, narrow layout, native template replacement, language-only continuity, detachment, stop/reset/manual replay and the unchanged 72-pixel audio strip. The 24 timing checks cover stationary marker hover, two changing timestamps during one continuous physical drag, a single native popup, popup placement below the image, actual source seeking, source replacement and hour-scale values. At 320 pixels, the full seek track and marker remain inside their allocated region even with both elapsed and total hours visible. Native End settles on the fixture's last frame at 3722.9166666 seconds; the displayed `1:02:02 / 1:02:03` correctly distinguishes position from duration.

Receipts are `TestOutput/pending-stock-controls/gallery-video-layout-final/receipt.json` and `gallery-video-timing-native-6/receipt.json`. The source, PDB, compiled XAML and screenshot boundary is `video-transport-final-acceptance.json` in the same artifact directory. The accepted shared WinUI DLL is `4BE8C45B4471F97E0B46EB4A11B5B82E850770878733BC7880AA151A43259D29`; its PDB matches 42 authored source documents and 17 generated documents. The gallery DLL is `6A627A1ABBC59E4E2D0464A7865130424F263BFA89E172BB0273BB9AD668F321`. These generated-source checks do not establish real VID decoder startup/seek behavior or replace native application acceptance after adopting the shared source pin.

The final source and compiled/PDB boundaries are recorded in `TestOutput/pending-playback-shared/stop-acceptance.json`. Native application acceptance must still exercise each application's real source paths and preference persistence. Earlier gallery receipts that assert advancing hidden playback describe a superseded requirement. Initial attempts for this gate also remain preserved: their failures came from harness foreground ownership and reselecting an already-selected Settings language after the diagnostic in-pane toggle; the passing gate uses explicit owned foreground and the matching in-pane language action.

The pinned `Microsoft.WindowsAppSDK.WinUI` 2.3.6 stock template defines `CastButton` (`Cast to Device`). Its public `Microsoft.UI.Xaml.Controls.MediaTransportControls` metadata exposes neither cast visibility/enabled properties nor the older `Windows.UI.Xaml.Controls` full-window button visibility/enabled properties. The cast exclusion depends on the two named stock template parts and must be checked when upgrading the SDK.

NMT's existing composition rectangle clip was extracted into `WinUI.Layout.RoundedClipHelper` and `RoundedClipAttachment` for its model and video views. Those owners now dispose the resize subscription and composition object explicitly. The source hash and retained donor MIT terms are recorded in `WinUI/Layout/NOTICE.md` and `LICENSE.NMT.txt`.

AWT's accepted Audio and Archive panes instantiate `NativeMediaPreview` and the
same shared `NativeMediaSession` at `5561f70`. `PreparedArchiveWave` has been
removed: the shared owner now releases the native player and source, prepared
file or cabinet materialization, and source lease. Audio retains its domain
decoder and finite authored-loop preparation. Scripts dialogue also uses this
shared preview/session, with 27 native checks and six portable resolver/CLI tests
recorded in `awt-dialogue-v3-acceptance.json`. Its last `AudioPlayer` caller and
class are removed; game-specific matching and verified source hashes remain in
the adapter. BMT asset audio uses the same shared owner, with 82 native checks
and two compact-close regressions passing after teardown moved before closure.
`bmt-audio-session-acceptance.json` binds that integrated source. BMT's
`AssetAudioPlayer` still serves dialogue. BMT's frame-based
`AssetVideoPreview` remains an application implementation.

AWT's published `awms5` checkpoint passed 45 native checks across Audio and
Archive, including exact prepared bytes, native seeking, volume, navigation
stop/reset, same-path source replacement, finite loop contents, malformed native
WAVE failure and recovery, and temporary-file cleanup on closure. Four Archive
exports remained byte-identical. Its normal Windows build and publish completed
with no warnings or errors. App and shared PDBs match the accepted source, and
the single-file bundle includes the shared playback donor's MIT license and
notice. The acceptance and original-checkout integration boundary is
`TestOutput/pending-stock-controls/awt-media-owner556-acceptance.json`.
Stationary hover and continuous pointer scrubbing retain their separate shared
gallery evidence; fast application fixtures do not establish native in-flight
preparation cancellation. Shared deterministic ownership tests cover late
preparation and disposal separately.

The extraction does not make existing full-file image, embedded-audio or direct-video decoding bounded. AWT's finite loop rendering still buffers its output. Streaming decoder migration, waveform rendering and synchronized dialogue/character clocks remain separate work.

Actual removal and remount of a retained media pane now refreshes the stock
transport from its borrowed player's current state. The view disables
`MediaPlayerElement.AreTransportControlsEnabled` on `Unloaded` and enables it on
`Loaded`. It preserves the player, source, volume, transport instance and
readiness state. Existing presentation activity still stops and resets playback
when the pane leaves. The SDK's enter path only resubscribes to playback events;
its enable path also initializes visual state, including the Play/Pause caption.
See the primary [MediaTransportControls implementation](https://github.com/microsoft/microsoft-ui-xaml/blob/main/dxaml/xcp/dxaml/lib/MediaTransportControls_partial.cpp)
and [MediaPlayerElement property routing](https://github.com/microsoft/microsoft-ui-xaml/blob/main/dxaml/xcp/dxaml/lib/MediaPlayerElement_partial.cpp).

The maintained `Media remount` gallery destination removes and readds the same
native WAVE content through a real `TabView`. The baseline visibly retained a
Pause icon while the native session was Paused at zero. After the correction,
`validate-remount-native.ps1` passed 27 assertions across three remount cycles,
retaining the native host and stock button identities, source, 27% volume and
90-second duration. It also verified no automatic resume, explicit manual replay
and stock Stop. The normal build had zero warnings and errors; PDB verification
covered 44 shared and 21 gallery authored documents. Receipts and the exact
baseline/fixed source boundary are in
`TestOutput/pending-stock-controls/media-remount-acceptance.json`. This is shared
component evidence; BMT's dialogue and Maps path still requires acceptance after
adopting the corrected source pin.
