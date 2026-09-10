# Shared playback transport

`Core.Playback.IPlaybackSession` describes one source's immutable state and supported commands without a UI or native media dependency. `PlaybackController` implements command routing, per-source serialization, seek bounds and source-generation cancellation. Unsupported commands return `false`; caller cancellation and current-source failures remain observable. Late failures from a retired source cannot replace the current preview's state. A replacement source can receive commands while an old backend finishes cooperative cancellation.

`WinUI.Playback.PlaybackTransport` is the common implementation of play/pause, stop, timeline, clock notation, volume, accessible names, tooltips and error display. Hosts mount this control instead of keeping private copies of transport buttons and sliders. State updates never feed back into seek or volume commands. Only explicit successful volume gestures raise `VolumeChanged`, allowing an application's existing debounced preference writer to remain in use.

The transport resolves the window's `LocalizationController` when mounted. Its shared resource keys refresh in place, including hidden controls. Automation identifiers remain invariant and begin with the host's `AutomationPrefix`. Language changes do not replace the session, reset position or invoke playback commands.

## Ownership and native backends

The application owns its source and session. The transport and controller borrow the session and own only their subscriptions and command cancellation. Detach `PlaybackTransport.Session`, dispose its observation adapter, then dispose the native player/source/stream. Dispose the transport when its owning page is permanently retired; ordinary navigation should retain the page and its control instances.

`MediaPlayerPlaybackSession` is the reusable Windows adapter for an application-owned `Windows.Media.Playback.MediaPlayer`. It reads source time at a fixed 200 ms interval and observes native state/end/failure events. Native `CanPause` and `CanSeek` govern command visibility; reset-style stop requires both. It does not own media decoding, source buffers, native playback or the player's lifetime.

OTV's `MidiPlaybackSession` retains its existing MCI sequencer. It opens on Play, retains native pause/resume/seek behavior and closes on Stop. Seek appears after the native timeline is available. Per-player volume is not advertised because this backend has no verified implementation. The page owns this adapter and its MCI player.

NMT retains its existing WAV decoding/cache, direct STR/VID media sources, archive staging, conversion fallback and autoplay policy. Its audio and video views use the same shared Windows adapter and transport. Platform-specific playback does not imply portable native playback or bounded decoding.

## Validation boundary

Seven portable controller tests cover state-driven command routing, unsupported commands, bounded seeks, volume validation, caller cancellation, per-source command serialization, source replacement with an uncooperative old command, stale failure rejection, and explicit ownership. Shared WinUI compilation is also required. Native acceptance must exercise play/pause/seek/stop/volume, backend capability visibility, retained playback during language/navigation changes, and source replacement/disposal on each adopted application.

The initial extraction does not make existing full-file image, embedded-audio or direct-video decoding bounded. Streaming decoder migration, loop controls, waveform rendering, synchronized dialogue/character clocks and adoption by the remaining application playback surfaces are separate work.
