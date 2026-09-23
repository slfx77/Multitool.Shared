# Lazy video posters and source retirement

This candidate continues M3 and TB2/TB3/TB6. It builds on Shared `a8d441c`
and NMT `0080e428`; it does not complete those requirements or release acceptance.

The shared thumbnail loader now supports asynchronous clearing and disposal.
It detaches the current session, publishes a retained completion before invoking
cancellation, and drains all detached workers before that completion finishes.
Synchronous callers retain their existing entry points. Cancellation callbacks
still execute synchronously and must not wait for their own retirement.

`ApplicationThumbnailCache.TryOpen(CancellationToken)` extends the existing
parameterless API. A canceled waiter leaves another producer's initialization
alone; a canceled initializer permits a later attempt. Storage failures retain
the existing optional-cache behavior. Root-file-lease admission observes the
token, preserving the existing approximately two-second contention budget.
Synchronous filesystem calls themselves have no cancellation guarantee.

Neversoft's candidate video browser passes the actual Explore folder snapshot
to its shared gallery adapter and retains a separate lease for lazy posters.
The window supplies one cache owner. Visible loose VID1 tiles use the existing
bounded decoder and shared timed-poster recipe. Export checks, sorting, search,
preview focus and language changes retain their existing owners. Archive
posters remain unadmitted pending streaming and duplicate-occurrence ownership.

Persistent identities include source, complete relative occurrence, original
variant filename, actual content SHA-256, immutable pixel settings, decoder and
timing recipes, and device-pixel bounds. Windows hashes and decodes the same
read-protected handle. The portable producer uses a private temporary snapshot
with a separate 512 MiB per-request limit. This is not the persistent cache's
512 MiB per-application budget and does not promise an atomic observation of
concurrent external writes. No tile creates an interactive playback session.

The authored portable tests and opt-in native retirement probe require current
builds and execution. Static source review does not verify compiled bindings,
native recycling, UI callback ordering, private-corpus imagery, or build/publish
compatibility. Existing Windows cache access-denied evidence remains unresolved;
this cancellation change is not represented as its repair.

Consumer acceptance must cover source replacement and shutdown during decoding,
cache hits and optional failures, duplicate basenames, search/layout/selection
continuity, keyboard checks, localized metadata, and pane departure stopping
playback. External file mutation requires source refresh for the current
in-memory session; automatic file watching and live monitor-DPI changes remain
separate checks. Existing CLI behavior and recovery workflows are unchanged.
