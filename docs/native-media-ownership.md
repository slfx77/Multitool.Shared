# Native media ownership

`NativeMediaSession` supplies one implementation for preparing, replacing and releasing media used by an existing `NativeMediaPreview`. Application adapters keep format detection, decoding, source identity, dialogue resolution and loop policy. The session owns its native player and prepared input; the stock preview borrows the player and retains its own controls, volume, language and presentation lifetime.

```csharp
var session = new NativeMediaSession(preview);
await session.ReplaceAsync(async token =>
{
    // The adapter validates the exact selected record and captures its source lease.
    // Its factory retains partial resources until input construction succeeds.
    return await PreparedMediaInput.FromWaveAsync(encodedWave, token);
}, autoPlay: false, cancellationToken: selectedSourceToken);
```

`ReplaceAsync` and its preparation factory start on the caller's dispatcher context. A factory can use explicit background work for expensive decoding; it must release its partial resources when it fails. The session rejects a stale completion, disposes the completed input, and returns normally for cancellation or replacement. A current preparation error and any failed discarded-resource cleanup remain observable. Native `Failed` events are dispatched to the owning UI thread and filtered against the current player.

`PreparedMediaInput.FromFile` accepts an existing independent file and ordered `IAsyncDisposable` retention owners, for example a cabinet materialization followed by its `BrowserLease`. It takes ownership only after construction succeeds. `FromBytesAsync` uses the one portable `PreparedMediaFile` implementation to write encoded bytes to a unique file; `FromWaveAsync` supplies the `.wav` extension. WAVE validation and encoded-format detection remain adapter responsibilities. These methods do not decode audio and do not claim to bound a decoder's memory. File writes use 64 KiB chunks; the caller must keep its input memory unchanged until preparation completes. Source paths are never used as cache keys.

The input retains its `MediaSource`, then its prepared file and any source leases. Teardown detaches the stock preview, unsubscribes/pauses the native player, clears and disposes that player, disposes the native source, and then releases retained owners in their supplied order. Later releases still run when an earlier release fails. The owner is adapted from AWT's accepted archive implementation; its scoped MIT notice is distributed alongside the shared playback source.

`OwnedPreparation<T>` implements the portable request lifetime. It registers each operation before invoking cancellation callbacks, so even callbacks that synchronously request shutdown cannot bypass the drain. Every completed result is either transferred by a successful synchronous adoption or asynchronously disposed. The adoption callback must not reenter the coordinator. Factories can ignore cancellation, but their late results still belong to the coordinator until released; `DisposeAsync` waits for them. Failed factories remain responsible for resources they did not return.

`ClearAsync` invalidates preparation and detaches the current player synchronously, then releases the current input. It does not wait for unrelated stale factories; their explicit source leases remain valid until the factories finish and their inputs are discarded. `DisposeAsync` also drains those factories and all retained cleanup tasks. Window teardown must await it before disposing the source workspace; blocking the UI dispatcher on the drain can deadlock an asynchronous factory.

Source cancellation retires the matching player through its owning dispatcher. Navigation departure uses the existing stock preview's stop/reset behavior. A same-selection preparation may finish paused after the user leaves the pane. Autoplay requires the presentation to have remained active with the same `PresentationVersion` throughout preparation. Returning to a pane never restores a retired autoplay request. Language-only refresh leaves the player and prepared input in place.

The portable tests cover late stale results, source cancellation, asynchronous cleanup drain, adoption failure, stale read failure, observable cleanup failure, reentrant/throwing cancellation callbacks, independent same-length payloads, chunk-spanning file copies and unsafe extensions. Native decoder/control behavior and application-specific preparation policies still require each consuming application's GUI acceptance.

Some native failures supply a blank `ErrorMessage` even though the stock player renders its own error. The shared `Failed` event preserves a nonblank native message unchanged. Otherwise it uses the common localized playback-error caption with the actual native category, optional HRESULT and extended exception detail. Category names and hexadecimal codes remain invariant. Formatting and event delivery happen only after the existing dispatcher/current-player check; an obsolete player's error cannot replace the current selection's status.

The exact `412dd77` source checkpoint also passed the source-only Linux gate: Core 117/117, Media 44/44 and DevTools 25/25, with no skips or build warnings. Locked restores used public NuGet, and committed source/lock hashes matched before and after execution. The subsequent native-message fallback changes only WinUI reporting; those portable owner/file inputs remain unchanged. Its malformed-input native acceptance belongs to the consuming application gate.

The local implementation checkpoint compiled Core tests and Shared.WinUI with zero warnings/errors. All 18 new ownership/file cases pass, including a canceled selection that releases an actual prepared file returned late. The full Core suite reports 116 passed and one existing Windows symbolic-link privilege skip (117 total). Assembly/PDB checks verify the authored source used by both builds and the test executable. These checks establish the portable ownership contract and Windows compilation; they do not yet establish native session behavior in a consuming application.
