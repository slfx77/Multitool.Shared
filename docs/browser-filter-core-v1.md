# Portable browser filtering candidate

`BrowserFilterController<TItem>` owns the actual source-to-visible projection for
an existing browser. It keeps one `ReadOnlyObservableCollection<TItem>` for the
view's lifetime. `ReplaceItems` copies the supplied sequence once; items remain
borrowed object references. `SetFilter` changes search text and an optional
adapter predicate together. Game fields and format rules stay in the adapter.

Search uses ordinal case-insensitive substring matching across adapter fields.
Whitespace-only queries admit all items without enumerating fields; otherwise
the query is used literally, including leading and trailing spaces. Null fields
are ignored. A null field sequence is an adapter failure. Search matches are
then tested by the optional predicate. Source order, equal-valued distinct
objects, and repeated source positions are preserved. No sorting, deduplication,
localized identifier comparison or hidden decoder work is introduced.

Enumeration and filter evaluation finish before source, query, predicate or
visible contents are committed. Evaluation failures preserve the prior state.
Publishing compares object references in order, so a no-op result emits no
collection reset. A repeated query still reevaluates current adapter metadata.
Changed results publish complete contents followed by normal count/indexer/reset
notifications. `IsUpdating` remains true through evaluation and notification;
all reentrant mutations, including disposal, are rejected. Observer exceptions
propagate after commitment and can prevent later notifications. There is no
observer rollback or cross-thread synchronization guarantee.

The caller owns source generations and leases, native preview focus, export
checks, layout choice and scrolling. A filter cannot select, check, decode or
dispose an item. Disposal releases borrowed references and callbacks, clears
the visible collection, and makes further mutation fail. It is idempotent after
completion, including when an observer threw during its committed reset.
Read-only properties remain available after disposal. Collection backing capacity
can remain as large as its previous maximum result until the collection itself
is collected; clearing releases item references rather than promising an
immediate process-memory reduction.

This is a Core implementation increment. Native toolbar/gallery integration,
application adoption, grouped audio projection, metadata localization, export
checks and the remaining TB1 acceptance are separate work. It does not change
the native media session, waveform, scene host or any application source owner.

## Source behavior and provenance

The behavior reference is AWT's `TexturesTab.xaml.cs` at application checkpoint
`71bbcd74ea935ef0fdfa7176c8df868a13702ab8`, especially `ApplyFilter` and
`MatchesName`, and its retained `CanvasGalleryItem` metadata. The source file's
exact Git-blob and physical-byte hashes are recorded in the accompanying
callable review. The controller, transactional projection and notification
collection are newly written here; no application method body, game parser,
format rule, resource asset or third-party implementation is copied into Core.
This does not alter the donor's existing MIT terms or make a broader ownership
or relicensing determination. Consumer UI extraction must retain any applicable
donor notices independently.

## Validation and complexity

Twenty-eight authored portable cases cover multi-field/literal search,
whitespace behavior, copied source ownership, duplicate identities, no-op
notifications, hidden external selection, metadata reevaluation, source and
predicate failures, reentrancy, read-only publication and disposal. They also
exercise count/indexer notification failures before the collection reset.
These cases have not been compiled or executed; no GUI acceptance is claimed.

`complexity/browser-filter-core-v1.json` records every new authored callable,
including test helpers, against its source and callable SHA-256. Search costs
include query/field characters, field enumeration and adapter predicates;
notification callbacks and test-framework work are external costs. Retained
source and collection capacity are distinguished from temporary result storage.
The available syntax reader reports its known empty-collection-expression
limitation at five sites. This observation is not compiler verification.
