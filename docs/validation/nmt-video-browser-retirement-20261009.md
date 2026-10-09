# NMT native Video browser retirement — October 9, 2026

Runtime **1c679fce0aa13905fd915269f7fb0c8927de29d2**; recorded/working Shared
**a99845df58ab584a684d77e8f060c25d82e81644** remains unchanged.
The [machine receipt](nmt-video-browser-retirement-20261009.json) is the root-verified
record of committed source, payloads, commands, earlier failures and storage.

Video source leases transfer to the existing Shared thumbnail loader. Dependent
cleanup failure retains the source; retries retain unfinished owners and reuse
successful retirement. Replacement reserves its generation before cleanup callbacks,
so reentrant clearing prevents stale publication. The outer tab retains its native
player until preview retirement succeeds. The scoped WinUI source review found no
remaining actionable defect under the owning-UI-thread contract.

**26 native observations pass**, exercising the actual production presentation:
source ownership through worker drainage, overlapping clear/shutdown, failed-owner
retry without repeating successful release, canceled thumbnail suppression and
reentrant replacement. The maintained native probe exits **0**, with empty stderr.
This does not inject faults into the outer Video tab or qualify codecs/playback.

**Three actual GUI checks pass** on the original THAW GameCube `atvi.vid`:
one filtered thumbnail and native preview; source replacement removes the old row,
clears preview and releases the original input. Its **1,821,888 bytes** remain
unchanged and exclusively readable after normal close. Original List/search and
workflow preferences were restored; exit **0**, empty stderr, no forced termination.
Root viewed the actual capture below, including the framed video and live timeline.

![Actual original VID1 thumbnail and native preview](../../../NeversoftMultitool/TestOutput/video-browser-retirement-20261009/video-gui-preview.png)

Final combined Windows **Full: 35 warnings / 0 errors, 177.193 s**; final probe-only
Full **35/0, 43.998 s**, with `BuildProjectReferences=false`. Production compiled
with Full during windows-2. Seven new/rewritten brace sites were repaired;
**27 inherited production findings remain**, alongside dependency debt. Incremental
counts do not clear that debt. The probe has no introduced scoped findings;
24 existing lockfiles stayed unchanged. No new portable validation is claimed.

Earlier MSB4057 reference selection, rejected restore-option forwarding, probe
CS9174/helper findings and native bootstrap failure remain recorded. Generated XAML
metadata repaired probe startup; the final native run above passed. These failures
are not erased or counted as successful validation.

Seven terminal logs were losslessly compressed: **806,095 → 33,590 bytes** gzip.
Evidence before the receipt draft occupies **441,567 bytes (~0.42 MiB)**; owned
compiler pipes are absent. The main application payload remains available, and
there were no corpus or manual payload copies.

**Cleanup remains incomplete:** fresh probe SDK `bin`/`obj` output totals
**315,924,459 bytes**. Automatic approval review rejected both recursive cleanup and
individually verified removal with only “blocked by policy.” No removal command
ran, no bytes were freed, and no bypass was attempted.

Outer-tab forced-failure injection, complete live codec/A/V parity, malformed and
other-revision corpus coverage, other pane/navigation work, clean recursive builds,
platform/publish/release qualification and the full migration program remain open.
The existing dirty checkout and four staged deletions remain outside this checkpoint.
