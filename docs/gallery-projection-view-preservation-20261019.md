# Gallery projection view preservation — partial qualification

The Shared runtime candidate preserves view position and selection through a
same-view recipe/projection replacement in the synthetic native gallery. All
**12 new assertions pass**, but the complete R2 probe is **70/71**: the existing
`disposed-gallery-returns-keyboard-table-copy` assertion still reports
`reached=True; menus=0`. The run is **not accepted**. Provisional AWE adoption is
for actual-consumer testing; it does not close this failure.

The Full Release Windows ControlGallery build completed with **937 warnings,
zero errors, in 3m40.85s**, using isolated compilation, one node, locked inputs and
no restore. Existing warning debt remains. Passive source binding matched two
authored documents to the actual ControlGallery and WinUI DLL/PDB pairs:

| Document | Source SHA-256 |
|---|---|
| `ThumbnailGallery.xaml.cs` | `5577920548f66436f1fc6813aded9803e37fe469adff656831f688703803d9ad` |
| `GalleryContextProbeWindow.cs` | `d785c5527f5538eb82cb6b9b1d1d917e7f9d061878817ade9bbb2b8188141257` |

The R2 freeze identifies HEAD `f3cbf7cd` plus the exact candidate source/index and
M6 hashes; HEAD alone does not represent all R2 candidate edits. Correspondence
receipt SHA-256 is `1452f361d7df069bf4224486dd0b7505e608a9e688e77c03c5bf94eee12e376e`.
The [validation receipt](validation/gallery-projection-view-preservation-20261019.json)
contains both exact assembly/PDB pairs and all evidence hashes.

The 12 passing checks cover List and Thumbnail offsets, replacement selection,
the other mode's saved position, publication failure, and rejection of stale
positions after mode/filter/explicit/source resets or structural insertion. They
retain the same one-pixel predicates and full 71-check cohort. The owned process
(PID 39712) exited normally with code 0, was absent afterward and released its
coordinator lease; this is separate from successful context handling or resource
disposal. The probe used no physical input and stayed within its 180-second bound.

The first run remains immutable: **68/71**, three failures, with its source/M6
bytes retained by checkpoint `f3cbf7cd`. R2 changes only the probe fixture and M6;
the runtime source hash above is identical in both builds. The first bottom
assertion remains. Later restoration checks now establish a reachable 900-pixel
baseline because the original 9535-pixel offset exceeded the later native maximum
of 9211 pixels. The fixture also reinstates the caller-owned native table template
after disposal clears the gallery-owned template, then reacquires the container.
The unchanged keyboard Copy assertion still fails. The wrapper now retains the
actual terminal count before rejecting failed records; the original null-count
result is preserved, and its actual JSONL terminal reports 71 checks/three failures.

Remaining scope is explicit:

- The disposal keyboard Copy failure remains open; all-pass synthetic acceptance
  has not passed.
- Real pointer/keyboard gestures and the physical disposal Copy path were not run.
- The recycling check observes one loaded, associated, unselected/unpinned
  `Asset 000` row outside the active panel. Its passing scoped predicate does not
  establish retention cause, repeated-cycle bounds or complete resource retirement.
- AWE has not adopted this runtime. Its prior actual eleven-check batch remains
  **one pass, one failure and nine unreached**, including the residual native
  scroll movement from 100% to 91.94630872483222%; see the
  [separate consumer evidence](browser-filter-awe-adoption-20261019.md).
- No Linux/macOS, clean recursive consumer publish, full application,
  rendering/animation/export, repository-wide quality, licensing or release
  acceptance follows from this Windows synthetic run.

[Actual R2 probe](../TestOutput/gallery-projection-view-20261019/qualification-r2/probe-01/probe.jsonl),
[unaccepted result](../TestOutput/gallery-projection-view-20261019/qualification-r2/probe-01/result.json),
[Windows build](../TestOutput/gallery-projection-view-20261019/qualification-r2/windows-build.log.json),
and [source correspondence](../TestOutput/gallery-projection-view-20261019/qualification-r2/source-correspondence.json)
remain the recorded evidence. The [initial failed result](../TestOutput/gallery-projection-view-20261019/probe-01/result.json)
and its actual JSONL are retained unchanged.
