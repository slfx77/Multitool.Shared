# Storage and backup retention

The owner reported excessive disk consumption on September 13, 2026. Routine
full backup generations are suspended. The prepared v21 generation was not run.
Do not resume the old `refresh-durability-v*.py` sequence after each commit.

Use Git commits and pinned submodule commits for ordinary implementation
checkpoints. Keep the active source checkouts and original staged/untracked
work. Creating another full repository clone, bundle set, published payload copy
or evidence-tree copy is not a routine completion step.

Before retiring existing backup data, identify the exact directories and sizes,
verify which retained copy contains their commits and unique source/index data,
and record that correspondence. A historical receipt may remain after a redundant
copy is retired, but it must identify the retained replacement. Do not delete
private corpora, original application work, or unique recovery snapshots as
generated clutter.

For future milestone recovery checkpoints, retain one verified source-only
recovery generation. Keep its predecessor only while verifying the replacement,
then retire it after checking unique source and ref coverage. This permits at most
two routine generations during replacement; the identified original/recovery
exceptions below remain until their unique contents have a verified home. Ordinary
implementation commits do not trigger that process.

Use incremental storage and exclude corpora, build outputs, dependency caches and
unchanged evidence. Keep compact manifests, source identities and useful results; retain large payloads only for a current
reproduction or an identified comparison that needs the actual bytes. Restore
verification should use temporary owned directories that are removed after
successful verification, rather than permanent copies of every generation.

At the end of each owned run, retire redundant runner scripts and disposable
staging inputs after checking any retained replacement. Reuse current build
directories rather than retaining a separate binary tree for each check. Record
added record bytes and actual removals separately; a small script cleanup is not
evidence that the accumulated storage problem has been resolved. Preserve useful
failure evidence and unique fixtures. Do not retry a policy-rejected removal
through another tool or path.

Completed validation logs may be losslessly compressed in place of their raw
copies. Verify the decoded SHA-256 against the original before removing it, and
retain the original hash, replacement path and sizes in the compact run receipt.
This keeps full diagnostic evidence without accumulating repeated uncompressed
analyzer output. Do not compress or retire logs belonging to a live process.

The owner's October 1 reminder applies to every run, including delegated work.
Reuse an existing output directory and current build trees. Before ending a run,
remove owned disposable inputs and redundant payloads, compact completed logs,
and report actual net storage changes. Do not create a new audit tree, backup,
checkout or payload copy merely to document progress or cleanup.

The October 1 static-armature build and diagnostic logs were compacted with
decoded SHA-256 verification: 148,973 raw bytes were replaced by 8,323 compressed
bytes and a 576-byte receipt, freeing 140,074 logical bytes. The reused
`TestOutput/archive-waveform-20260914/BlenderNativeCandidates02` directory then
contained 415,751 bytes across 61 files. This small cleanup does not establish
that the accumulated storage problem is resolved. The replacement map is
`armature-static-final-log-retention.json` in that directory.

## Measured locations

The October 2 native geometry run retained **31,781 bytes** of compact new
records in its existing output folder. Verified log/runner compression reclaimed
**425,551 bytes**; there are no loose logs/runners or new build trees, backups,
checkouts or payload copies from that run. No new test temporary directories
remained. Exact replacements are in `BlenderNativeCandidates02/native-integration.json`.

A separate removal of two obsolete test `bin` directories in
`.worktrees/media-process-v1` (Core.Tests and Media.Tests, **25,541,063 bytes**)
was rejected before execution by automatic approval review: `blocked by policy`.
Those directories remain, as do the four previously rejected ControlGallery
targets. Do not retry these removals through another route. Exact paths and the
zero-deletion result are appended to
`docs/validation/obsolete-gallery-output-cleanup-20261001.json`.


The October 2 cleanup replaced 884 completed build/test logs with lossless gzip
copies, checking every decoded SHA-256 before removing its original. Terminal
run receipts remain alongside their logs. The replacement manifest is
`TestOutput/archive-waveform-20260914/completed-log-retention-20261002.jsonl`:
66,480,195 raw bytes became 4,029,769 compressed bytes plus a 356,223-byte manifest.

Six obsolete ignored Core/Media build directories in the clean, merged
`.worktrees/browser-modes-v1` checkout were also removed: 12,175,305 bytes.
Its source commit `8a1b6087` remains in canonical main, its source checkout is
unchanged, and the 1,505-byte removal receipt is
`TestOutput/archive-waveform-20260914/obsolete-browser-build-retention-20261002.json`.
Together these operations reclaimed **74,268,003 logical bytes (70.83 MiB)**,
after their receipts. This is not a machine-wide disk-space recovery claim.
Current build trees, private fixtures, failure dumps and unrelated work were
retained. Previously rejected cleanup targets were not retried.

The initial September 13 metadata inventory, before duplicate cleanup, found
these separate locations. Windows values are logical file lengths; the Linux cache uses allocated bytes from
`du -x -B1`. Values are GiB (2^30 bytes), not decimal GB.

| Location | GiB | Current handling |
| --- | ---: | --- |
| `D:/MultitoolBackup/20260911` | 41.89 | Preserve original snapshots and unique recovery metadata |
| `D:/MultitoolBackup/20260912` | 7.76 | Verify redundant generations against retained bundles and evidence |
| Shared `TestOutput` | 19.96 | Separate generated payloads from source snapshots and receipts |
| Shared worktrees and `C:/dev/Multitool-validation` | 3.62 | Preserve active checkouts and staged/source changes |
| Other measured application outputs, BMT worktrees and history backup | 18.65 | Includes fixture preparation and research data; no blanket deletion |
| Linux `~/.cache/multitool-modernization-20260909` | 58.87 | Audit repeated validation outputs and source copies |

The Ubuntu virtual disk file is about 100 GiB. It contains the Linux cache and
other data; do not add that file's size to the cache as separate disk consumption.
No historical free-space baseline is available here to attribute the reported
400 GB change. The drive and comparison date have been requested from the owner.

Within the Linux cache, 45 separate NuGet directories consume 41.85 GiB.
`tools/validation/linux-acceptance.sh` now directs source-only restores to one
program cache at `$cache_root/nuget-source`. Committed locks and source checks
are unchanged. Historical package-mode runs retain isolation because local Shared
package payloads and deliberate empty-cache consumer checks must not reuse an
earlier payload with the same package identity. This edit does not remove any
existing cache or compact the WSL virtual disk.

The v20 bundle and evidence hashes were rechecked successfully. However, three
older Bethesda bundle-head objects are absent from its verified mirror:
`36eef7db6207c8a3ecfc09f5212539a1aa800884`,
`8ddb4cd965060506623b23ad016afb053cfe8954`, and
`f76a3e07a51df772c756ac00bc78b687acb85c84`.
Keep their older bundles. A successful v20 verification does not establish
coverage of every older ref or authorize discarding those generations.

The initial duplicate-removal review stopped on a verification-mirror
ref mismatch. That first review produced no valid deletion manifest and deleted nothing.
The retained incomplete review records that historical result explicitly. Bash syntax
validation passed for the cache-path change; no SDK restore was run for it.

The current metadata-only inventory is under
`TestOutput/disk-usage-20260913`. It reports logical file lengths separately from
drive free-space measurements. Its measured totals do not establish when the
space was consumed. A completed cleanup receipt is required for any recovered-space claim; the
inventory alone does not establish one.


## Completed duplicate cleanup

The September 13 local-time cleanup completed successfully. Both deletion passes
rehash their exact targets and retained replacements, refuse redirected paths,
and record individual outcomes. No source backup generation or payload copy was
created.

| Location and targets | Removed data | Retained data |
| --- | ---: | --- |
| D: backup generations v4–v18: 105 verification mirrors and 15 repeated evidence directories | 3,699,452,357 logical bytes (3.445 GiB); observed drive free space increased by 3,720,966,144 bytes (3.465 GiB) | Every standalone bundle and generation receipt/log; all of 20260911, v19 and v20; identical evidence in v20 |
| Ubuntu task-local NuGet caches: 1,496 duplicate package/version directories in 104 groups | 41,681,550,499 logical bytes; 42,006,216,704 allocated bytes (39.121 GiB) | 164 distinct complete package trees, including metadata and historical same-version Shared variants; source checkouts and all unlisted cache paths |

The mirror comparison was corrected to distinguish ordinary Git refs from
`worktrees/*/HEAD` pseudo-refs. Exact pack/bundle equality, original receipt hashes
and complete evidence correspondence passed. Older BMT bundles continue to retain
the three objects missing from v20. The deleted paths were checked absent and all
retained replacements present after execution.

The package pass hashed each candidate immediately before deletion and one retained
copy per group. A held directory descriptor and complete metadata fingerprints
protected the retained identity between checks. Symlinks, hardlinks and active or
uninspectable cache users were refused. The first normal-user request stopped at
process inspection without deleting anything; the unchanged helper then ran as
Ubuntu root so it could inspect root-owned system processes. It did not stop any
process. Six tiny synthetic helper checks and independent source review preceded
the production pass. An append-only journal records started/completed/failed
removals; the final summary is written once.

Execution records under Shared main's `TestOutput/disk-usage-20260913`:

- `backup-cleanup-review-v2.json`: SHA-256
  `12e724166aaacb56f242c4e8cfc84902d2d7bcf48ef296335ecee6db9f266dbb`.
- `backup-cleanup-execution-v1.json`: SHA-256
  `f515d142478e7608d90269e1bde27782e03ea9c94dd29ba9efe5929679f76209`.
- `linux-task-nuget-duplicates-v1.json`: SHA-256
  `61ad47d52404af035d4a3857415e462d97060fcbfa56c97772c55ca21911aa34`.
- `linux-task-nuget-cleanup-execution-v1.json`: SHA-256
  `acdc23be6aa498c89c60ae86d32476677c9338ed12e7b70adc93e0d1994cd805`.
- `linux-task-nuget-cleanup-execution-v1.jsonl`: SHA-256
  `82a17f56a84edbe48a12543d9bf6c95088c0884f8e392d6d8fcb3fd95aeb1615`.

A 35,996-byte retirement correspondence record also lives beside the retained
backup at `D:/MultitoolBackup/20260912/completion-candidates-v20-221939-428438/retired-copies-20260913.json`
(SHA-256 `fb3a35db30e2d11c35fb184f5388c2adaba5dd7ee7a54ac2566de751b8128ace`).
It maps retired paths to retained replacements without altering original receipts.

Ubuntu's `ext4.vhdx` still measures 107,367,890,944 bytes on C: and is not sparse.
The Linux cleanup makes guest filesystem space reusable; it does not establish
Windows host-space recovery. The current Windows session is not elevated, and no
WSL shutdown, VHD compaction, sparse-mode change, global NuGet cleanup or unrelated
process termination was performed. Windows compaction remains a separate step
requiring administrator access and interruption of Ubuntu. The full reported
400 GB change remains unattributed without the drive and comparison baseline.
