# AWT source loading and native model verification

AWT `a58997cfa5cb292c6b7c0a1561d8124bdad99a2c`, using Shared
`38179c81a1430c5d2593fde9df5ab44a1b123e72`, passes the native opaque/unlit
fixture check and its ordinary portable suite. This follows the successful
[four-application GUI startup check](gui-startup-20260914.md).
The [exact-source record](validation/awt-native-source-20260914.json) includes
builds, payload correspondence, tests, source reviews and local receipt hashes.

| Check | Result |
| --- | --- |
| Release Windows GUI, locked restore | Passed; 57.42 seconds, 25 warnings, zero errors |
| Release portable test build, locked restore | Passed; 21.54 seconds, 26 warnings, zero errors |
| Ordinary portable suite | 553 passed, 191 skipped, zero failed; 7.666 seconds |
| Existing viewer page-function groups | Five passed using actual JavaScript functions with input/animation doubles |
| Actual native model | Two fixture triangles visibly rendered from the normalized document; no GLB input |
| Inspection and camera | Both identically named placements resolve to distinct exact targets; eight orbit steps produce no extra inspection |
| Pane retention | Settings hides the viewport; returning retains its source, camera and selection. Post-orbit and returned captures are byte-identical |
| Retirement | One native source acquisition/release, zero remaining graphics leases, normal window exit 0 |

The nine new portable cases cover joined source publication/cleanup (eight) and
unsupported cabinet occurrence references (one). All run in the full suite. The
preceding 14 naming, nine preparation and four traced/untraced lease cases also
passed. Explicit corpus sweeps were excluded; missing-fixture skips remain gaps.

The actual GUI payload has six managed DLL/PDB correspondence checks, including
330 physical application source documents and 53 native-renderer documents;
virtual generated documents are recorded separately. All 638 payload files are
hashed. The shader's complete embedded bytes match the pinned source. Portable
DLL/PDB checks verify 115 test and 258 application source documents, with 26
virtual generated application documents.

The native trace's `route-opened.data.sharedCommit` still contains the hard-coded
earlier `0aee567` label. It is stale diagnostic metadata, not the loaded dependency
identity. The GUI-5 checkout, executable hashes and compiled-source/PDB checks
establish the actual Shared `38179c8` payload. Original traces are preserved;
AWT's subsequent [archive checkpoint](awt-archive-browser-20260914.md) replaces
the constant with loaded assembly metadata. That later archive launch does not
exercise the parity trace route, so runtime verification of the field remains open.

## Corrections

Automatic pane loading and the explicit fixture route previously started
independent scans. Late catalog publication could clear the explicit selection
before native admission. The route now joins the existing source-load task,
including publication and lease cleanup, then selects the existing catalog row.
Failed attempts can retry; an obsolete failure cannot reset a replacement task.
Explicit callers observe load failures. BrowserSession and LatestOnlyJob remain
the source and cancellation owners.

Shared NativeSceneView now exposes an automation peer, using the same pattern as
the native media control. Renderer behavior and child discovery remain unchanged.
The exact Shared adoption changes no dependency versions or project edges; locked
restore passes without changing application locks. AWT's cabinet adapter rejects
unsupported occurrence tokens before metadata, reads or export destination
creation, retaining its existing unique record paths and duplicate-name behavior.

## Evidence boundaries

Native-1 failed before admission. Native-2 rendered the fixture but exposed the
missing viewport automation peer. Native-3 had additional input before the
harness actions, so its two scripted clicks were not an isolated picking check.
Native-4 and Native-5 stopped at foreground/focus guards without controlled clicks.
Native-6, Native-7 and Native-8 pass the short controlled sequence.

An apparent blank return image in the assistant's image previews was disproved
by the saved files: all eight post-orbit/return captures across those last three
runs have SHA256 `d1eaad48b19eae2f6a735d1f0ebe7fc4820fddf2aaf0a3c3097d554cc022e556`.
They contain the full UI and meshes; no saved blank or application redraw defect
was established. The repeated runs remain identified rather than silently
replacing the earlier evidence.

These are synthetic opaque/unlit geometry and geometric both-face picking
checks. They do not complete richer material/animation fidelity, source
replacement during native preparation, hidden/occluded picking, inspection
highlight/history/cycling, fly/walk/jump, native maps, offscreen capture, portraits,
export stress, private-corpus parity or release acceptance. Existing specialized
and browser fallback paths remain until their replacement passes.

Warning counts are specific to incremental invocations and are not a clean
analyzer census. The new source-scan/automation/reference changes have no reported
diagnostics in the final GUI build. Other actionable findings remain. Scoped
source reviews retain their actual source hashes and do not replace complete
callable-review coverage.

The original portable pass used the usual 4 GiB admission threshold. Follow-up
GUI and regression checks used the owner's explicit RAM override with checkout
exclusion and sequential isolated, single-node builds; the coordinator default
is unchanged. Local evidence totals about 8 MB under
`TestOutput/awt-post-gui-20260914`, plus the small AWT review/Node receipts. No
payload copies, new checkouts, backup generations, pushes or releases were made.
