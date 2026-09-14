# AWE window workflow context verification

AWE `0f6398035a5c1a5a5e4a6b31f565b09aa567e869`, pinning Shared
`02ef90079c259f7d82b842757795b906e1ade311`, passes the scoped window-service
adoption checks. These are committed checkpoints in the existing implementation
checkouts; no other consumer pin, public release or hosting changed.

Shared WinUI now implements native folder/file pickers with explicit window
ownership and borrowed localization/status services. AWE injects those services
and its existing workspace into seven retained folder panes. Source loading still
uses the shared `BrowserSourceLoad`; input policy, prepared media and domain
interpretation remain with their existing owners. Audio/Textures retain the exact
language service they subscribe to. Late picker/status results respect shutdown.

| Check | Current result |
| --- | --- |
| Windows GUI Release build | Pass; 48 warnings, zero errors; SDK elapsed 1:07.47 |
| Portable target build on Windows | Pass; 25 warnings, zero errors; SDK elapsed 0:19.81 |
| Ordinary portable suite on Windows | 605 passed, 191 explicit fixture skips, zero failures |
| Payload correspondence | Six managed assemblies/PDBs verified against source; 640 runtime files, 248,857,715 bytes hashed in place |
| Native Models route | Two distinct geometric picks; orbit and camera retained through Settings; balanced source/native retirement |
| Seven-pane interaction | Scripts, Levels, Scenes, Grids, Models, Textures and Audio opened; recorded UIA elements/runtime IDs retained through live pseudo-localization |
| Native pickers | Four owner chains verified against the exact AWE HWND; input-folder, model-file and export-folder dismissal preserved Explore source |
| Direct model opening | Existing tiny GLB selected as the pane-local catalog; Explore source unchanged; existing browser fallback retained |
| Shutdown | Both successful runs exited normally with code 0, no remaining graphics leases or recorded cleanup failures; preferences restored |

The GUI warning count includes dependencies that the previous incremental build
did not recompile. All 25 dependency warning identities match the earlier full
GUI graph, with unchanged implicated source blobs. Two AWE “make static” warnings
disappeared because their handlers now use instance services. No new diagnostic
was introduced. The 23 remaining AWE and eight owned Shared diagnostics remain
outstanding; only the previously documented exact 17 upstream warnings retain an
exception.

The first three wider desktop attempts are retained as incomplete harness runs:
an unexpanded navigation parent, an incorrect automation comparison API, and an
obscured passive screenshot. Each AWE instance closed normally and preferences
were restored. The fourth run corrected those harness issues and passed without
an intervening application change. It used the standard native expansion pattern,
the actual UI Automation comparison API and the existing owned-window capture
helper. The application source was not altered to satisfy the harness.

The [compact receipt](validation/awt-window-workflow-context-20260914.json) binds
source, builds, tests, PDB correspondence, native traces, screenshots, interrupted
attempts and observed limits. Full logs remain under
`TestOutput/archive-waveform-20260914/WorkflowContext*` and
`TestOutput/awt-post-gui-20260914/WorkflowContext*`. No payload copy or routine
backup generation was made. The owned picker adaptation uses the scoped 0BSD
provenance in its distributed `Workflows/NOTICE.md`; imported terms are unchanged.

## Remaining scope

This check used one tiny ASE catalog, leaving the other six format catalogs empty.
It does not establish their media/format fidelity, an export write, a pending-picker
shutdown race, source replacement stress or complete migration. Native file filter
metadata was not exposed by the picker peers; exact extensions were checked in
source only. GLB uses the existing browser fallback and is not native fidelity
acceptance. Current Linux/macOS, recursive checkout and publish gates remain open.

The next ownership step removes the remaining Archive export picker and retained
viewer globals, then resolves initial and detached display declarations through
the existing shared localization controller. The current `UiText` fallback also
serves dynamically created detached labels, so deleting it before deferred binding
is implemented would break valid presentation paths. The viewer/native lifetimes
and source leases remain explicit acceptance requirements during that extraction.

Full workflow registration, reusable panel composition, custom codecs, richer
native scenes, domain presentation and all other accepted requirements remain in
the same [application workflow](application-migration-workflows.md). Scoped callable
reviews do not complete the broader quality inventory; source changes invalidate
affected earlier whole-method reviews until refreshed.
