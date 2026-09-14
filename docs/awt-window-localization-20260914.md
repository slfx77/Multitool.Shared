# AWE window ownership and deferred localization

AWE `14257e317e769aa0770b6520040b9e58b611bb93` consumes Shared
`448d82259b6570e501c8f890ccb73325b4c3ce64`. These are ordinary local Git
checkpoints in the existing implementation checkouts. The other consumers retain
their previous pins. No new checkout, backup generation or payload copy was made.

The remaining `MainWindow.Instance` and `UiText.Language` references are removed.
Archive, both retained model viewers and the native ASE presenter use their
actual window's services. `UiText` delegates to Shared's existing localization
controller. Declarations created before ownership wait on their target; native
loading or explicit context assignment resolves them without replacing controls.
Raw values, including equal-value writes through `SetRaw`, retire pending display
bindings. The existing formatter, catalog and declaration parser remain shared.

Camera menu items and Texture filter choices receive explicit ownership before
first opening. Archive retains selected references and its source lease before
the export picker; cancellation and window closure reject late destinations.
The private application context is now `WindowWorkflowContext`, retaining the
same workspace, source session and lifetime owners.

| Verification | Result and exact scope |
| --- | --- |
| Shared gallery Release | Pass at `448d822`; 30 existing warnings, no errors. |
| Native localization probe | Ten cases, 43 assertions; real dependency properties, ancestor loading, detached menus, raw overrides, reentrancy, independent controllers and disposal. Normal exit and owner release. |
| AWE Windows Release | Pass at `14257e3`; 23 application warnings, no errors. Six DLL/PDB pairs checked against source; 640 distributable files hashed in place. |
| Portable build/tests on Windows | Pass at `60b4737`: 605 passed, 191 explicit skips. The subsequent application delta changes only a Windows-only `App` file and its review; the project excludes that directory from the portable target. This is not a fresh portable build or Linux run at `14257e3`. |
| Seven persistent folder panes | Initial and pseudo-localized visits retain recorded native control identities and source. Nine Texture choices and six first-open camera captions resolve; native input/export pickers retain the correct HWND owner. |
| Archive | List/thumbnail selection, search, filters, pseudo-localization, exact relative exports with duplicate names, partial failures, preserved successful outputs, source replacement and normal close pass. Preferences restored byte-for-byte. |
| Native media/waveform | Native-clock advance, paused/playing seeks, elapsed/total timestamps, mono-to-stereo replacement, retained controls/checks, contextual image controls and stop/reset on pane departure pass. |
| Native Models | Two distinct placed triangle identities, orbit without an extra pick, retained camera through Settings, one source acquisition/release, zero remaining graphics leases and normal exit pass. |

The first application GUI check found an empty accessible name for the initial
Texture depth choice. Explicit ownership of the existing items and their content
corrected it; the unchanged assertions pass at `14257e3`. A separate archive
harness attempt did not observe a flyout reopening between consecutive edits.
The corrected harness checks the actual stock ExpandCollapse capability and
completed state before continuing. Both attempts remain recorded; the earlier
archive attempt is not evidence of a translation failure or completed exports.

The first gallery build introduced one CA1859 warning in the new probe factory;
the concrete return type removes it. Existing owned warnings remain outstanding:
the full AWE build at `60b4737` reports 23 application, eight Shared-owned and 17
upstream diagnostics. The later incremental build does not re-emit dependency
diagnostics. Only the documented exact 17 upstream warnings have an exception.

The payload inventory separates the retained WebView's mutable user-data folder
from distributable binaries and viewer assets. That existing folder was preserved
in place. Its initial 151 files were not compiled output; six source/PDB checks
and all distributable hashes are retained in the corrected inventory.

This completes the scoped global-owner removal and binding adoption, not the
whole shell/localization milestone. Story and animation options still contain
literal display captions; story selection currently parses its label and must
retain a stable gate identity when localized. Shared panel composition and
workflow registration remain next AWE work. Rich renderer parity, custom codecs,
domain presentation, final publishes, current Linux/macOS checks, complete
callable review coverage and the rest of all six milestones remain outstanding.

These small fixtures do not establish large-cache behavior, long/unknown-duration
media, in-flight decoder/picker shutdown races, active-session language changes,
resource collectibility, occlusion/material parity or native GLB rendering. The
direct GLB check exercises the retained browser fallback. Native Models evidence
is geometric; the six menu captions were checked through UI Automation, while
the owned-window capture does not include the entire external popup.

Exact source identities, artifact hashes, failed attempts and limits are in
[the compact acceptance record](validation/awt-window-localization-20260914.json).
The preceding context extraction remains documented in
[its original record](awt-window-workflow-context-20260914.md).
