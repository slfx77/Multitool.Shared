# Retained preview preparation

`LatestOnlyJob.RunRetainedOnContextAsync` extends the existing scheduler for a
selection whose token must remain usable after preparation. Native playback,
waveforms and codec fallback may use that token until replacement, clear or
shutdown. This is preparation scheduling; `NativeMediaSession` remains the
playback owner.

The API passes its focused portable qualification: 47 scheduler cases, including
20 new retained-lifetime cases, and a Full locked build. Consumer adoption and
native playback acceptance remain pending. Ordinary borrowed-result overloads
retain their existing semantics.

## Ownership and ordering

The caller captures its exact selection, source lifetime and autoplay identity
before admission. An optional preparation input transfers only after admission
is published. Invalid arguments or closed admission leave it with the caller.
Reusing an input already owned by this scheduler is refused without changing
the original transfer.
Playback acquires an independent source lease before preparation returns.

With `maximumConcurrency: 1`, preparation runs on the caller's context after its
predecessor and callback drainage, including a predecessor canceled explicitly
before the replacement is admitted. A started action retains its slot through its
first input-release attempt. A canceled queued request never invokes the action,
but still releases its accepted input. Input cleanup failure remains observable
even when the request is obsolete. Failed inputs remain reachable without being
retried just because another selection arrives.

The preparation task completes after the action and first input-release attempt.
Its selected-source token remains alive afterward. Cancellation requests stop
publication immediately; callback drainage, accepted preparation and token
retirement belong to `CancelAndDrainAsync` or `DisposeAsync`. The caller must
await those boundaries before releasing inputs borrowed by ongoing work.

## Explicit retries

`RetryRetainedInputCleanupAsync` retries only already-failed preparation owners.
It does not replay preparation or recover a player. A successful retry settles
current ownership without rewriting a historical faulted run, drain or shutdown
task. Adapters observe those historical failures separately from the current
ownership retry.

Native playback cleanup and format-specific staging prerequisites still use
their existing owners. A release failure must not be treated as successful
disposal merely because its preparation task ended.

## Application boundary

NMT Audio and Video are the initial intended consumers. Their adapters retain
source/occurrence validation, codec and cache policy, native control calls,
autoplay identities, error captions and failed staging projection. Shared
replaces their predecessor-task, completion-marker and selection-token
bookkeeping. Delayed clear remains guarded by the adapter's selection identity,
so clearing an old selection cannot retire a new player.

Implementation and qualification are recorded in [WORKING-STATE](../WORKING-STATE.md).
No native playback or GUI acceptance follows from the API's presence.
