# DevTools single-target evaluation qualification - October 21, 2026

The source slice passed its focused qualification through two separate accepted phases: **new3 passed 3 cases / 2 methods on the corrected R3 test PE**, and **original21 passed 21 cases / 14 methods on the R1 test PE**. Both owned apphosts exited 0 without watchdog expiry, drained output and released their leases. This composes two phase results; it is not a combined 24-case run on the current test PE.

| Full build, Release `net10.0` | Warnings / errors | Reported elapsed |
|---|---|---|
| Production runtime | 16 / 0 | 26.02 seconds |
| Tests R1 | 2 / 0 | 21.17 seconds |
| Tests R2 | 2 / 0 | 23.51 seconds |
| Tests R3 | 2 / 0 | 16.36 seconds |

The runtime was not rebuilt for the fixture repairs. Build times are observations, not speedup measurements. The [validation record](validation/devtools-single-target-evaluation-20261021.json) binds logs, reports, source revisions and payloads by SHA-256. The final new test file has **0 actionable diagnostics** in the [R3 review](../TestOutput/devtools-single-target-20261021/tests-r3-diagnostics.json). Existing S4036 at `MsBuildReader.cs:96` and S3358 at `:188` remain open in unchanged members; other source warnings were not re-audited.

`MsBuildReader.ReadAsync` reuses complete initial evaluated Properties and Items only when `TargetFrameworks` is blank, existing split/trim rules select exactly one token, and that token exactly matches the initial `TargetFramework` using Ordinal comparison. All `TargetFrameworks` declarations retain globally pinned inner evaluations, including a one-entry list. The tests exercise conditional Compile, DefineConstants, project-reference metadata, central package version and unchanged fixture paths/bytes through the real analyzer.

This deliberately repairs ordinary default single-target evaluation. An initial local `TargetFramework` can differ from a second query with global `-p:TargetFramework`, which affects early imports/property groups. Universal equivalence to historical graph output is not claimed. CLI names/options and JSON field contracts are unchanged; those compatibility claims are separate from the semantic repair.

| Current source slice | SHA-256 |
|---|---|
| `src/Slfx77.Multitool.DevTools/MsBuildReader.cs` | `43f6b575a0bb49bf9928848683c33997fb7f426ab5dcb879a2d9ffe0f952d444` |
| `tests/Slfx77.Multitool.DevTools.Tests/MsBuildReaderTests.cs` | `d3e35b68e78ce78bd63e470c5c20f90db57875c50e237ca286345c9b241bba3c` |

The [R3 manifest](../TestOutput/devtools-single-target-20261021/source-r3.json) records base `be9da30e01f7e8e0f43a427e65d9925c69de8563` plus these working-file hashes; no new source commit is asserted here. Runtime PDB correspondence covers **42 physical documents / 0 virtual**; each test PDB covers **19 physical / 0 virtual**. Comparing R1 and R3 recorded document hashes changes only `MsBuildReaderTests.cs`; the other **18** documents and runtime `F10E7E77...` are unchanged. The [composition receipt](../TestOutput/devtools-single-target-20261021/qualification-composition-r3.json) therefore retains original21's exact sealed selectors and pass without another original-cohort/runtime run. Its **291.573501-second** phase interval includes admission and cleanup.

Both failed fixture revisions remain preserved: R1 new3 had **1 pass / 2 failures** from joining `MethodRecord.Project` to `project.Id`; R2 had **1 pass / 2 failures** from expecting one reference edge instead of `declared` plus `excluded-from-compilation`. R3 checks the path/framework join and both edge resolutions. The original scratch helper also allowed pipeline output from unassigned `GetResult()` to override its Boolean gate; its overall exit 0 was not whole-gate proof. The R3 helper suppresses that output and explicitly checks the receipt's Boolean `passed` value. The [R3 new3 receipt](../TestOutput/devtools-single-target-20261021/new-results-r3/result.json) and [retained original21 receipt](../TestOutput/devtools-single-target-20261021/original-results/result.json), with their case reports, are the phase authorities.

The [R3 callable review](complexity/devtools-single-target-evaluation-20261021.json) is a byte-for-byte copy of [its source record](../TestOutput/devtools-single-target-20261021/callable-review-r3.json), SHA-256 `f9c77ab9142066f9e727d565a35d864d505d20590b8545dd860a4509f6c82bb2`, with no entry alterations during this copy. It covers four scoped callable groups and actual external MSBuild/filesystem costs. It does not establish a hard elapsed-time bound or all-M6 completion.

The [historical delegate watchdog evidence](validation/devtools-delegate-types-20261020.json) remains distinct. No sole timeout cause, measured speedup, complete graph regeneration, repository-wide quality, consumer adoption or native/GUI qualification is claimed. Owned-parent absence does not separately certify all descendants.
