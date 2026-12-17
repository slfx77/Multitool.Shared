# Portable table ordering and observation repairs

This source candidate builds on Shared `f280ba08e1eab8fa01a354ca34b611248216061d`.
It repairs the three confirmed limitations recorded by the original table
extraction. Earlier receipts, tests and native/application facades are unchanged.
The repairs and ten new portable cases are authored and **UNRUN**; this is not
compiler, test, native or consumer acceptance.

Subscription differences now explicitly use reference equality, matching the
sets that own them. Distinct notifying rows that compare equal by value each
remain subscribed. Replacing one such row retires the old object and observes
the new one; notifications from the removed object no longer request work.
The same source objects, grouping and selected-object Move algorithm are retained.
Public `IList.Contains`/`IndexOf` retain their existing value-equality behavior;
these repairs do not promise identity semantics for every collection API.

`TablePropertyValue` now shares one segment-normalization helper between reflected
lookup and sort notification matching. A path such as ` Child . . Name ` responds
to an ordinary `PropertyChanged("Child")` just as `Child.Name` does. Missing
properties, null intermediates and getter exceptions retain their existing
behavior. Only the source rows are observed: a nested object's independent event
does not refresh the table unless its parent emits the root or all-properties
notification. No recursive observer network is introduced.

Display strings are classified independently of their comparison partner.
Ascending order is **ordinary text, byte sizes, display durations**, with nulls
before all three. Ordinary text still uses the unchanged natural comparer;
recognized sizes and durations compare their existing parsed quantities. Equal
quantities remain ties resolved by original source position, including descending
sort. Empty, unknown and malformed captions belong to text, so they consistently
precede recognized quantities in ascending order. Descending reverses class order.

This deliberately changes mixed/unknown GUI column order. The old pair-dependent
policy could form cycles such as `900 B < 1 KB < 2 x < 900 B` or
`59:00 < 1:00:00 < 2:xx < 59:00`. The new policy has no pair-dependent choice of
parser. Homogeneous valid size/duration columns and their stable ties retain the
prior behavior. Existing parsers are unchanged, including their permissive size
forms, invariant/current-culture fallback and supported units. Classification is
deterministic for a fixed parsing culture; it does not mutate process culture.

This ordering guarantee concerns display-string domains. Arbitrary custom
`IComparable`, enum conversion, `ToString` and reflected getters remain external
contracts and may throw or violate comparison requirements. `NaturalStringComparer`,
CLI APIs, native table code and application commands are unchanged.

The new cases exercise both former cyclic triples across all six input permutations
and both sort directions, mixed classes with source-stable quantity ties, malformed
captions, three equivalent normalized paths, unrelated/nested events and exact
subscription ownership for equal objects. They use the actual portable projection;
no replacement comparer or sorting algorithm is embedded in the tests. Existing
homogeneous/grouping/Move tests remain unchanged and also need execution at this pin.

Source hashes, explicit callable costs, before/after correspondence and syntax
observations are recorded in [the manifest](table-ordering-fixes-v1.json) and
[callable review](complexity/table-ordering-fixes-v1.json). No SDK, native application
or authored test runner was launched; memory remains below the coordinator's 4 GiB
build threshold. Native sort/filter/check behavior and consumer adoption remain
separate gates. This recorded ordering increment did not change licensing. The
subsequent owner-authorized review applies 0BSD to the seven owned Core
table/comparer adaptations listed in the
[Presentation notice](../src/Slfx77.Multitool.Core/Presentation/NOTICE.md).
The [WinUI table scope](../src/Slfx77.Multitool.WinUI/Tables/NOTICE.md) retains MIT
terms, and historical source and distribution manifests remain unchanged.
