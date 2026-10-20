# NMT prepared-playback retirement adoption and qualification

NMT runtime `785fd9c832103b7df19d64f5410dba1efc29e460`, with exact Shared
`15d3458e67a4feb407f10175684ff40049069606`, passes its focused qualification.
The current application checkpoint `e9a023cfe93cdc7ab8bf26a4532ca68caf5de9ac`
records that evidence and a separate test-only diagnostic correction. Its runtime
and pin are unchanged; its corrected tests remain unbuilt and unexecuted.
Milestones 2, 3 and 6 advance; all six milestones and TB1-TB6 remain in scope.

| Gate | Qualified runtime and original test source |
| --- | --- |
| Full portable Release build | 1,484 warnings, 0 errors; 5 minutes 19.41 seconds |
| Focused cases | 112 passed, 0 failed, 0 skipped, across 66 methods |
| Full Windows x64 build | 1,037 warnings, 0 errors; 5 minutes 51.39 seconds |
| Actual source correspondence | 13 PE/PDB pairs, 28 unique body documents, 66 occurrences |
| Executed payloads and lifetime | Ten DLL/PDB identities match; runner exited 0, process absent and lease released |

The [NMT qualification receipt](../../NeversoftMultitool/docs/validation/prepared-playback-storage-retirement-r2-20261019.json)
binds these results to the original `fc805d77` source seal. The first runner
rejected obsolete reporter switches before executing any tests. That failure is
retained; a separate report-only adapter then ran against unchanged source and
payloads. No application build was repeated for the reporter correction.

Ordinary audio, VAG and XA now keep failed prepared storage ahead of borrowed
input retirement. Source-error normalization preserves process and storage
owners through aggregate failures. Process retirement remains first; input
cursors, snapshots and the encompassing source remain held until prerequisites
finish. Existing Shared ownership and NMT adapters are reused; no decoder,
playback clock or payload-buffering service is added.

The compatibility checkpoint was created in canonical Shared from NMT's previous
`0a2093e6` pin using seventeen exact `a4f4a914` Git blobs. No framework source was
authored inside the consumer submodule. NMT additionally needs the existing
`OriginalExportTestStream.cs` fixture, absent from the earlier AWE sixteen-file
list. Named staging and its dependencies remain unchanged.

Seven appended methods provide fourteen new literal cases. The four directly
affected classes contain 41 methods / 63 cases; input admission, observed reads
and named archive-video staging complete the 112-case cohort. The fixture
observes actual nonrecursive cleanup failure of returned Shared storage, then
attaches that exact owner to controlled source failures. This proves the adapter
marker contract, not failed creation inside Shared; independent Core creation
tests retain their own evidence.

Seven new test findings remain open in the qualified build: five S5034 and two
S8969. The current test-only correction consumes one fresh retirement ValueTask
per explicit attempt and removes redundant null-forgiving operators. Assertions,
retry order, counters and case inventory are unchanged. A later coordinated
test-project-only build and the same 112 cases must qualify those test bytes,
protecting the qualified runtime and Windows payloads. No application or Windows
rebuild is planned solely for this correction.

README, all 25 locks, four inherited staged SampleGenerator deletions and
unrelated work remain preserved. The [initial source receipt](validation/nmt-prepared-playback-retirement-source-20261019.json)
is historical; the [current NMT component note](../../NeversoftMultitool/docs/prepared-playback-storage-retirement-20261019.md)
separates qualified runtime, pending test cleanup and remaining acceptance.

Native playback, replacement/cancellation/shutdown, real codecs, allocation
benchmarks, full analyzer remediation and platform/publish readiness remain open.
Earlier R2 Windows evidence at `dfbf7628` / `0a2093e6` remains attached to its
actual source. No milestone or complete application acceptance is claimed.
