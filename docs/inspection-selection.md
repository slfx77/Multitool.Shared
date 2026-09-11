# Portable inspection selection

`InspectionSelection` applies provider-ranked targets, cycles through a fresh hit
list and retains bounded back history. It creates no viewer, geometry provider,
clock, event bus or source operation. This initial source checkpoint is awaiting
review and compilation; no test or native execution is claimed.

An `InspectionDomain` is one exact source identity/generation, document or catalog,
provider, target-granularity policy and immutable occurrence mapping. Domain
identity uses the domain object's reference, not equality of its names or fields.
Construct a new domain whenever one of those meanings changes. The provider maps
`InspectionTarget.OccurrenceIndex` to an original node/placement occurrence; two
placements of identical content remain distinct. Default object picking supplies
one target per node placement, while the exact primitive/triangle remains result
metadata. Primitive-granularity selection requires its own mapping/domain.

Source/provider identity objects are borrowed opaque markers. They must not be
active leases or expiring pose buffers. The domain retains references but owns no
resource lifetime and invokes no methods on those objects. The host must call
`Bind(null)` when its source ends; this controller does not observe source
cancellation on the host's behalf. A new domain clears targets and history.
Binding the same exact domain is a true no-op, including query admission.

Camera movement, animation samples, viewport/DPI changes and visibility toggles
belong to the ephemeral query context. Call `InvalidateQueries()` when that
context changes. Selection and history survive, while pending query tokens and
geometric hit evidence expire. A later native bridge must capture an actual
acknowledged camera and matching complete paired sample under its source lifetime.
This portable token neither certifies a native frame nor protects borrowed memory.

```csharp
var selection = new InspectionSelection(historyCapacity: 32, maximumResults: 4096);
selection.Bind(domain);
var query = selection.BeginQuery();
// The provider captures the actual context and returns one owned result per target.
bool accepted = selection.TryApply(query, orderedResults,
    InspectionMissBehavior.RetainSelection, cancellationToken);
```

`BeginQuery` supersedes earlier queries and clears previous hit evidence. A valid
`TryApply` finds the selected target in the fresh provider order and advances to
the next, wrapping at the end; if absent, it chooses first. It does not reorder by
distance or invent an occlusion rule. Two triangles or primitives of one target
must be combined by the provider before publication. Duplicate targets are an
invalid list, even if they have different evidence. Result limits reject rather
than silently truncate a list.

`InspectionResult` owns finite scalar evidence. `CollisionGeometry` can describe
authored Havok or an explicitly qualified visual collision soup; `PosedTriangle`
describes a triangle from complete posed geometry; `Bounds` and `MapMarker`
identify their fallbacks. None claims exact pixel visibility. Optional distance
and position use the provider's document coordinates; clipping, alpha, winding,
original-index bounds and renderer occlusion remain provider responsibilities.
No mutable details object or borrowed vertex view is retained.

The selected target is stable until a selection/domain command changes it.
`CurrentResult` is valid only for its current query context. `Back`, `Select` and
`Clear` invalidate pending queries and hit evidence even when their selection
effect is a no-op. Back restores a target, never old geometric evidence. Selecting
the same exact target suppresses history; changing it pushes the previous target
when history is enabled. Accepted empty lists either retain selection or select
nothing with back history. Explicit `Clear` removes the selection and all history,
as an Escape/reset action, while retaining the bound domain.

Calls are serialized by the owner. A guard rejects every concurrent or reentrant
mutator before its actions, including callbacks from a custom list's Count or
indexer. A callback can catch that rejection and keep returning results, but it
cannot mutate the controller. The list is read with one captured count and one
indexed read per entry, copied and fully validated before publication. It is not
retained or enumerated after publication. No user comparator or observer runs
inside a partially committed transition; UI notifications belong after the call.
Capturing Count once is a deliberate bounded-read boundary. It does not make an
arbitrarily or concurrently mutated provider collection coherent. A provider must
supply its own coherent result view. If the captured count becomes unreadable,
the accessor failure propagates atomically; no partially copied hit is selected.

| Admission outcome | State and query behavior |
| --- | --- |
| Foreign, expired or consumed query | Return false without reading the list, checking its policy, or observing its cancellation token |
| Current canceled query | Throw `OperationCanceledException` before list access or publication; retain target/history and the query for an uncanceled retry |
| Current invalid list/policy or failing accessor | Propagate the failure; retain target/history and the query for corrected results |
| Accepted current list, including empty | Publish one complete transition and consume the query; return true even when target selection is unchanged |
| Null query | Throw `ArgumentNullException` before accessing its list |
| Overlapping/reentrant mutator | Throw `InvalidOperationException` before actions |

For H results, current application copies O(H) references, scans O(H) and validates
unique integer occurrence IDs with a hash set: expected O(H), worst-case O(H²)
hash behavior. Both result storage and the hash set are bounded by the explicit
maximum. History uses an O(K) ring allocated from caller capacity; push and pop
cost O(1), while Clear/domain replacement clears O(K) slots. No provider geometry,
texture sampling, source acquisition or user callback cost is hidden in those
figures. Returned evidence owns only fixed scalar data and identity references.

The source reuses Bethesda's ordered cycling and back-history transitions under
the scoped [MIT notice](../src/Slfx77.Multitool.Core/Inspection/NOTICE.md). Its
collision/terrain/visibility and 2D map policies remain in Bethesda. No app route,
submodule pin, native bridge or inspection-provider implementation changes here.
The later provider/native gates must preserve source generations, exact posed
geometry, visibility distinctions and source-operation retirement.

Focused tests cover provider order/wrap, history eviction, same-numeric identities
in distinct domains, current-query retry after invalid/canceled input, stale lists
that must never be accessed, changed list storage, null results and caught or
uncaught reentry. Changing/shrinking list cases establish bounded reads and atomic
failure, not coherence of arbitrary mutable provider data. These are controller
behaviors, not synthetic renderer parity.
After source review, normal Core tests and source/PDB evidence remain required;
the notice gate must verify both unchanged MIT/notice bytes in ordinary build,
publish and package outputs. No package publication is authorized or implied.
