# Native file metadata and posters

The owner confirmed Windows-first codec selection on September 23: try installed
Windows codecs, then available Shared FFmpeg support, then registered application
codecs for audio and video. Shared retains playback and its native controls.
`NativeMediaUnsupportedException` preserves unsupported admission and its HRESULT
for fallback; `IsMissingCodec` distinguishes an explicit missing decoder.
Automatic playback fallback and a streaming FFmpeg provider remain outstanding;
the existing FFmpeg probe/poster helpers do not implement that playback provider.

`NativeFileMediaProbe.ReadAsync(path, cancellationToken)` and
`NativeFileVideoPoster.ReadAsync(path, cellPixels, cancellationToken)` inspect a
borrowed immutable absolute file through the installed Windows media stack.
The caller retains the file, its snapshot and any source lease until the task
finishes. Neither helper changes, deletes or caches that file. Use
`NativeFileVideoPoster.CacheIdentity` with source and size identity when caching
native posters. It combines `RecipeId` with the reported Windows version/build.
Separately installed codecs and graphics drivers are not fingerprinted; decoding
changes caused by those updates require cache invalidation.

The probe opens a `MediaSource` and `MediaPlaybackItem` in an offscreen
`MediaPlayer`, then copies the resolved track counts, nullable source duration
and available natural video dimensions. It never starts playback. Track counts
describe what Windows resolves for that particular file; they are not codec
promises based on an extension, or a complete inventory of unsupported tracks.
Native failures remain failures rather than being reported as absent audio.

Poster capture uses the default native video track, `VideoPosterPosition` and
frame-server mode. A known seekable duration selects 10%, capped at one second.
The operation waits for seek completion and a subsequent available frame before
copying. Unknown duration, an unseekable source or a position rounded to zero
uses the first available frame, retaining a preroll frame when already offered.
Native seek/frame quantization determines the delivered presentation frame.
There is no application frame timer, whole-video conversion or FFmpeg dependency.

The player is muted with volume zero before its source is assigned; automatic
playback and its command manager are disabled. Poster decoding briefly runs that
private player without a XAML surface. A metadata-only request never plays.

Natural dimensions must be positive and fit the shared 16,777,216 source-pixel
limit. Output fits within `cellPixels` without enlargement, up to the shared
2048-pixel dimension bound. One disposable Win2D `CanvasRenderTarget` receives
the scaled frame, then its BGRA bytes are converted in place to opaque RGBA.
The output buffer is at most 16 MiB. Native decoder allocations remain outside
that managed-output bound. Natural dimensions and Windows frame presentation
are used directly; anamorphic, rotated and unusual track-selection cases still
need their own fixture evidence.

One gate serializes native callbacks, seeking and surface access. Completion
continuations run asynchronously. Retirement first drains this gate and makes
late callbacks inert, then detaches events and disposes the player, source,
surface and dedicated graphics device. No native object escapes with metadata
or pixels. Disposal is outside the gate so native close cannot deadlock on a
late callback waiting to enter it. Each independent release is attempted even
if an earlier release fails.

The shared native operation has a 20-second deadline covering managed opening,
seek and frame-delivery waits. Caller cancellation preserves the caller's token;
deadline expiry produces `TimeoutException`. Synchronous native decoder/GPU
calls cannot be force-aborted safely: retirement waits for an active copy before
releasing its owners. A stuck native call is therefore not a hard process-level
timeout. Unsupported native admission becomes `NativeMediaUnsupportedException`;
other `MediaFailed` events become `InvalidDataException`, retaining the native
error. Native initialization and cleanup errors can also propagate. A poster
returns null for resolved audio-only input or end of stream without a frame,
not for unsupported decoding.

## Acceptance probe

Shared runtime `72b28c1` passes the Release gallery build and 31 native fixture
checks in `NativeFileGalleryBuild02` / `NativeFileProbe01` under the maintained
4 GiB admission and process guards. The window closes normally after releasing
all owners. Evidence is in the canonical checkout's
`TestOutput/archive-waveform-20260914`. Later cancellation-helper parameter order
cleanup changes only the test fixture and is not part of that built payload.

The checks cover generated WAV/H.264/AAC inputs and precancellation. In-flight
cancellation, unusual geometry, actual consumer interaction and automatic codec
fallback remain outstanding. The full acceptance scope is:

- A generated WAV reports one audio track, no video and no poster.
- H.264/AAC and silent H.264 fixtures report actual track counts and dimensions.
- A four-second video with distinct early frame colors selects the color at
  0.4 seconds; a twenty-second video selects the color at the one-second cap.
- A 64-pixel request retains aspect ratio and yields bounded opaque RGBA.
- Malformed/truncated media and unsupported text fail explicitly.
- Cancellation before opening and during native work completes without stale
  publication; every success, failure and cancellation permits an immediate
  exclusive reopen of the borrowed file after the task finishes.
- Repeated captures do not retain source handles, and the user's active player
  and system media transport remain unaffected.

Pixel, seek, file-unlock and lifecycle checks must use the built consumer payload.
No runtime acceptance is claimed by API inspection alone.

## API references

The shared 19041 SDK reference includes all APIs used here. Microsoft's
[MediaPlayer frame-server guidance](https://learn.microsoft.com/en-us/windows/apps/develop/media-playback/play-audio-and-video-with-mediaplayer#use-mediaplayer-in-frame-server-mode)
describes offscreen frame copying and player disposal.
[MediaSource.Duration](https://learn.microsoft.com/en-us/uwp/api/windows.media.core.mediasource.duration?view=winrt-26100)
is nullable, and
[MediaPlaybackItem](https://learn.microsoft.com/en-us/uwp/api/windows.media.playback.mediaplaybackitem?view=winrt-26100)
exposes resolved tracks.
[CanvasRenderTarget](https://microsoft.github.io/Win2D/WinUI3/html/T_Microsoft_Graphics_Canvas_CanvasRenderTarget.htm)
implements both `IDirect3DSurface` and `IDisposable`; its inherited pixel-read
operation supplies the independently owned output bytes.
