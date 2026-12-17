# Indexed VID1 playback

October 8, 2026. NMT runtime `86d7a475496d903f068baf3d5ca43d1269080139` retains exact Shared `52c3ca37`.
This is production playback implementation and portable parity evidence. Live GUI
acceptance and the complete migration program remain open.

Production VID1 playback now indexes chunk offsets and bounded header prefixes,
then reads compressed packets on demand through the original codec. Each entry
retains the sprite state preceding its frame, including updates made by partial
headers. Original filename variants, B-frame ordering and safe seek anchors remain.
Poster limits do not restrict playback. The eager compatibility/conversion APIs remain.

Shared's existing file-range stream gives video its own cursor over the same
protected handle used by audio preparation. The existing retirement chain drains
video, audio and then the range/file owner. Packet reads and seek replay honor
cancellation. No Shared runtime or submodule update was required.

Full builds passed: portable **931 warnings/0 errors**, Windows **344/0**.
No introduced warnings remain on changed lines; existing diagnostic debt remains.
The first portable build had951 warnings; style, nullable-flow and test argument/
cancellation findings were corrected before the final builds.

**106 distinct cases passed:**31 new indexed-reader cases,71 existing regression
cases, one real PCM parity case and three explicitly selected seek cases. The
ordinary regression run initially filtered four explicit cases; the separate seek
run executes three of those. The full THAW parser census remains unrun.

The actual1,821,888-byte `atvi.vid` fixture matches every indexed compressed packet
and header against eager parsing, including reverse reads. Selected rendered
frames, forward/backward seeks and every first-track PCM sample match the original
paths. The existing real seek tests also pass beyond saved anchors and at EOF.
Original source hashes and exclusive access after disposal are checked. These
comparisons preserve existing codec behavior; they do not prove new engine fidelity
or live A/V synchronization. A sparse20MiB packet test confirms indexing reads at
most512 bytes of its frame rather than its payload, without applying poster caps.

Retained index memory is O(frame count); transient compressed memory is O(largest
requested packet), alongside existing bounded decoded queues/anchors. Audio still
uses complete PCM scratch and finishes preparation before playback. Whole-input
conversion paths, startup latency, other variants and loaded GUI acceptance remain.
No GUI was launched, corpus/payload copied, WSL started, or backup created.

[Structured receipt](nmt-vid1-indexed-playback-20261008.json) records14 source hashes,
three payload hashes, fixture identity, scoped complexity and exact test boundaries.
[Local logs](../../TestOutput/world-viewer-20261008/) use `vid1-video-stream-*`.
