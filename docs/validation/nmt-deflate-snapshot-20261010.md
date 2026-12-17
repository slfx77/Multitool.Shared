# NMT bounded ZIP/DTRZ archive reads

October 10, 2026. Source `9cf15d993c2380ec246c85557f959c50abb37543`; exact clean Shared
`94bf7f9d091a5a65a73afc840687fab842404a27` is unchanged. File-backed compressed ZIP/DTRZ and
buffer-backed compressed DTRZ use Shared's existing seekable snapshot, avoiding
stored and decoded entry-sized arrays. A direct synthetic buffered ZIP route is
also checked; production archive nesting policy is unchanged.

One application exact-size codec adapter serves original PKR zlib and ZIP/DTRZ
Deflate. Complete decoding, an excess-byte probe and opaque stored-padding drain
precede cursor admission. Original short/long diagnostics, size/range checks,
duplicate occurrence identity, raw streams, public ReadEntry and companion rules
remain. Inputs and source leases remain borrowed; admitted cursors independently
own only decoded delete-on-close storage and survive archive retirement.

Preparation takes O(stored + decoded) time with fixed codec/hash state and bounded
64 KiB copy/drain buffers. Disk is O(decoded) per retained cursor. Parent/index
arrays, compressed PRE/LZSS and QB parser graphs/payloads remain buffered. This is
not a global bounded-memory or complete migration claim. Temporary I/O can fail;
cancellation and combined corrupted/truncated/mutated-input fault ordering can
differ from the old array path. No partial cursor is admitted. Original PKR cleanup
failure metadata remains; ZIP/DTRZ retains original opening errors similarly.

Initial Full portable build passed with 933 warnings/zero errors in 328.26s;
four new test diagnostics were repaired in the two new test files. Final Full
tests-only compilation passed with 620 warnings/zero errors in
141.61s, reusing unchanged production assemblies from that portable
gate. The first focused run passed 81/82; the empty fixture contained no final
DEFLATE block, so appended padding was interpreted as compressed data. Correcting
that fixture and checking it against the original decoder left production source
unchanged. A frozen-input path-separator guard also rejected one launcher before
compilation; it is not source validation.

Windows Full consumer build passed with 338 warnings/zero errors in
391.74s. 82 focused tests passed, zero failures/skips: two new
Deflate classes and four unchanged archive/PKR/decoder classes. All
116 recorded inputs remained fixed. No changed-file findings;
inherited repository diagnostic debt remains. Source, pin and actual assembly
hashes are recorded in the [machine receipt](nmt-deflate-snapshot-20261010.json).

Actual temporary-path deletion under forced storage faults, independent cleanup
failure injection, peak allocation/disk measurements, larger real archives and
native source-replacement/export lifecycle remain open. GUI, fidelity, platform,
quality, licensing and release acceptance are separate. No GUI/WSL, new backups,
payload copies or publication occurred. Retained logs are compressed, with raw
logs retired after byte verification.
