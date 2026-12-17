# Neversoft retained mesh archives and export lifetime

October 8, 2026. Runtime: NMT `ce7e4e675f0a77d708ec73731a297a0f32360ab4`;
oracle comment correction: `792e9f20b687a8814a965d75457193d54986552b`.
Recorded and working Shared pin: `7229247640ab3084da9874f08333255969938b30`.

## Implementation and consumer integration

The window's mesh catalog now borrows the original Explore archive and retains
every opened nested archive. ZIP and physical PSP CUT admission remain explicit;
DDX/BON exclusions, raw GBC, worldzone routing, ordering and companion rules stay
unchanged. Mesh rows carry their exact source owner. Preview preparation, deferred
capture and animation-panel reads retain leases and drain before releasing inputs.

Models and Levels use Shared `ExclusiveWorkflowOperation` through a thin
application adapter. One complete export action owns the original catalog through
destination picking, processing and reporting. Source replacement cannot release
its input. Shutdown cancels and drains actions before controls retire. Failed final
lease cleanup remains retryable; simultaneous processing and cleanup failures keep
both original exceptions. Panes retry failed scan/preview/animation stages without
repeating successful control teardown.

The maintained GBC Windows route oracle calls the owned scanner with real source
lifetimes. Its source compiles; its pixel comparison was not repeated here.

## Verification

- **64 focused portable cases pass:** 59 archive ownership, source, slicing,
  output planning and filter-policy cases; five production export-owner cases.
  No skips. Cases cover blocked actions, replacement, exclusion, cancellation,
  cleanup retries and original exception identity.
- Full portable build: **1,368 warnings / 0 errors**. Final test-only rebuild:
  **622 / 0**. Full Windows build: **348 / 0**. Existing diagnostic debt remains;
  no final finding in changed files. Introduced CA1859 and two S5034 findings were
  repaired. The oracle's missing-assets attempt and invalid XML local-function
  comment are recorded; corrected oracle build is **0 / 0**.
- Actual GUI: a 334,094-byte ZIP holds two nested PRE packages, each containing
  the same real THPS2X Xbox controller DDM and DDX. Maps-first discovery reports
  two models; Meshes preserves two distinct rows. Both load textured compatibility
  previews. Collapsing the export panel retains the preview. Refresh clears the
  retired preview, republishes both rows, and permits a new preview.
- The export picker disables competing conversion/render controls. Canceling it
  restores controls and retains the preview. **Export confirmation was not
  verified:** the desktop tool rejects the separate `PickerHost.exe` button as a
  non-target window. No converted file was written.
- Normal close exits **0**, stderr is empty, and an exclusive open of the archive
  succeeds afterward. Original fixture hashes are unchanged.

These are application ownership and interaction checks. They do not establish
native archive rendering, animation fidelity, successful GUI export, forced GUI
cleanup recovery, or replacement during a blocked GUI export. Archived DDM still
uses the existing compatibility renderer. Root archive native admission can reuse
existing references; nested native admission additionally needs occurrence-qualified
ancestry. Existing external animation-catalog cleanup retry debt remains separate.

## Evidence and cleanup

Bounded local evidence: [manifest](../../TestOutput/nmt-mesh-archive-lifetime-20261008/manifest.json),
[GUI checks](../../TestOutput/nmt-mesh-archive-lifetime-20261008/gui-checks.json),
[preview](../../TestOutput/nmt-mesh-archive-lifetime-20261008/nested-model-preview.png),
[preview after refresh](../../TestOutput/nmt-mesh-archive-lifetime-20261008/refreshed-model-preview.png),
and [cleanup record](../../TestOutput/nmt-mesh-archive-lifetime-20261008/fixture-cleanup.json).
The directory also holds source/payload hashes, build/test logs, fixture recipe,
original hashes and exit receipt; about 1.8 MB total at recording.

Owned processes are terminal. Automatic approval review rejected the temporary
archive/empty output-folder cleanup command with `blocked by policy`; no specific
reason was supplied. The generated 334 KB archive and empty `converted` directory
remain recorded for cleanup. No original corpus files were removed or changed.
No backup, payload copy, WSL startup or publication occurred. Unrelated application
changes and four staged deletions remain preserved. All six milestones and TB1-TB6
remain in scope; broader adoption, fidelity, quality and release acceptance are open.
