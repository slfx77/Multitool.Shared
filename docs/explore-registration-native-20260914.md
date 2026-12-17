# Shared Explore registration native acceptance

**Current repeat acceptance: Shared `4a50477cf84aa1ea19525591adcfec8f1bccbb10` passes the same 10 native routing cases and 69 assertions.** `ExploreRegistrationProbe3` (PID 21228) closes normally with exit 0, no failure or forced cleanup, and unchanged source/payload. Build 10 passes with 30 warnings and zero errors in 59.81 SDK seconds / 62.356 seconds overall; six assembly/PDB pairs and 605 runtime files / 240,823,878 bytes match. The exact 17 upstream SharpGLTF warnings retain their documented exception; remaining authored-code findings stay actionable.

`ExploreRegistrationProbe2` also passed 69 assertions at `3d87026` (PID 34888, normal exit 0). The eight focused source files are unchanged from `27ac416` and match Build 10's PDB hashes. The [splitter lifecycle report](splitter-lifecycle-native-20260914.md) separately records two consecutive 15-case/164-assertion passes on the same latest payload and preserves all failed earlier attempts. AWE now passes [scoped route integration and normal shutdown](awt-explore-registration-20260914.md) at `2a6e81e` / Shared `4a50477`, with all three native segments and eight separately reviewed captures. Active-workflow status ownership remains open. The older Models checkpoint remains `b646235` / `fe610d3`.

The initial acceptance below retains its original source, counts and payload; the evidence JSON records both later repetitions separately.

**The actual native Gallery passes 10 routing cases and 69 assertions at Shared `27ac4168b311d6d2eda7dbe70d1b9bb681c13da1`.** PID 55852 completed, released its owners and closed normally with exit 0, without forced cleanup or reported errors. The launcher verified unchanged source and all 605 payload files before and after the run. **AWE adoption remains unapplied at this checkpoint; this is shared implementation acceptance, not consumer acceptance.**

The implementation commit is `e8ef7f16bd828fa5dc38b0b4a60338c80553738c`. Follow-up `27ac416` moves the probe's unchanged limitation strings into a static readonly array to resolve its new CA1861 warning. Product routing remains unchanged from `e8ef7f1`.

| Recorded build | Source | SDK / total time | Result |
|---|---|---|---|
| SplitterLifetimeGalleryBuild1 | `e8ef7f1` | 58.42 / 61.36 s | 31 warnings, 0 errors; new probe CA1861 retained as historical evidence. |
| SplitterLifetimeGalleryBuild2 | `27ac416` | 78.15 / 80.46 s | 30 warnings, 0 errors; new CA1861 corrected. |

Both builds began and ended with clean source. The final payload has six verified assembly/PDB pairs and 605 files totaling 240,803,189 bytes. The target is the unpackaged native Gallery, `net10.0-windows10.0.19041.0/win-x64`, minimum Windows 17763. The recorded memory override applies to this owner-authorized verification; the coordinator's default admission policy is unchanged. The remaining 30 warnings are not accepted as a completed quality pass.

`ExploreRegistrationProbe1` ran `--explore-registration-probe` against that payload. Its cases use actual retained XAML objects, native selection/visibility callbacks, dispatcher/layout progress and the production presentation-activity observer. They do not simulate media or game processing.

| Case | Assertions |
|---|---:|
| Retained factories and defaults | 8 |
| Identity and registration rejections | 15 |
| Idempotent navigation and localization | 9 |
| Inactive Settings and atomic availability | 9 |
| Archive variants and child restoration | 8 |
| Native policy reentrant selection | 4 |
| Callback reentrant selection | 4 |
| Failed activity retry | 4 |
| Failed variant retry | 5 |
| Failed activation before variant | 3 |

All eight pane factories execute once. Same-route and language changes retain native pane/navigation instances, text selection and independent fixture content, with no callback, visibility or presentation-departure churn for those operations. Application route labels, including unopened menus, update through the borrowed window localization controller. The existing Data/Maps/Assets parents remain usable; foreign native items and duplicate parent/child automation identities are rejected.

Settings retains global selection while a background source policy changes; no preview activates until the chosen route returns. Availability input is copied and validated before publication. One retained Archive pane handles Data/Assets variants, repeated selection is idempotent, and returning to folder policy restores the remembered Models child and content. An actual native Visibility callback selects another route while policy publication is underway: logical unavailability already applies, intermediate activation is suppressed, and the final route wins. Reentrant activity callbacks likewise leave the effective final route and parent notification consistent.

The passing failure cases inject controlled delegate exceptions. A failed outgoing stop prevents incoming activation until the stop succeeds. A failed variant remains unapplied and retries. Following failed activation with unknown side effects, changing that pane's variant requires successful deactivation first. These assertions establish the tested retry/order behavior, not rollback of arbitrary application side effects or coverage of every reentrancy combination.

The shell borrows factories, returned controls, delegates and application localization. Applications still mount and dispose their controls and own sources, leases, asynchronous task drains, playback, jobs and ordered shutdown. The probe records eight pane loads and no observed pane unload during the run; this does not claim application renderer/resource ownership coverage.

The [evidence JSON](validation/explore-registration-native-20260914.json) hashes 18 receipts/helpers, checks the embedded probe against its standalone report, verifies the 69-assertion sum, cross-checks all six assembly/PDB pairs against the payload manifest, and ties eight focused committed source files to their PDB source hashes. Physical and Git-blob hashes remain separate where line endings differ. No payload copies were created; receipts identify the historical build even if its output directory is reused.

Physical input, screenshots, assistive-technology workflows, long-string layout, actual AWE sources, asynchronous renderers, playback, exports, preferences, cross-window behavior and consumer parity remain outside this probe. The prepared AWE MainWindow patch has not been applied as part of this acceptance. The build directory names mention splitter lifetime, but this routing probe does not validate the separate AWE splitter shutdown access violation or its repair. No TB item, complete migration milestone, release or cross-platform acceptance is completed by this result.
