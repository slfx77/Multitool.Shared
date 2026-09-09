# Settings, localization, capabilities and normalized contracts review

These source-derived reviews concern authored Core methods outside the assets,
selection, browser-lifecycle and cache slices. The 24 method IDs/hashes in
`reviews/settings-localization.json` match the final cleanup inventory; its scoped
review check passes. The workflow ledger separately covers seven current methods
and retains one removed getter. Tests establish behavioral
examples; they do not prove asymptotic bounds. Returned buffers and retained
storage are distinguished from traversal scratch below.

## Preferences and locations

`PreferencesStore` construction normalizes one path of length P and allocates a
save gate: O(P) time and retained path storage, with platform path-normalization
work external. `Dispose` performs a constant number of field/gate operations,
assuming callers have awaited pending saves before disposing the instance.

`LoadAsync` parses a JSON file of B bytes into a document, then reads three named
properties and validates the language. Time is O(B + P) plus culture lookup and
filesystem costs; managed allocation is O(B + P), including the document and
returned string. JSON property searches are linear in the object's property count,
but their fixed number remains bounded by B. This method has no byte-size cap;
the workflow store's 1 MiB cap does not apply here. The default parser depth limit
does not bound total bytes. Missing files return constant-size defaults.

`SaveAsync` validates a language of length L, waits for the per-instance gate,
serializes a fixed number of fields, flushes and atomically renames a temporary.
Its own character work and allocations are O(P + L); culture resolution, scheduling,
pending writers and file operations are external. There is no bounded total wait
in the absence of cancellation. Temporary cleanup always releases the gate, even
when deletion itself fails. The lock serializes this instance; distinct instances
can each publish a complete snapshot, with the last rename determining the result.

`ValidateLanguage` performs one length check and, for nonempty input, one
`CultureInfo.GetCultureInfo` call. O(1) describes only its wrapper work. Culture
validation/cache lookup and any platform globalization work remain delegated.
`SettingsLocation.ForApplication` scans an identifier of length A against a
platform-fixed invalid-character set, reads the platform configuration root P,
and constructs a result. Character work and allocated output are O(A + P);
environment/special-folder lookup is external. It creates no directories.

The separate workflow-store ledger records parsing, ordinal dictionary collision
costs, key sorting, retry attempts, migration callbacks and durable publication.
Cleanup replaced its authored path getter with an auto-property; that getter's old
review becomes removed, rather than being reassigned to an unrelated source hash.

## Localization

`SharedStrings.Create` reparses the embedded catalog each call. For JSON size B,
K entries and maximum key length L, expected construction time is O(B + K), with
O(B + K) managed allocation including returned dictionaries. Collision-heavy
dictionary insertion can cost O(B + K²L). Resource lookup and stream reading are
external. There is no process-wide catalog cache in this implementation.

`StringCatalog` retains caller-owned dictionary interfaces and culture references.
Its constructor makes one catalog lookup to verify en-US. Dictionary access cannot
be assigned a universal constant bound because callers can supply implementations.
`Resolve` makes at most one culture-map and one resource-map lookup per culture
ancestor, then an English fallback lookup. If H culture levels are visited, its
wrapper work is O(H + key length); custom dictionary, comparer and culture-parent
costs remain explicit. For ordinary hash dictionaries with ordinary cultures,
expected lookup work includes hashing each culture name and the key at each level;
worst-case bucket collisions also depend on catalog/resource entry counts.

`GetString` adds optional expansion to resolution. `Expand` allocates output and
padding linear in message length R, so time/space are O(R). `Format` delegates
composite formatting to the selected culture before expansion. Its bound includes
format parsing, final output length and every argument's formatting implementation;
arbitrary `IFormattable` callbacks cannot be assigned a fixed generic cost.
The culture getter, pseudo-localization getter and resource dictionary references
are retained values; compiler-generated auto-getters are accounted for separately
from authored callables.

## Capabilities and media contracts

`CapabilityRegistry` uses an ordinal `SortedDictionary`, not a hash map. With N
registered entries and maximum compared identifier length L, registration and
lookup cost O(L log(N + 1)); an insertion retains one tree node and capability
reference. Listing walks N entries and allocates an N-element result; the enumerator
may use O(log N) traversal scratch. Registration is a startup operation and this
class does not provide concurrent mutation synchronization.

`DecodedImage` checks fixed-width dimensions and a memory length, then retains the
supplied memory view without copying pixels: O(1) wrapper time and additional
storage. Pixel bytes remain producer-owned. Compiler-generated property getters
are accounted for separately. Authored primary record constructors for
`ApplicationPreferences`, `OperationCapability` and `VideoFrame` appear in the
inventory: each assigns a fixed number of values/references in O(1) time/space
without traversing the strings, collections or pixel data it retains. Other
compiler-generated record members are not authored method bodies.

`IAudioSource.ReadAsync`, `IVideoSource.ReadAsync` and `IVideoSource.SeekAsync`
declare contracts, not decoder algorithms. Costs depend on the concrete codec,
source I/O, requested buffer/frame, keyframe distance and seek support. The caller
buffer constrains returned PCM samples, and the video contract requests bounded
decoding, but this interface alone proves no implementation's memory bound or
cancellation latency. Such limits must be reviewed in every concrete adapter.
