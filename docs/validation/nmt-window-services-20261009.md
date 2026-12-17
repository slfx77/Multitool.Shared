# Neversoft independent window services — October 9, 2026

NMT **0a46f222fcfbd6af1f45418c6245ce588288a32b** injects the existing Shared
`IWindowWorkflowServices` into Archive, Unpacker and Hash Reviewer. Their native
file/folder picker and status calls no longer look up `MainWindow.Instance`.
Shared runtime and the exact recorded/working submodule commit
**eb59dad449d7761341b38f72d3dac42bcb45097e** are unchanged.

| State | Evidence |
| --- | --- |
| Implementation | Four canonical application files committed; consumers call the existing Shared implementation directly. |
| Consumer integration | Actual Windows Release x64/19041 Full-analyzer build passes. Composition configures the retained panes before activation. |
| Acceptance | Focused WinUI review passes; new interactive owner/picker/language checks remain open. This is not release qualification. |

Archive's language subscription now uses its injected window controller rather
than waiting for Loaded. Configuration rejects null, disposed panes and a
different owner; repeating the same owner is harmless. Archive unsubscribes
synchronously before draining shutdown. Picker filters, canceled/late-result
guards, independent input and job ownership, review/session data and Unpacker raw
status wording remain intact. No layout, decoder, conversion or CLI change.

The actual consumer build reports **339 warnings / 0 errors** in **254.671 seconds**
including coordinator overhead, with no diagnostics in the four changed files.
Inherited diagnostic and package debt remains. Four source hashes and 28 lock
files stayed fixed; normalized committed source matches the candidate that was
built. [The JSON receipt](nmt-window-services-20261009.json) identifies the exact
application DLL and hashes. The build used the maintained coordinator, default
memory admission, one node, Full analyzers, all project references and
`--no-restore`; it is not a clean recursive restore or publish.

No new portable checks were run because only Windows application sources changed.
No GUI windows, source/payload copies, backups, WSL or publication were introduced.
The completed build log was compressed and byte-verified, freeing **239,221 bytes**.
Four inherited staged SampleGenerator deletions and the unstaged README remain
preserved. Previously rejected cleanup was not retried.

Next, localize pane-authored Archive rejection and Unpacker status messages through
the existing controller, keeping reader diagnostics and machine fields invariant.
Broader workflow-specific status/progress authority remains separate: this change
does not replace the application's existing `GlobalProgress` implementation or
close the full M1–M6/TB1–TB6, fidelity, quality, licensing and release obligations.
