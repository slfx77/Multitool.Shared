# Shared status and NMT parallel Texture export

October 10, 2026. Implementation and consumer compilation are delivered; native
interaction and the full six-milestone program remain open.

NMT `232d2f8f51a78a6b16a01948dbb9c5715bbd4ac2` uses one Shared native status control for its
parallel Texture exports. Shared canonical source is `c50a07ae49db1bf72013570a2b7d015c91efac4a`;
NMT's exact recorded/working pin is `94bf7f9d091a5a65a73afc840687fab842404a27`, parented on
`56ebdd274187933712b13ca517c7c60cf22cd96c`. The Git tree delta contains only
`TypedExportJobPresenter.cs` and `NativeExportJobStatus.cs`, byte-identical to
canonical source. No framework edits were made in a child checkout; no unrelated
renderer, portable processing, package or lock change was adopted.

The existing typed presenter retains its public APIs and owning sequential job.
The extracted control shares native writes, live localization, revision fencing,
and one pending progress slot. It owns no scheduler, decoder, source or task.
Texture retains its original limit of four workers, indexed occurrence results,
partial outputs, independent lease, cancellation and failed-cleanup retry. Source
replacement clears obsolete display without canceling accepted export. Normal
completion restores the original visible 100-percent bar; cancellation/failure
retains the last displayed percentage. Counts describe original input occurrences.

| Check | Result | Boundary |
| --- | --- | --- |
| Canonical Shared WinUI Full | 537 warnings, zero errors; 122.65s; 50 frozen inputs fixed | No affected-file findings; compile only |
| Actual NMT Windows Full | 982 warnings, zero errors; 315.75s; 61 frozen inputs fixed | Zero introduced scoped findings; inherited debt remains |
| Source/pin/payload correspondence | Committed source checked; deployed Shared DLL equals its child producer | Canonical dirty checkout, not clean recursive release validation |
| Native/lifetime review | Existing typed clients, parallel results, per-write guards, terminal barriers and cleanup reviewed | Runtime GUI reentry/language/cancellation still queued |

19 used contracts, ten framework/package inputs and five used resource keys were
checked against the prior pin. No portable tests were repeated: portable sources
and dependencies are unchanged by this UI-only extraction/adoption.

Native acceptance remains queued for sequential default/custom captions and
parallel progress ordering, source replacement, cancellation, errors, reentry,
language, keyboard, resizing and shutdown. This receipt establishes no new GPU,
codec, corpus-fidelity, Linux/macOS, publish, licensing or release qualification.
Inherited staging and root README were preserved. Terminal logs were gzip-verified
before retiring raw copies; no payload copies or backups were created.

The [machine receipt](nmt-texture-export-presentation-20261010.json) records exact
commits, hashes, inherited findings, timings, bounds and evidence retention.
