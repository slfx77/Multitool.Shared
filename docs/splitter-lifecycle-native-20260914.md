**The focused native splitter lifecycle gate passes at Shared `4a50477cf84aa1ea19525591adcfec8f1bccbb10`.** Probes 12 and 13 consecutively pass all 15 cases and 164 assertions on the same recorded payload, including all three original removal/remount scenarios and actual queued-close/unload checks. Their owned processes (PIDs 16812 and 51964) close normally with exit 0, no failure or forced cleanup, and unchanged source/payload. All earlier failed attempts remain below; this does not complete a migration milestone or establish every native close-event ordering.

Shared's production `SplitterNameBinding` repair remains unchanged from `fe610d38c2518c9fa0c555d008391bab3ecbf305`. It gates deferred binding work with observed loading/unloading, defers exact owned-binding retirement until remount, and preserves application overrides and the current language. The subsequent checkpoints here modify Gallery checks and diagnostics. Source review alone does not establish safe access for every native close-event ordering.

Builds 1-10 refer to `SplitterLifetimeGalleryBuildN`. All completed with clean source before and after, zero errors, and the owner-authorized verification memory override; the coordinator default is unchanged.

| Build | Source | Warnings / errors | SDK / wall time |
|---|---|---:|---:|
| 1 | `e8ef7f1` | 31 / 0 | 58.42 / 61.36 s |
| 2 | `27ac416` | 30 / 0 | 78.15 / 80.46 s |
| 3 | `10712fc` | 30 / 0 | 93.73 / 96.19 s |
| 4 | `8a1a6ff` | 31 / 0 | 53.47 / 56.06 s |
| 5 | `423dc48` | 30 / 0 | 65.53 / 67.75 s |
| 6 | `971b501` | 30 / 0 | 98.84 / 102.25 s |
| 7 | `989a453` | 30 / 0 | 50.52 / 52.91 s |
| 8 | `3d87026` | 30 / 0 | 50.75 / 53.47 s |
| 9 | `cd0691f` | 30 / 0 | 59.13 / 62.04 s |
| 10 | `4a50477` | 30 / 0 | 59.81 / 62.356 s |

Build 10's unpackaged `net10.0-windows10.0.19041.0/win-x64` payload has six matching assembly/PDB pairs and 605 files totaling **240,823,878 bytes**. Minimum Windows remains 17763. Build 1's new routing CA1861 and Build 4's new lifecycle CA2219 remain historical findings corrected in subsequent probe changes. The total 30 warnings include the exact 17 documented upstream SharpGLTF warnings with their retained exception; remaining authored-code warnings stay actionable. This is not completed quality acceptance. No separate Build 1 payload receipt is retained; Build 2's receipt is not substituted for it.

Attempts below refer to `SplitterLifetimeProbeN`. Assertion totals include the assertion that fails. Exit 1 is an orderly failing probe, distinct from the earlier AWE access violation. Probe 6 never supplied a probe report.

| Probe | Source | Assertions / exit | Recorded result |
|---|---|---:|---|
| 1 | `27ac416` | 146 / 1 | All 14 prior cases pass; the new lifecycle case fails its mounted English-name baseline. No removal/remount or queued-close acceptance. |
| 2 | `10712fc` | 145 / 1 | All 14 prior cases pass; lifecycle cleanup cannot observe the original splitter loaded. No removal/remount or queued-close acceptance. |
| 3 | `8a1a6ff` | 145 / 1 | All 14 prior cases pass; lifecycle case fails the mounted original-splitter precondition. No removal/remount or queued-close acceptance. |
| 4 | `423dc48` | 145 / 1 | All 14 prior cases pass; lifecycle baseline name and cleanup loaded-state waits fail. No removal/remount or queued-close acceptance. |
| 5 | `971b501` | 144 / 1 | All 14 prior cases pass; lifecycle initial loaded-state wait fails. No removal/remount or queued-close acceptance. |
| 6 | `971b501` | - / -1 | Launcher foreground acquisition is denied before guarded hover; owned process is cleaned up. No native probe report or acceptance. |
| 7 | `989a453` | 164 / 0 | All 15 cases pass with 164 assertions, three actual removal/remount cycles and queued-close preparation/unloading; normal exit 0. |
| 8 | `989a453` | 143 / 1 | The 21-assertion lifecycle case and 13 other prior cases pass, but the prior localized-name case fails its first unowned-style assertion. Close preparation is not reached; normal exit 1. |
| 9 | `3d87026` | 164 / 0 | All 15 cases pass with 164 assertions, including the revised 24-assertion name case, three actual removal/remount cycles and queued-close work; normal exit 0. |
| 10 | `3d87026` | 144 / 1 | All 14 prior cases pass, including 24 name assertions; the initial lifecycle loaded-state wait fails again. Mounted visible state persists at initial/deadline diagnostics. Normal exit 1; no lifecycle-removal or queued-close acceptance. |
| 11 | `cd0691f` | 145 / 1 | All 14 prior cases pass with 143 assertions; lifecycle mounted-name baseline and restoration waits fail after adding observers to the mounted splitter. The probe records 1,203 Rendering callbacks but zero Loaded/Unloaded observations. Normal exit 1, total 145 assertions, no lifecycle-removal or queued-close acceptance. |
| 12 | `4a50477` | 164 / 0 | All 15 cases pass, including original lifecycle scenarios and queued close; PID 16812. |
| 13 | `4a50477` | 164 / 0 | Consecutive same-payload repeat passes all 15 cases and queued close; PID 51964. |

The successful 21-assertion lifetime case uses the same retained native splitter through three actual removals/remounts. It checks that queued localization does not publish after the observed unload, that remount reconciles the current language, that deferred retirement clears only the still-owned binding, and that newer application names survive retirement and re-enabling. Detached observations use callback counters; binding/peer reads wait for mounted readiness. Probes 7, 9, 12 and 13 additionally prepare a real binding, queue a name change immediately before close, observe shutdown unloading and exit normally. Probe 8's lifetime case passes, but its earlier name failure prevents this separate close preparation.

Probe 7 records `IsLoaded` changing from true to false immediately after adding its Loaded observer, with original parent, visibility, 8-by-582 size, XamlRoot and loaded root/column state unchanged. Probe 10's initial and five-second-deadline samples both show false while visibly mounted, with no observed lifecycle callbacks. These facts do not establish the cause of each earlier failed wait, and no failed attempt is recast as merely an early sample.

The [primary-source note](../TestOutput/awt-post-gui-20260914/splitter-isloaded-source-note.md) explains pending-Loaded bookkeeping in public Microsoft source. It explicitly distinguishes public commit `5a1af81` from the deployed DLL's unavailable public revision `aa188bf`; exact shipped-source correspondence and a general API guarantee are **not** claimed. The rendering-event candidate was executed in Probe 11: all 14 prior cases pass, but the lifecycle baseline and cleanup still fail with zero observed Loaded/Unloaded callbacks. Its 1,203 Rendering callbacks do not prove that pending Loaded dispatch was scheduled. The note now distinguishes first-listener pending membership from the separate dispatch-needed flag. The final test-only correction attaches the probe observers before constructor first mount and keeps them through drained close. Probes 12 and 13 then observe four loads and three unloads across the original lifecycle case, exact names and ownership checks, plus separate successful close preparation/unloading. They record 10 and 9 rendering callbacks respectively. The 24 old name assertions, 21 lifecycle assertions and 164 total are retained; production binding code is unchanged.

[Shared Explore registration](explore-registration-native-20260914.md) is separate: `ExploreRegistrationProbe3` passes 10 cases and 69 assertions at `4a50477`, PID 21228, normal exit 0, against Build 10's recorded payload. Probe 2 remains a historical 69-assertion pass at `3d87026`. AWE [route integration and normal shutdown](awt-explore-registration-20260914.md) now pass separately at `2a6e81e` / Shared `4a50477`, with all three native segments and eight reviewed captures; active-workflow status ownership remains open. The [AWE Models report](awt-direct-model-catalog-race-20260914.md) separately records consumer `b646235` / Shared `fe610d3`, fifteen reviewed captures and normal shutdown, preserving the original `0xC0000005` failure. Gallery success does not replace that consumer evidence, and its unsuccessful repetitions do not rewrite it.

The [evidence JSON](validation/splitter-lifecycle-native-20260914.json) retains compact hashes for 124 source-note, helper, report and raw receipt files, every build/probe conclusion, latest PDB-to-manifest checks and three focused committed source hashes. It does not duplicate the full payload or callable inventory. Native automation is not physical keyboard/assistive-technology coverage; no assets, media, exports, source replacement, cross-window behavior, complete migration, TB acceptance, cross-platform publish or release is established here.
