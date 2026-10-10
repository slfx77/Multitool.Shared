# Neversoft VID source metadata — October 9, 2026

Runtime `03d1f9c0e8e9ff6925e91949e8c1366c4ec62ef0`; unchanged Shared `56ebdd274187933712b13ca517c7c60cf22cd96c`.

**Current VID metadata checkpoint (October 9):** NMT **03d1f9c0**
is committed; exact clean recorded/working Shared **56ebdd27** is unchanged.
The existing background metadata worker probes VID tracks through owned source
cursors and the existing scanner. Seekable scans skip compressed audio bodies;
forward input uses the existing bounded disk snapshot. Byte/source paths share
the longest-positive-duration rule, including unknown/malformed results.
Original errors, cancellation and caller leases remain; no new VID child list.
Full portable **931/0** and Windows
**338/0**, **43 focused passes (13 new cases)**;
6 explicit corpus tests not run. Four sources/29 locks stayed fixed;
committed-source/payload correspondence is recorded, with no scoped diagnostics.
Synthetic metadata checks do not qualify codec fidelity or interactive behavior.
Next: adopt Shared's native map presentation for NMT's GBA/GBC Levels.
Full M1-M6/TB1-TB6 and platform/quality/release acceptance remain open.


| Area | Implementation | Consumer integration | Acceptance |
| --- | --- | --- | --- |
| Duration | Existing stream scanner, common duration projection | Background GUI metadata worker uses source cursor | Byte parity, three tracks, longest/unknown/malformed cases pass |
| Ownership | Existing borrowed range / seekable snapshot | One opened cursor, caller retains source lease | Positioned/fragmented/forward input, original failure and cancellation cases pass |
| Playback and codec fidelity | Existing implementation unchanged | No new child list/player/export behavior | GUI and optional original-corpus checks remain open |

Seekable tests reject compressed-payload reads. Forward-only preparation reads remaining
input through the existing 64 KiB snapshot buffer; disk usage remains proportional to
input length. Provider OpenRead fallbacks may still buffer internally. Existing scanner
metadata allocations are unchanged. Numeric-overflow malformed parity was repaired
before the final builds; source I/O and cleanup exception identities are preserved.

Both Full builds use the maintained coordinator, MaxNodes=1, normal memory admission,
ShutdownAfter and --no-restore. The four source inputs and 29 locks stayed fixed;
normalized Git blobs and actual built payloads are recorded. Existing warning debt and
inherited dirty source remain. Four unrelated staged deletions are preserved.
Completed logs and the published claim draft were verified/retired, freeing
1,757,319 bytes. No GUI, WSL, backups, payload copies, peer changes or publication.

[Machine receipt](nmt-vid-metadata-20261009.json).
