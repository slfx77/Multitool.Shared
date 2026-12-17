# Persistent thumbnail cache process acceptance

The worker invokes the real `ThumbnailDiskCache` through a bounded JSON-line
session protocol. It retains one cache instance across commands so a foreign
mutation must invalidate an already populated local catalog. This is an
**unbuilt and unexecuted source candidate**. Python oracle tests and C# syntax
parsing do not establish cache or operating-system lease acceptance.

Build the worker through the shared coordinator after its memory and build-slot
admission gates permit SDK work. Its first restore must generate the real
`packages.lock.json`; do not synthesize that file from another project. From the
candidate checkout:

```powershell
pwsh -NoProfile -File tools/scripts/build.ps1 -Action restore -Project tools/validation/thumbnail-cache-worker/ThumbnailCacheWorker.csproj
pwsh -NoProfile -File tools/scripts/build.ps1 -Action build -Project tools/validation/thumbnail-cache-worker/ThumbnailCacheWorker.csproj -Configuration Release
python tools/validation/run-thumbnail-cache-process-probes.py --worker tools/validation/thumbnail-cache-worker/bin/Release/net10.0/ThumbnailCacheWorker.dll --output TestOutput/thumbnail-cache-process-full-NEW --profile full
```

Use a fresh output directory for each run. `--build-receipt <path>` retains a
coordinated build/source receipt alongside the execution artifacts. Loaded worker
and Core hashes must match the files hashed before launch; the apphost, dependency
manifest and runtime configuration are also hashed and checked again at the end.
Those checks establish which binaries ran and whether they changed. Their
correspondence to source remains the responsibility of the coordinated build
receipt, which must be reviewed separately.

The full run requires 1 GiB of free artifact disk space. It keeps its caches and
logs. The default-budget case writes 128 independently identified 1024×1024 RGBA
images through two processes, four images per writer per shard. Under the real
512 MiB/16,384-entry defaults, each shard can retain seven complete images and
refuses the eighth (a full cache stops saving; nothing is evicted). The oracle
therefore requires exactly 112 surviving images, 112 stores and 16 refusals across
the writers, and validates their logical file bytes against the byte budget. Fixed shard allocation deliberately
leaves unused capacity; this is not a claim of 512 MiB physical disk allocation
or measured process-memory usage. The smaller entry-quota and byte-quota cases
separately force the respective limits. `--profile quick` omits only the large
default-budget case and cannot complete that acceptance requirement.

The scenarios require:

- Two writers to acknowledge readiness at a shared barrier before release, with
  overlapping active workload intervals. Smaller cases also have a concurrent
  reader that must observe valid hits. A fresh final reader must report exactly
  the source identities found by the independent file audit; all misses cannot
  pass as successful persistence.
- A long-lived process to recover its catalog after a foreign write and clear.
  Ten subsequent local reads must add no recovery scans. A foreign write into the
  full shard is refused and both earlier entries stay readable (eviction would
  have removed one). A foreign clear canceled after one removal in shard 0 then
  leaves two files; the long-lived reader's own usage (count and bytes) equals
  them, and it hits one of the shard-0 pair and the shard-1 entry the clear
  never reached.
- Another process to lower the limit, canceled after one removal: the long-lived
  reader adopts the new record on its next read of the shard the change never
  reached, trims it from its current catalog without a rescan and serves only the
  newer entry. Off is then recorded and its removal canceled: the reader serves
  nothing and its store is refused as Off, and no cache file (hash and time) or
  new shard directory changes. Leaving Off starts empty, and the reader stores
  again at the restored limit.
- An explicitly held OS shard lease before a waiter is started. The harness kills
  only its retained holder process. Dirty state, a partial state replacement and a
  pending image are injected under that lease; after owner exit the real cache
  must recover them and retain a valid prior image. This is controlled interrupted
  state injection, not a claim that the harness killed `TryStore` at a particular
  production instruction.
- A blocked request to honor cancellation before the two-second storage timeout,
  without mutating committed state or image bytes. The held `.lease` itself is
  not read while `FileShare.None` is active.
- Requested checksum, embedded-identity and oversized-dimension corruption to
  produce exact misses and remove the invalid entries, followed by valid repair.
- Every surviving image's header, dimensions, identity, payload checksum and
  source-specific pixel pattern to match. State must be clean, temporary files
  absent, logical bytes bounded, and every shard within its entry/byte share.

Worker sessions last at most 90 seconds and accept at most 64 commands. A request
has bounded image dimensions, keys, rounds and delays. Harness event waits last at
most 45 seconds; owned process reaping and stream draining have shorter limits.
Both output streams are drained and bounded. `acceptance.json` records a passed or
failed outcome, exact worker logs, owned PIDs and exit codes, artifact hashes,
scenario evidence and failure details. Failure cleanup addresses retained child
handles only; it never enumerates or terminates foreign processes.

For a storage failure that the production cache reports only through `LastError`,
set `MULTITOOL_THUMBNAIL_PROBE_EXCEPTION_TRACE=1` in the harness process before
launch. Workers then retain at most sixteen storage exception stacks on their
already bounded stderr streams. Windows sharing violations are excluded, including
a terminal lease timeout. Reporting is best effort; a full trace quota or failed
diagnostic sink can omit later detail. The ordinary worker result still determines
success or failure. The trace changes neither cache behavior nor acceptance
requirements; it is disabled by default and is a validation-worker feature only.

The support tests distinguish oracle and supervisor validation:

```powershell
python -m unittest discover -s tools/validation -p test_thumbnail_cache_probe.py
```

`AuditTests` and `ReceiptTests` do not start workers. `SupervisionTests` start tiny
owned Python children to check bounded timeout, abnormal exits, errors after the
final response and cleanup when a pipe reader cannot start. They do not simulate
the cache. All real worker scenarios must still execute on
Windows and Linux against the corresponding published/built binaries. Disk
exhaustion, hostile-directory races and an arbitrary instruction-level crash
during a production write are not covered by these scenarios.
