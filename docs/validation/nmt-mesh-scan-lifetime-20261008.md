# Neversoft window-owned mesh scans

October 8, 2026. Implementation and focused consumer checks are complete for this
slice. The six milestones and TB1–TB6 remain incomplete.

## Source and behavior

NMT `00c6d5d265a4b7df38a25cb0fe33c78ae4139438` replaces the process-static
mesh catalog with one window-owned `MeshTabScanSession`, injected into Models and
Levels. Existing Shared `BrowserSourceLoad` and `LatestOnlyJob` retain the exact
source during discovery, share one scan across both slices, reject stale
publication and drain canceled workers. Existing scan order and format policies
remain unchanged. Picker actions capture their initiating preview, visibility,
rendering options and names before awaiting the picker.

NMT `59791abd78d9d54102e6ccbf2f4491ea5a2b1dd7` repairs cancellation of
`ScanSummaryDialog`: the dispatcher receives a managed lambda rather than a
delegate targeting the projected WinRT `Hide` method. Recorded and working Shared
pin remains `7229247640ab3084da9874f08333255969938b30`.

## Validation

| Check | Result and boundary |
| --- | --- |
| Shared lifetime primitives | 43 existing BrowserSourceLoad/LatestOnlyJob cases pass; unchanged tested implementation matches the pin. |
| NMT mesh policies | 29 existing slicing, output planning and GUI file-filter cases pass; these portable policies were unchanged. |
| Windows Full build | Final application build: 348 warnings, zero errors, no diagnostics in changed files. Existing diagnostic debt remains. |
| Actual Maps-first browsing | Maps reports no levels and one model; Models displays the original DDM row and a native 1,478-triangle preview. |
| Preview and selection | Collapsing the file panel retains the preview; refresh republishes the model; unchecked export selection survives Maps → Models. |
| Dialog-close regression | Initial committed build hangs after Close because cancellation throws `InvalidCastException` in `DispatcherQueue.TryEnqueue`. Manual Cancel allows exit. Final repaired build closes with the Maps Scan Summary open, exits 0, and has empty stderr. |

The initial browsing checks use `00c6d5d2`. The final close regression uses
`59791abd`; its only runtime difference is the dialog callback. Source and payload
hashes, test/build logs, both outcomes and cleanup are retained under
[`TestOutput/nmt-mesh-scan-20261008`](../../TestOutput/nmt-mesh-scan-20261008).
The owned windows exited normally. Two temporary hardlinks and a synthetic file
were removed; original fixture hashes are unchanged. Evidence is under 1 MiB.

Actual native preview with the file panel collapsed:

![Native Neversoft model preview](../../TestOutput/nmt-mesh-scan-20261008/maps-first-native.png)

## Remaining ownership and acceptance

This scan lease does not yet retain the archive catalog through later previews or
exports. The legacy scanner still opens its own root/children, and conversion jobs
still need independently retained input leases and awaited retirement. These are
the next implementation slice. Picker-time source replacement, forced
uncooperative decoder cancellation, multiple simultaneous windows, broader
geometry/animation fidelity, platform publishes and repository-wide quality are
not accepted by these checks.

No peer pins, private corpora, original staged deletions, unrelated source or
release documentation changed. No WSL, backup, payload copy or publication ran.
