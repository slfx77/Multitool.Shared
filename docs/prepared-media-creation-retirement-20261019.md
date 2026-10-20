# Failed prepared-media storage ownership

This is a **source candidate**. It has not been built or executed, and no consumer
or native acceptance is claimed.

`PreparedMediaFile` now uses the existing staged exporter for bytes, borrowed
streams and generated payloads. It keeps the same suffix, exact-length checks,
bounded writes, borrowed-source policy and successful file/lease lifetime. The
two private output-writing paths have been removed.

The staged exporter closes its exact output before validation and publication.
A failed close retains that handle ahead of its exact temporary file. If deletion
fails, the existing two-cause aggregate remains, with an explicit retry owner.
An original write or cancellation exception remains primary when close also
fails; the close error is attached separately. Cleanup never guesses filenames,
deletes recursively or retries a failed close during propagation.

Preparation retains pending staged output before its private storage. Storage
owns the final file only after staging successfully publishes it. A failed empty
directory deletion now attaches `CleanupFailureDataKey` and `RetirementDataKey`
to the original exception instead of replacing it with a cleanup aggregate. This
is a deliberate error-reporting repair. An unexpected child is preserved and
continues to block cleanup until its actual owner removes it.

Nested producer failures retain their already owned inputs, including markers
inside aggregates. The existing `MediaInputRetirement` traversal supplies an
internal uncached projection while an outer operation is still publishing its
markers. Public completed-failure lookup still caches one retry owner. Original
export's EOF translation forwards output markers and preserves output-close EOF
identity, as it already does for input-close EOF.

Callers use `PreparedMediaFile.GetInputRetirement` after the failure is complete,
retain the result before their original source lease and explicitly retry after
work drains. Merely adding this contract does not complete application adoption.

The focused pending Core cohort comprises 144 literal cases across 100 methods:

- All existing Original-export cases plus two new EOF/output-owner cases.
- The three staged-export classes, including eight new output-close, deletion,
  ordering, cancellation and nested-owner cases.
- Prepared file, producer and lease cases, including five new storage-failure
  cases with real files and unexpected children.
- The 20 retained-disposal cases and six failure-projection cases.

These counts describe authored tests, **not results**. Relevant builds, test
execution, source/payload correspondence and AWE adoption remain pending the
coordinated build window. NMT's separate Windows-only map candidate is unaffected
by this source change until its pinned Shared dependency is deliberately updated.

Source-hashed analytical reviews are in
[the preparation record](complexity/prepared-media-creation-retirement-20261019.json),
[the prepared-storage test record](complexity/prepared-media-creation-retirement-tests-20261019.json)
and [the staging record](complexity/staged-output-retirement-20261019.json).
